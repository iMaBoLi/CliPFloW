using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClipFlow.Core;
using ClipFlow.Services;
using WinForms = System.Windows.Forms;

namespace ClipFlow.Views;

public sealed partial class SettingsWindow : ThemedWindow
{
    private static SettingsWindow? _open;
    private readonly List<Action> _apply = new();
    private readonly AppSettings _settings = App.Settings;
    private readonly TabControl _tabs = new();

    public static void Open()
    {
        _open ??= new SettingsWindow();
        _open.Show();
        _open.Activate();
    }

    private SettingsWindow()
    {
        Title = "Settings";
        Width = 620;
        Height = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _tabs.Background = System.Windows.Media.Brushes.Transparent;

        var general = Tab("\uE713", "General");
        var theme = Choice(general, "Theme", new[] { "Follow system", "Light", "Dark" }, Array.IndexOf(new[] { "system", "light", "dark" }, _settings.Theme));
        var palette = Choice(general, "Accent color", ThemeService.Palettes.Select(p => p.Name).ToArray(), Array.FindIndex(ThemeService.Palettes, p => p.Id == _settings.Palette));
        _apply.Add(() => _settings.Palette = ThemeService.Palettes[palette.SelectedIndex].Id);
        _apply.Add(() => { _settings.Theme = new[] { "system", "light", "dark" }[theme.SelectedIndex]; ThemeService.Apply(_settings.Theme); });
        Check(general, "Open with Win+V instead of the Windows clipboard", _settings.ReplaceWinV, v => { _settings.ReplaceWinV = v; App.Current.ApplyWinV(); });
        Check(general, "Start with Windows", _settings.StartWithWindows, v => { _settings.StartWithWindows = v; StartupService.Set(v); });
        Check(general, "Keep running in the system tray when closed", _settings.CloseToTray, v => _settings.CloseToTray = v);
        Check(general, "Notify when a new item is saved", _settings.ShowToast, v => _settings.ShowToast = v);

        var history = Tab("\uE81C", "History");
        Number(history, "Maximum number of items (0 = unlimited)", _settings.HistoryLimit, v => _settings.HistoryLimit = v);
        Number(history, "Maximum history size in MB (0 = unlimited)", _settings.MaxHistoryMb, v => _settings.MaxHistoryMb = v);
        Number(history, "Maximum size of one item in MB", _settings.MaxItemMb, v => _settings.MaxItemMb = v);
        Number(history, "Delete items older than this many days (0 = never)", _settings.RetentionDays, v => _settings.RetentionDays = v);
        history.Children.Add(Ui.Text("Pinned, favorite and collected items are never removed.", 12, "Muted"));
        history.Children.Add(Ui.Text("Data folder", bold: true));
        var folder = new TextBox { Text = _settings.DataDirectory, IsReadOnly = true, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        history.Children.Add(folder);
        history.Children.Add(Ui.Button("\uE8B7", "Choose folder", () =>
        {
            using var dialog = new WinForms.FolderBrowserDialog { SelectedPath = folder.Text };
            if (dialog.ShowDialog() == WinForms.DialogResult.OK) folder.Text = dialog.SelectedPath;
        }));

        var privacy = Tab("\uEA18", "Privacy");
        Check(privacy, "Private mode (pause capture)", _settings.Paused, v => { if (v != _settings.Paused) App.Current.TogglePause(); });
        Check(privacy, "Never save passwords, tokens, one-time codes or card numbers", _settings.SkipSensitive, v => _settings.SkipSensitive = v);
        privacy.Children.Add(Ui.Text("Excluded apps (executable name, one per line)", bold: true));
        var excluded = new TextBox { Text = string.Join(Environment.NewLine, _settings.ExcludedApps), AcceptsReturn = true, Height = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        privacy.Children.Add(excluded);
        _apply.Add(() => _settings.ExcludedApps = excluded.Text.Split('\n').Select(a => a.Trim()).Where(a => a.Length > 0).ToList());

        Check(privacy, "Encrypt saved data (AES-256, tied to your Windows account)", _settings.Encrypt, v =>
        {
            try { App.Db.SetEncryption(v); }
            catch (Exception ex)
            {
                App.Log(ex);
                Dialogs.Info("Changing encryption failed. Your data is unchanged.", this);
            }
        });
        privacy.Children.Add(Ui.Text("If the Windows account is deleted, encrypted data cannot be recovered.", 12, "Muted"));

        var keys = Tab("\uE765", "Shortcuts");
        keys.Children.Add(Ui.Text("Click a box and press the key combination. Backspace turns the shortcut off.", 12, "Muted"));
        foreach (var definition in HotkeyService.Definitions) Hotkey(keys, definition);

        DataTab(Tab("\uEDA2", "Data"));
        // [settings-extra]

        var buttons = new WrapPanel { Margin = new Thickness(10) };
        buttons.Children.Add(Ui.Button("\uE73E", "Save", () => Save(folder.Text), accent: true));
        buttons.Children.Add(Ui.Button("\uE711", "Cancel", Close));
        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(_tabs);
        Content = root;

        App.Current.Hotkeys?.Unregister(); // so the shortcuts can be typed into the boxes
        Closed += (_, _) =>
        {
            _open = null;
            var failed = App.Current.Hotkeys?.Register();
            if (failed is { Count: > 0 }) Dialogs.Info("These shortcuts are used by another program:\n" + string.Join("\n", failed));
        };
    }

    private void Save(string folder)
    {
        _apply.ForEach(a => a());
        var moved = !string.Equals(Path.GetFullPath(folder), Path.GetFullPath(_settings.DataDirectory), StringComparison.OrdinalIgnoreCase);
        if (moved)
        {
            try
            {
                if (File.Exists(Path.Combine(folder, "clipflow.db")))
                    moved = Dialogs.Confirm("This folder already has a history. Use it?", this);
                else App.Db.CopyTo(folder);
                if (moved) _settings.DataDirectory = folder;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
            {
                App.Log(ex);
                Dialogs.Info("Could not move to the new folder. The old location is still in use.", this);
                moved = false;
            }
        }
        _settings.Save();
        App.Db.Trim();
        Close();
        if (moved) App.Current.Restart();
    }

    private StackPanel Tab(string glyph, string title)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(Ui.Icon(glyph, 14));
        header.Children.Add(new TextBlock { Text = title, Margin = new Thickness(6, 0, 0, 0), Foreground = System.Windows.Media.Brushes.Black });
        var panel = new StackPanel { Margin = new Thickness(14) };
        var page = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        page.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "Bg");
        page.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Fg");
        _tabs.Items.Add(new TabItem { Header = header, Content = page });
        return panel;
    }

    private void Check(Panel panel, string label, bool value, Action<bool> save)
    {
        var box = new CheckBox { Content = label, IsChecked = value };
        panel.Children.Add(box);
        _apply.Add(() => save(box.IsChecked == true));
    }

    private void Number(Panel panel, string label, int value, Action<int> save)
    {
        panel.Children.Add(Ui.Text(label));
        var box = new TextBox { Text = value.ToString(), Width = 140, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 10) };
        panel.Children.Add(box);
        _apply.Add(() => { if (int.TryParse(Classifier.NormalizeDigits(box.Text), out var n) && n >= 0) save(n); });
    }

    private static ComboBox Choice(Panel panel, string label, string[] options, int selected)
    {
        panel.Children.Add(Ui.Text(label));
        var box = new ComboBox { ItemsSource = options, SelectedIndex = Math.Max(0, selected), Width = 200, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        panel.Children.Add(box);
        return box;
    }

    private void Hotkey(Panel panel, HotkeyService.Definition definition)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        var box = new TextBox { Text = HotkeyService.Gesture(definition.Id), IsReadOnly = true, Width = 200, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        System.Windows.Automation.AutomationProperties.SetName(box, definition.Title);
        DockPanel.SetDock(box, Dock.Left);
        row.Children.Add(box);
        row.Children.Add(Ui.Text("  " + definition.Title));
        box.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Tab) return;
            e.Handled = true;
            if (key == Key.Back) box.Text = "";
            else if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            else if (Keyboard.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift))
            {
                var gesture = HotkeyService.Format(Keyboard.Modifiers, key);
                var clash = panel.Children.OfType<DockPanel>().SelectMany(d => d.Children.OfType<TextBox>()).Any(other => other != box && other.Text == gesture);
                box.Text = clash ? box.Text : gesture;
            }
        };
        panel.Children.Add(row);
        _apply.Add(() => _settings.Hotkeys[definition.Id] = box.Text);
    }
}
