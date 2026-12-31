using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Orientation = System.Windows.Controls.Orientation;

namespace ClipFlow.Views;

/// <summary>Small "copied" notice near the tray that never takes focus.</summary>
public sealed class Toast : ThemedWindow
{
    private static Toast? _current;
    private readonly TextBlock _text = new() { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 250, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _card = new() { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1.5), Margin = new Thickness(6) };
    private readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(1.6) };

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    private Toast()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Width = 320;
        Height = 68;
        _card.SetResourceReference(Border.BackgroundProperty, "Surface");
        _card.SetResourceReference(Border.BorderBrushProperty, "Primary");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 0) };
        _text.Margin = new Thickness(12, 0, 0, 0);
        row.Children.Add(Logo.Create(24));
        row.Children.Add(_text);
        _card.Child = row;
        Content = _card;
        // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x08000000 | 0x80);
        };
        _hide.Tick += (_, _) => { _hide.Stop(); _current = null; Close(); };
    }

    public static void Show(string message)
    {
        _current ??= new Toast();
        _current._text.Text = message.ReplaceLineEndings(" ");
        var area = SystemParameters.WorkArea;
        _current.Left = area.Right - _current.Width - 12;
        _current.Top = area.Bottom - _current.Height - 12;
        _current.Show();
        Anim.Pop(_current._card, 0.85);
        _current._hide.Stop();
        _current._hide.Start();
    }
}
