using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ClipFlow.Core;

namespace ClipFlow.Views;

public partial class MainWindow
{
    private ComboBox _date = null!, _type = null!, _sort = null!;
    private CheckBox _exact = null!;

    private void InitSearch()
    {
        _type = Combo("All types", Enum.GetValues(typeof(ClipKind)).Cast<ClipKind>().Select(ItemView.KindName).ToArray());
        _date = Combo("Any time", "Today", "Yesterday", "Last 7 days", "Last 30 days", "Date range");
        _sort = Combo("Newest", "Oldest", "Most used");
        var from = new DatePicker { Width = 130, Margin = new Thickness(3), Visibility = Visibility.Collapsed };
        var to = new DatePicker { Width = 130, Margin = new Thickness(3), Visibility = Visibility.Collapsed };
        from.SelectedDateChanged += (_, _) => Refresh();
        to.SelectedDateChanged += (_, _) => Refresh();
        _date.SelectionChanged += (_, _) => from.Visibility = to.Visibility = _date.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed;
        FilterBar.Children.Add(from);
        FilterBar.Children.Add(to);
        _exact = new CheckBox { Content = "Exact phrase", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
        _exact.Click += (_, _) => Refresh();
        FilterBar.Children.Add(_exact);

        _pipeline.Add(items =>
        {
            if (_type.SelectedIndex > 0) items = items.Where(i => (int)i.Kind == _type.SelectedIndex - 1);
            var today = DateTime.Today;
            var (start, end) = _date.SelectedIndex switch
            {
                1 => (today, DateTime.MaxValue),
                2 => (today.AddDays(-1), today),
                3 => (today.AddDays(-6), DateTime.MaxValue),
                4 => (today.AddDays(-29), DateTime.MaxValue),
                5 => (from.SelectedDate ?? DateTime.MinValue, to.SelectedDate?.AddDays(1) ?? DateTime.MaxValue),
                _ => (DateTime.MinValue, DateTime.MaxValue)
            };
            items = items.Where(i => i.CreatedAt >= start && i.CreatedAt < end);
            var terms = Terms();
            if (terms.Length > 0)
                items = items.Where(i => terms.All(t => Fold(i.Text).Contains(t, StringComparison.OrdinalIgnoreCase)
                                                     || Fold(i.SourceApp).Contains(t, StringComparison.OrdinalIgnoreCase)));
            return _sort.SelectedIndex switch
            {
                1 => items.OrderBy(i => i.CreatedAt),
                2 => items.OrderByDescending(i => i.UseCount).ThenByDescending(i => i.CreatedAt),
                _ => items.OrderByDescending(i => i.CreatedAt)
            };
        });
        List.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler(OnTitleLoaded), true);
    }

    private ComboBox Combo(params object[] first)
    {
        var box = new ComboBox { MinWidth = 130 };
        foreach (var value in first.SelectMany(v => v as string[] ?? new[] { (string)v })) box.Items.Add(value);
        box.SelectedIndex = 0;
        box.SelectionChanged += (_, _) => Refresh();
        FilterBar.Children.Add(box);
        return box;
    }

    /// <summary>Treats Arabic and Persian forms of the same letter as equal. Keeps the string length.</summary>
    private static string Fold(string text) => Classifier.NormalizeDigits(text.Replace('\u064A', '\u06CC').Replace('\u0643', '\u06A9'));

    private string[] Terms()
    {
        var query = Fold(SearchBox.Text);
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        return _exact.IsChecked == true ? new[] { query } : query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private void OnTitleLoaded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ListBoxItem container) container.Dispatcher.BeginInvoke(() => Highlight(container));
    }

    private void HighlightAll()
    {
        Dispatcher.BeginInvoke(() =>
        {
            foreach (var view in _visible)
                if (List.ItemContainerGenerator.ContainerFromItem(view) is ListBoxItem container) Highlight(container);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Marks the matches in a card, showing the part of a long text around the first one.</summary>
    private void Highlight(ListBoxItem container)
    {
        if (container.DataContext is not ItemView view || FindTitle(container) is not { } block) return;
        var terms = Terms();
        var text = view.Title;
        if (terms.Length > 0 && view.Item.Kind is not (ClipKind.Image or ClipKind.File))
        {
            var hit = terms.Select(t => Fold(view.Item.Text).IndexOf(t, StringComparison.OrdinalIgnoreCase)).Where(n => n >= 0).DefaultIfEmpty(0).Min();
            var start = Math.Max(0, hit - 40);
            text = (start > 0 ? "…" : "") + view.Item.Text.Substring(start, Math.Min(300, view.Item.Text.Length - start)).Trim();
        }
        var folded = Fold(text);
        block.Inlines.Clear();
        var position = 0;
        while (position < text.Length)
        {
            var next = terms.Select(t => (At: folded.IndexOf(t, position, StringComparison.OrdinalIgnoreCase), t.Length))
                .Where(m => m.At >= 0).OrderBy(m => m.At).ThenByDescending(m => m.Length).FirstOrDefault();
            if (next.Length == 0) break;
            block.Inlines.Add(new Run(text[position..next.At]));
            var mark = new Run(text.Substring(next.At, next.Length));
            mark.SetResourceReference(TextElement.BackgroundProperty, "Highlight");
            block.Inlines.Add(mark);
            position = next.At + next.Length;
        }
        block.Inlines.Add(new Run(text[position..]));
    }

    private static TextBlock? FindTitle(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock { Name: "TitleText" } block) return block;
            if (FindTitle(child) is { } found) return found;
        }
        return null;
    }
}
