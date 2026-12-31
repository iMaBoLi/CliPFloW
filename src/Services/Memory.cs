using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ClipFlow.Services;

/// <summary>Gives memory back to Windows once a window is out of sight.</summary>
internal static class Memory
{
    private static DispatcherTimer? _timer;

    /// <summary>Waits a few seconds, so reopening a window right away costs nothing. UI thread only.</summary>
    public static void TrimSoon()
    {
        if (_timer == null)
        {
            _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(3) };
            _timer.Tick += (_, _) => { _timer.Stop(); Trim(); };
        }
        _timer.Stop();
        _timer.Start();
    }

    private static void Trim()
    {
        // Paging out a window the user is looking at would only make it stutter.
        if (System.Windows.Application.Current.Windows.Cast<System.Windows.Window>().Any(w => w.IsVisible)) return;
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr minimum, IntPtr maximum);
}
