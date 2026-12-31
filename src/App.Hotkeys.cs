using ClipFlow.Services;

namespace ClipFlow;

public partial class App
{
    public HotkeyService? Hotkeys { get; private set; }

    private void InitHotkeys()
    {
        Hotkeys = new HotkeyService();
        Hotkeys.Pressed += OnHotkey;
        ApplyWinV();
        var failed = Hotkeys.Register();
        if (failed.Count > 0) Log(new InvalidOperationException("Hotkeys in use: " + string.Join(", ", failed)));
    }

    private WinVHook? _winV;

    public void ApplyWinV()
    {
        _winV?.Dispose();
        _winV = Settings.ReplaceWinV ? new WinVHook(() => ShowPanel(Native.GetForegroundWindow())) : null;
    }

    private async void OnHotkey(string id)
    {
        var target = Native.GetForegroundWindow();
        if (id == "panel") ShowPanel(target);
        else if (id == "history") ShowMain();
        else if (id == "pause") TogglePause();
        else if (id == "next") await PasteQueue.PasteNextAsync(target);
        else if (id.StartsWith("quick") && int.TryParse(id[5..], out var slot))
        {
            // An assigned item wins; otherwise the nth pinned item.
            var item = Db.Items.FirstOrDefault(i => i.QuickSlot == slot)
                       ?? Db.Items.Where(i => i.Pinned).Skip(slot - 1).FirstOrDefault();
            if (item != null) await PasteService.PasteAsync(item, target);
        }
    }

    private Views.QuickPanel? _panel;

    public void ShowPanel(IntPtr target)
    {
        _panel ??= new Views.QuickPanel();
        if (_panel.IsVisible) _panel.Hide();
        else _panel.Open(target);
    }

    public void TogglePause()
    {
        Settings.Paused = !Settings.Paused;
        Settings.Save();
        Tray?.Update();
        // [pause-changed]
    }
}
