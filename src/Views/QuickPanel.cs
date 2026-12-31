using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views;

/// <summary>Floating panel at the text caret: type to search, arrows to choose, Enter to paste.</summary>
public sealed partial class QuickPanel : ThemedWindow
{
    private readonly TextBox _search = new() { FontSize = 15 };
    private readonly ListBox _emoji = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private Button _tab = null!;
    private readonly ListBox _list = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, SelectionMode = SelectionMode.Extended };
    private readonly WrapPanel _footer = new() { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
    private IntPtr _target;
    private int _cursor;
    private bool _closing;

    public QuickPanel()
    {
        Title = "ClipFlow";
        Width = 440;
        Height = 600;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        System.Windows.Automation.AutomationProperties.SetName(_search, "Search");

        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 10) };
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(tools, Dock.Right);
        tools.Children.Add(Small("\uE81C", "History window", () => { Hide(); App.Current.ShowMain(); }));
        tools.Children.Add(Small("\uE713", "Settings", () => { Hide(); SettingsWindow.Open(); }));
        tools.Children.Add(Small("\uE711", "Close (Esc)", Hide));
        header.Children.Add(tools);
        header.Children.Add(Logo());
        header.Children.Add(Ui.Text("ClipFlow", 17, "Fg", true));

        _footer.Children.Add(Chip("\uE8D2", "Plain", "Paste as plain text (Shift+Enter)", () => PasteSelected(true)));
        _footer.Children.Add(Chip("\uE8C8", "Merge", "Paste the selected items as one (Ctrl+click to select)", () => PasteSelected(true)));
        _footer.Children.Add(Chip("\uE70F", "Edit", "Edit or transform before pasting (Ctrl+E)", Edit));
        _footer.Children.Add(Chip("\uED14", "QR", "Show as QR code (Ctrl+Q)", ShowQr));

        InitEmoji();
        _tab = Chip("\uE76E", "Emoji", "Emoji and symbols (Tab)", ToggleEmoji);
        _footer.Children.Add(_tab);

        var root = new DockPanel { Margin = new Thickness(14) };
        _search.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(_search, Dock.Top);
        DockPanel.SetDock(_footer, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(_search);
        root.Children.Add(_footer);
        var pages = new Grid();
        pages.Children.Add(_list);
        pages.Children.Add(_emoji);
        root.Children.Add(pages);

        var frame = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1.5) };
        frame.SetResourceReference(Border.BorderBrushProperty, "Primary");
        frame.SetResourceReference(Border.BackgroundProperty, "Bg");
        // A soft aurora glow over the top of the panel.
        var glow = new LinearGradientBrush(Color.FromArgb(70, 139, 92, 246), Color.FromArgb(0, 45, 212, 191), 70);
        frame.Child = new Border { CornerRadius = new CornerRadius(21), Background = glow, Child = root };
        Content = frame;
        Opacity = 0.98;

        _search.TextChanged += (_, _) => { if (EmojiOpen) FillEmoji(); else Fill(); };
        PreviewKeyDown += OnKey;
        header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is not DependencyObject source || Inside<Button>(source)) return;
            if (ItemsControl.ContainerFromElement(_list, source) is ListBoxItem { Tag: ClipItem item }) Paste(item, false);
        };
        Deactivated += (_, _) => { if (!_closing) Hide(); };
        Closing += (_, _) => _closing = true;
        IsVisibleChanged += (_, _) => { if (!IsVisible) { _thumbnails.Clear(); _list.Items.Clear(); } };
        App.Db.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Fill(); }));
    }

    private static bool Inside<T>(DependencyObject? element) where T : DependencyObject
    {
        for (; element is Visual; element = VisualTreeHelper.GetParent(element))
            if (element is T) return true;
        return false;
    }

    private static UIElement Logo() => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse("F0 M56,24 H144 A32,32 0 0 1 176,56 V144 A32,32 0 0 1 144,176 H56 A32,32 0 0 1 24,144 V56 A32,32 0 0 1 56,24 Z M112,80 H200 A32,32 0 0 1 232,112 V200 A32,32 0 0 1 200,232 H112 A32,32 0 0 1 80,200 V112 A32,32 0 0 1 112,80 Z"),
        Fill = new LinearGradientBrush(Color.FromRgb(139, 92, 246), Color.FromRgb(45, 212, 191), 45),
        Stretch = Stretch.Uniform, Width = 24, Height = 24, Margin = new Thickness(0, 0, 9, 0)
    };

    private static Button Chip(string glyph, string label, string tip, Action click)
    {
        var button = Ui.Button(glyph, label, click, tip);
        button.Focusable = false;
        return button;
    }

    public void Open(IntPtr target)
    {
        _target = target;
        if (EmojiOpen) ToggleEmoji();
        _search.Text = "";
        Fill();
        var mouse = System.Windows.Forms.Cursor.Position;
        var caret = Native.Caret(target) ?? (mouse.X, mouse.Y, mouse.Y);
        var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(caret.X, caret.Top)).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        var spot = PanelPlacement.Place(caret.X, caret.Top, caret.Bottom, Width * dpi.DpiScaleX, Height * dpi.DpiScaleY, area.Left, area.Top, area.Right, area.Bottom);
        Left = spot.Left / dpi.DpiScaleX;
        Top = spot.Top / dpi.DpiScaleY;
        Show();
        Activate();
        Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        _search.Focus();
    }

    private void Fill(long keep = 0)
    {
        var animate = _list.Items.Count == 0;
        _list.Items.Clear();
        _cursor = 0;
        foreach (var item in ClipSearch.Run(App.Db.Items, _search.Text, 50))
        {
            var card = Card(item, _list.Items.Count + 1);
            if (animate) SlideIn(card, _list.Items.Count);
            if (item.Id == keep) _cursor = _list.Items.Count;
            _list.Items.Add(card);
        }
        if (_list.Items.Count > 0) _list.SelectedIndex = _cursor;
    }

    private List<ClipItem> Selected() => _list.Items.Cast<ListBoxItem>().Where(c => c.IsSelected).Select(c => (ClipItem)c.Tag).ToList();

    private static bool Textual(ClipItem i) => i.Kind is not (ClipKind.Image or ClipKind.File);

    private async void Paste(ClipItem item, bool plain)
    {
        Hide();
        await PasteService.PasteAsync(item, _target, plain);
    }

    private async void PasteSelected(bool plain)
    {
        var items = Selected();
        if (items.Count == 1) Paste(items[0], plain);
        else if (items.Count > 1 && items.All(Textual))
        {
            Hide();
            await PasteService.PasteTextAsync(ClipMerge.Join(items.Select(i => i.Text)), _target);
        }
    }

    private void Edit()
    {
        var items = Selected();
        if (items.Count == 0 || !items.All(Textual)) return;
        var target = _target;
        Hide();
        var window = new TextToolsWindow(ClipMerge.Join(items.Select(i => i.Text)), target);
        window.Show();
        window.Activate();
    }

    private void ShowQr()
    {
        var item = Selected().FirstOrDefault();
        if (item == null || !Textual(item)) return;
        if (item.Text.Length > QrWindow.MaxLength) { Toast.Show("Too long for a QR code"); return; }
        Hide();
        var window = new QrWindow(item.Text);
        window.Show();
        window.Activate();
    }

    private void TogglePin(ClipItem item)
    {
        item.Pinned = !item.Pinned;
        App.Db.Save(new[] { item });
        Fill(item.Id);
    }

    private void Remove(IReadOnlyList<ClipItem> items)
    {
        if (items.Count == 0) return;
        var card = _list.Items.Cast<ListBoxItem>().FirstOrDefault(c => c.Tag == items[0]);
        void Done() { App.Db.Delete(items); Fill(); }
        if (card == null) Done();
        else SlideOut(card, Done);
    }

    private void Move(int step, bool extend)
    {
        if (_list.Items.Count == 0) return;
        _cursor = Math.Max(0, Math.Min(_cursor + step, _list.Items.Count - 1));
        var card = (ListBoxItem)_list.Items[_cursor]!;
        if (!extend) _list.SelectedItems.Clear();
        card.IsSelected = true;
        _list.ScrollIntoView(card);
    }

    private static bool Matches(string id, KeyEventArgs e) =>
        HotkeyService.TryParse(HotkeyService.Gesture(id), out var modifiers, out var key) &&
        Keyboard.Modifiers == modifiers && (e.Key == Key.System ? e.SystemKey : e.Key) == key;

    private void OnKey(object sender, KeyEventArgs e)
    {
        // Typing always searches, even after a click moved the focus to a card.
        if (!_search.IsKeyboardFocused) _search.Focus();

        var current = Selected().FirstOrDefault();
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        if (e.Key == Key.Escape) Hide();
        else if (e.Key == Key.Tab) ToggleEmoji();
        else if (EmojiOpen)
        {
            if (!EmojiKey(e.Key)) return;
        }
        else if (e.Key is Key.Down or Key.Up) Move(e.Key == Key.Down ? 1 : -1, Keyboard.Modifiers == ModifierKeys.Shift);
        else if (e.Key == Key.Enter) PasteSelected(Keyboard.Modifiers == ModifierKeys.Shift);
        else if (control && e.Key is >= Key.D1 and <= Key.D9)
        {
            if (e.Key - Key.D1 < _list.Items.Count) Paste((ClipItem)((ListBoxItem)_list.Items[e.Key - Key.D1]!).Tag, false);
        }
        else if (control && e.Key == Key.M) PasteSelected(true);
        else if (control && e.Key == Key.E) Edit();
        else if (control && e.Key == Key.Q) ShowQr();
        else if (current != null && Matches("panel.pin", e)) TogglePin(current);
        // Ctrl+C keeps copying selected search text when there is some.
        else if (current != null && _search.SelectionLength == 0 && Matches("panel.copy", e)) { PasteService.Copy(current); Hide(); Toast.Show("Copied"); }
        else if (current != null && Matches("panel.delete", e)) Remove(Selected());
        else return;
        e.Handled = true;
    }
}
