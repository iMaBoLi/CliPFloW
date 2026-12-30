using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitPins()
    {
        _navProviders.Add(() => new[]
        {
            new NavEntry("pinned", "\uE718", "Pinned", i => i.Pinned),
            new NavEntry("favorite", "\uE735", "Favorites", i => i.Favorite)
        });
        Toggle("Pin", "\uE718", "Unpin", "\uE77A", i => i.Pinned, (i, v) => i.Pinned = v);
        Toggle("Add to favorites", "\uE734", "Remove from favorites", "\uE735", i => i.Favorite, (i, v) => i.Favorite = v);
        // Pinned items stay on top of every list.
        _pipeline.Add(items => items.OrderByDescending(i => i.Pinned));
    }

    private void Toggle(string on, string onGlyph, string off, string offGlyph, Func<ClipItem, bool> get, Action<ClipItem, bool> set)
    {
        void Apply(List<ClipItem> items, bool value)
        {
            items.ForEach(i => set(i, value));
            App.Db.Save(items);
        }
        _actions.Add(new ItemAction(on, onGlyph, items => Apply(items, true), items => !items.All(get)));
        _actions.Add(new ItemAction(off, offGlyph, items => Apply(items, false), items => items.All(get)));
    }
}
