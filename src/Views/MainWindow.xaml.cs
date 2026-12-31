using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views;

public sealed record NavEntry(string Key, string Glyph, string Title, Func<ClipItem, bool> Match);

public sealed record ItemAction(string Title, string Glyph, Action<List<ClipItem>> Run, Func<List<ClipItem>, bool>? CanRun = null);

/// <summary>History window. Features plug in through the nav, filter, action and header registries.</summary>
public partial class MainWindow : ThemedWindow
{
    private const int PageSize = 60;

    private readonly List<Func<IEnumerable<NavEntry>>> _navProviders = new();
    private readonly List<ItemAction> _actions = new();
    private readonly List<Func<IEnumerable<ClipItem>, IEnumerable<ClipItem>>> _pipeline = new();
    private List<ClipItem> _results = new();
    private readonly System.Collections.ObjectModel.ObservableCollection<ItemView> _visible = new();
    private string _navKey = "all";
    private bool _refreshQueued, _rebuildingNav;
    private long _previewId;

    public MainWindow()
    {
        InitializeComponent();
        List.ItemsSource = _visible;
        InitCore();
        InitSearch();
        InitPins();
        InitCollections();
        InitTools();
        InitSmartPaste();
        InitTemplates();
        InitMultiPaste();
        InitQuickSlots();
        InitSettings();
        InitStats();
        // [features]

        Nav.SelectionChanged += (_, _) =>
        {
            if (_rebuildingNav || Nav.SelectedItem is not ListBoxItem { Tag: NavEntry entry }) return;
            _navKey = entry.Key;
            FilterPopup.IsOpen = false;
            Refresh();
        };
        SearchBox.TextChanged += (_, _) => Refresh();
        List.SelectionChanged += (_, _) => ShowPreview();
        List.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnCardButton));
        List.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll));
        List.ContextMenuOpening += (_, _) => BuildContextMenu();
        List.ContextMenu = new ContextMenu();
        List.MouseDoubleClick += (_, _) => { if (Selected.Count == 1) PasteService.Copy(Selected[0]); };
        PreviewKeyDown += OnKey;
        App.Db.Changed += QueueRefresh;
        BuildNav();
        Refresh();
    }

    private List<ClipItem> Selected => List.SelectedItems.Cast<ItemView>().Select(v => v.Item).ToList();

    private void InitCore()
    {
        _navProviders.Add(() => new[]
        {
            new NavEntry("all", "\uE81C", "All", _ => true),
        });

        _actions.Add(new ItemAction("Copy", "\uE8C8", items =>
        {
            if (items.Count == 1) PasteService.Copy(items[0]);
            else PasteService.SetText(string.Join(Environment.NewLine, items.Where(i => i.Kind != ClipKind.Image).Select(i => i.Text)));
        }));
        _actions.Add(new ItemAction("Delete", "\uE74D", items =>
        {
            if (items.Count == 1 || Dialogs.Confirm($"Delete {items.Count} items?", this)) App.Db.Delete(items);
        }));

        HeaderButtons.Children.Add(new System.Windows.Controls.Border { Child = Logo.Create(22), Margin = new Thickness(4, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        Button pause = null!;
        pause = AddHeaderButton("\uE769", "Pause history capture", () =>
        {
            App.Current.TogglePause();
            UpdatePause(pause);
            Refresh();
        });
        UpdatePause(pause);
        IsVisibleChanged += (_, _) => UpdatePause(pause);
    }

    private static void UpdatePause(Button button)
    {
        var paused = App.Settings.Paused;
        button.Content = Ui.Icon(paused ? "\uE768" : "\uE769");
        button.ToolTip = paused ? "Resume history capture" : "Pause capture (private mode)";
    }

    private Button AddHeaderButton(string glyph, string tooltip, Action click)
    {
        var button = Ui.Button(glyph, null, click, tooltip);
        button.SetResourceReference(StyleProperty, "Ghost");
        HeaderButtons.Children.Add(button);
        return button;
    }

    private void BuildNav()
    {
        _rebuildingNav = true;
        Nav.Items.Clear();
        var entries = _navProviders.SelectMany(p => p()).ToList();
        if (entries.All(e => e.Key != _navKey)) _navKey = "all";
        foreach (var entry in entries)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Ui.Icon(entry.Glyph));
            row.Children.Add(new TextBlock { Text = entry.Title, Margin = new Thickness(10, 0, 0, 0) });
            var item = new ListBoxItem { Content = row, Tag = entry, IsSelected = entry.Key == _navKey };
            Nav.Items.Add(item);
        }
        _rebuildingNav = false;
    }

    private void QueueRefresh()
    {
        if (_refreshQueued) return;
        _refreshQueued = true;
        Dispatcher.BeginInvoke(() => { _refreshQueued = false; Refresh(); });
    }

    private void Refresh()
    {
        var entry = Nav.Items.Cast<ListBoxItem>().Select(i => (NavEntry)i.Tag).FirstOrDefault(e => e.Key == _navKey);
        IEnumerable<ClipItem> query = App.Db.Items.Where(entry?.Match ?? (_ => true));
        foreach (var step in _pipeline) query = step(query);
        _results = query.ToList();

        var selected = Selected.Select(i => i.Id).ToHashSet();
        var count = Math.Max(PageSize, _visible.Count);
        _visible.Clear();
        foreach (var item in _results.Take(count)) _visible.Add(new ItemView(item));
        foreach (var view in _visible.Where(v => selected.Contains(v.Item.Id))) List.SelectedItems.Add(view);
        EmptyState.Visibility = _results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowPreview();
        HighlightAll();
    }

    private void OnScroll(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is not ScrollViewer viewer || viewer.ScrollableHeight - viewer.VerticalOffset > 4) return;
        foreach (var item in _results.Skip(_visible.Count).Take(PageSize).ToList()) _visible.Add(new ItemView(item));
    }

    private void ShowPreview()
    {
        var selected = Selected;
        var single = selected.Count == 1 ? selected[0] : null;
        var image = single?.Kind switch
        {
            ClipKind.Image => PasteService.LoadImage(single, 0),
            ClipKind.File => FilePreview.Image(single.Files),
            _ => null
        };
        // Fade only when another item is chosen, not on every refresh while searching.
        if (single != null && single.Id != _previewId) Motion.Enter((UIElement)PreviewImageHost.Parent, 0, 120);
        _previewId = single?.Id ?? _previewId;
        PreviewImage.Source = image;
        PreviewImageHost.Visibility = image != null ? Visibility.Visible : Visibility.Collapsed;
        PreviewText.Visibility = image != null ? Visibility.Collapsed : Visibility.Visible;
        PreviewText.Text = (single?.Kind == ClipKind.File ? FilePreview.Describe(single.Files) : single?.Text) ?? (selected.Count > 1 ? $"{selected.Count} items selected" : "Select an item.");
        PreviewText.FontFamily = (System.Windows.Media.FontFamily)FindResource(single?.Kind == ClipKind.Code ? "CodeFont" : "UiFont");
        PreviewMeta.Text = single == null ? "" :
            $"{ItemView.Stamp(single.CreatedAt)}  |  {single.SourceApp}  |  used {single.UseCount} times";

        ActionBar.Children.Clear();
        if (selected.Count > 0)
            foreach (var action in _actions.Where(a => a.CanRun?.Invoke(selected) ?? true))
                {
                var button = Ui.Button(action.Glyph, null, () => Run(action), action.Title);
                button.SetResourceReference(StyleProperty, "Ghost");
                ActionBar.Children.Add(button);
            }

        var total = App.Db.Items.Count;
        Status.Text = $"{_results.Count} of {total} items" + (App.Settings.Paused ? "  |  Capture paused" : "");
    }

    private void Run(ItemAction action)
    {
        var items = Selected;
        if (items.Count == 0 || !(action.CanRun?.Invoke(items) ?? true)) return;
        action.Run(items);
    }

    private void BuildContextMenu()
    {
        var menu = List.ContextMenu!;
        menu.Items.Clear();
        menu.FlowDirection = System.Windows.FlowDirection.LeftToRight;
        var items = Selected;
        foreach (var action in _actions.Where(a => items.Count > 0 && (a.CanRun?.Invoke(items) ?? true)))
        {
            var entry = new MenuItem { Header = action.Title, Icon = Ui.Icon(action.Glyph) };
            entry.Click += (_, _) => Run(action);
            menu.Items.Add(entry);
        }
    }

    private void OnCardButton(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is Button { Tag: "copy", DataContext: ItemView view }) PasteService.Copy(view.Item);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { SearchBox.Clear(); Close(); }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) SearchBox.Focus();
        else if (List.IsKeyboardFocusWithin && e.Key == Key.Delete) Run(_actions[1]);
        else if (List.IsKeyboardFocusWithin && e.Key == Key.Enter && Selected.Count == 1) PasteService.Copy(Selected[0]);
        else return;
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        // [closing]
    }

    protected override void OnClosed(EventArgs e)
    {
        App.Db.Changed -= QueueRefresh;
        base.OnClosed(e);
        // [closed]
    }
}
