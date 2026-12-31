using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views.Pages;

/// <summary>Edit a text, chain transformations, then copy, paste or keep the result.</summary>
internal sealed class LabPage : Page
{
    private static string _draft = "";

    private readonly Grid _root = new() { Margin = new Thickness(16, 12, 16, 12) };
    private readonly TextBox _editor = new() { AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock _status = Ui.Text("", 12, "Muted");
    private readonly TextBlock _steps = Ui.Text("", 12, "Primary");
    private readonly Stack<(string Text, string Tool)> _history = new();

    public LabPage(MainWindow shell) : base(shell)
    {
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        _root.ColumnDefinitions.Add(new ColumnDefinition());

        var tools = new StackPanel();
        var find = new TextBox { Margin = new Thickness(0, 10, 0, 6), ToolTip = "Filter tools" };
        System.Windows.Automation.AutomationProperties.SetName(find, "Filter tools");
        var groups = new List<(FrameworkElement Heading, List<(FrameworkElement Row, string Name)> Rows)>();
        foreach (var group in TextTools.All.GroupBy(t => t.Group))
        {
            var heading = Ui.Text(group.Key, 12, "Muted", true);
            heading.Margin = new Thickness(9, 10, 0, 2);
            tools.Children.Add(heading);
            var rows = new List<(FrameworkElement, string)>();
            foreach (var tool in group)
            {
                var row = Ui.Row("\uE90F", tool.Name, "", () => Apply(tool));
                tools.Children.Add(row);
                rows.Add((row, group.Key + " " + tool.Name));
            }
            groups.Add((heading, rows));
        }
        find.TextChanged += (_, _) =>
        {
            foreach (var (heading, rows) in groups)
            {
                foreach (var (row, name) in rows)
                    row.Visibility = name.IndexOf(find.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 ? Visibility.Visible : Visibility.Collapsed;
                heading.Visibility = rows.Any(r => r.Row.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
            }
        };
        var left = new DockPanel { Margin = new Thickness(0, 0, 14, 0) };
        left.Docked(Ui.Title("Text lab"), Dock.Top);
        left.Docked(find, Dock.Top);
        left.Children.Add(Ui.Scroll(tools));
        _root.Children.Add(left);

        var right = new DockPanel();
        Grid.SetColumn(right, 1);
        right.Docked(_steps, Dock.Top).Margin = new Thickness(0, 0, 0, 6);
        var buttons = right.Docked(new WrapPanel(), Dock.Bottom);
        buttons.Children.Add(Ui.Button("\uE8C8", "Copy result", () => { if (PasteService.SetText(_editor.Text)) Shell.Notify("Copied"); }, accent: true));
        buttons.Children.Add(Ui.Button("\uE77F", "Paste into previous app", async () =>
        {
            var text = _editor.Text;
            if (text.Length == 0) return;
            var target = ForegroundTracker.LastExternal;
            Shell.Close();
            await PasteService.PasteTextAsync(text, target);
        }));
        buttons.Children.Add(Ui.Button("\uE74E", "Save to history", SaveToHistory));
        buttons.Children.Add(Ui.Button("\uE7A7", "Undo step", Undo, style: "Ghost"));
        right.Docked(_status, Dock.Bottom).Margin = new Thickness(0, 6, 0, 4);
        System.Windows.Automation.AutomationProperties.SetName(_editor, "Text to transform");
        right.Children.Add(_editor);
        _root.Children.Add(right);

        _editor.TextChanged += (_, _) =>
        {
            _draft = _editor.Text;
            _status.Text = TextTools.Count(_editor.Text);
        };
        _editor.Text = _draft;
        _status.Text = TextTools.Count(_editor.Text);
        DrawSteps();
    }

    public override FrameworkElement View => _root;

    public void Load(string text)
    {
        _history.Clear();
        _editor.Text = text;
        DrawSteps();
    }

    private void Apply(TextTools.Tool tool)
    {
        try
        {
            var result = tool.Apply(_editor.Text);
            _history.Push((_editor.Text, tool.Name));
            _editor.Text = result;
            DrawSteps();
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or ArgumentException or UriFormatException)
        {
            _status.Text = $"\"{tool.Name}\" cannot be applied to this text.";
        }
    }

    private void Undo()
    {
        if (_history.Count == 0) return;
        _editor.Text = _history.Pop().Text;
        DrawSteps();
    }

    private void DrawSteps() => _steps.Text = _history.Count == 0
        ? "Type or paste a text, then pick tools. Steps stack up and can be undone."
        : string.Join("  →  ", _history.Reverse().Select(h => h.Tool));

    private void SaveToHistory()
    {
        if (_editor.Text.Length == 0) return;
        var bytes = System.Text.Encoding.UTF8.GetBytes(_editor.Text);
        var item = new ClipItem { Text = _editor.Text, Kind = Classifier.Classify(_editor.Text), SourceApp = "ClipFlow", Size = bytes.Length };
        item.Hash = (int)item.Kind + ":" + Compat.Hex(Compat.Sha256(bytes));
        App.Db.Add(item);
        Shell.Notify("Saved to history");
    }
}
