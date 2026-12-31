using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ClipFlow.Services;

/// <summary>Takes over Win+V. RegisterHotKey cannot, because Windows reserves it, so this is a low-level keyboard hook.</summary>
public sealed class WinKeyHook : IDisposable
{
    private delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);

    private readonly HookProc _proc; // kept alive for the native side
    private readonly IntPtr _hook;
    private readonly Action _pressed;
    private bool _down;

    public WinKeyHook(Action pressed)
    {
        _pressed = pressed;
        _proc = Callback;
        _hook = SetWindowsHookEx(13, _proc, GetModuleHandle(null), 0);
    }

    private static bool Held(int key) => Native.GetAsyncKeyState(key) < 0;

    private IntPtr Callback(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && Marshal.ReadInt32(l) == 0x56) // V
        {
            var message = w.ToInt32();
            if (message is 0x100 or 0x104 && (Held(0x5B) || Held(0x5C)) && !Held(0x10) && !Held(0x11) && !Held(0x12))
            {
                if (!_down)
                {
                    _down = true;
                    // An unused key in between keeps the Start menu from opening when Win is released.
                    keybd_event(0xE8, 0, 0, IntPtr.Zero);
                    keybd_event(0xE8, 0, 2, IntPtr.Zero);
                    Dispatcher.CurrentDispatcher.BeginInvoke(_pressed);
                }
                return (IntPtr)1;
            }
            if (message is 0x101 or 0x105 && _down)
            {
                _down = false;
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(_hook, code, w, l);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
    }
}
