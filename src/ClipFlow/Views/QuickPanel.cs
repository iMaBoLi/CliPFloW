using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipFlow.Views;

/// <summary>Small always-on-top panel: type to search, arrows to choose, Enter to paste.</summary>
public sealed class QuickPanel : ThemedWindow
{
    private readonly TextBox _search = new() { FontSize = 16 };
    private readonly ListBox _list = new() { BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent };
    private IntPtr _target;
    private bool _closing;

    public QuickPanel()
    {
        Title = "ClipFlow";
        Width = 440;
        Height = 500;
        MinWidth = 320;
        MinHeight = 260;
        WindowStyle = WindowStyle.ToolWindow;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        Topmost = true;
        ShowInTaskbar = false;
        _list.SetResourceReference(ForegroundProperty, "Fg");
        _list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "Card");
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);

        var hint = Ui.Text("Enter پیست  |  Ctrl+1…9 پیست مستقیم  |  Esc بستن", 11, "Muted");
        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(_search, Dock.Top);
        DockPanel.SetDock(hint, Dock.Bottom);
        root.Children.Add(_search);
        root.Children.Add(hint);
        root.Children.Add(_list);
        Content = root;

        _search.TextChanged += (_, _) => Fill();
        PreviewKeyDown += OnKey;
        _list.PreviewMouseLeftButtonUp += async (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem { Tag: ClipItem item }) await PasteAsync(item);
        };
        Deactivated += (_, _) => { if (!_closing) Hide(); };
        Closing += (_, _) => _closing = true;
    }

    public void Open(IntPtr target)
    {
        _target = target;
        _search.Text = "";
        Fill();
        // Next to the mouse, kept inside that screen's work area (in WPF units).
        var mouse = System.Windows.Forms.Cursor.Position;
        var area = System.Windows.Forms.Screen.FromPoint(mouse).WorkingArea;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        Left = Math.Max(area.Left / dpi.DpiScaleX, Math.Min(mouse.X / dpi.DpiScaleX, area.Right / dpi.DpiScaleX - Width));
        Top = Math.Max(area.Top / dpi.DpiScaleY, Math.Min(mouse.Y / dpi.DpiScaleY, area.Bottom / dpi.DpiScaleY - Height));
        Show();
        Activate();
        Services.Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        _search.Focus();
        if (SystemParameters.ClientAreaAnimation)
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
    }

    private void Fill(long keep = 0)
    {
        var query = Classifier.NormalizeDigits(_search.Text.Trim().Replace('ي', 'ی').Replace('ك', 'ک'));
        _list.Items.Clear();
        var items = App.Db.Items
            .Where(i => query.Length == 0 || Classifier.NormalizeDigits(i.Text.Replace('ي', 'ی').Replace('ك', 'ک')).Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => i.Pinned).ThenByDescending(i => i.CreatedAt).Take(50);
        var number = 1;
        foreach (var item in items)
        {
            var row = new DockPanel();
            var icon = Ui.Icon(ItemView.GlyphFor(item.Kind));
            icon.SetResourceReference(TextBlock.ForegroundProperty, "Primary");
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var badge = item.Pinned ? Ui.Icon("\uE718", 12) : null;
            var key = Ui.Text(number <= 9 ? number.ToString() : "", 11, "Muted");
            DockPanel.SetDock(key, Dock.Right);
            row.Children.Add(key);
            if (badge != null)
            {
                badge.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                badge.Margin = new Thickness(6, 0, 6, 0);
                DockPanel.SetDock(badge, Dock.Right);
                row.Children.Add(badge);
            }
            var line = item.Preview.ReplaceLineEndings(" ");
            row.Children.Add(new TextBlock { Text = line, Margin = new Thickness(10, 0, 6, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            var container = new ListBoxItem { Content = row, Tag = item, ToolTip = line.Length > 50 ? item.Preview : null };
            _list.Items.Add(container);
            if (item.Id == keep) _list.SelectedItem = container;
            number++;
        }
        if (_list.SelectedIndex < 0 && _list.Items.Count > 0) _list.SelectedIndex = 0;
    }

    private async Task PasteAsync(ClipItem item)
    {
        Hide();
        await PasteService.PasteAsync(item, _target);
    }

    private static bool Matches(string id, KeyEventArgs e) =>
        HotkeyService.TryParse(HotkeyService.Gesture(id), out var modifiers, out var key) &&
        Keyboard.Modifiers == modifiers && (e.Key == Key.System ? e.SystemKey : e.Key) == key;

    private async void OnKey(object sender, KeyEventArgs e)
    {
        var current = (_list.SelectedItem as ListBoxItem)?.Tag as ClipItem;
        if (e.Key == Key.Escape) Hide();
        else if (e.Key is Key.Down or Key.Up && _list.Items.Count > 0)
        {
            _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, _list.Items.Count - 1);
            _list.ScrollIntoView(_list.SelectedItem);
        }
        else if (e.Key == Key.Enter && current != null) { e.Handled = true; await PasteAsync(current); return; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is >= Key.D1 and <= Key.D9)
        {
            e.Handled = true;
            var index = e.Key - Key.D1;
            if (index < _list.Items.Count && ((ListBoxItem)_list.Items[index]!).Tag is ClipItem item) await PasteAsync(item);
            return;
        }
        else if (current != null && Matches("panel.pin", e))
        {
            current.Pinned = !current.Pinned;
            App.Db.Save(new[] { current });
            Fill(current.Id);
        }
        // Ctrl+C keeps copying selected search text when there is some.
        else if (current != null && _search.SelectionLength == 0 && Matches("panel.copy", e)) { PasteService.Copy(current); Hide(); }
        else if (current != null && Matches("panel.delete", e)) { App.Db.Delete(new[] { current }); Fill(); }
        else return;
        e.Handled = true;
    }
}
