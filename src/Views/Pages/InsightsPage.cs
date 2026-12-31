using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views.Pages;

/// <summary>Usage numbers: copies per day, what gets reused and where it comes from.</summary>
internal sealed class InsightsPage : Page
{
    private readonly StackPanel _panel = new() { Margin = new Thickness(20, 12, 20, 20), MaxWidth = 860 };
    private readonly ScrollViewer _root;

    public InsightsPage(MainWindow shell) : base(shell) => _root = Ui.Scroll(_panel);

    public override FrameworkElement View => _root;

    public override void Shown()
    {
        _panel.Children.Clear();
        _panel.Children.Add(Ui.Title("Insights"));
        var items = App.Db.Items;
        var days = App.Db.Stats();
        var today = days.FirstOrDefault(d => d.Day == DateTime.Today);

        var totals = new WrapPanel { Margin = new Thickness(0, 14, 0, 6) };
        foreach (var (value, label) in new[]
        {
            (days.Sum(d => d.Copies).ToString("N0"), "total copies"), (days.Sum(d => d.Pastes).ToString("N0"), "reuses"),
            ((today?.Copies ?? 0).ToString("N0"), "copied today"), (items.Count.ToString("N0"), "saved items"),
            ($"{items.Sum(i => i.Size) / 1048576.0:N1} MB", "history size")
        })
        {
            var box = new StackPanel { MinWidth = 110, Margin = new Thickness(0, 0, 28, 10) };
            box.Children.Add(Ui.Title(value, 30));
            box.Children.Add(Ui.Text(label, 12, "Muted"));
            totals.Children.Add(box);
        }
        _panel.Children.Add(totals);

        Heading("Copies in the last 14 days");
        var counts = Enumerable.Range(0, 14).Select(n => DateTime.Today.AddDays(n - 13))
            .Select(day => (Day: day, Count: days.FirstOrDefault(d => d.Day == day)?.Copies ?? 0)).ToList();
        var peak = Math.Max(1, counts.Max(c => c.Count));
        var chart = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Height = 150 };
        foreach (var (day, count) in counts)
        {
            var column = new DockPanel { Margin = new Thickness(3, 0, 3, 0), Background = System.Windows.Media.Brushes.Transparent, ToolTip = $"{ItemView.Day(day)}: {count} copies" };
            var label = column.Docked(Ui.Text(day.Day.ToString(), 11, "Muted"), Dock.Bottom);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var bar = new Border { Height = Math.Max(3, 120.0 * count / peak), CornerRadius = new CornerRadius(4, 4, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
            bar.SetResourceReference(Border.BackgroundProperty, count == 0 ? "Line" : "Primary");
            column.Children.Add(bar);
            chart.Children.Add(column);
        }
        _panel.Children.Add(Ui.Card(chart));

        Heading("Most used items");
        var used = items.Where(i => i.UseCount > 0).OrderByDescending(i => i.UseCount).Take(8).ToList();
        if (used.Count == 0) Nothing("Items you paste again show up here.");
        foreach (var item in used)
        {
            var captured = item;
            _panel.Children.Add(Ui.Row(ItemView.GlyphFor(item.Kind), item.Preview.ReplaceLineEndings(" "), $"{item.UseCount}×  Copy", () =>
            {
                PasteService.Copy(captured);
                Shell.Notify("Copied");
            }, "Kind" + item.Kind));
        }

        Heading("What you copy");
        Bars(items.GroupBy(i => i.Kind).OrderByDescending(g => g.Count()).Select(g => (ItemView.KindName(g.Key), g.Count(), "Kind" + g.Key)));
        Heading("Where it comes from");
        Bars(items.Where(i => i.SourceApp.Length > 0).GroupBy(i => i.SourceApp).OrderByDescending(g => g.Count()).Take(8)
            .Select(g => (g.Key, g.Count(), "Primary")));
    }

    private void Heading(string text)
    {
        var block = Ui.Title(text, 15);
        block.Margin = new Thickness(0, 18, 0, 8);
        _panel.Children.Add(block);
    }

    private void Nothing(string text) => _panel.Children.Add(Ui.Text(text, 12, "Muted"));

    private void Bars(IEnumerable<(string Label, int Value, string Brush)> rows)
    {
        var list = rows.ToList();
        if (list.Count == 0) { Nothing("No data yet."); return; }
        var max = Math.Max(1, list.Max(r => r.Value));
        foreach (var (label, value, brush) in list)
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            var name = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis };
            // Two star columns keep the bar proportional at any window width.
            var track = new Grid();
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(value, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(max - value, GridUnitType.Star) });
            var bar = new Border { Height = 8, CornerRadius = new CornerRadius(4) };
            bar.SetResourceReference(Border.BackgroundProperty, brush);
            track.Children.Add(bar);
            var count = new TextBlock { Text = value.ToString("N0"), HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(track, 1);
            Grid.SetColumn(count, 2);
            row.Children.Add(name);
            row.Children.Add(track);
            row.Children.Add(count);
            _panel.Children.Add(row);
        }
    }
}
