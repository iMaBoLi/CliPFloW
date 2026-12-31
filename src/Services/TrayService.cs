using WinForms = System.Windows.Forms;

namespace ClipFlow.Services;

public sealed class TrayService : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ContextMenuStrip _menu = new() { RightToLeft = WinForms.RightToLeft.No };
    private readonly WinForms.ToolStripMenuItem _pause;

    public TrayService()
    {
        using var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/clipflow.ico")).Stream;
        _icon = new WinForms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize),
            Text = "ClipFlow",
            ContextMenuStrip = _menu,
            Visible = true
        };
        Add("Quick panel", () => App.Current.ShowPanel(ForegroundTracker.LastExternal));
        Add("History", App.Current.ShowMain);
        _pause = Add("Pause capture", App.Current.TogglePause);
        Add("Snippets", () => App.Current.ShowPage("snippets"));
        Add("Settings", () => App.Current.ShowPage("settings"));
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        Add("Exit", System.Windows.Application.Current.Shutdown);
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) App.Current.ShowMain(); };
        Update();
    }

    public WinForms.ToolStripMenuItem Add(string title, Action click, int index = -1)
    {
        var item = new WinForms.ToolStripMenuItem(title);
        item.Click += (_, _) => click();
        if (index < 0) _menu.Items.Add(item);
        else _menu.Items.Insert(index, item);
        return item;
    }

    public void Update()
    {
        _pause.Checked = App.Settings.Paused;
        _icon.Text = App.Settings.Paused ? "ClipFlow (capture paused)" : "ClipFlow";
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
