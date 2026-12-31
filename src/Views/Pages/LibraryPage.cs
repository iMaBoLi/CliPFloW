using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views.Pages;

/// <summary>The history as a timeline, with an inspector for the selection.</summary>
internal sealed partial class LibraryPage : Page
{
    private const int PageSize = 80;

    private readonly Grid _root = new();
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Extended, BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent };
    private readonly ObservableCollection<RowModel> _rows = new();
    private readonly TextBlock _heading = Ui.Title("All items");
    private readonly TextBlock _status = Ui.Text("", 12, "Muted");
    private readonly Grid _listHost = new();
    private readonly ColumnDefinition _inspectorColumn = new() { MinWidth = 260, MaxWidth = 640 };
    private UIElement? _empty;
    private List<ClipItem> _results = new();
    private string _query = "", _view = "all";
    private ClipKind? _kind;
    private int _limit = PageSize;
    private bool _queued, _dirty = true, _refreshing;

    public LibraryPage(MainWindow shell) : base(shell)
    {
        Build();
        App.Db.Changed += QueueRefresh;
    }

    public override FrameworkElement View => _root;

    public override void Closed() => App.Db.Changed -= QueueRefresh;

    public override void Shown()
    {
        if (_dirty) Refresh();
    }

    public List<ClipItem> Selected => _list.SelectedItems.Cast<RowModel>().Where(r => r.Item != null).Select(r => r.Item!).ToList();

    public string CurrentView => _view;

    /// <summary>Redraw on the next visit, after a display setting changed.</summary>
    public void Invalidate() => _dirty = true;

    public void Search(string query)
    {
        _query = query;
        _limit = PageSize;
        Refresh();
    }

    /// <summary>"all", "pinned", "favorite", "col:ID" or "cat:NAME".</summary>
    public void ShowView(string view)
    {
        _view = view;
        _limit = PageSize;
        _list.SelectedItems.Clear();
        Refresh();
    }

    private (string Title, Func<ClipItem, bool> Match) ViewInfo()
    {
        if (_view == "pinned") return ("Pinned", i => i.Pinned);
        if (_view == "favorite") return ("Favorites", i => i.Favorite);
        if (_view.StartsWith("col:") && App.Db.Collections.FirstOrDefault(c => "col:" + c.Id == _view) is { } collection)
            return (collection.Name, i => i.Collections.Contains(collection.Id));
        if (_view.StartsWith("cat:") && App.Settings.Categories.Contains(_view[4..])) { var name = _view[4..]; return (name, i => i.Category == name); }
        _view = "all";
        return ("All items", _ => true);
    }

    private void Build()
    {
        _root.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 300 });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _inspectorColumn.Width = new GridLength(App.Settings.InspectorWidth);
        _root.ColumnDefinitions.Add(_inspectorColumn);

        var main = new DockPanel { Margin = new Thickness(16, 12, 4, 8) };
        var header = main.Docked(new DockPanel { Margin = new Thickness(0, 0, 0, 8) }, Dock.Top);
        var tools = header.Docked(new StackPanel { Orientation = Orientation.Horizontal }, Dock.Right);
        BuildFilters(tools);
        header.Children.Add(_heading);
        main.Docked(BuildChips(), Dock.Top);
        _status.Margin = new Thickness(8, 6, 0, 0);
        main.Docked(_status, Dock.Bottom);
        main.Docked(BuildQueue(), Dock.Bottom);

        _list.ItemsSource = _rows;
        _list.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(RowView)) };
        var container = new Style(typeof(ListBoxItem), (Style)System.Windows.Application.Current.FindResource("Card"));
        var header2 = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(RowModel.IsHeader)), Value = true };
        header2.Setters.Add(new Setter(UIElement.IsEnabledProperty, false));
        container.Triggers.Add(header2);
        _list.ItemContainerStyle = container;
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(_list, true);
        VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Pixel);
        _list.SelectionChanged += (_, _) => { if (!_refreshing) Inspect(); };
        _list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll));
        _list.MouseDoubleClick += (_, e) => { if (ItemAt(e.OriginalSource) != null) CopySelected(); };
        _list.ContextMenu = Ui.Menu();
        _list.ContextMenuOpening += (_, e) => e.Handled = !FillMenu(_list.ContextMenu);
        EnableDrag();
        _listHost.Children.Add(_list);
        main.Children.Add(_listHost);
        _root.Children.Add(main);

        var splitter = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch, Background = System.Windows.Media.Brushes.Transparent };
        splitter.DragCompleted += (_, _) =>
        {
            App.Settings.InspectorWidth = _inspectorColumn.ActualWidth;
            App.Settings.Save();
        };
        Grid.SetColumn(splitter, 1);
        _root.Children.Add(splitter);

        var inspector = BuildInspector();
        Grid.SetColumn(inspector, 2);
        _root.Children.Add(inspector);

        // Narrow windows give the whole width to the timeline; the context menu still has every action.
        _root.SizeChanged += (_, _) =>
        {
            var narrow = _root.ActualWidth < 640;
            if (narrow == (inspector.Visibility == Visibility.Collapsed)) return;
            inspector.Visibility = splitter.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            _inspectorColumn.MinWidth = narrow ? 0 : 260;
            _inspectorColumn.Width = new GridLength(narrow ? 0 : App.Settings.InspectorWidth);
        };
    }

    private UIElement BuildChips()
    {
        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        var buttons = new List<(Button Button, ClipKind? Kind)>();
        foreach (var kind in new ClipKind?[] { null }.Concat(Enum.GetValues(typeof(ClipKind)).Cast<ClipKind?>()))
        {
            var button = new Button { Content = kind == null ? "Everything" : ItemView.KindName(kind.Value), MinHeight = 26, FontSize = 12, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 4, 4) };
            button.Click += (_, _) =>
            {
                _kind = kind;
                _limit = PageSize;
                foreach (var (other, k) in buttons) Paint(other, k == _kind);
                Refresh();
            };
            Paint(button, kind == null);
            buttons.Add((button, kind));
            chips.Children.Add(button);
        }
        return chips;

        static void Paint(Button button, bool on) =>
            button.SetResourceReference(FrameworkElement.StyleProperty, on ? "AccentButton" : "Ghost");
    }

    private void QueueRefresh()
    {
        _dirty = true;
        if (_queued || !_root.IsVisible) return;
        _queued = true;
        _root.Dispatcher.BeginInvoke(() => { _queued = false; Refresh(); });
    }

    public void Refresh()
    {
        _dirty = false;
        var (title, match) = ViewInfo();
        _heading.Text = title;
        var query = App.Db.Items.Where(match);
        if (_kind != null) query = query.Where(i => i.Kind == _kind);
        var terms = Terms();
        _results = Filter(query, terms).ToList();

        var selected = Selected.Select(i => i.Id).ToHashSet();
        // The inspector is drawn once, after the rows are rebuilt.
        _refreshing = true;
        _rows.Clear();
        string? group = null;
        foreach (var item in _results.Take(_limit))
        {
            // Day headings only make sense when the list is ordered by time.
            var next = item.Pinned ? "Pinned" : SortByUse ? "Most used" : ItemView.Day(item.CreatedAt);
            if (next != group) _rows.Add(new RowModel(group = next, null, terms));
            _rows.Add(new RowModel(null, item, terms));
        }
        foreach (var row in _rows.Where(r => r.Item != null && selected.Contains(r.Item.Id))) _list.SelectedItems.Add(row);
        if (_list.SelectedItems.Count == 0 && _rows.FirstOrDefault(r => r.Item != null) is { } first) _list.SelectedItems.Add(first);
        _refreshing = false;

        if (_empty != null) _listHost.Children.Remove(_empty);
        _empty = null;
        if (_results.Count == 0)
        {
            _empty = App.Db.Items.Count == 0
                ? Ui.Empty("\uE8C8", "Your history starts here", "Copy any text, picture or file and it appears in this timeline.")
                : Ui.Empty("\uE721", "Nothing matches", "Try fewer letters, another kind, or a wider date range.");
            _listHost.Children.Add(_empty);
        }
        _status.Text = $"{_results.Count} of {App.Db.Items.Count} items" + (App.Settings.Paused ? "   Capture is paused" : "");
        Inspect();
    }

    private void OnScroll(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange <= 0 || e.OriginalSource is not ScrollViewer viewer || viewer.ScrollableHeight - viewer.VerticalOffset > 4) return;
        if (_results.Count <= _limit) return;
        var offset = viewer.VerticalOffset;
        _limit += PageSize;
        Refresh();
        viewer.ScrollToVerticalOffset(offset);
    }

    private ClipItem? ItemAt(object source) =>
        source is DependencyObject element && ItemsControl.ContainerFromElement(_list, element) is ListBoxItem { DataContext: RowModel row } ? row.Item : null;

    /// <summary>Dragging a row out drops its text or files into another program.</summary>
    private void EnableDrag()
    {
        System.Windows.Point start = default;
        ClipItem? pressed = null;
        _list.PreviewMouseLeftButtonDown += (_, e) => { start = e.GetPosition(_list); pressed = ItemAt(e.OriginalSource); };
        _list.PreviewMouseLeftButtonUp += (_, _) => pressed = null;
        _list.PreviewMouseMove += (_, e) =>
        {
            if (pressed == null || e.LeftButton != MouseButtonState.Pressed) return;
            var moved = e.GetPosition(_list) - start;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var item = pressed;
            pressed = null;
            var data = new System.Windows.DataObject();
            if (item.Kind == ClipKind.File) data.SetData(System.Windows.DataFormats.FileDrop, item.Files);
            else if (item.Kind != ClipKind.Image) data.SetText(item.Text);
            else return;
            data.SetData(ClipboardMonitor.SelfFormat, true);
            DragDrop.DoDragDrop(_list, data, System.Windows.DragDropEffects.Copy);
        };
    }

    public override bool Key(KeyEventArgs e)
    {
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        // From the search box, the arrows and Enter act on the results.
        if (Keyboard.FocusedElement is TextBox && !_list.IsKeyboardFocusWithin)
        {
            if (e.Key == System.Windows.Input.Key.Down && _list.SelectedItem != null)
            {
                _list.ScrollIntoView(_list.SelectedItem);
                (_list.ItemContainerGenerator.ContainerFromItem(_list.SelectedItem) as ListBoxItem)?.Focus();
                return true;
            }
            if (e.Key != System.Windows.Input.Key.Enter) return false;
        }
        return RunShortcut(e, control);
    }
}
