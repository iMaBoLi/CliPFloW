using System.Windows.Input;
using System.Windows.Interop;

namespace ClipFlow.Services;

/// <summary>Configurable global hotkeys through RegisterHotKey.</summary>
public sealed class HotkeyService : IDisposable
{
    public sealed record Definition(string Id, string Title, string Default, bool Global = true);

    public static readonly IReadOnlyList<Definition> Definitions = new List<Definition>
    {
        new("panel", "Open quick panel", "Ctrl+Shift+V"),
        new("history", "Open history", "Ctrl+Shift+H"),
        new("pause", "Pause / resume capture", "Ctrl+Shift+X"),
        new("next", "Paste next queued item", "Ctrl+Shift+N"),
        new("panel.pin", "Pin (in panel)", "Ctrl+P", false),
        new("panel.copy", "Copy only (in panel)", "Ctrl+C", false),
        new("panel.delete", "Delete (in panel)", "Ctrl+D", false),
    }.Concat(Enumerable.Range(1, 9).Select(n => new Definition("quick" + n, $"Quick paste {n}", "Ctrl+Alt+" + n))).ToList();

    private readonly HwndSource _window;
    private readonly Dictionary<int, string> _registered = new();

    public event Action<string>? Pressed;

    public HotkeyService()
    {
        _window = new HwndSource(new HwndSourceParameters("ClipFlow.Hotkeys") { ParentWindow = new IntPtr(-3) });
        _window.AddHook((IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (message == 0x0312 && _registered.TryGetValue(w.ToInt32(), out var id))
            {
                handled = true;
                Pressed?.Invoke(id);
            }
            return IntPtr.Zero;
        });
    }

    public static string Gesture(string id) =>
        App.Settings.Hotkeys.TryGetValue(id, out var value) ? value : Definitions.First(d => d.Id == id).Default;

    public static bool TryParse(string gesture, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;
        foreach (var part in gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Control;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Alt;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Shift;
            else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Windows;
            else if (!Enum.TryParse(part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part, true, out key)) return false;
        }
        return key != Key.None;
    }

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key is >= Key.D0 and <= Key.D9 ? ((int)key - (int)Key.D0).ToString() : key.ToString());
        return string.Join('+', parts);
    }

    /// <summary>Registers every global hotkey and returns those another program already owns.</summary>
    public List<string> Register()
    {
        Unregister();
        var failed = new List<string>();
        var number = 1;
        foreach (var definition in Definitions.Where(d => d.Global))
        {
            var gesture = Gesture(definition.Id);
            if (gesture.Length == 0) continue;
            // 0x4000 = MOD_NOREPEAT
            if (TryParse(gesture, out var modifiers, out var key) &&
                Native.RegisterHotKey(_window.Handle, number, (uint)modifiers | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(key)))
                _registered[number++] = definition.Id;
            else failed.Add($"{definition.Title} ({gesture})");
        }
        return failed;
    }

    public void Unregister()
    {
        foreach (var number in _registered.Keys) Native.UnregisterHotKey(_window.Handle, number);
        _registered.Clear();
    }

    public void Dispose()
    {
        Unregister();
        _window.Dispose();
    }
}
