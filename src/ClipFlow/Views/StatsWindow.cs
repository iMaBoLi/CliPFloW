using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;

namespace ClipFlow.Views;

public sealed class StatsWindow : ThemedWindow
{
    public StatsWindow()
    {
        Title = "آمار استفاده";
        Width = 560;
        Height = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var panel = new StackPanel { Margin = new Thickness(18) };
        var items = App.Db.Items;
        var days = App.Db.Stats();
        var today = days.FirstOrDefault(d => d.Day == DateTime.Today);

        var totals = new WrapPanel();
        foreach (var (value, label) in new[]
        {
            (days.Sum(d => d.Copies), "کل کپی‌ها"), (days.Sum(d => d.Pastes), "استفاده‌ی مجدد"),
            (today?.Copies ?? 0, "کپی امروز"), (items.Count, "موارد ذخیره‌شده")
        })
        {
            var box = new StackPanel { Width = 116, Margin = new Thickness(0, 0, 10, 10) };
            box.Children.Add(Ui.Text(value.ToString("N0"), 26, "Primary", true));
            box.Children.Add(Ui.Text(label, 12, "Muted"));
            totals.Children.Add(box);
        }
        panel.Children.Add(totals);
        panel.Children.Add(Ui.Text($"حجم تاریخچه: {items.Sum(i => i.Size) / 1048576.0:N1} مگابایت", 13, "Muted"));

        Section(panel, "کپی‌های ۱۴ روز اخیر", Enumerable.Range(0, 14).Select(n => DateTime.Today.AddDays(-n))
            .Select(day => (ItemView.Stamp(day)[..10], days.FirstOrDefault(d => d.Day == day)?.Copies ?? 0)));
        Section(panel, "انواع محتوا", items.GroupBy(i => i.Kind).OrderByDescending(g => g.Count()).Select(g => (ItemView.KindName(g.Key), g.Count())));
        Section(panel, "پراستفاده‌ترین موارد", items.Where(i => i.UseCount > 0).OrderByDescending(i => i.UseCount).Take(10)
            .Select(i => (Short(i.Preview), i.UseCount)));
        Section(panel, "برنامه‌های مبدأ", items.Where(i => i.SourceApp.Length > 0).GroupBy(i => i.SourceApp)
            .OrderByDescending(g => g.Count()).Take(8).Select(g => (g.Key, g.Count())));
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static string Short(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > 32 ? line[..32] + "…" : line;
    }

    private static void Section(Panel panel, string title, IEnumerable<(string Label, int Value)> rows)
    {
        var list = rows.ToList();
        var heading = Ui.Text(title, 15, "Fg", true);
        heading.Margin = new Thickness(0, 18, 0, 6);
        panel.Children.Add(heading);
        if (list.Count == 0) { panel.Children.Add(Ui.Text("هنوز داده‌ای نیست.", 12, "Muted")); return; }
        var max = Math.Max(1, list.Max(r => r.Value));
        foreach (var (label, value) in list)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            var name = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis };
            var bar = new Border { Height = 10, CornerRadius = new CornerRadius(5), Width = 240.0 * value / max, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
            bar.SetResourceReference(Border.BackgroundProperty, "Primary");
            var count = new TextBlock { Text = value.ToString("N0"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            Grid.SetColumn(bar, 1);
            Grid.SetColumn(count, 2);
            row.Children.Add(name);
            row.Children.Add(bar);
            row.Children.Add(count);
            panel.Children.Add(row);
        }
    }
}
