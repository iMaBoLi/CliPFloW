using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views.Pages;

/// <summary>One thing that can be done with the selection. Shared by the inspector, context menu and command palette.</summary>
internal sealed record ClipAction(int Group, string Title, string Glyph, string Keys, Func<List<ClipItem>, bool> Can, Action<List<ClipItem>> Run);

internal sealed partial class LibraryPage
{
    private List<ClipAction>? _actions;

    public IReadOnlyList<ClipAction> Actions => _actions ??= CreateActions();

    public void Run(ClipAction action)
    {
        var items = Selected;
        if (items.Count > 0 && action.Can(items)) action.Run(items);
    }

    private static bool Textual(List<ClipItem> items) => items.All(i => i.Kind is not (ClipKind.Image or ClipKind.File));

    private static Func<List<ClipItem>, bool> One(Func<ClipItem, bool> test) => items => items.Count == 1 && test(items[0]);

    private static string Joined(List<ClipItem> items) => string.Join(Environment.NewLine, items.Where(i => i.Kind != ClipKind.Image).Select(i => i.Text));

    private void CopySelected()
    {
        var items = Selected;
        if (items.Count == 1) PasteService.Copy(items[0]);
        else if (items.Count > 1) PasteService.SetText(Joined(items));
        else return;
        Shell.Notify("Copied");
    }

    private async void PasteSelected(bool plain)
    {
        var items = Selected;
        if (items.Count == 0) return;
        var target = ForegroundTracker.LastExternal;
        Shell.Dismiss();
        if (items.Count > 1) await PasteService.PasteTextAsync(PanelLogic.Merge(items), target);
        else await PasteService.PasteAsync(items[0], target, plain);
    }

    private void Set(List<ClipItem> items, Action<ClipItem> change)
    {
        items.ForEach(change);
        App.Db.Save(items);
    }

    private List<ClipAction> CreateActions()
    {
        var list = new List<ClipAction>();
        void Add(int group, string title, string glyph, string keys, Func<List<ClipItem>, bool> can, Action<List<ClipItem>> run) =>
            list.Add(new ClipAction(group, title, glyph, keys, can, run));
        static bool Any(List<ClipItem> items) => items.Count > 0;

        Add(0, "Copy", "\uE8C8", "Enter", Any, _ => CopySelected());
        Add(0, "Paste into previous app", "\uE77F", "Ctrl+Enter", Any, _ => PasteSelected(false));
        Add(0, "Paste as plain text", "\uE8D2", "Shift+Enter", items => items.Count == 1 && Textual(items), _ => PasteSelected(true));
        Add(0, "Add to paste queue", "\uE762", "Ctrl+Q", Any, items => Enqueue(items.OrderBy(i => i.CreatedAt).ToList()));

        Add(1, "Open link", "\uE8A7", "", One(i => i.Kind == ClipKind.Link), items => OpenLink(items[0].Text));
        Add(1, "Open link in text", "\uE8A7", "", One(i => i.Kind is ClipKind.Text or ClipKind.Code && FirstLink(i.Text) != null), items => OpenLink(FirstLink(items[0].Text)!));
        Add(1, "Copy domain", "\uE774", "", One(i => i.Kind == ClipKind.Link), items =>
        {
            if (Uri.TryCreate(WithScheme(items[0].Text), UriKind.Absolute, out var uri)) PasteService.SetText(uri.Host);
        });
        Add(1, "Send email", "\uE715", "", One(i => i.Kind == ClipKind.Email), items => Open("mailto:" + Uri.EscapeDataString(items[0].Text.Trim().Replace("mailto:", "")).Replace("%40", "@")));
        Add(1, "Call", "\uE717", "", One(i => i.Kind == ClipKind.Phone), items => Open("tel:" + Regex.Replace(Classifier.NormalizeDigits(items[0].Text), @"[^\d+]", "")));
        Add(1, "Open file", "\uE8E5", "", One(i => i.Kind == ClipKind.File && i.Files.Length == 1 && (File.Exists(i.Files[0]) || Directory.Exists(i.Files[0]))), items => Open(items[0].Files[0]));
        Add(1, "Show in folder", "\uE8B7", "", One(i => i.Kind == ClipKind.File && i.Files.Length > 0), items => Start("explorer.exe", $"/select,\"{items[0].Files[0]}\""));
        Add(1, "Copy path", "\uE8C8", "", One(i => i.Kind == ClipKind.File), items => PasteService.SetText(items[0].Text));
        Add(1, "Edit in Text lab", "\uE70F", "Ctrl+E", items => items.Count > 0 && Textual(items), items => Shell.OpenInLab(Joined(items)));
        Add(1, "Save as snippet", "\uE70B", "", items => items.Count == 1 && Textual(items), items => Shell.NewSnippet(items[0].Text));

        Add(2, "Pin", "\uE718", "Ctrl+P", items => items.Count > 0 && !items.All(i => i.Pinned), items => Set(items, i => i.Pinned = true));
        Add(2, "Unpin", "\uE77A", "Ctrl+P", items => items.Count > 0 && items.All(i => i.Pinned), items => Set(items, i => i.Pinned = false));
        Add(2, "Add to favorites", "\uE734", "Ctrl+D", items => items.Count > 0 && !items.All(i => i.Favorite), items => Set(items, i => i.Favorite = true));
        Add(2, "Remove from favorites", "\uE735", "Ctrl+D", items => items.Count > 0 && items.All(i => i.Favorite), items => Set(items, i => i.Favorite = false));
        Add(2, "Collections…", "\uE8F1", "", Any, CollectionMenu);
        Add(2, "Category…", "\uE8EC", "", Any, CategoryMenu);
        Add(2, "Quick paste shortcut…", "\uE945", "", items => items.Count == 1, SlotMenu);

        Add(3, "Delete", "\uE74D", "Del", Any, items => Shell.Delete(items));
        return list;
    }

    private void CollectionMenu(List<ClipItem> items)
    {
        var menu = Ui.Menu();
        foreach (var collection in App.Db.Collections)
        {
            var inside = items.All(i => i.Collections.Contains(collection.Id));
            Ui.Entry(menu, inside ? "\uE73E" : "\uE8F1", collection.Name, () =>
                Set(items, i => { if (inside) i.Collections.Remove(collection.Id); else i.Collections.Add(collection.Id); }));
        }
        Ui.Entry(menu, "\uE710", "New collection…", () =>
        {
            if (Shell.NewCollection() is { } created) Set(items, i => i.Collections.Add(created.Id));
        });
        menu.IsOpen = true;
    }

    private void CategoryMenu(List<ClipItem> items)
    {
        var menu = Ui.Menu();
        foreach (var category in App.Settings.Categories) Ui.Entry(menu, "\uE8EC", category, () => Set(items, i => i.Category = category));
        Ui.Entry(menu, "\uE711", "No category", () => Set(items, i => i.Category = ""));
        Ui.Entry(menu, "\uE710", "New category…", () => { if (Shell.NewCategory() is { } created) Set(items, i => i.Category = created); });
        menu.IsOpen = true;
    }

    private void SlotMenu(List<ClipItem> items)
    {
        var item = items[0];
        var menu = Ui.Menu();
        void Assign(int slot)
        {
            var changed = App.Db.Items.Where(i => slot > 0 && i.QuickSlot == slot).ToList();
            changed.ForEach(i => i.QuickSlot = 0);
            item.QuickSlot = slot;
            // A slotted item is pinned so history limits never remove it.
            if (slot > 0) item.Pinned = true;
            changed.Add(item);
            App.Db.Save(changed);
        }
        for (var n = 1; n <= 9; n++)
        {
            var slot = n;
            Ui.Entry(menu, item.QuickSlot == slot ? "\uE73E" : "\uE945", HotkeyService.Gesture("quick" + slot), () => Assign(slot));
        }
        Ui.Entry(menu, "\uE711", "No shortcut", () => Assign(0));
        menu.IsOpen = true;
    }

    private bool FillMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        var items = Selected;
        foreach (var action in Actions.Where(a => items.Count > 0 && a.Can(items)))
            Ui.Entry(menu, action.Glyph, action.Title, () => Run(action), action.Keys);
        return menu.Items.Count > 0;
    }

    /// <summary>Matches the key hints shown beside the actions.</summary>
    private bool RunShortcut(KeyEventArgs e, bool control)
    {
        // Buttons and other controls keep their own Enter.
        if (e.Key == System.Windows.Input.Key.Enter && Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase or ComboBox) return false;
        if (e.Key == System.Windows.Input.Key.Delete && !_list.IsKeyboardFocusWithin) return false;
        var name = e.Key switch
        {
            System.Windows.Input.Key.Enter => control ? "Ctrl+Enter" : Keyboard.Modifiers == ModifierKeys.Shift ? "Shift+Enter" : "Enter",
            System.Windows.Input.Key.Delete => "Del",
            var key when control => "Ctrl+" + key,
            _ => ""
        };
        var items = Selected;
        var action = items.Count == 0 || name.Length == 0 ? null : Actions.FirstOrDefault(a => a.Keys == name && a.Can(items));
        if (action == null) return false;
        action.Run(items);
        return true;
    }

    private static string? FirstLink(string text)
    {
        var match = Regex.Match(text.Length > 20000 ? text[..20000] : text, @"https?://[^\s""'<>]+");
        return match.Success ? match.Value : null;
    }

    private static string WithScheme(string link) => link.Trim().Contains("://") ? link.Trim() : "https://" + link.Trim();

    private static void OpenLink(string link)
    {
        if (Uri.TryCreate(WithScheme(link), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ftp") Open(uri.AbsoluteUri);
    }

    private static void Open(string target)
    {
        // Clipboard content is untrusted: ask before running programs or scripts.
        var risky = new[] { ".exe", ".bat", ".cmd", ".com", ".msi", ".ps1", ".vbs", ".js", ".scr", ".lnk", ".hta", ".reg" };
        if (File.Exists(target) && risky.Contains(Path.GetExtension(target).ToLowerInvariant()) && !Dialogs.Confirm($"This file is executable. Run it?\n{target}")) return;
        Start(target, "");
    }

    private static void Start(string file, string arguments)
    {
        try { Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            App.Log(ex);
            Dialogs.Info("Could not open this item.");
        }
    }
}
