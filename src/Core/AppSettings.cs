using System.Text.Json;

namespace ClipFlow.Core;

public sealed class AppSettings
{
    public string DataDirectory { get; set; } = DefaultDirectory;
    public string Theme { get; set; } = "ink";
    /// <summary>"#RRGGBB", or empty for the theme's own accent.</summary>
    public string Accent { get; set; } = "";
    public bool Compact { get; set; }
    public bool SidebarCollapsed { get; set; }
    public double InspectorWidth { get; set; } = 340;
    public double SidebarWidth { get; set; } = 210;
    public bool Onboarded { get; set; }
    public double WindowWidth { get; set; } = 1040;
    public double WindowHeight { get; set; } = 680;
    public bool WindowMaximized { get; set; }
    public bool WinV { get; set; } = true;
    public int Look { get; set; }
    public int HistoryLimit { get; set; } = 1000;
    public int MaxHistoryMb { get; set; } = 500;
    public int MaxItemMb { get; set; } = 20;
    public int RetentionDays { get; set; }
    public bool Paused { get; set; }
    public bool SkipSensitive { get; set; } = true;
    public bool Encrypt { get; set; }
    public bool ShowToast { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public List<string> ExcludedApps { get; set; } = new() { "keepass", "keepassxc", "1password", "bitwarden", "lastpass", "dashlane", "enpass" };
    public List<string> Categories { get; set; } = new();
    public Dictionary<string, string> Hotkeys { get; set; } = new();

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipFlow");

    private static string FilePath => Path.Combine(DefaultDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException) { App.Log(ex); }
        return new();
    }

    /// <summary>Writes through a temp file so a crash never leaves half a settings file.</summary>
    public void Save()
    {
        Directory.CreateDirectory(DefaultDirectory);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        Compat.Replace(temp, FilePath);
    }
}
