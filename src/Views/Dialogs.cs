using System.Windows;
using System.Windows.Controls;
using Orientation = System.Windows.Controls.Orientation;

namespace ClipFlow.Views;

/// <summary>Confirm, message and text prompts with the app's own frame.</summary>
internal static class Dialogs
{
    public static bool Confirm(string message, Window? owner = null)
    {
        var dialog = Create("Please confirm", owner, out var panel);
        panel.Children.Add(Ui.Text(message));
        AddButtons(dialog, panel, "Yes, continue");
        return dialog.ShowDialog() == true;
    }

    public static void Info(string message, Window? owner = null)
    {
        var dialog = Create("ClipFlow", owner, out var panel);
        panel.Children.Add(Ui.Text(message));
        AddButtons(dialog, panel, "OK", cancel: false);
        dialog.ShowDialog();
    }

    public static string? Input(string title, string initial = "", bool multiline = false, Window? owner = null, bool secret = false)
    {
        var dialog = Create(title, owner, out var panel);
        var box = new TextBox { Text = initial, AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap };
        if (multiline) { box.Height = 180; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        var password = new PasswordBox();
        FrameworkElement input = secret ? password : box;
        System.Windows.Automation.AutomationProperties.SetName(input, title);
        panel.Children.Add(input);
        AddButtons(dialog, panel, "Save", isDefault: !multiline);
        dialog.Loaded += (_, _) => { input.Focus(); box.SelectAll(); };
        if (dialog.ShowDialog() != true) return null;
        return secret ? password.Password : box.Text;
    }

    private static ThemedWindow Create(string title, Window? owner, out StackPanel panel)
    {
        var dialog = new ThemedWindow
        {
            Title = title, Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.None,
            ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        panel = new StackPanel();
        var layout = new StackPanel { Margin = new Thickness(20, 16, 20, 18) };
        var heading = Ui.Title(title, 17);
        heading.Margin = new Thickness(0, 0, 0, 12);
        layout.Children.Add(heading);
        layout.Children.Add(panel);
        var frame = new Border { BorderThickness = new Thickness(1), Child = layout, Background = System.Windows.Media.Brushes.Transparent };
        frame.SetResourceReference(Border.BorderBrushProperty, "Primary");
        frame.MouseLeftButtonDown += (_, _) => dialog.DragMove();
        dialog.Content = frame;
        return dialog;
    }

    private static void AddButtons(Window dialog, Panel panel, string okText, bool cancel = true, bool isDefault = true)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        if (cancel)
        {
            var no = Ui.Button("\uE711", "Cancel", () => dialog.DialogResult = false, style: "Ghost");
            no.IsCancel = true;
            row.Children.Add(no);
        }
        var ok = Ui.Button("\uE73E", okText, () => dialog.DialogResult = true, accent: true);
        ok.IsDefault = isDefault;
        ok.IsCancel = !cancel;
        row.Children.Add(ok);
        panel.Children.Add(row);
    }
}
