using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private void InitPins()
    {
        _navProviders.Add(() => new[]
        {
            new NavEntry("pinned", "\uE718", "سنجاق‌شده‌ها", i => i.Pinned),
            new NavEntry("favorite", "\uE735", "علاقه‌مندی‌ها", i => i.Favorite)
        });
        Toggle("سنجاق کردن", "\uE718", "برداشتن سنجاق", "\uE77A", i => i.Pinned, (i, v) => i.Pinned = v);
        Toggle("افزودن به علاقه‌مندی", "\uE734", "حذف از علاقه‌مندی", "\uE735", i => i.Favorite, (i, v) => i.Favorite = v);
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
