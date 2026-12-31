using System.Windows;
using System.Windows.Controls;
using ClipFlow.Core;
using ClipFlow.Services;
using Orientation = System.Windows.Controls.Orientation;

namespace ClipFlow.Views.Pages;

/// <summary>The paste queue: a tray under the timeline for pasting several items in a chosen order.</summary>
internal sealed partial class LibraryPage
{
    private readonly List<ClipItem> _queue = new();
    private readonly StackPanel _tray = new();
    private Border? _trayHost;

    private UIElement BuildQueue()
    {
        _trayHost = Ui.Card(_tray, 10);
        _trayHost.Margin = new Thickness(0, 8, 0, 0);
        _trayHost.Visibility = Visibility.Collapsed;
        return _trayHost;
    }

    public void Enqueue(List<ClipItem> items)
    {
        _queue.AddRange(items.Where(i => !_queue.Contains(i)));
        DrawQueue();
        Motion.Enter(_trayHost!);
    }

    private void DrawQueue()
    {
        _tray.Children.Clear();
        _trayHost!.Visibility = _queue.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_queue.Count == 0) return;
        _tray.Children.Add(Ui.Text($"Paste queue ({_queue.Count})", 13, "Fg", true));
        var rows = new StackPanel();
        for (var n = 0; n < _queue.Count; n++)
        {
            var index = n;
            var row = new DockPanel();
            var tools = row.Docked(new StackPanel { Orientation = Orientation.Horizontal }, Dock.Right);
            tools.Children.Add(Ui.Button("\uE70E", null, () => Move(index, -1), "Move up", style: "Ghost"));
            tools.Children.Add(Ui.Button("\uE70D", null, () => Move(index, 1), "Move down", style: "Ghost"));
            tools.Children.Add(Ui.Button("\uE711", null, () => { _queue.RemoveAt(index); PasteQueue.Load(Array.Empty<ClipItem>()); DrawQueue(); }, "Remove", style: "Ghost"));
            var line = new TextBlock { Text = $"{n + 1}.  {_queue[n].Preview.ReplaceLineEndings(" ")}", TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(line);
            rows.Children.Add(row);
        }
        var scroll = Ui.Scroll(rows);
        scroll.MaxHeight = 130;
        _tray.Children.Add(scroll);

        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Button("\uE77F", "Paste all", async () =>
        {
            PasteQueue.Load(_queue);
            var target = ForegroundTracker.LastExternal;
            Shell.Dismiss();
            await PasteQueue.PasteAllAsync(target);
        }, "Paste all items into the previous app", accent: true));
        buttons.Children.Add(Ui.Button("\uE893", "Paste one by one", () =>
        {
            PasteQueue.Load(_queue);
            Shell.Notify($"Press {HotkeyService.Gesture("next")} to paste each item");
        }, "Each press of the 'next item' shortcut pastes one item"));
        buttons.Children.Add(Ui.Button("\uE8C8", "Copy together", () =>
        {
            PasteService.SetText(Joined(_queue));
            Shell.Notify("Copied");
        }));
        buttons.Children.Add(Ui.Button("\uE74D", "Clear", () => { _queue.Clear(); PasteQueue.Load(_queue); DrawQueue(); }, style: "Ghost"));
        _tray.Children.Add(buttons);
    }

    private void Move(int from, int step)
    {
        var to = from + step;
        if (to < 0 || to >= _queue.Count) return;
        (_queue[from], _queue[to]) = (_queue[to], _queue[from]);
        DrawQueue();
    }

    /// <summary>Deleted items leave the queue too.</summary>
    public void Dequeue(IEnumerable<ClipItem> items)
    {
        if (_queue.RemoveAll(items.Contains) == 0) return;
        PasteQueue.Load(Array.Empty<ClipItem>());
        DrawQueue();
    }
}
