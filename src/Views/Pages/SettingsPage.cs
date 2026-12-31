using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClipFlow.Core;
using ClipFlow.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using WinForms = System.Windows.Forms;

namespace ClipFlow.Views.Pages;

/// <summary>Every setting on one searchable page. Changes take effect at once.</summary>
internal sealed partial class SettingsPage : Page
{
    private readonly DockPanel _root = new() { Margin = new Thickness(20, 12, 8, 8) };
    private readonly StackPanel _sections = new() { MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 12, 0) };
    private readonly List<(FrameworkElement Card, List<(FrameworkElement Element, string Words)> Entries)> _search = new();
    private StackPanel _section = new();
    private bool _recording;

    private static AppSettings Settings => App.Settings;

    public SettingsPage(MainWindow shell) : base(shell)
    {
        var header = _root.Docked(new DockPanel { Margin = new Thickness(0, 0, 12, 10), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left, Width = 560 }, Dock.Top);
        var find = new TextBox { Width = 240, ToolTip = "Search settings" };
        System.Windows.Automation.AutomationProperties.SetName(find, "Search settings");
        header.Docked(find, Dock.Right);
        header.Children.Add(Ui.Title("Settings"));
        find.TextChanged += (_, _) => Filter(find.Text.Trim());

        Appearance();
        General();
        History();
        Privacy();
        Shortcuts();
        Data();
        _root.Children.Add(Ui.Scroll(_sections));
    }

    public override FrameworkElement View => _root;

    public override void Closed()
    {
        Settings.Save();
        if (_recording) Register();
    }

    // Layout and search

    private void Section(string title)
    {
        _section = new StackPanel();
        var heading = Ui.Title(title, 15);
        heading.Margin = new Thickness(0, 0, 0, 8);
        _section.Children.Add(heading);
        var card = Ui.Card(_section);
        _sections.Children.Add(card);
        _search.Add((card, new()));
    }

    private T Add<T>(T element, string words) where T : FrameworkElement
    {
        _section.Children.Add(element);
        _search[^1].Entries.Add((element, words));
        return element;
    }

    private void Filter(string query)
    {
        foreach (var (card, entries) in _search)
        {
            var heading = ((TextBlock)((StackPanel)((Border)card).Child).Children[0]).Text;
            var whole = query.Length == 0 || heading.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            var any = whole;
            foreach (var (element, words) in entries)
            {
                var match = whole || words.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                element.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                any |= match;
            }
            card.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void Switch(string label, bool value, Action<bool> change, string advice = "")
    {
        var panel = new StackPanel();
        var box = new CheckBox { Content = label, IsChecked = value };
        box.Click += (_, _) =>
        {
            change(box.IsChecked == true);
            Settings.Save();
        };
        panel.Children.Add(box);
        if (advice.Length > 0) panel.Children.Add(Advice(advice));
        Add(panel, label + " " + advice);
    }

    private static TextBlock Advice(string text)
    {
        var block = Ui.Text(text, 12, "Muted");
        block.Margin = new Thickness(3, 0, 0, 6);
        return block;
    }

    // Appearance

    private void Appearance()
    {
        Section("Appearance");
        var themes = new WrapPanel();
        var cards = new List<(Button Button, string Id)>();
        void Mark()
        {
            foreach (var (button, id) in cards) button.SetResourceReference(Control.BorderBrushProperty, id == Settings.Theme ? "Primary" : "Line");
        }
        foreach (var theme in new Theme?[] { null }.Concat(ThemeService.Themes))
        {
            var id = theme?.Id ?? "system";
            var content = new StackPanel { Width = 104 };
            var sample = new Grid { Height = 54 };
            sample.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            sample.ColumnDefinitions.Add(new ColumnDefinition());
            // "Follow system" shows one light and one dark half.
            var side = Solid(theme?.Surface ?? "#FFFFFF");
            var back = Solid(theme?.Bg ?? "#1B1F27");
            sample.Children.Add(new Border { Background = side, CornerRadius = new CornerRadius(5, 0, 0, 5) });
            var page = new Border { Background = back, CornerRadius = new CornerRadius(0, 5, 5, 0), Padding = new Thickness(8) };
            Grid.SetColumn(page, 1);
            var lines = new StackPanel();
            foreach (var (color, width) in new[] { (theme?.Accent ?? "#7AA2FF", 44.0), (theme?.Fg ?? "#EDF0F5", 56.0), (theme?.Muted ?? "#A3ACBD", 34.0) })
                lines.Children.Add(new Border { Height = 5, Width = width, Margin = new Thickness(0, 2, 0, 4), CornerRadius = new CornerRadius(2), Background = Solid(color), HorizontalAlignment = HorizontalAlignment.Left });
            page.Child = lines;
            sample.Children.Add(page);
            content.Children.Add(sample);
            var name = theme?.Name ?? "Follow system";
            content.Children.Add(new TextBlock { Text = name, FontSize = 12, Margin = new Thickness(2, 6, 0, 0) });
            var button = new Button { Content = content, Padding = new Thickness(5) };
            System.Windows.Automation.AutomationProperties.SetName(button, name + " theme");
            button.Click += (_, _) =>
            {
                Settings.Theme = id;
                Settings.Save();
                ThemeService.Apply();
                Mark();
            };
            cards.Add((button, id));
            themes.Children.Add(button);
        }
        Mark();
        Add(themes, "theme dark light color " + string.Join(" ", ThemeService.Themes.Select(t => t.Name)));

        var accent = new StackPanel();
        accent.Children.Add(Ui.Text("Accent color", 13));
        var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        var hex = new TextBox { Text = Settings.Accent, Width = 96, Margin = new Thickness(8, 0, 4, 0), ToolTip = "Custom color as #RRGGBB" };
        System.Windows.Automation.AutomationProperties.SetName(hex, "Custom accent color");
        var dots = new List<(Button Button, string Color)>();
        void Choose(string color)
        {
            Settings.Accent = color;
            Settings.Save();
            ThemeService.Apply();
            hex.Text = color;
            foreach (var (button, c) in dots) button.SetResourceReference(Control.BorderBrushProperty, string.Equals(c, color, StringComparison.OrdinalIgnoreCase) ? "Fg" : "Line");
            Mark();
        }
        foreach (var color in ThemeService.Accents)
        {
            var dot = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18 };
            var button = new Button { Padding = new Thickness(5), MinWidth = 32, Margin = new Thickness(2), ToolTip = color.Length == 0 ? "Theme's own color" : color };
            if (color.Length == 0) button.Content = Ui.Icon("\uE790", 15);
            else
            {
                dot.Fill = Solid(color);
                button.Content = dot;
            }
            System.Windows.Automation.AutomationProperties.SetName(button, "Accent " + button.ToolTip);
            button.SetResourceReference(Control.BorderBrushProperty, string.Equals(color, Settings.Accent, StringComparison.OrdinalIgnoreCase) ? "Fg" : "Line");
            button.Click += (_, _) => Choose(color);
            dots.Add((button, color));
            row.Children.Add(button);
        }
        void Custom()
        {
            var text = hex.Text.Trim();
            if (text.Length > 0 && !text.StartsWith("#")) text = "#" + text;
            if (text.Length == 0 || ThemeService.TryParse(text) != null) Choose(text);
            else Shell.Notify("Write the color as #RRGGBB, for example #7C3AED");
        }
        hex.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { Custom(); e.Handled = true; } };
        row.Children.Add(hex);
        row.Children.Add(Ui.Button("\uE73E", "Use", Custom, "Use this color"));
        accent.Children.Add(row);
        Add(accent, "accent custom color hex");

        Switch("Compact rows in the library", Settings.Compact, v => { Settings.Compact = v; Shell.InvalidateLibrary(); }, "Shows more items at once.");
    }

    private static Brush Solid(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    // General and history

    private void General()
    {
        Section("General");
        Switch("Open with Win+V", Settings.WinV, v => { Settings.WinV = v; App.Current.ApplyWinV(); }, "Replaces Windows clipboard history with the quick panel.");
        Switch("Start with Windows", Settings.StartWithWindows, v => { Settings.StartWithWindows = v; StartupService.Set(v); });
        Switch("Keep running in the system tray when closed", Settings.CloseToTray, v => Settings.CloseToTray = v);
        Switch("Notify when a new item is saved", Settings.ShowToast, v => Settings.ShowToast = v);
    }

    private void History()
    {
        Section("History limits");
        var apply = new List<Action>();
        void Number(string label, int value, Action<int> save)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var box = row.Docked(new TextBox { Text = value.ToString(), Width = 100 }, Dock.Right);
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            row.Children.Add(Ui.Text(label, 13));
            Add(row, label);
            apply.Add(() =>
            {
                if (int.TryParse(Classifier.NormalizeDigits(box.Text), out var n) && n >= 0) save(n);
            });
        }
        Number("Maximum number of items (0 = unlimited)", Settings.HistoryLimit, v => Settings.HistoryLimit = v);
        Number("Maximum history size in MB (0 = unlimited)", Settings.MaxHistoryMb, v => Settings.MaxHistoryMb = v);
        Number("Maximum size of one item in MB", Settings.MaxItemMb, v => Settings.MaxItemMb = v);
        Number("Delete items older than this many days (0 = never)", Settings.RetentionDays, v => Settings.RetentionDays = v);
        // Lowering a limit deletes items, so it needs a deliberate click.
        var button = Ui.Button("\uE73E", "Apply limits", () =>
        {
            apply.ForEach(a => a());
            Settings.Save();
            Shell.Forget();
            App.Db.Trim();
            Shell.Notify("Limits applied");
        }, accent: true);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        Add(button, "apply limits history");
        Add(Advice("Pinned, favorite and collected items are never removed."), "pinned favorite removed");

        var folder = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        folder.Children.Add(Ui.Text("Data folder", 13));
        var path = new TextBox { Text = Settings.DataDirectory, IsReadOnly = true, Margin = new Thickness(0, 4, 0, 4) };
        System.Windows.Automation.AutomationProperties.SetName(path, "Data folder");
        folder.Children.Add(path);
        var choose = Ui.Button("\uE8B7", "Move to another folder", MoveData);
        choose.HorizontalAlignment = HorizontalAlignment.Left;
        folder.Children.Add(choose);
        Add(folder, "data folder location move");
    }

    private void MoveData()
    {
        using var dialog = new WinForms.FolderBrowserDialog { SelectedPath = Settings.DataDirectory };
        if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
        var folder = dialog.SelectedPath;
        if (string.Equals(Path.GetFullPath(folder), Path.GetFullPath(Settings.DataDirectory), StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            Shell.Forget();
            if (File.Exists(Path.Combine(folder, "clipflow.db")))
            {
                if (!Dialogs.Confirm("This folder already has a history. Use it? ClipFlow will restart.", Shell)) return;
            }
            else
            {
                if (!Dialogs.Confirm($"Move your history to {folder}? ClipFlow will restart.", Shell)) return;
                Ui.Busy(() => App.Db.CopyTo(folder));
            }
            Settings.DataDirectory = folder;
            Settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            App.Log(ex);
            Dialogs.Info("Could not move to the new folder. The old location is still in use.", Shell);
            return;
        }
        App.Current.Restart();
    }

    // Privacy

    private void Privacy()
    {
        Section("Privacy");
        Switch("Private mode (pause capture)", Settings.Paused, v =>
        {
            if (v != Settings.Paused) App.Current.TogglePause();
            Shell.RefreshPause();
        });
        Switch("Never save passwords, tokens, one-time codes or card numbers", Settings.SkipSensitive, v => Settings.SkipSensitive = v);

        var excluded = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
        excluded.Children.Add(Ui.Text("Excluded apps (executable name, one per line)", 13));
        var box = new TextBox { Text = string.Join(Environment.NewLine, Settings.ExcludedApps), AcceptsReturn = true, Height = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(box, "Excluded apps");
        box.TextChanged += (_, _) => Settings.ExcludedApps = box.Text.Split('\n').Select(a => a.Trim()).Where(a => a.Length > 0).ToList();
        box.LostKeyboardFocus += (_, _) => Settings.Save();
        excluded.Children.Add(box);
        Add(excluded, "excluded apps ignore password manager");

        var panel = new StackPanel();
        var encrypt = new CheckBox { Content = "Encrypt saved data", IsChecked = Settings.Encrypt };
        encrypt.Click += (_, _) =>
        {
            try
            {
                Shell.Forget();
                Ui.Busy(() => App.Db.SetEncryption(encrypt.IsChecked == true));
                Settings.Save();
            }
            catch (Exception ex)
            {
                App.Log(ex);
                encrypt.IsChecked = Settings.Encrypt;
                Dialogs.Info("Changing encryption failed. Your data is unchanged.", Shell);
            }
        };
        panel.Children.Add(encrypt);
        panel.Children.Add(Advice("AES-256, tied to your Windows account. If the account is deleted, the data cannot be recovered."));
        Add(panel, "encrypt encryption security AES");
    }

    // Shortcuts

    private void Shortcuts()
    {
        Section("Shortcuts");
        Add(Advice("Click a box and press the key combination. Backspace turns the shortcut off."), "shortcut keyboard hotkey");
        var boxes = new List<TextBox>();
        foreach (var definition in HotkeyService.Definitions)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var box = row.Docked(new TextBox { Text = HotkeyService.Gesture(definition.Id), IsReadOnly = true, Width = 190 }, Dock.Right);
            System.Windows.Automation.AutomationProperties.SetName(box, definition.Title);
            row.Children.Add(Ui.Text(definition.Title, 13));
            boxes.Add(box);
            // Global shortcuts are released while recording, so they can be typed into the box.
            box.GotKeyboardFocus += (_, _) => { _recording = true; App.Current.Hotkeys?.Unregister(); };
            box.LostKeyboardFocus += (_, _) => Register();
            box.PreviewKeyDown += (_, e) =>
            {
                var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
                if (key == System.Windows.Input.Key.Tab || (key == System.Windows.Input.Key.Escape && Keyboard.Modifiers == ModifierKeys.None)) return;
                e.Handled = true;
                if (key == System.Windows.Input.Key.Back) box.Text = "";
                else if (key is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
                         or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin) return;
                else if (Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift) return;
                else
                {
                    var gesture = HotkeyService.Format(Keyboard.Modifiers, key);
                    if (boxes.Any(other => other != box && other.Text == gesture)) { Shell.Notify(gesture + " is already in use here"); return; }
                    box.Text = gesture;
                }
                Settings.Hotkeys[definition.Id] = box.Text;
                Settings.Save();
            };
            Add(row, "shortcut keyboard hotkey " + definition.Title);
        }
    }

    private void Register()
    {
        _recording = false;
        var failed = App.Current.Hotkeys?.Register();
        if (failed is { Count: > 0 }) Shell.Notify("Used by another program: " + string.Join(", ", failed), seconds: 6);
    }
}
