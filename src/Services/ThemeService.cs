using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ClipFlow.Services;

public sealed record Theme(string Id, string Name, bool Dark, string Bg, string Surface, string Raised, string Fg, string Muted,
    string Line, string Accent, string Selected);

/// <summary>
/// Every color in the app comes from here. Views refer to brushes by resource key only,
/// so switching theme or accent repaints every open window.
/// </summary>
public static class ThemeService
{
    public static readonly Theme[] Themes =
    {
        new("ink", "Ink", true, "#1B1F27", "#232833", "#2C3240", "#EDF0F5", "#A3ACBD", "#353C4C", "#7AA2FF", "#2F3B5C"),
        new("paper", "Paper", false, "#F3F5F8", "#FFFFFF", "#E8ECF2", "#1A2030", "#535D70", "#D8DEE8", "#2456D6", "#DCE6FC"),
        new("midnight", "Midnight", true, "#10182B", "#172238", "#1F2D49", "#E6EEFC", "#97A8C8", "#2A3A5C", "#4CC9F0", "#1D3A5C"),
        new("moss", "Moss", true, "#17211D", "#1E2B25", "#283830", "#E8F1EC", "#9DB3A8", "#31443A", "#5FD0A0", "#254A3A"),
        new("plum", "Plum", true, "#221B2B", "#2C2338", "#382D47", "#F3ECF8", "#B6A6C4", "#453757", "#E39BFF", "#4A2F5E"),
        new("sky", "Sky", false, "#EEF6FB", "#FFFFFF", "#DFEEF7", "#0F2533", "#47606F", "#CCE0EC", "#0369A1", "#CDE7F7"),
    };

    /// <summary>Ready-made accent choices; an empty value keeps the theme's own.</summary>
    public static readonly string[] Accents = { "", "#3B82F6", "#14B8A6", "#22C55E", "#F59E0B", "#F97316", "#EF4444", "#EC4899", "#8B5CF6" };

    private static ResourceDictionary? _colors;
    private static bool _listening;

    public static bool IsDark { get; private set; }

    public static void Apply()
    {
        var id = App.Settings.Theme;
        if (id == "system") id = SystemUsesDark() ? "ink" : "paper";
        var theme = Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];
        IsDark = theme.Dark;

        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        var colors = Build(theme, App.Settings.Accent);
        if (_colors == null)
        {
            dictionaries.Clear();
            dictionaries.Add(colors);
            dictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Themes/Styles.xaml") });
        }
        else dictionaries[dictionaries.IndexOf(_colors)] = colors;
        _colors = colors;

        foreach (Window window in System.Windows.Application.Current.Windows)
        {
            ApplyTitleBar(window);
            if (window.IsVisible && window.Content is UIElement content) Views.Motion.Enter(content, 0, 260);
        }

        if (_listening) return;
        _listening = true;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            // Accessibility and Color cover high contrast being switched on or off.
            if (e.Category is UserPreferenceCategory.Accessibility or UserPreferenceCategory.Color
                || (e.Category == UserPreferenceCategory.General && App.Settings.Theme == "system"))
                System.Windows.Application.Current.Dispatcher.BeginInvoke(Apply);
        };
    }

    private static ResourceDictionary Build(Theme theme, string accentText)
    {
        var accent = TryParse(accentText) ?? Parse(theme.Accent);
        var colors = new ResourceDictionary();
        void Add(string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            colors[key] = brush;
        }
        Add("Bg", Parse(theme.Bg));
        Add("Surface", Parse(theme.Surface));
        Add("SurfaceAlt", Parse(theme.Raised));
        Add("Fg", Parse(theme.Fg));
        Add("Muted", Parse(theme.Muted));
        Add("Line", Parse(theme.Line));
        Add("Primary", accent);
        Add("Accent", accent);
        Add("OnPrimary", Luminance(accent) > 0.3 ? Color.FromRgb(0x0B, 0x10, 0x1C) : Colors.White);
        Add("Selected", string.IsNullOrEmpty(accentText) ? Parse(theme.Selected) : Mix(accent, Parse(theme.Surface), 0.24));
        Add("Highlight", Mix(accent, Parse(theme.Surface), 0.42));
        Add("Danger", Parse(theme.Dark ? "#FF8A8A" : "#C81E1E"));
        Add("Scrim", Color.FromArgb(0x99, 0, 0, 0));

        // Windows high contrast wins over every theme, so text stays readable for those who need it.
        if (SystemParameters.HighContrast)
        {
            Add("Bg", SystemColors.WindowColor);
            Add("Surface", SystemColors.WindowColor);
            Add("SurfaceAlt", SystemColors.ControlColor);
            Add("Fg", SystemColors.WindowTextColor);
            Add("Muted", SystemColors.WindowTextColor);
            Add("Line", SystemColors.WindowTextColor);
            Add("Primary", SystemColors.HighlightColor);
            Add("Accent", SystemColors.HighlightColor);
            Add("OnPrimary", SystemColors.HighlightTextColor);
            Add("Selected", SystemColors.ControlColor);
            Add("Highlight", SystemColors.ControlColor);
            Add("Danger", SystemColors.WindowTextColor);
            foreach (var kind in Enum.GetNames(typeof(Core.ClipKind))) Add("Kind" + kind, SystemColors.WindowTextColor);
            return colors;
        }

        // One color per kind of content, used on row edges and icons.
        foreach (var (kind, dark, light) in new[]
        {
            ("Text", "#8E9AAF", "#64748B"), ("Link", "#5AB8FF", "#0369A1"), ("Code", "#5EDB9B", "#047857"),
            ("Email", "#FF8CC6", "#BE185D"), ("Phone", "#FFC25C", "#A16207"), ("Image", "#C49BFF", "#7C3AED"),
            ("File", "#FF9A76", "#C2410C")
        })
            Add("Kind" + kind, Parse(theme.Dark ? dark : light));
        return colors;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>Null unless the text is a #RRGGBB color.</summary>
    public static Color? TryParse(string text) =>
        System.Text.RegularExpressions.Regex.IsMatch(text ?? "", "^#[0-9a-fA-F]{6}$") ? Parse(text!) : null;

    private static Color Mix(Color top, Color bottom, double amount)
    {
        byte Blend(byte a, byte b) => (byte)(a * amount + b * (1 - amount));
        return Color.FromRgb(Blend(top.R, bottom.R), Blend(top.G, bottom.G), Blend(top.B, bottom.B));
    }

    private static double Luminance(Color c)
    {
        static double Linear(byte v) => Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static bool SystemUsesDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }

    /// <summary>Dark title bar to match a dark theme. Windows ignores it where unsupported.</summary>
    public static void ApplyTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        var dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
