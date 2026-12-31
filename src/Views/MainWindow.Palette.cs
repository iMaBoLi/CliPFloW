using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>Ctrl+K: every page, action, view, theme and recent item from one box.</summary>
public sealed partial class MainWindow
{
    private sealed record Command(string Glyph, string Title, string Hint, Action Run);

    private readonly Grid _overlay = new() { Visibility = Visibility.Collapsed };
    private Action<KeyEventArgs>? _overlayKey;

    /// <summary>A card over a dimmed window. Clicking outside runs <paramref name="dismiss"/>.</summary>
    private void ShowOverlay(FrameworkElement card, Action<KeyEventArgs> key, Action dismiss)
    {
        _overlay.Children.Clear();
        var scrim = new Border();
        scrim.SetResourceReference(Border.BackgroundProperty, "Scrim");
        scrim.MouseLeftButtonDown += (_, _) => dismiss();
        _overlay.Children.Add(scrim);
        _overlay.Children.Add(card);
        _overlay.Visibility = Visibility.Visible;
        _overlayKey = key;
        Anim.Pop(card, 0.96, 180);
    }

    private void CloseOverlay()
    {
        _overlay.Visibility = Visibility.Collapsed;
        _overlay.Children.Clear();
        _overlayKey = null;
    }

    private static Border OverlayCard(UIElement child, double width)
    {
        var card = Ui.Card(child, 14);
        card.Width = width;
        card.BorderThickness = new Thickness(1);
        card.SetResourceReference(Border.BorderBrushProperty, "Primary");
        card.HorizontalAlignment = HorizontalAlignment.Center;
        return card;
    }

    private IEnumerable<Command> Commands()
    {
        for (var n = 0; n < PageList.Length; n++)
        {
            var (id, glyph, title) = PageList[n];
            yield return new(glyph, "Go to " + title, "Ctrl+" + (n + 1), () => Go(id));
        }

        var selected = _library.Selected;
        if (_pageId == "library" && selected.Count > 0)
            foreach (var action in _library.Actions.Where(a => a.Can(selected)))
                yield return new(action.Glyph, action.Title + (selected.Count > 1 ? $" ({selected.Count} items)" : ""), action.Keys, () => _library.Run(action));

        Command View(string view, string glyph, string title) => new(glyph, "Show " + title, "", () => { Go("library"); _library.ShowView(view); BuildSidebar(); });
        yield return View("all", "\uE81C", "all items");
        yield return View("pinned", "\uE718", "pinned items");
        yield return View("favorite", "\uE735", "favorites");
        foreach (var collection in App.Db.Collections) yield return View("col:" + collection.Id, "\uE8F1", "collection " + collection.Name);
        foreach (var category in App.Settings.Categories) yield return View("cat:" + category, "\uE8EC", "category " + category);

        yield return new("\uE710", "New collection", "", () => NewCollection());
        yield return new("\uE710", "New category", "", () => NewCategory());
        yield return new("\uE769", App.Settings.Paused ? "Resume capture" : "Pause capture", HotkeyService.Gesture("pause"), () => { App.Current.TogglePause(); RefreshPause(); _library.Refresh(); });
        yield return new("\uE700", "Toggle sidebar", "Ctrl+B", ToggleSidebar);
        yield return new("\uE8FD", "Toggle compact rows", "", () => { App.Settings.Compact = !App.Settings.Compact; App.Settings.Save(); _library.Refresh(); });
        foreach (var theme in ThemeService.Themes)
            yield return new("\uE790", "Theme: " + theme.Name, "", () => { App.Settings.Theme = theme.Id; App.Settings.Save(); ThemeService.Apply(); });
        yield return new("\uE897", "Show the introduction", "", ShowWelcome);
    }

    private void ShowPalette()
    {
        var commands = Commands().ToList();
        var box = new TextBox { FontSize = 16 };
        System.Windows.Automation.AutomationProperties.SetName(box, "Command");
        var list = new ListBox { MaxHeight = 380, BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent, Margin = new Thickness(0, 8, 0, 0), Focusable = false };
        list.SetResourceReference(ForegroundProperty, "Fg");
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "NavItem");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);

        void Run(Command command)
        {
            CloseOverlay();
            command.Run();
        }

        void Fill()
        {
            var query = box.Text.Trim();
            var words = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var found = commands.Where(c => words.All(w => c.Title.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0));
            if (query.Length >= 2)
                found = found.Concat(PanelLogic.Search(App.Db.Items, query).Take(8).Select(item => new Command(
                    ItemView.GlyphFor(item.Kind), item.Preview.ReplaceLineEndings(" "), "Copy", () => { PasteService.Copy(item); Notify("Copied"); })));
            list.Items.Clear();
            foreach (var command in found)
            {
                var row = new DockPanel();
                var icon = row.Docked(Ui.Icon(command.Glyph, 15, "Muted"), Dock.Left);
                icon.Width = 28;
                row.Docked(Ui.Text(command.Hint, 11.5, "Muted"), Dock.Right);
                row.Children.Add(new TextBlock { Text = command.Title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                var entry = new ListBoxItem { Content = row, Tag = command };
                entry.PreviewMouseLeftButtonUp += (_, _) => Run(command);
                list.Items.Add(entry);
            }
            list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
        }

        box.TextChanged += (_, _) => Fill();
        Fill();
        var panel = new StackPanel();
        panel.Children.Add(box);
        panel.Children.Add(list);
        panel.Children.Add(Ui.Text("↑ ↓ choose    Enter run    Esc close", 11, "Muted"));
        var card = OverlayCard(panel, 560);
        card.VerticalAlignment = VerticalAlignment.Top;
        card.Margin = new Thickness(0, 60, 0, 0);
        ShowOverlay(card, e =>
        {
            if (e.Key == Key.Escape) CloseOverlay();
            else if (e.Key == Key.Enter)
            {
                if ((list.SelectedItem as ListBoxItem)?.Tag is Command command) Run(command);
            }
            else if (e.Key is Key.Down or Key.Up)
            {
                if (list.Items.Count > 0)
                {
                    list.SelectedIndex = (list.SelectedIndex + (e.Key == Key.Down ? 1 : list.Items.Count - 1)) % list.Items.Count;
                    list.ScrollIntoView(list.SelectedItem);
                }
            }
            else if (e.Key != Key.Tab) return;
            e.Handled = true;
        }, CloseOverlay);
        Dispatcher.BeginInvoke(() => box.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }
}
