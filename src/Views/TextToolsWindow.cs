using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views;

/// <summary>Edit a text, chain transformations, then copy or save the result.</summary>
public sealed class TextToolsWindow : ThemedWindow
{
    public TextToolsWindow(string text, IntPtr target = default)
    {
        Title = "Text tools";
        Width = 860;
        Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var history = new Stack<string>();
        var editor = new TextBox { Text = text, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var status = Ui.Text("", 12, "Muted");
        void Count() => status.Text = TextTools.Count(editor.Text);
        editor.TextChanged += (_, _) => Count();
        Count();

        var tools = new StackPanel();
        foreach (var group in TextTools.All.GroupBy(t => t.Group))
        {
            tools.Children.Add(Ui.Text(group.Key, 13, "Muted", true));
            var wrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 10) };
            foreach (var tool in group)
                wrap.Children.Add(Ui.Button("\uE90F", tool.Name, () =>
                {
                    try
                    {
                        var result = tool.Apply(editor.Text);
                        history.Push(editor.Text);
                        editor.Text = result;
                    }
                    catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or ArgumentException or UriFormatException)
                    {
                        status.Text = $"\"{tool.Name}\" cannot be applied to this text.";
                    }
                }));
            tools.Children.Add(wrap);
        }

        var buttons = new WrapPanel();
        if (target != IntPtr.Zero)
            buttons.Children.Add(Ui.Button("\uE77F", "Paste", async () => { var result = editor.Text; Close(); await PasteService.PasteTextAsync(result, target); }, accent: true));
        buttons.Children.Add(Ui.Button("\uE8C8", "Copy result", () => { if (PasteService.SetText(editor.Text)) status.Text = "Copied."; }, accent: true));
        buttons.Children.Add(Ui.Button("\uE74E", "Save to history", () =>
        {
            if (editor.Text.Length == 0) return;
            var bytes = System.Text.Encoding.UTF8.GetBytes(editor.Text);
            var item = new ClipItem { Text = editor.Text, Kind = Classifier.Classify(editor.Text), SourceApp = "ClipFlow", Size = bytes.Length };
            item.Hash = (int)item.Kind + ":" + Compat.Hex(Compat.Sha256(bytes));
            App.Db.Add(item);
            status.Text = "Saved.";
        }));
        buttons.Children.Add(Ui.Button("\uE7A7", "Undo", () => { if (history.Count > 0) editor.Text = history.Pop(); }));

        var grid = new Grid { Margin = new Thickness(14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(new ScrollViewer { Content = tools, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var right = new DockPanel { Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(status, Dock.Bottom);
        right.Children.Add(buttons);
        right.Children.Add(status);
        right.Children.Add(editor);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        Content = grid;
    }
}
