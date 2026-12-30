using Microsoft.Win32;

namespace ClipFlow.Services;

public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue("ClipFlow", $"\"{Environment.ProcessPath}\" --minimized");
        else key.DeleteValue("ClipFlow", false);
    }
}
