using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ClipFlow.Core;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>Emoji and symbol grids, the editor and the QR card.</summary>
public sealed partial class QuickPanel
{
    private Border? _overlay;
    private Action? _confirm;

    private static readonly (string Name, string Signs)[] Symbols =
    {
        ("Arrows", "← → ↑ ↓ ↔ ↕ ⇐ ⇒ ⇑ ⇓ ⇔ ↩ ↪ ➜ ➤"),
        ("Math", "+ − × ÷ ± = ≠ ≈ ≤ ≥ ∞ √ ∑ ∏ ∫ π µ ° ‰ ½ ⅓ ¼ ¾ ² ³"),
        ("Money", "$ € £ ¥ ₺ ₽ ₹ ₩ ₿ ¢ ﷼"),
        ("Marks", "✓ ✔ ✗ ✘ ★ ☆ ♥ ♦ ♣ ♠ • ◦ ■ □ ▲ △ ● ○ ◆ ◇"),
        ("Text", "… — – « » “ ” ‘ ’ ؟ ، ؛ § ¶ © ® ™ † ‡ №")
    };

    private static ScrollViewer Scroll(UIElement content) =>
        new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

    private Button Tile(object content, string value, string name)
    {
        var button = new Button { Content = content, ToolTip = name, Focusable = false, Width = 44, Height = 44, Padding = new Thickness(0), Margin = new Thickness(2) };
        System.Windows.Automation.AutomationProperties.SetName(button, name);
        button.Click += async (_, _) => await PasteTextAsync(value);
        return button;
    }

    private const string BasicEmoji = "😀 😁 😂 🤣 😊 😍 😘 😎 🤔 😅 😉 🙃 😢 😭 😡 😱 🥳 🥰 😴 🤯 👍 👎 👏 🙏 💪 👌 ✌ 👋 🤝 👀 ❤ 🧡 💛 💚 💙 💜 🖤 💔 ✨ ⭐ 🔥 💯 🎉 🎁 🚀 ✅ ❌ ⚠ ❓ ❗ 💡 📌 📎 📅 ⏰ 📞 ✉ 💻 📱 🔒 🔑 ☕ 🍕 🌹 🌙 ☀";

    private UIElement EmojiPage()
    {
        var query = _search.Text.Trim();
        var grid = new WrapPanel();
        try
        {
            // A page of results keeps opening instant; searching reaches the rest.
            foreach (var emoji in Emoji.Wpf.EmojiData.AllEmoji
                         .Where(e => e.Renderable && (query.Length == 0 || (e.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                         .Take(160))
                grid.Children.Add(Tile(new Emoji.Wpf.TextBlock { Text = emoji.Text, FontSize = 22 }, emoji.Text, emoji.Name ?? emoji.Text));
        }
        catch (Exception ex) // the color emoji library cannot read every system font
        {
            App.Log(ex);
            grid.Children.Clear();
            query = "";
        }
        if (grid.Children.Count == 0 && query.Length == 0)
            foreach (var sign in BasicEmoji.Split(' ')) grid.Children.Add(Tile(new TextBlock { Text = sign, FontSize = 22 }, sign, sign));
        if (grid.Children.Count == 0) return Ui.Text("No emoji with that name.", 13, "Muted");
        return Scroll(grid);
    }

    private UIElement SymbolPage()
    {
        var query = _search.Text.Trim();
        var panel = new StackPanel();
        foreach (var (name, signs) in Symbols)
        {
            if (query.Length > 0 && name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 && !signs.Contains(query)) continue;
            panel.Children.Add(Ui.Text(name, 12, "Muted", true));
            var grid = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
            foreach (var sign in signs.Split(' ')) grid.Children.Add(Tile(new TextBlock { Text = sign, FontSize = 18 }, sign, sign));
            panel.Children.Add(grid);
        }
        return Scroll(panel);
    }

    private void Overlay(string title, UIElement content, string? action, Action? confirm)
    {
        CloseOverlay();
        _confirm = confirm;
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        if (action != null) buttons.Children.Add(Ui.Button("\uE77F", action, () => _confirm?.Invoke(), accent: true));
        buttons.Children.Add(Ui.Button("\uE711", "Close", () => { CloseOverlay(); _search.Focus(); }));
        var layout = new DockPanel { Margin = new Thickness(12) };
        var head = Ui.Text(title, 15, "Fg", true);
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(head);
        layout.Children.Add(buttons);
        layout.Children.Add(content);
        _overlay = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = layout };
        _overlay.SetResourceReference(Border.BackgroundProperty, "Surface");
        _overlay.SetResourceReference(Border.BorderBrushProperty, "Primary");
        _body.Children.Add(_overlay);
        Anim.Pop(_overlay);
    }

    private void CloseOverlay()
    {
        if (_overlay != null) _body.Children.Remove(_overlay);
        _overlay = null;
        _confirm = null;
    }

    private void OverlayKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { CloseOverlay(); _search.Focus(); }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) _confirm?.Invoke();
        else return;
        e.Handled = true;
    }

    private void Edit(ClipItem item)
    {
        var box = new TextBox { Text = item.Text, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 6), VerticalContentAlignment = VerticalAlignment.Top };
        // The history keeps the original; only what gets pasted changes.
        Overlay("Edit, then paste (Ctrl+Enter)", box, "Paste", async () => await PasteTextAsync(box.Text));
        box.Dispatcher.BeginInvoke(() => box.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void ShowQr(string text)
    {
        try
        {
            using var generator = new QRCoder.QRCodeGenerator();
            using var data = generator.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M, forceUtf8: true);
            var png = new QRCoder.PngByteQRCode(data).GetGraphic(8);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(png);
            image.EndInit();
            Overlay("Scan with your phone", new System.Windows.Controls.Image { Source = image, MaxWidth = 300, MaxHeight = 300, Margin = new Thickness(10) }, null, null);
        }
        catch (QRCoder.Exceptions.DataTooLongException)
        {
            Overlay("Too long for a QR code", Ui.Text("A QR code holds about 2,300 characters. Edit the text to shorten it.", 13, "Muted"), null, null);
        }
    }

    private void Transform()
    {
        var marked = Marked;
        if (marked.Count == 0 || marked.Any(i => i.Kind is ClipKind.Image or ClipKind.File)) return;
        var text = PanelLogic.Merge(marked);
        var menu = new ContextMenu { PlacementTarget = _actions, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        foreach (var tool in TextTools.All)
        {
            var entry = new MenuItem { Header = tool.Name };
            entry.Click += async (_, _) =>
            {
                string result;
                try { result = tool.Apply(text); }
                catch (Exception ex) when (ex is FormatException or ArgumentException or System.Text.Json.JsonException)
                {
                    Overlay("Cannot do that", Ui.Text($"This text is not valid input for \"{tool.Name}\".", 13, "Muted"), null, null);
                    return;
                }
                await PasteTextAsync(result);
            };
            menu.Items.Add(entry);
        }
        menu.IsOpen = true;
    }
}
