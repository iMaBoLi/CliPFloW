using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;
using ClipFlow.Core;
using ClipFlow.Views.Pages;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Page = ClipFlow.Views.Pages.Page;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>The one window: title bar with search, sidebar and the open page.</summary>
public sealed partial class MainWindow : ThemedWindow
{
    private const double RailWidth = 56;

    private readonly TextBox _search = new() { Padding = new Thickness(34, 5, 70, 5), MinHeight = 30 };
    private readonly ColumnDefinition _sideColumn = new();
    private readonly StackPanel _side = new() { Margin = new Thickness(8) };
    private readonly Grid _host = new();
    private readonly LibraryPage _library;
    private Page? _page;
    private string _pageId = "library";

    public MainWindow()
    {
        Title = "ClipFlow";
        MinWidth = 720;
        MinHeight = 480;
        // The size from last time, never larger than the screen it opens on.
        Width = Math.Min(App.Settings.WindowWidth, SystemParameters.WorkArea.Width);
        Height = Math.Min(App.Settings.WindowHeight, SystemParameters.WorkArea.Height);
        if (App.Settings.WindowMaximized) Loaded += (_, _) => WindowState = WindowState.Maximized;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // Keeps Windows resizing, snapping and the drop shadow while drawing our own title bar.
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 44, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1),
            UseAeroCaptionButtons = false, CornerRadius = new CornerRadius(0)
        });

        _library = new LibraryPage(this);
        var root = new DockPanel();
        root.Docked(BuildTitleBar(), Dock.Top);
        root.Children.Add(BuildBody());
        var layers = new Grid();
        layers.Children.Add(root);
        layers.Children.Add(BuildNotice());
        layers.Children.Add(_overlay);
        Content = layers;
        // A maximized chrome window hangs over the screen edge by the resize border.
        StateChanged += (_, _) => layers.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);

        _search.TextChanged += (_, _) =>
        {
            if (_pageId != "library") Go("library");
            _library.Search(_search.Text);
        };
        PreviewKeyDown += OnKey;
        EnableDrop();
        App.Db.Changed += QueueSidebar;
        IsVisibleChanged += (_, _) => { if (IsVisible) BuildSidebar(); };
        Go("library");
        if (!App.Settings.Onboarded) Loaded += (_, _) => ShowWelcome();
    }

    private UIElement BuildTitleBar()
    {
        var bar = new DockPanel { Height = 44, LastChildFill = true };
        bar.SetResourceReference(Panel.BackgroundProperty, "Surface");

        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), MinWidth = 150 };
        brand.Children.Add(Logo.Create(20));
        var name = Ui.Title("ClipFlow", 14);
        name.Margin = new Thickness(10, 0, 0, 0);
        brand.Children.Add(name);
        bar.Docked(brand, Dock.Left);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        Button Caption(string glyph, string label, Action click)
        {
            var button = new Button { Content = Ui.Icon(glyph, 10), ToolTip = label };
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            button.SetResourceReference(StyleProperty, "Caption");
            button.Click += (_, _) => click();
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            buttons.Children.Add(button);
            return button;
        }
        Caption("\uE921", "Minimize", () => SystemCommands.MinimizeWindow(this));
        var max = Caption("\uE922", "Maximize", () =>
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        });
        StateChanged += (_, _) => max.Content = Ui.Icon(WindowState == WindowState.Maximized ? "\uE923" : "\uE922", 10);
        Caption("\uE8BB", "Close", Close).Tag = "close";
        bar.Docked(buttons, Dock.Right);

        var pause = Ui.Button("\uE769", null, () => { }, "Pause capture", style: "Ghost");
        void DrawPause()
        {
            var paused = App.Settings.Paused;
            pause.Content = Ui.Icon(paused ? "\uE768" : "\uE769", 13, paused ? "Danger" : null);
            pause.ToolTip = paused ? "Resume history capture" : "Pause capture (private mode)";
        }
        pause.Click += (_, _) => { App.Current.TogglePause(); DrawPause(); _library.Refresh(); };
        IsVisibleChanged += (_, _) => DrawPause();
        Activated += (_, _) => DrawPause();
        DrawPause();
        _drawPause = DrawPause;
        WindowChrome.SetIsHitTestVisibleInChrome(pause, true);
        bar.Docked(pause, Dock.Right);

        var commands = Ui.Button("\uE756", "Commands", ShowPalette, "All commands (Ctrl+K)", style: "Ghost");
        WindowChrome.SetIsHitTestVisibleInChrome(commands, true);
        bar.Docked(commands, Dock.Right);

        var box = new Grid { MaxWidth = 520, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        box.Children.Add(_search);
        System.Windows.Automation.AutomationProperties.SetName(_search, "Search history");
        var glass = Ui.Icon("\uE721", 13, "Muted");
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.Margin = new Thickness(12, 0, 0, 0);
        glass.IsHitTestVisible = false;
        box.Children.Add(glass);
        var hint = Ui.Text("Ctrl+F", 11, "Muted");
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        hint.Margin = new Thickness(0, 0, 10, 0);
        hint.IsHitTestVisible = false;
        box.Children.Add(hint);
        WindowChrome.SetIsHitTestVisibleInChrome(box, true);
        bar.Children.Add(box);
        return bar;
    }

    private UIElement BuildBody()
    {
        var body = new Grid();
        _sideColumn.Width = new GridLength(App.Settings.SidebarCollapsed ? RailWidth : App.Settings.SidebarWidth);
        body.ColumnDefinitions.Add(_sideColumn);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition());

        var side = new Border { Child = Ui.Scroll(_side) };
        side.SetResourceReference(Border.BackgroundProperty, "Surface");
        body.Children.Add(side);
        var splitter = new GridSplitter { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, Background = System.Windows.Media.Brushes.Transparent };
        splitter.DragCompleted += (_, _) =>
        {
            var width = _sideColumn.ActualWidth;
            App.Settings.SidebarCollapsed = width < 140;
            if (width >= 140) App.Settings.SidebarWidth = Math.Min(width, 340);
            ApplySidebarWidth();
        };
        Grid.SetColumn(splitter, 1);
        body.Children.Add(splitter);
        Grid.SetColumn(_host, 2);
        body.Children.Add(_host);
        return body;
    }

    private void ApplySidebarWidth()
    {
        _sideColumn.Width = new GridLength(App.Settings.SidebarCollapsed ? RailWidth : App.Settings.SidebarWidth);
        App.Settings.Save();
        BuildSidebar();
    }

    private void ToggleSidebar()
    {
        App.Settings.SidebarCollapsed = !App.Settings.SidebarCollapsed;
        ApplySidebarWidth();
        Motion.Enter(_side, 0);
    }

    private Action _drawPause = () => { };

    internal void RefreshPause() => _drawPause();

    private bool _sidebarQueued;

    private void QueueSidebar()
    {
        if (_sidebarQueued || !IsVisible) return;
        _sidebarQueued = true;
        Dispatcher.BeginInvoke(() => { _sidebarQueued = false; BuildSidebar(); }, DispatcherPriority.Background);
    }

    private void BuildSidebar()
    {
        var rail = App.Settings.SidebarCollapsed;
        _side.Children.Clear();
        Button Entry(string glyph, string label, string count, bool on, Action click)
        {
            var button = Ui.Row(glyph, rail ? "" : label, rail ? "" : count, click, on ? "Primary" : "Muted");
            button.ToolTip = rail ? label : null;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            if (on) button.SetResourceReference(BackgroundProperty, "Selected");
            _side.Children.Add(button);
            return button;
        }
        void Section(string title, Action? add)
        {
            if (rail) { _side.Children.Add(new Border { Height = 14 }); return; }
            var row = new DockPanel { Margin = new Thickness(9, 16, 0, 2) };
            if (add != null) row.Docked(Ui.Button("\uE710", null, add, "New " + title.TrimEnd('s').ToLowerInvariant(), style: "Ghost"), Dock.Right);
            row.Children.Add(Ui.Text(title, 12, "Muted", true));
            _side.Children.Add(row);
        }

        Entry("\uE700", "Collapse sidebar", "Ctrl+B", false, ToggleSidebar);
        _side.Children.Add(new Border { Height = 8 });
        foreach (var (id, glyph, label) in PageList)
            Entry(glyph, label, "", id == _pageId && (id != "library" || _library.CurrentView == "all"), () =>
            {
                if (id == "library") _library.ShowView("all");
                Go(id);
            });

        var items = App.Db.Items;
        Button View(string view, string glyph, string label, int count) =>
            Entry(glyph, label, count.ToString(), _pageId == "library" && _library.CurrentView == view, () => { Go("library"); _library.ShowView(view); BuildSidebar(); });

        Section("Shortlist", null);
        View("pinned", "\uE718", "Pinned", items.Count(i => i.Pinned));
        View("favorite", "\uE735", "Favorites", items.Count(i => i.Favorite));

        Section("Collections", () => NewCollection());
        foreach (var collection in App.Db.Collections)
        {
            var button = View("col:" + collection.Id, "\uE8F1", collection.Name, items.Count(i => i.Collections.Contains(collection.Id)));
            Removable(button, "Delete collection", () =>
            {
                if (Dialogs.Confirm("Delete the collection? Its items stay in history.", this)) App.Db.DeleteCollection(collection);
            });
        }

        Section("Categories", () => NewCategory());
        foreach (var category in App.Settings.Categories.ToList())
        {
            var button = View("cat:" + category, "\uE8EC", category, items.Count(i => i.Category == category));
            Removable(button, "Delete category", () =>
            {
                var members = App.Db.Items.Where(i => i.Category == category).ToList();
                members.ForEach(i => i.Category = "");
                App.Settings.Categories.Remove(category);
                App.Settings.Save();
                App.Db.Save(members);
            });
        }

        void Removable(Button button, string label, Action remove)
        {
            var menu = Ui.Menu();
            Ui.Entry(menu, "\uE74D", label, () => { remove(); BuildSidebar(); _library.Refresh(); });
            button.ContextMenu = menu;
        }
    }

    public ClipCollection? NewCollection()
    {
        var name = Dialogs.Input("Collection name", owner: this)?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        App.Db.AddCollection(name);
        BuildSidebar();
        return App.Db.Collections[^1];
    }

    public string? NewCategory()
    {
        var name = Dialogs.Input("Category name", owner: this)?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        if (!App.Settings.Categories.Contains(name)) App.Settings.Categories.Add(name);
        App.Settings.Save();
        BuildSidebar();
        return name;
    }

    /// <summary>Gets out of the way of a paste. Closing would quit the app when it does not stay in the tray.</summary>
    internal void Dismiss()
    {
        if (App.Settings.CloseToTray) Close();
        else WindowState = WindowState.Minimized;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (_overlayKey != null) { _overlayKey(e); return; }
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        if (control && e.Key == Key.K) ShowPalette();
        else if (control && e.Key == Key.F) { _search.Focus(); _search.SelectAll(); }
        else if (control && e.Key == Key.B) ToggleSidebar();
        else if (control && e.Key >= Key.D1 && e.Key < Key.D1 + PageList.Length) Go(PageList[e.Key - Key.D1].Id);
        // Text boxes keep their own undo.
        else if (control && e.Key == Key.Z && _removed.Count > 0 && Keyboard.FocusedElement is not System.Windows.Controls.TextBox { IsReadOnly: false }) Undo();
        // An open drop-down closes itself.
        else if (e.Key == Key.Escape && Keyboard.FocusedElement is ComboBox or ComboBoxItem) return;
        else if (e.Key == Key.Escape)
        {
            if (_search.Text.Length > 0) _search.Clear();
            else if (_pageId != "library") Go("library");
            else Close();
        }
        else if (_page?.Key(e) != true) return;
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        var bounds = RestoreBounds;
        if (!bounds.IsEmpty)
        {
            App.Settings.WindowWidth = bounds.Width;
            App.Settings.WindowHeight = bounds.Height;
            App.Settings.WindowMaximized = WindowState == WindowState.Maximized;
            App.Settings.Save();
        }
        Leaving();
    }

    protected override void OnClosed(EventArgs e)
    {
        App.Db.Changed -= QueueSidebar;
        foreach (var page in _pages.Values) page.Closed();
        ItemView.Forget();
        base.OnClosed(e);
    }
}
