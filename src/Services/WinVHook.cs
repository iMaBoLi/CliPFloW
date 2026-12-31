using System.Diagnostics;
using System.Runtime.InteropServices;
using ClipFlow.Core;

namespace ClipFlow.Services;

/// <summary>Takes Win+V over from the Windows clipboard history with a low-level keyboard hook.</summary>
public sealed class WinVHook : IDisposable
{
    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);

    private readonly WinVKey _keys = new();
    private readonly HookProc _proc; // held so the callback is not collected
    private readonly Action _pressed;
    private IntPtr _hook;

    public WinVHook(Action pressed)
    {
        _pressed = pressed;
        _proc = Handle;
        using var process = Process.GetCurrentProcess();
        _hook = SetWindowsHookEx(13, _proc, GetModuleHandle(process.MainModule!.ModuleName), 0);
        if (_hook == IntPtr.Zero) App.Log(new System.ComponentModel.Win32Exception());
    }

    private static bool Down(int key) => Native.GetAsyncKeyState(key) < 0;

    private IntPtr Handle(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var down = message.ToInt32() is 0x100 or 0x104;
            // Only plain Win+V: with Ctrl, Alt or Shift it belongs to someone else.
            var win = (Down(0x5B) || Down(0x5C)) && !Down(0x10) && !Down(0x11) && !Down(0x12);
            var action = _keys.Handle(Marshal.ReadInt32(data), down, win);
            if (action == KeyAction.Fire)
            {
                // A key nothing uses, so releasing Win does not open the Start menu.
                Native.Tap(0xE8);
                System.Windows.Application.Current.Dispatcher.BeginInvoke(_pressed);
            }
            if (action != KeyAction.Pass) return (IntPtr)1;
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}
