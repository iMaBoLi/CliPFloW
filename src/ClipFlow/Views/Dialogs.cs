using System.Windows;
using System.Windows.Controls;

namespace ClipFlow.Views;

internal static class Dialogs
{
    public static bool Confirm(string message, Window? owner = null)
    {
        var dialog = Create("تأیید", owner, out var panel);
        panel.Children.Add(Ui.Text(message));
        AddButtons(dialog, panel, "بله، انجام شود");
        return dialog.ShowDialog() == true;
    }

    public static void Info(string message, Window? owner = null)
    {
        var dialog = Create("ClipFlow", owner, out var panel);
        panel.Children.Add(Ui.Text(message));
        AddButtons(dialog, panel, "باشه", cancel: false);
        dialog.ShowDialog();
    }

    public static string? Input(string title, string initial = "", bool multiline = false, Window? owner = null, bool secret = false)
    {
        var dialog = Create(title, owner, out var panel);
        panel.Children.Add(Ui.Text(title));
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 8, 0, 0), AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap };
        if (multiline) { box.Height = 180; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        var password = new PasswordBox { Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(8) };
        FrameworkElement input = secret ? password : box;
        panel.Children.Add(input);
        AddButtons(dialog, panel, "ذخیره", isDefault: !multiline);
        dialog.Loaded += (_, _) => { input.Focus(); box.SelectAll(); };
        if (dialog.ShowDialog() != true) return null;
        return secret ? password.Password : box.Text;
    }

    private static Views.ThemedWindow Create(string title, Window? owner, out StackPanel panel)
    {
        var dialog = new ThemedWindow
        {
            Title = title, Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        panel = new StackPanel { Margin = new Thickness(20) };
        dialog.Content = panel;
        return dialog;
    }

    private static void AddButtons(Window dialog, Panel panel, string okText, bool cancel = true, bool isDefault = true)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 18, 0, 0) };
        var ok = Ui.Button("\uE73E", okText, () => dialog.DialogResult = true, accent: true);
        ok.IsDefault = isDefault;
        row.Children.Add(ok);
        if (cancel)
        {
            var no = Ui.Button("\uE711", "انصراف", () => dialog.DialogResult = false);
            no.IsCancel = true;
            row.Children.Add(no);
        }
        panel.Children.Add(row);
    }
}
