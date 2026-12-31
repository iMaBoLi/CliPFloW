using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ClipFlow.Core;

/// <summary>Export and restore. A backup is a zip (backup.json + images), optionally sealed with a password.</summary>
public sealed partial class Database
{
    private static readonly byte[] SealedMagic = Encoding.ASCII.GetBytes("CFENC1");
    private const int SaltSize = 16;

    private sealed record ItemData(ClipKind Kind, string Text, string? Image, string SourceApp, DateTime CreatedAt,
        int UseCount, bool Pinned, bool Favorite, string Category, int QuickSlot, string Hash, long Size, List<string> Collections, string? Html = null, string? Rtf = null);
    private sealed record TemplateData(string Title, string Body);
    private sealed record BackupData(int Version, List<ItemData> Items, List<string> Collections, List<TemplateData> Templates, List<string> Categories);

    /// <summary>Writes through a temp file so a failed export never leaves a broken backup.</summary>
    public void Export(string path, string password)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            var items = new List<ItemData>();
            foreach (var i in _items)
            {
                string? name = null;
                if (i.ImagePath != null)
                {
                    var bytes = ReadImage(i);
                    if (bytes == null) continue;
                    name = "images/" + i.ImagePath;
                    using var image = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
                    image.Write(bytes, 0, bytes.Length);
                }
                items.Add(new ItemData(i.Kind, i.Text, name, i.SourceApp, i.CreatedAt, i.UseCount, i.Pinned, i.Favorite,
                    i.Category, i.QuickSlot, i.Hash, i.Size, Collections.Where(c => i.Collections.Contains(c.Id)).Select(c => c.Name).ToList(), i.Html, i.Rtf));
            }
            var data = new BackupData(1, items, Collections.Select(c => c.Name).ToList(),
                Templates().Select(t => new TemplateData(t.Title, t.Body)).ToList(), _settings.Categories);
            using var json = zip.CreateEntry("backup.json").Open();
            JsonSerializer.Serialize(json, data);
        }
        var output = buffer.ToArray();
        if (password.Length > 0)
        {
            var salt = Compat.Random(SaltSize);
            output = SealedMagic.Concat(salt).Concat(AesProtector.FromPassword(password, salt).Protect(output)).ToArray();
        }
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, output);
        Compat.Replace(temp, path);
    }

    public static bool IsSealed(string path)
    {
        using var file = File.OpenRead(path);
        var head = new byte[SealedMagic.Length];
        return file.Read(head, 0, head.Length) == head.Length && head.SequenceEqual(SealedMagic);
    }

    /// <summary>Merges a backup into the history; content that already exists is skipped. Returns the number added.</summary>
    /// <exception cref="CryptographicException">Wrong password or damaged file.</exception>
    public int Import(string path, string password)
    {
        var raw = File.ReadAllBytes(path);
        if (IsSealed(path))
        {
            var start = SealedMagic.Length + SaltSize;
            if (raw.Length < start) throw new InvalidDataException("backup is truncated");
            var salt = raw.Slice(SealedMagic.Length, SaltSize);
            raw = AesProtector.FromPassword(password, salt).Unprotect(raw.Slice(start));
        }
        using var zip = new ZipArchive(new MemoryStream(raw), ZipArchiveMode.Read);
        BackupData data;
        using (var json = (zip.GetEntry("backup.json") ?? throw new InvalidDataException("not a ClipFlow backup")).Open())
            data = JsonSerializer.Deserialize<BackupData>(json) ?? throw new InvalidDataException("empty backup");
        if (data.Version != 1 || data.Items == null) throw new InvalidDataException("unsupported backup");

        var added = new List<ClipItem>();
        var written = new List<string>();
        var newCollections = new List<ClipCollection>();
        try
        {
            Transaction(() =>
            {
                long CollectionId(string name)
                {
                    var found = Collections.Concat(newCollections).FirstOrDefault(c => c.Name == name);
                    if (found != null) return found.Id;
                    Run("INSERT INTO collections(name) VALUES($a)", name);
                    var created = new ClipCollection((long)Scalar("SELECT last_insert_rowid()")!, name);
                    newCollections.Add(created);
                    return created.Id;
                }

                foreach (var name in data.Collections ?? new()) CollectionId(name);
                var hashes = _items.Select(i => i.Hash).ToHashSet();
                var slots = _items.Select(i => i.QuickSlot).ToHashSet();
                foreach (var d in data.Items)
                {
                    if (d.Text == null || d.Hash == null || !hashes.Add(d.Hash)) continue;
                    var item = new ClipItem
                    {
                        Kind = d.Kind, Text = d.Text, SourceApp = d.SourceApp ?? "", CreatedAt = d.CreatedAt, UseCount = d.UseCount,
                        Pinned = d.Pinned, Favorite = d.Favorite, Category = d.Category ?? "",
                        QuickSlot = d.QuickSlot > 0 && slots.Add(d.QuickSlot) ? d.QuickSlot : 0, Hash = d.Hash, Size = d.Size, Html = d.Html, Rtf = d.Rtf
                    };
                    if (d.Image != null)
                    {
                        var entry = zip.GetEntry(d.Image);
                        if (entry == null) continue;
                        using var source = entry.Open();
                        using var bytes = new MemoryStream();
                        source.CopyTo(bytes);
                        // A fresh name: nothing from the backup is ever used as a file path.
                        item.ImagePath = Guid.NewGuid().ToString("N") + ".img";
                        var file = Path.Combine(ImageDirectory, item.ImagePath);
                        written.Add(file);
                        File.WriteAllBytes(file, Protector.Protect(bytes.ToArray()));
                    }
                    foreach (var name in d.Collections ?? new()) item.Collections.Add(CollectionId(name));
                    Insert(item);
                    added.Add(item);
                }
                var templates = Templates().Select(t => (t.Title, t.Body)).ToHashSet();
                foreach (var t in data.Templates ?? new())
                    if (templates.Add((t.Title, t.Body))) SaveTemplate(new ClipTemplate(0, t.Title, t.Body));
            });
        }
        catch
        {
            foreach (var file in written) File.Delete(file);
            throw;
        }
        _items.AddRange(added);
        _items.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
        Collections.AddRange(newCollections);
        foreach (var name in data.Categories ?? new())
            if (!_settings.Categories.Contains(name)) _settings.Categories.Add(name);
        _settings.Save();
        Changed?.Invoke();
        return added.Count;
    }
}

/// <summary>Complete wipe.</summary>
public sealed partial class Database
{
    /// <summary>Removes every item, image, collection, template and statistic, and the old copies on disk.
    /// The app must restart afterwards; default collections are created again then.</summary>
    public void Wipe()
    {
        Transaction(() =>
        {
            foreach (var table in new[] { "item_collections", "items", "collections", "templates", "stats" })
                Run($"DELETE FROM {table}");
            Run("PRAGMA user_version=0");
        });
        _items.Clear();
        Collections.Clear();
        _settings.Categories.Clear();
        _settings.Save();
        Run("VACUUM");
        Run("PRAGMA wal_checkpoint(TRUNCATE)");
        foreach (var file in Directory.GetFiles(ImageDirectory)) File.Delete(file);
        foreach (var file in Directory.GetFiles(_settings.DataDirectory, "clipflow.db.*")) File.Delete(file);
    }
}
