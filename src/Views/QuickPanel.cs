using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Brushes = System.Windows.Media.Brushes;

namespace ClipFlow.Views;

/// <summary>The panel next to the text cursor: history cards, emoji and symbols.</summary>
public sealed partial class QuickPanel : ThemedWindow
{
    private const int Page = 60;

    private readonly TextBox _search = new() { FontSize = 15, Padding = new Thickness(36, 9, 12, 9) };
    private readonly ListBox _list = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, SelectionMode = SelectionMode.Extended };
    private readonly Grid _body = new();
    private readonly Border _frame = new() { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.5), Margin = new Thickness(16) };
    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal };
    private readonly WrapPanel _actions = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _hint = Ui.Text("", 11, "Muted");
    private IntPtr _target;
    private int _tab, _cursor, _anchor, _limit = Page;
    private bool _closing;

    public QuickPanel()
    {
        Title = "ClipFlow";
        Width = 472;
        Height = 620;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        System.Windows.Automation.AutomationProperties.SetName(_search, "Search");
        _list.SetResourceReference(ForegroundProperty, "Fg");
        _list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "Card");
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        _frame.SetResourceReference(Border.BackgroundProperty, "Surface");
        _frame.SetResourceReference(Border.BorderBrushProperty, "Primary");
        Content = Build();

        _search.TextChanged += (_, _) => { _limit = Page; Fill(); };
        PreviewKeyDown += OnKey;
        _list.SelectionChanged += (_, _) => ShowActions();
        _list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll));
        _list.PreviewMouseLeftButtonUp += async (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.None && ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem { Tag: ClipItem item })
                await PasteAsync(item);
        };
        Deactivated += (_, _) => { if (!_closing) Hide(); };
        Closing += (_, _) => _closing = true;
    }

    private UIElement Build()
    {
        var brand = new StackPanel { Orientation = Orientation.Horizontal };
        brand.Children.Add(Logo.Create(24));
        var name = Ui.Text("ClipFlow", 17, "Fg", true);
        name.Margin = new Thickness(10, 0, 0, 0);
        brand.Children.Add(name);

        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        tools.Children.Add(Ghost("\uE81C", "Open the full history", () => { Hide(); App.Current.ShowMain(); }));
        tools.Children.Add(Ghost("\uE713", "Settings", () => { Hide(); App.Current.ShowPage("settings"); }));
        tools.Children.Add(Ghost("\uE711", "Close (Esc)", Hide));

        var header = new Grid { Background = Brushes.Transparent, Margin = new Thickness(4, 0, 0, 10) };
        header.Children.Add(brand);
        header.Children.Add(tools);
        header.MouseLeftButtonDown += (_, _) => DragMove();

        var search = new Grid();
        search.Children.Add(_search);
        var glass = Ui.Icon("\uE721", 14);
        glass.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.Margin = new Thickness(13, 0, 0, 0);
        glass.IsHitTestVisible = false;
        search.Children.Add(glass);

        _tabs.Margin = new Thickness(0, 10, 0, 8);
        _body.Children.Add(_list);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.Margin = new Thickness(0, 4, 0, 0);

        var layout = new DockPanel { Margin = new Thickness(14) };
        foreach (var top in new UIElement[] { header, search, _tabs })
        {
            DockPanel.SetDock(top, Dock.Top);
            layout.Children.Add(top);
        }
        DockPanel.SetDock(_hint, Dock.Bottom);
        DockPanel.SetDock(_actions, Dock.Bottom);
        layout.Children.Add(_hint);
        layout.Children.Add(_actions);
        layout.Children.Add(_body);
        _frame.Child = layout;

        // The shadow sits on its own layer so it never blurs the text.
        var shadow = new Border { CornerRadius = _frame.CornerRadius, Margin = _frame.Margin, Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.45 } };
        shadow.SetResourceReference(Border.BackgroundProperty, "Surface");
        var root = new Grid();
        root.Children.Add(shadow);
        root.Children.Add(_frame);
        return root;
    }

    private static Button Ghost(string glyph, string tooltip, Action click)
    {
        var button = Ui.Button(glyph, null, click, tooltip);
        button.SetResourceReference(StyleProperty, "Ghost");
        button.Focusable = false;
        return button;
    }

    public void Open(IntPtr target)
    {
        _target = target;
        CloseOverlay();
        _tab = 0;
        _limit = Page;
        _search.Text = "";
        ShowTab(0);
        // At the text cursor, kept inside that screen's work area (in WPF units).
        var at = Caret.Locate(target);
        var area = System.Windows.Forms.Screen.FromPoint(at).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        Left = Math.Max(area.Left / dpi.DpiScaleX, Math.Min(at.X / dpi.DpiScaleX - 40, area.Right / dpi.DpiScaleX - Width));
        Top = Math.Max(area.Top / dpi.DpiScaleY, Math.Min(at.Y / dpi.DpiScaleY, area.Bottom / dpi.DpiScaleY - Height));
        Show();
        Activate();
        Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        _search.Focus();
        Anim.Pop(_frame);
    }

    private void ShowTab(int tab)
    {
        _tab = tab;
        _tabs.Children.Clear();
        string[] names = { "Clipboard", "Emoji", "Symbols" };
        for (var n = 0; n < names.Length; n++)
        {
            var index = n;
            var button = new Button { Content = names[n], Focusable = false, Margin = new Thickness(0, 0, 6, 0), MinHeight = 30, Padding = new Thickness(14, 4, 14, 4) };
            if (n == tab) button.SetResourceReference(StyleProperty, "AccentButton");
            button.Click += (_, _) => { _search.Text = ""; ShowTab(index); _search.Focus(); };
            _tabs.Children.Add(button);
        }
        Fill();
    }

    private void Fill(long keep = 0)
    {
        while (_body.Children.Count > 1) _body.Children.RemoveAt(1);
        _list.Visibility = _tab == 0 ? Visibility.Visible : Visibility.Collapsed;
        _hint.Text = _tab == 0
            ? "Enter paste    1-9 quick paste    Ctrl+click merge    Tab emoji"
            : "Click to paste    Type to search    Tab next page";
        if (_tab != 0)
        {
            _actions.Children.Clear();
            _body.Children.Add(_tab == 1 ? EmojiPage() : SymbolPage());
            return;
        }

        _list.Items.Clear();
        var number = 1;
        foreach (var item in PanelLogic.Search(App.Db.Items, _search.Text).Take(_limit))
        {
            var row = new ListBoxItem { Content = Card(item, number++), Tag = item };
            _list.Items.Add(row);
            if (item.Id == keep) _list.SelectedItem = row;
        }
        if (_list.SelectedIndex < 0 && _list.Items.Count > 0) _list.SelectedIndex = 0;
        _cursor = _anchor = Math.Max(0, _list.SelectedIndex);
        if (_list.Items.Count == 0) _body.Children.Add(Empty());
        ShowActions();
    }

    private UIElement Empty()
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var logo = Logo.Create(64);
        logo.Opacity = 0.7;
        panel.Children.Add(logo);
        var text = Ui.Text(_search.Text.Length == 0 ? "Copy something and it shows up here." : "No match. Try fewer letters.", 13, "Muted");
        text.Margin = new Thickness(0, 14, 0, 0);
        panel.Children.Add(text);
        return panel;
    }

    private static Brush Tile(string from, string to) =>
        new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), 45);

    private static FrameworkElement Thumb(ClipItem item)
    {
        var tile = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
        if (item.Kind == ClipKind.Image && PasteService.LoadImage(item, 96) is { } image)
            tile.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        else if (PanelLogic.ColorOf(item.Text) is { } color)
        {
            tile.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            tile.BorderThickness = new Thickness(1);
            tile.SetResourceReference(Border.BorderBrushProperty, "Muted");
        }
        else
        {
            tile.Background = item.Kind switch
            {
                ClipKind.Link => Tile("#2563EB", "#22D3EE"),
                ClipKind.Code => Tile("#059669", "#34D399"),
                ClipKind.Email => Tile("#DB2777", "#F472B6"),
                ClipKind.Phone => Tile("#D97706", "#FBBF24"),
                ClipKind.File => Tile("#EA580C", "#FB7185"),
                _ => Tile("#7C3AED", "#A78BFA")
            };
            var icon = Ui.Icon(ItemView.GlyphFor(item.Kind), 17);
            icon.Foreground = Brushes.White;
            tile.Child = icon;
        }
        return tile;
    }

    private static string Ago(DateTime date)
    {
        var age = DateTime.Now - date;
        return age.TotalMinutes < 1 ? "now" : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min ago"
            : age.TotalDays < 1 ? $"{(int)age.TotalHours} h ago" : ItemView.Stamp(date);
    }

    private static UIElement Card(ClipItem item, int number)
    {
        var row = new DockPanel();
        var thumb = Thumb(item);
        DockPanel.SetDock(thumb, Dock.Left);
        row.Children.Add(thumb);

        var side = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        if (number <= 9)
        {
            var key = new Border { CornerRadius = new CornerRadius(5), MinWidth = 20, Padding = new Thickness(5, 1, 5, 1), Child = Ui.Text(number.ToString(), 11, "Muted") };
            key.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
            side.Children.Add(key);
        }
        if (item.Pinned)
        {
            var pin = Ui.Icon("\uE840", 13);
            pin.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            pin.Margin = new Thickness(0, 4, 0, 0);
            side.Children.Add(pin);
        }
        DockPanel.SetDock(side, Dock.Right);
        row.Children.Add(side);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var preview = new TextBlock { Text = item.Preview, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 38, FontSize = 13.5 };
        if (item.Kind == ClipKind.Code) preview.SetResourceReference(TextBlock.FontFamilyProperty, "CodeFont");
        text.Children.Add(preview);
        var meta = Ui.Text(string.Join("   ", new[] { Ago(item.CreatedAt), item.SourceApp }.Where(s => s.Length > 0)), 11, "Muted");
        meta.Margin = new Thickness(0, 3, 0, 0);
        text.Children.Add(meta);
        row.Children.Add(text);
        return row;
    }

    private void OnScroll(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange <= 0 || e.OriginalSource is not ScrollViewer viewer || viewer.ScrollableHeight - viewer.VerticalOffset > 2) return;
        if (_list.Items.Count < _limit) return;
        var offset = viewer.VerticalOffset;
        _limit += Page;
        Fill((Current?.Id) ?? 0);
        viewer.ScrollToVerticalOffset(offset);
    }

    private ClipItem? Current => (_list.SelectedItem as ListBoxItem)?.Tag as ClipItem;

    private List<ClipItem> Marked => _list.SelectedItems.Cast<ListBoxItem>().Select(r => (ClipItem)r.Tag).ToList();

    private void ShowActions()
    {
        _actions.Children.Clear();
        var marked = Marked;
        if (_tab != 0 || marked.Count == 0) return;
        void Add(string glyph, string label, string tooltip, Action click)
        {
            var button = Ui.Button(glyph, label, click, tooltip, label.StartsWith("Paste"));
            button.Focusable = false;
            button.Padding = new Thickness(10, 5, 10, 5);
            _actions.Children.Add(button);
        }
        var one = marked.Count == 1 ? marked[0] : null;
        var textual = marked.All(i => i.Kind is not (ClipKind.Image or ClipKind.File));
        Add("\uE77F", marked.Count > 1 ? $"Paste {marked.Count}" : "Paste", "Paste (Enter)", async () => await PasteSelectionAsync(false));
        if (one != null)
        {
            Add("\uE8C8", "Copy", "Copy without pasting (Ctrl+C)", () => { PasteService.Copy(one); Hide(); Toast.Show("Copied"); });
            Add("\uE718", one.Pinned ? "Unpin" : "Pin", "Pin (Ctrl+P)", () => Pin(one));
        }
        if (textual && one != null) Add("\uE70F", "Edit", "Edit before pasting (Ctrl+E)", () => Edit(one));
        if (textual) Add("\uE90F", "Change", "Transform and paste (Ctrl+T)", Transform);
        if (textual && one != null) Add("\uED14", "QR", "Show as QR code (Ctrl+Q)", () => ShowQr(one.Text));
        Add("\uE74D", "Delete", "Delete (Ctrl+D)", Delete);
    }

    private void Pin(ClipItem item)
    {
        item.Pinned = !item.Pinned;
        App.Db.Save(new[] { item });
        Fill(item.Id);
        if (_list.SelectedItem is ListBoxItem row) Anim.Pop(row, 0.9);
    }

    private void Delete()
    {
        var doomed = Marked;
        if (doomed.Count == 0 || _list.SelectedItem is not ListBoxItem row) return;
        var next = _list.Items.Cast<ListBoxItem>().SkipWhile(r => r != row).Skip(1).Select(r => (ClipItem)r.Tag).FirstOrDefault(i => !doomed.Contains(i));
        Anim.Leave(row, () => { App.Db.Delete(doomed); Fill(next?.Id ?? 0); });
    }

    private async Task PasteAsync(ClipItem item)
    {
        Hide();
        await PasteService.PasteAsync(item, _target);
    }

    private async Task PasteTextAsync(string text)
    {
        Hide();
        await PasteService.PasteTextAsync(text, _target);
    }

    private async Task PasteSelectionAsync(bool plain)
    {
        var marked = Marked;
        if (marked.Count > 1) await PasteTextAsync(PanelLogic.Merge(marked));
        else if (marked.Count == 1 && plain && marked[0].Kind != ClipKind.Image) await PasteTextAsync(marked[0].Text.Trim());
        else if (marked.Count == 1) await PasteAsync(marked[0]);
    }

    private void Move(int step, bool extend)
    {
        if (_list.Items.Count == 0) return;
        _cursor = Math.Max(0, Math.Min(_cursor + step, _list.Items.Count - 1));
        if (!extend) _anchor = _cursor;
        _list.SelectedItems.Clear();
        for (var n = Math.Min(_anchor, _cursor); n <= Math.Max(_anchor, _cursor); n++) _list.SelectedItems.Add(_list.Items[n]);
        _list.ScrollIntoView(_list.Items[_cursor]);
    }

    private async void OnKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        if (_overlay != null) { OverlayKey(e); return; }
        if (key == Key.Escape) Hide();
        else if (key == Key.Tab) { _search.Text = ""; ShowTab((_tab + (Keyboard.Modifiers == ModifierKeys.Shift ? 2 : 1)) % 3); }
        else if (_tab != 0) return;
        else if (key is Key.Down or Key.Up) Move(key == Key.Down ? 1 : -1, Keyboard.Modifiers == ModifierKeys.Shift);
        else if (key == Key.Enter) { e.Handled = true; await PasteSelectionAsync(Keyboard.Modifiers == ModifierKeys.Shift); return; }
        // Plain digits paste while nothing is typed; with text in the box they are part of the search.
        else if ((control || (Keyboard.Modifiers == ModifierKeys.None && _search.Text.Length == 0)) && Digit(key) is var digit and >= 0)
        {
            e.Handled = true;
            if (digit < _list.Items.Count) await PasteAsync((ClipItem)((ListBoxItem)_list.Items[digit]!).Tag);
            return;
        }
        else if (Current is not { } current) return;
        else if (Matches("panel.pin", e)) Pin(current);
        // Ctrl+C keeps copying selected search text when there is some.
        else if (_search.SelectionLength == 0 && Matches("panel.copy", e)) { PasteService.Copy(current); Hide(); Toast.Show("Copied"); }
        else if (Matches("panel.delete", e) || (key == Key.Delete && _search.CaretIndex == _search.Text.Length)) Delete();
        else if (control && key == Key.E && current.Kind is not (ClipKind.Image or ClipKind.File)) Edit(current);
        else if (control && key == Key.T) Transform();
        else if (control && key == Key.Q && current.Kind is not (ClipKind.Image or ClipKind.File)) ShowQr(current.Text);
        else return;
        e.Handled = true;
    }

    private static int Digit(Key key) =>
        key is >= Key.D1 and <= Key.D9 ? key - Key.D1 : key is >= Key.NumPad1 and <= Key.NumPad9 ? key - Key.NumPad1 : -1;

    private static bool Matches(string id, KeyEventArgs e) =>
        HotkeyService.TryParse(HotkeyService.Gesture(id), out var modifiers, out var key) &&
        Keyboard.Modifiers == modifiers && (e.Key == Key.System ? e.SystemKey : e.Key) == key;
}
