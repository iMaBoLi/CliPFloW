using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ClipFlow.Core;

/// <summary>
/// SQLite storage with an in-memory copy of the history. Search and filtering run on the copy,
/// so they stay instant and keep working when the content on disk is encrypted.
/// Used from the UI thread only.
/// </summary>
public sealed partial class Database : IDisposable
{
    private readonly AppSettings _settings;
    private SqliteConnection _db = null!;
    private readonly List<ClipItem> _items = new();

    public IProtector Protector { get; private set; }
    public IReadOnlyList<ClipItem> Items => _items;
    public List<ClipCollection> Collections { get; } = new();
    public string ImageDirectory => Path.Combine(_settings.DataDirectory, "images");
    private string DbPath => Path.Combine(_settings.DataDirectory, "clipflow.db");

    public event Action? Changed;

    public Database(AppSettings settings, IProtector protector)
    {
        _settings = settings;
        Protector = protector;
        Directory.CreateDirectory(ImageDirectory);
        OpenWithRecovery();
        // The database records its own format, so settings and data cannot disagree.
        var encrypted = Scalar("PRAGMA application_id") is long id && id == EncryptedMark;
        Protector = encrypted ? AesProtector.Open(settings.DataDirectory) : protector;
        _settings.Encrypt = encrypted;
        Load();
    }

    private void OpenWithRecovery()
    {
        try { Open(); }
        catch (SqliteException ex)
        {
            App.Log(ex);
            _db.Dispose();
            SqliteConnection.ClearAllPools();
            if (File.Exists(DbPath)) File.Move(DbPath, $"{DbPath}.corrupt-{DateTime.Now:yyyyMMddHHmmss}");
            File.Delete(DbPath + "-wal");
            File.Delete(DbPath + "-shm");
            if (File.Exists(DbPath + ".bak")) File.Copy(DbPath + ".bak", DbPath);
            Open();
        }
    }

    private void Open()
    {
        _db = new SqliteConnection($"Data Source={DbPath}");
        _db.Open();
        if (Scalar("PRAGMA quick_check") as string != "ok") throw new SqliteException("database is corrupt", 11);
        Run("PRAGMA journal_mode=WAL");
        Run("PRAGMA synchronous=NORMAL");
        Run("PRAGMA secure_delete=ON");
        Run(@"CREATE TABLE IF NOT EXISTS items(id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER, text TEXT, image TEXT, source TEXT,
              created INTEGER, uses INTEGER DEFAULT 0, pinned INTEGER DEFAULT 0, favorite INTEGER DEFAULT 0, category TEXT DEFAULT '',
              slot INTEGER DEFAULT 0, hash TEXT, size INTEGER)");
        Run("CREATE TABLE IF NOT EXISTS collections(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT)");
        Run("CREATE TABLE IF NOT EXISTS item_collections(item INTEGER, collection INTEGER, PRIMARY KEY(item, collection))");
        Run("CREATE TABLE IF NOT EXISTS templates(id INTEGER PRIMARY KEY AUTOINCREMENT, title TEXT, body TEXT)");
        Run("CREATE TABLE IF NOT EXISTS stats(day TEXT PRIMARY KEY, copies INTEGER DEFAULT 0, pastes INTEGER DEFAULT 0)");
        foreach (var column in new[] { "html", "rtf" })
            if (Scalar($"SELECT COUNT(*) FROM pragma_table_info('items') WHERE name='{column}'") is long found && found == 0)
                Run($"ALTER TABLE items ADD COLUMN {column} TEXT");
        if (Scalar("PRAGMA user_version") is long version && version == 0)
        {
            foreach (var name in new[] { "Programming", "Work", "Personal", "Frequently used" })
                Run("INSERT INTO collections(name) VALUES($a)", name);
            Run("PRAGMA user_version=1");
        }
    }

    private void Load()
    {
        _items.Clear();
        Collections.Clear();
        using (var command = Command("SELECT id,kind,text,image,source,created,uses,pinned,favorite,category,slot,hash,size,html,rtf FROM items ORDER BY created DESC"))
        using (var r = command.ExecuteReader())
            while (r.Read())
            {
                try
                {
                    _items.Add(new ClipItem
                    {
                        Id = r.GetInt64(0), Kind = (ClipKind)r.GetInt32(1), Text = Protector.Unprotect(r.GetString(2)),
                        ImagePath = r.IsDBNull(3) ? null : r.GetString(3), SourceApp = r.GetString(4),
                        CreatedAt = new DateTime(r.GetInt64(5)), UseCount = r.GetInt32(6), Pinned = r.GetBoolean(7),
                        Favorite = r.GetBoolean(8), Category = r.GetString(9), QuickSlot = r.GetInt32(10),
                        Hash = r.GetString(11), Size = r.GetInt64(12),
                        Html = r.IsDBNull(13) ? null : Protector.Unprotect(r.GetString(13)),
                        Rtf = r.IsDBNull(14) ? null : Protector.Unprotect(r.GetString(14))
                    });
                }
                catch (Exception ex) when (ex is CryptographicException or FormatException) { App.Log(ex); }
            }
        using (var command = Command("SELECT id,name FROM collections ORDER BY id"))
        using (var r = command.ExecuteReader())
            while (r.Read()) Collections.Add(new ClipCollection(r.GetInt64(0), r.GetString(1)));
        var byId = _items.ToDictionary(i => i.Id);
        using (var command = Command("SELECT item,collection FROM item_collections"))
        using (var r = command.ExecuteReader())
            while (r.Read())
                if (byId.TryGetValue(r.GetInt64(0), out var item)) item.Collections.Add(r.GetInt64(1));
    }

    /// <summary>Adds a capture. A repeat of the newest item is ignored; an older duplicate moves to the top.</summary>
    public bool Add(ClipItem item, byte[]? image = null)
    {
        var newest = _items.OrderByDescending(i => i.CreatedAt).FirstOrDefault();
        if (newest?.Hash == item.Hash) return false;
        var old = _items.FirstOrDefault(i => i.Hash == item.Hash);
        if (old != null)
        {
            old.CreatedAt = DateTime.Now;
            old.Html = item.Html;
            old.Rtf = item.Rtf;
            _items.Remove(old);
            _items.Insert(0, old);
            Update(old);
        }
        else
        {
            if (image != null)
            {
                item.ImagePath = Guid.NewGuid().ToString("N") + ".img";
                File.WriteAllBytes(Path.Combine(ImageDirectory, item.ImagePath), Protector.Protect(image));
            }
            Insert(item);
            _items.Insert(0, item);
        }
        Count("copies");
        Trim();
        Changed?.Invoke();
        return true;
    }

    private void Insert(ClipItem i)
    {
        Run("INSERT INTO items(kind,text,image,source,created,uses,pinned,favorite,category,slot,hash,size,html,rtf) VALUES($a,$b,$c,$d,$e,$f,$g,$h,$i,$j,$k,$l,$m,$n)",
            (int)i.Kind, Protector.Protect(i.Text), i.ImagePath, i.SourceApp, i.CreatedAt.Ticks, i.UseCount, i.Pinned, i.Favorite, i.Category, i.QuickSlot, i.Hash, i.Size, Seal(i.Html), Seal(i.Rtf));
        i.Id = (long)Scalar("SELECT last_insert_rowid()")!;
        foreach (var c in i.Collections) Run("INSERT OR IGNORE INTO item_collections VALUES($a,$b)", i.Id, c);
    }

    private string? Seal(string? value) => value == null ? null : Protector.Protect(value);

    public void Update(ClipItem i)
    {
        Run("UPDATE items SET kind=$a,text=$b,created=$c,uses=$d,pinned=$e,favorite=$f,category=$g,slot=$h,html=$j,rtf=$k WHERE id=$i",
            (int)i.Kind, Protector.Protect(i.Text), i.CreatedAt.Ticks, i.UseCount, i.Pinned, i.Favorite, i.Category, i.QuickSlot, i.Id, Seal(i.Html), Seal(i.Rtf));
        Run("DELETE FROM item_collections WHERE item=$a", i.Id);
        foreach (var c in i.Collections) Run("INSERT OR IGNORE INTO item_collections VALUES($a,$b)", i.Id, c);
    }

    public void Save(IEnumerable<ClipItem> items)
    {
        Transaction(() => { foreach (var item in items) Update(item); });
        Changed?.Invoke();
    }

    /// <param name="keepImages">Leaves image files on disk so <see cref="Restore"/> can bring the items back.
    /// Call <see cref="DropImages"/> once undo is no longer offered.</param>
    public void Delete(IEnumerable<ClipItem> items, bool keepImages = false)
    {
        var doomed = items.ToList();
        Transaction(() =>
        {
            foreach (var item in doomed)
            {
                Run("DELETE FROM items WHERE id=$a", item.Id);
                Run("DELETE FROM item_collections WHERE item=$a", item.Id);
            }
        });
        foreach (var item in doomed) _items.Remove(item);
        if (!keepImages) DropImages(doomed);
        Changed?.Invoke();
    }

    /// <summary>Puts just-deleted items back. Content captured again in the meantime is not duplicated.</summary>
    public void Restore(IEnumerable<ClipItem> items)
    {
        var back = items.Where(i => _items.All(existing => existing.Hash != i.Hash)).ToList();
        Transaction(() => { foreach (var item in back) Insert(item); });
        _items.AddRange(back);
        _items.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
        DropImages(items.Except(back));
        Changed?.Invoke();
    }

    /// <summary>Deletes the image files of items that are no longer in the history.</summary>
    public void DropImages(IEnumerable<ClipItem> items)
    {
        foreach (var item in items)
            if (item.ImagePath != null && _items.All(i => i.ImagePath != item.ImagePath))
                File.Delete(Path.Combine(ImageDirectory, item.ImagePath));
    }

    /// <summary>Applies age, count and size limits. Pinned, favorite and collected items are never removed.</summary>
    public void Trim()
    {
        static bool Keep(ClipItem i) => i.Pinned || i.Favorite || i.Collections.Count > 0;
        var removable = _items.Where(i => !Keep(i)).OrderByDescending(i => i.CreatedAt).ToList();
        var doomed = new HashSet<ClipItem>();
        if (_settings.RetentionDays > 0)
            doomed.UnionWith(removable.Where(i => i.CreatedAt < DateTime.Now.AddDays(-_settings.RetentionDays)));
        if (_settings.HistoryLimit > 0) doomed.UnionWith(removable.Skip(_settings.HistoryLimit));
        if (_settings.MaxHistoryMb > 0)
        {
            var total = _items.Sum(i => i.Size);
            var max = _settings.MaxHistoryMb * 1024L * 1024;
            for (var n = removable.Count - 1; n >= 0 && total > max; n--)
            {
                doomed.Add(removable[n]);
                total -= removable[n].Size;
            }
        }
        if (doomed.Count > 0) Delete(doomed);
    }

    private const int EncryptedMark = 0x43465A01;

    /// <summary>Rewrites all content encrypted or plain, then removes traces of the old form.</summary>
    public void SetEncryption(bool enabled)
    {
        if (enabled == _settings.Encrypt) return;
        IProtector next = enabled ? AesProtector.Open(_settings.DataDirectory) : new PlainProtector();
        var templates = Templates();
        // New image files are written first and swapped in only after the database commits.
        var renamed = new Dictionary<ClipItem, (string Old, string New)>();
        foreach (var item in _items.Where(i => i.ImagePath != null))
        {
            var bytes = ReadImage(item);
            if (bytes == null) continue;
            var name = Guid.NewGuid().ToString("N") + ".img";
            File.WriteAllBytes(Path.Combine(ImageDirectory, name), next.Protect(bytes));
            renamed[item] = (item.ImagePath!, name);
        }
        var previous = Protector;
        Protector = next;
        try
        {
            Transaction(() =>
            {
                foreach (var item in _items) Update(item);
                foreach (var (item, names) in renamed) Run("UPDATE items SET image=$a WHERE id=$b", names.New, item.Id);
                foreach (var template in templates) SaveTemplate(template);
                Run($"PRAGMA application_id={(enabled ? EncryptedMark : 0)}");
            });
        }
        catch
        {
            Protector = previous;
            foreach (var names in renamed.Values) File.Delete(Path.Combine(ImageDirectory, names.New));
            throw;
        }
        foreach (var (item, names) in renamed)
        {
            item.ImagePath = names.New;
            File.Delete(Path.Combine(ImageDirectory, names.Old));
        }
        _settings.Encrypt = enabled;
        Run("VACUUM");
        Run("PRAGMA wal_checkpoint(TRUNCATE)");
        File.Delete(DbPath + ".bak"); // the old backup holds the previous form
        Backup();
    }

    public void AddCollection(string name)
    {
        Run("INSERT INTO collections(name) VALUES($a)", name);
        Collections.Add(new ClipCollection((long)Scalar("SELECT last_insert_rowid()")!, name));
        Changed?.Invoke();
    }

    public void DeleteCollection(ClipCollection collection)
    {
        Run("DELETE FROM item_collections WHERE collection=$a", collection.Id);
        Run("DELETE FROM collections WHERE id=$a", collection.Id);
        Collections.Remove(collection);
        foreach (var item in _items) item.Collections.Remove(collection.Id);
        Changed?.Invoke();
    }

    public List<ClipTemplate> Templates()
    {
        var list = new List<ClipTemplate>();
        using var command = Command("SELECT id,title,body FROM templates ORDER BY title");
        command.Transaction = _transaction;
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            try { list.Add(new ClipTemplate(r.GetInt64(0), Protector.Unprotect(r.GetString(1)), Protector.Unprotect(r.GetString(2)))); }
            catch (Exception ex) when (ex is CryptographicException or FormatException) { App.Log(ex); }
        }
        return list;
    }

    public void SaveTemplate(ClipTemplate t)
    {
        if (t.Id == 0) Run("INSERT INTO templates(title,body) VALUES($a,$b)", Protector.Protect(t.Title), Protector.Protect(t.Body));
        else Run("UPDATE templates SET title=$a,body=$b WHERE id=$c", Protector.Protect(t.Title), Protector.Protect(t.Body), t.Id);
    }

    public void DeleteTemplate(long id) => Run("DELETE FROM templates WHERE id=$a", id);

    public byte[]? ReadImage(ClipItem item)
    {
        if (item.ImagePath == null) return null;
        var path = Path.Combine(ImageDirectory, item.ImagePath);
        return File.Exists(path) ? Protector.Unprotect(File.ReadAllBytes(path)) : null;
    }

    public void Count(string column)
    {
        var name = column == "pastes" ? "pastes" : "copies";
        Run($"INSERT INTO stats(day,{name}) VALUES($a,1) ON CONFLICT(day) DO UPDATE SET {name}={name}+1", DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }

    public sealed record DayStats(DateTime Day, int Copies, int Pastes);

    public List<DayStats> Stats()
    {
        var list = new List<DayStats>();
        using var command = Command("SELECT day,copies,pastes FROM stats");
        using var r = command.ExecuteReader();
        while (r.Read())
            list.Add(new DayStats(DateTime.ParseExact(r.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), r.GetInt32(1), r.GetInt32(2)));
        return list;
    }

    /// <summary>Keeps a consistent copy used if the main file is ever damaged.</summary>
    public void Backup()
    {
        using var target = new SqliteConnection($"Data Source={DbPath}.bak;Pooling=False");
        target.Open();
        _db.BackupDatabase(target);
    }

    /// <summary>Copies the database, images and key to another folder. The old copy is left in place.</summary>
    public void CopyTo(string directory)
    {
        var images = Path.Combine(directory, "images");
        Directory.CreateDirectory(images);
        using (var target = new SqliteConnection($"Data Source={Path.Combine(directory, "clipflow.db")};Pooling=False"))
        {
            target.Open();
            _db.BackupDatabase(target);
        }
        foreach (var file in Directory.GetFiles(ImageDirectory)) File.Copy(file, Path.Combine(images, Path.GetFileName(file)), true);
        var key = Path.Combine(_settings.DataDirectory, "key.bin");
        if (File.Exists(key)) File.Copy(key, Path.Combine(directory, "key.bin"), true);
    }

    private SqliteCommand Command(string sql, params object?[] args)
    {
        var command = _db.CreateCommand();
        command.CommandText = sql;
        for (var n = 0; n < args.Length; n++) command.Parameters.AddWithValue("$" + (char)('a' + n), args[n] ?? DBNull.Value);
        return command;
    }

    private SqliteTransaction? _transaction;

    private void Run(string sql, params object?[] args)
    {
        using var command = Command(sql, args);
        command.Transaction = _transaction;
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql)
    {
        using var command = Command(sql);
        command.Transaction = _transaction;
        return command.ExecuteScalar();
    }

    private void Transaction(Action work)
    {
        if (_transaction != null) { work(); return; }
        using var transaction = _db.BeginTransaction();
        _transaction = transaction;
        try { work(); transaction.Commit(); }
        finally { _transaction = null; }
    }

    public void Dispose() => _db.Dispose();
}
