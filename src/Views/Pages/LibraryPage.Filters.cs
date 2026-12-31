using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClipFlow.Core;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views.Pages;

/// <summary>Date range, exact phrase and sort order.</summary>
internal sealed partial class LibraryPage
{
    private readonly ComboBox _date = new(), _sort = new();
    private readonly DatePicker _from = new(), _to = new();
    private readonly CheckBox _exact = new() { Content = "Exact phrase" };

    private bool SortByUse => _sort.SelectedIndex == 2;

    private void BuildFilters(System.Windows.Controls.Panel tools)
    {
        var panel = new StackPanel { Width = 230 };
        panel.Children.Add(Ui.Text("Date", 12, "Muted"));
        foreach (var value in new[] { "Any time", "Today", "Yesterday", "Last 7 days", "Last 30 days", "Date range" }) _date.Items.Add(value);
        panel.Children.Add(_date);
        var range = new StackPanel { Visibility = Visibility.Collapsed };
        _from.Margin = _to.Margin = new Thickness(3);
        range.Children.Add(_from);
        range.Children.Add(_to);
        panel.Children.Add(range);
        panel.Children.Add(Ui.Text("Order", 12, "Muted"));
        foreach (var value in new[] { "Newest first", "Oldest first", "Most used" }) _sort.Items.Add(value);
        panel.Children.Add(_sort);
        panel.Children.Add(_exact);
        _date.SelectedIndex = _sort.SelectedIndex = 0;
        _date.SelectionChanged += (_, _) => { range.Visibility = _date.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed; Refresh(); };
        _sort.SelectionChanged += (_, _) => Refresh();
        _from.SelectedDateChanged += (_, _) => Refresh();
        _to.SelectedDateChanged += (_, _) => Refresh();
        _exact.Click += (_, _) => Refresh();

        var card = Ui.Card(panel, 12);
        card.BorderThickness = new Thickness(1);
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        var popup = new Popup { Child = card, StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom, PopupAnimation = PopupAnimation.Fade };
        var button = Ui.Button("\uE71C", "Filter", () => popup.IsOpen = true, "Filter and sort", style: "Ghost");
        popup.PlacementTarget = button;
        tools.Children.Add(button);
        tools.Children.Add(Ui.Button("\uE8FD", null, () =>
        {
            App.Settings.Compact = !App.Settings.Compact;
            App.Settings.Save();
            Refresh();
        }, "Switch row density", style: "Ghost"));
    }

    private string[] Terms()
    {
        var query = PanelLogic.Fold(_query);
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        return _exact.IsChecked == true ? new[] { query } : query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private IEnumerable<ClipItem> Filter(IEnumerable<ClipItem> items, string[] terms)
    {
        var today = DateTime.Today;
        var (start, end) = _date.SelectedIndex switch
        {
            1 => (today, DateTime.MaxValue),
            2 => (today.AddDays(-1), today),
            3 => (today.AddDays(-6), DateTime.MaxValue),
            4 => (today.AddDays(-29), DateTime.MaxValue),
            5 => (_from.SelectedDate ?? DateTime.MinValue, _to.SelectedDate?.AddDays(1) ?? DateTime.MaxValue),
            _ => (DateTime.MinValue, DateTime.MaxValue)
        };
        items = items.Where(i => i.CreatedAt >= start && i.CreatedAt < end);
        if (terms.Length > 0)
            items = items.Where(i => terms.All(t => PanelLogic.Fold(i.Text).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0
                                                 || PanelLogic.Fold(i.SourceApp).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
        var ordered = items.OrderByDescending(i => i.Pinned);
        return _sort.SelectedIndex switch
        {
            1 => ordered.ThenBy(i => i.CreatedAt),
            2 => ordered.ThenByDescending(i => i.UseCount).ThenByDescending(i => i.CreatedAt),
            _ => ordered.ThenByDescending(i => i.CreatedAt)
        };
    }
}
