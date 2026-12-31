using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClipFlow.Core;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>The message bar at the bottom, and undo for deleted items.</summary>
public sealed partial class MainWindow
{
    private readonly Border _notice = new() { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(14, 6, 8, 6), Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _noticeTimer = new();
    private List<ClipItem> _removed = new();

    private UIElement BuildNotice()
    {
        _notice.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        _notice.SetResourceReference(Border.BorderBrushProperty, "Line");
        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); _notice.Visibility = Visibility.Collapsed; Forget(); };
        return _notice;
    }

    internal void Notify(string message, string? action = null, Action? run = null, double seconds = 2.5)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var text = Ui.Text(message, 13);
        text.Margin = new Thickness(0, 4, 8, 4);
        row.Children.Add(text);
        if (action != null) row.Children.Add(Ui.Button("\uE7A7", action, run!, accent: true));
        _notice.Child = row;
        _notice.Visibility = Visibility.Visible;
        Motion.Enter(_notice, 12);
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(seconds);
        _noticeTimer.Start();
    }

    internal void Delete(List<ClipItem> items)
    {
        if (items.Count > 20 && !Dialogs.Confirm($"Delete {items.Count} items?", this)) return;
        Forget();
        _removed = items;
        _library.Dequeue(items);
        App.Db.Delete(items, keepImages: true);
        Notify(items.Count == 1 ? "Item deleted" : $"{items.Count} items deleted", "Undo", Undo, 7);
    }

    private void Undo()
    {
        var back = _removed;
        _removed = new();
        _noticeTimer.Stop();
        _notice.Visibility = Visibility.Collapsed;
        if (back.Count > 0) App.Db.Restore(back);
    }

    /// <summary>Ends the chance to undo and removes what was left on disk.</summary>
    internal void Forget()
    {
        if (_removed.Count == 0) return;
        App.Db.DropImages(_removed);
        _removed = new();
    }

    private void Leaving()
    {
        _noticeTimer.Stop();
        Forget();
    }
}
