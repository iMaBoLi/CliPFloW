using System.Runtime.InteropServices;

namespace ClipFlow.Services;

/// <summary>Where the text cursor of another window is, in screen pixels.</summary>
internal static class Caret
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ThreadInfo { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public Rect Box; }

    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);

    public static System.Drawing.Point Locate(IntPtr target)
    {
        var info = new ThreadInfo { Size = Marshal.SizeOf<ThreadInfo>() };
        if (target != IntPtr.Zero && GetGUIThreadInfo(Native.GetWindowThreadProcessId(target, out _), ref info) && info.Caret != IntPtr.Zero)
        {
            var point = new Point { X = info.Box.Left, Y = info.Box.Bottom };
            if (ClientToScreen(info.Caret, ref point)) return new System.Drawing.Point(point.X, point.Y + 4);
        }
        return System.Windows.Forms.Cursor.Position; // many apps draw their own caret
    }
}
