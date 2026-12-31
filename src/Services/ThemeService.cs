using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace ClipFlow.Services;

/// <summary>Light, dark and system themes.</summary>
public static partial class ThemeService
{
    private static string _mode = "system";
    private static bool _listening;

    public static bool IsDark { get; private set; }

    public static void Apply(string mode)
    {
        _mode = mode;
        IsDark = mode == "dark" || (mode == "system" && SystemUsesDark());
        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        dictionaries.Clear();
        dictionaries.Add(Load(IsDark ? "Dark" : "Light"));
        if (PaletteFor(App.Settings.Palette, IsDark) is { } palette) dictionaries.Add(palette);
        dictionaries.Add(Load("Styles"));
        foreach (Window window in System.Windows.Application.Current.Windows) ApplyTitleBar(window);

        if (_listening) return;
        _listening = true;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _mode == "system")
                System.Windows.Application.Current.Dispatcher.BeginInvoke(() => Apply(_mode));
        };
    }

    private static ResourceDictionary Load(string name) =>
        new() { Source = new Uri($"pack://application:,,,/Themes/{name}.xaml") };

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
