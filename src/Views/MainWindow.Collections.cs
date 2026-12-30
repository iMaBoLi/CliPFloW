using System.Windows.Controls;
using ClipFlow.Core;

namespace ClipFlow.Views;

/// <summary>Collections (an item can be in several) and custom categories (one per item).</summary>
public partial class MainWindow
{
    private void InitCollections()
    {
        _navProviders.Add(() => App.Db.Collections.Select(c =>
            new NavEntry("col:" + c.Id, "\uE8F1", c.Name, i => i.Collections.Contains(c.Id))));
        _navProviders.Add(() => App.Settings.Categories.Select(c => new NavEntry("cat:" + c, "\uE8EC", c, i => i.Category == c)));
        _navProviders.Add(() => App.Db.Items.Select(i => i.SourceApp).Where(a => a.Length > 0).Distinct().OrderBy(a => a)
            .Select(a => new NavEntry("app:" + a, "\uE71D", a, i => i.SourceApp == a)));

        _actions.Add(new ItemAction("Collections", "\uE8F1", ShowCollectionMenu));
        _actions.Add(new ItemAction("Category", "\uE8EC", ShowCategoryMenu));
        AddHeaderButton("\uE8F4", "New collection or category", () =>
        {
            var menu = Menu();
            Entry(menu, "\uE8F1", "New collection", () => NewCollection());
            Entry(menu, "\uE8EC", "New category", () => NewCategory());
            menu.IsOpen = true;
        });

        Nav.ContextMenuOpening += (_, e) =>
        {
            var key = _navKey;
            var menu = Menu();
            if (key.StartsWith("col:") && App.Db.Collections.FirstOrDefault(c => "col:" + c.Id == key) is { } collection)
                Entry(menu, "\uE74D", $"Delete collection '{collection.Name}'", () =>
                {
                    if (Dialogs.Confirm("Delete the collection? Its items stay in history.", this)) App.Db.DeleteCollection(collection);
                    BuildNav();
                });
            else if (key.StartsWith("cat:"))
                Entry(menu, "\uE74D", $"Delete category '{key[4..]}'", () =>
                {
                    var members = App.Db.Items.Where(i => i.Category == key[4..]).ToList();
                    members.ForEach(i => i.Category = "");
                    App.Settings.Categories.Remove(key[4..]);
                    App.Settings.Save();
                    App.Db.Save(members);
                    BuildNav();
                });
            else { e.Handled = true; return; }
            menu.IsOpen = true;
            e.Handled = true;
        };
        // Source apps and collections can appear after a new capture.
        App.Db.Changed += QueueNav;
        Closed += (_, _) => App.Db.Changed -= QueueNav;
    }

    private void QueueNav() => Dispatcher.BeginInvoke(BuildNav);

    private static ContextMenu Menu() => new() { FlowDirection = System.Windows.FlowDirection.LeftToRight };

    private static void Entry(ContextMenu menu, string glyph, string title, Action click)
    {
        var entry = new MenuItem { Header = title, Icon = Ui.Icon(glyph) };
        entry.Click += (_, _) => click();
        menu.Items.Add(entry);
    }

    private ClipCollection? NewCollection()
    {
        var name = Dialogs.Input("Collection name", owner: this)?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        App.Db.AddCollection(name);
        BuildNav();
        return App.Db.Collections[^1];
    }

    private string? NewCategory()
    {
        var name = Dialogs.Input("Category name", owner: this)?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        if (!App.Settings.Categories.Contains(name)) App.Settings.Categories.Add(name);
        App.Settings.Save();
        BuildNav();
        return name;
    }

    private void ShowCollectionMenu(List<ClipItem> items)
    {
        var menu = Menu();
        foreach (var collection in App.Db.Collections)
        {
            var inside = items.All(i => i.Collections.Contains(collection.Id));
            Entry(menu, inside ? "\uE73E" : "\uE8F1", collection.Name, () =>
            {
                items.ForEach(i => { if (inside) i.Collections.Remove(collection.Id); else i.Collections.Add(collection.Id); });
                App.Db.Save(items);
            });
        }
        Entry(menu, "\uE710", "New collection…", () =>
        {
            if (NewCollection() is not { } created) return;
            items.ForEach(i => i.Collections.Add(created.Id));
            App.Db.Save(items);
        });
        menu.IsOpen = true;
    }

    private void ShowCategoryMenu(List<ClipItem> items)
    {
        var menu = Menu();
        void Set(string category)
        {
            items.ForEach(i => i.Category = category);
            App.Db.Save(items);
        }
        foreach (var category in App.Settings.Categories) Entry(menu, "\uE8EC", category, () => Set(category));
        Entry(menu, "\uE711", "No category", () => Set(""));
        Entry(menu, "\uE710", "New category…", () => { if (NewCategory() is { } created) Set(created); });
        menu.IsOpen = true;
    }
}
