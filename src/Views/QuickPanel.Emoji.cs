using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views;

/// <summary>Second page of the panel: emoji and symbols, searched with the same box.</summary>
public sealed partial class QuickPanel
{
    private bool EmojiOpen => _emoji.Visibility == Visibility.Visible;

    private void InitEmoji()
    {
        _emoji.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
        _emoji.SetResourceReference(ForegroundProperty, "Fg");
        ScrollViewer.SetHorizontalScrollBarVisibility(_emoji, ScrollBarVisibility.Disabled);
        _emoji.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_emoji, source) is ListBoxItem { Tag: string symbol }) Insert(symbol);
        };
    }

    private void ToggleEmoji()
    {
        var open = !EmojiOpen;
        _emoji.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _list.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        ((TextBlock)((StackPanel)_tab.Content).Children[1]).Text = open ? "History" : "Emoji";
        _search.Text = "";
        if (open) { FillEmoji(); Motion.Enter(_emoji); }
        else { _emoji.Items.Clear(); Fill(); Motion.Enter(_list); }
    }

    private void FillEmoji()
    {
        _emoji.Items.Clear();
        foreach (var entry in Emoji.Search(_search.Text))
        {
            var cell = new ListBoxItem
            {
                Tag = entry.Symbol, ToolTip = entry.Name, Width = 46, Height = 46,
                Content = new TextBlock { Text = entry.Symbol, FontSize = 22, FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI Symbol"), TextAlignment = TextAlignment.Center }
            };
            cell.SetResourceReference(StyleProperty, "PanelCard");
            cell.Padding = new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetName(cell, entry.Name);
            _emoji.Items.Add(cell);
        }
        if (_emoji.Items.Count > 0) _emoji.SelectedIndex = 0;
    }

    private bool EmojiKey(Key key)
    {
        var step = key switch { Key.Left => -1, Key.Right => 1, Key.Up => -8, Key.Down => 8, _ => 0 };
        if (step != 0 && _emoji.Items.Count > 0)
        {
            _emoji.SelectedIndex = Math.Max(0, Math.Min(_emoji.SelectedIndex + step, _emoji.Items.Count - 1));
            _emoji.ScrollIntoView(_emoji.SelectedItem);
            return true;
        }
        if (key != Key.Enter || _emoji.SelectedItem is not ListBoxItem { Tag: string symbol }) return false;
        Insert(symbol);
        return true;
    }

    private async void Insert(string symbol)
    {
        Hide();
        await PasteService.PasteTextAsync(symbol, _target);
    }
}
