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
        Title = "تنظیمات";
        Width = 620;
        Height = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _tabs.Background = System.Windows.Media.Brushes.Transparent;

        var general = Tab("\uE713", "عمومی");
        var theme = Choice(general, "تم", new[] { "هماهنگ با سیستم", "روشن", "تاریک" }, Array.IndexOf(new[] { "system", "light", "dark" }, _settings.Theme));
        var palette = Choice(general, "رنگ برنامه", ThemeService.Palettes.Select(p => p.Name).ToArray(), Array.FindIndex(ThemeService.Palettes, p => p.Id == _settings.Palette));
        _apply.Add(() => _settings.Palette = ThemeService.Palettes[palette.SelectedIndex].Id);
        _apply.Add(() => { _settings.Theme = new[] { "system", "light", "dark" }[theme.SelectedIndex]; ThemeService.Apply(_settings.Theme); });
        Check(general, "اجرای خودکار همراه ویندوز", _settings.StartWithWindows, v => { _settings.StartWithWindows = v; StartupService.Set(v); });
        Check(general, "با بستن پنجره در System Tray بماند", _settings.CloseToTray, v => _settings.CloseToTray = v);
        Check(general, "اعلان هنگام ثبت مورد جدید", _settings.ShowToast, v => _settings.ShowToast = v);

        var history = Tab("\uE81C", "تاریخچه");
        Number(history, "حداکثر تعداد موارد (۰ = نامحدود)", _settings.HistoryLimit, v => _settings.HistoryLimit = v);
        Number(history, "حداکثر حجم تاریخچه، مگابایت (۰ = نامحدود)", _settings.MaxHistoryMb, v => _settings.MaxHistoryMb = v);
        Number(history, "حداکثر حجم هر مورد، مگابایت", _settings.MaxItemMb, v => _settings.MaxItemMb = v);
        Number(history, "پاک‌سازی خودکار موارد قدیمی‌تر از چند روز (۰ = هرگز)", _settings.RetentionDays, v => _settings.RetentionDays = v);
        history.Children.Add(Ui.Text("موارد سنجاق‌شده، علاقه‌مندی‌ها و مجموعه‌ها پاک نمی‌شوند.", 12, "Muted"));
        history.Children.Add(Ui.Text("محل ذخیره‌ی اطلاعات", bold: true));
        var folder = new TextBox { Text = _settings.DataDirectory, IsReadOnly = true, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        history.Children.Add(folder);
        history.Children.Add(Ui.Button("\uE8B7", "انتخاب پوشه", () =>
        {
            using var dialog = new WinForms.FolderBrowserDialog { SelectedPath = folder.Text };
            if (dialog.ShowDialog() == WinForms.DialogResult.OK) folder.Text = dialog.SelectedPath;
        }));

        var privacy = Tab("\uEA18", "حریم خصوصی");
        Check(privacy, "حالت خصوصی (توقف ثبت)", _settings.Paused, v => { if (v != _settings.Paused) App.Current.TogglePause(); });
        Check(privacy, "رمزها، توکن‌ها، کدهای یک‌بارمصرف و شماره کارت ذخیره نشوند", _settings.SkipSensitive, v => _settings.SkipSensitive = v);
        privacy.Children.Add(Ui.Text("برنامه‌های مستثنا (نام فایل اجرایی، هر خط یکی)", bold: true));
        var excluded = new TextBox { Text = string.Join(Environment.NewLine, _settings.ExcludedApps), AcceptsReturn = true, Height = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FlowDirection = System.Windows.FlowDirection.LeftToRight };
        privacy.Children.Add(excluded);
        _apply.Add(() => _settings.ExcludedApps = excluded.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList());

        Check(privacy, "رمزگذاری اطلاعات ذخیره‌شده (AES-256، وابسته به حساب ویندوز شما)", _settings.Encrypt, v =>
        {
            try { App.Db.SetEncryption(v); }
            catch (Exception ex)
            {
                App.Log(ex);
                Dialogs.Info("تغییر رمزگذاری ناموفق بود؛ داده‌ها دست‌نخورده ماندند.", this);
            }
        });
        privacy.Children.Add(Ui.Text("اگر حساب ویندوز حذف شود، داده‌های رمزشده قابل بازیابی نیستند.", 12, "Muted"));

        var keys = Tab("\uE765", "میانبرها");
        keys.Children.Add(Ui.Text("روی کادر کلیک کنید و ترکیب کلید را فشار دهید. Backspace میانبر را خاموش می‌کند.", 12, "Muted"));
        foreach (var definition in HotkeyService.Definitions) Hotkey(keys, definition);

        DataTab(Tab("\uEDA2", "داده‌ها"));
        // [settings-extra]

        var buttons = new WrapPanel { Margin = new Thickness(10) };
        buttons.Children.Add(Ui.Button("\uE73E", "ذخیره", () => Save(folder.Text), accent: true));
        buttons.Children.Add(Ui.Button("\uE711", "انصراف", Close));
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
            if (failed is { Count: > 0 }) Dialogs.Info("این میانبرها توسط برنامه‌ی دیگری استفاده می‌شوند:\n" + string.Join("\n", failed));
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
                    moved = Dialogs.Confirm("در این پوشه تاریخچه‌ای هست. همان استفاده شود؟", this);
                else App.Db.CopyTo(folder);
                if (moved) _settings.DataDirectory = folder;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
            {
                App.Log(ex);
                Dialogs.Info("انتقال به پوشه‌ی جدید ممکن نشد؛ محل قبلی حفظ شد.", this);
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
