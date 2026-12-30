using System.Runtime.InteropServices;

namespace ClipFlow.Services;

/// <summary>Remembers the last window of another program, which is where pasting should go.</summary>
public static class ForegroundTracker
{
    private delegate void WinEventProc(IntPtr hook, uint type, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);

    private static WinEventProc? _callback; // kept alive for the native hook

    public static IntPtr LastExternal { get; private set; }

    public static void Start()
    {
        _callback = (_, _, hwnd, _, _, _, _) => Remember(hwnd);
        // EVENT_SYSTEM_FOREGROUND, out of context, skipping our own process.
        SetWinEventHook(3, 3, IntPtr.Zero, _callback, 0, 0, 2);
        Remember(Native.GetForegroundWindow());
    }

    private static void Remember(IntPtr hwnd)
    {
        var name = Native.ProcessName(hwnd);
        if (name.Length == 0 || name == System.Diagnostics.Process.GetCurrentProcess().ProcessName) return;
        // The taskbar and tray are not paste targets.
        var shell = name is "explorer" && IsShell(hwnd);
        if (!shell) LastExternal = hwnd;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int max);

    private static bool IsShell(IntPtr hwnd)
    {
        var text = new System.Text.StringBuilder(128);
        GetClassName(hwnd, text, text.Capacity);
        return text.ToString() is "Shell_TrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland";
    }
}
