using ClipFlow.Views.Pages;
using Page = ClipFlow.Views.Pages.Page;

namespace ClipFlow.Views;

/// <summary>Which pages exist and how to reach them.</summary>
public sealed partial class MainWindow
{
    private static readonly (string Id, string Glyph, string Title)[] PageList =
    {
        ("library", "\uE81C", "Library"),
        ("snippets", "\uE70B", "Snippets"),
        ("lab", "\uE90F", "Text lab"),
        ("insights", "\uE9D2", "Insights"),
        ("settings", "\uE713", "Settings"),
    };

    private readonly Dictionary<string, Page> _pages = new();

    public void Go(string id)
    {
        if (!_pages.TryGetValue(id, out var page))
            _pages[id] = page = id switch
            {
                "snippets" => new SnippetsPage(this),
                "lab" => new LabPage(this),
                "insights" => new InsightsPage(this),
                "settings" => new SettingsPage(this),
                _ => _library
            };
        if (page != _page)
        {
            _page = page;
            _host.Children.Clear();
            _host.Children.Add(page.View);
            Motion.Enter(page.View, 10, 180);
        }
        _pageId = id;
        page.Shown();
        BuildSidebar();
    }

    internal void OpenInLab(string text)
    {
        Go("lab");
        ((LabPage)_pages["lab"]).Load(text);
    }

    internal void InvalidateLibrary() => _library.Invalidate();

    internal void NewSnippet(string text)
    {
        var title = Dialogs.Input("Snippet title", owner: this)?.Trim();
        if (string.IsNullOrEmpty(title)) return;
        App.Db.SaveTemplate(new Core.ClipTemplate(0, title, text));
        Notify("Snippet saved");
    }
}
