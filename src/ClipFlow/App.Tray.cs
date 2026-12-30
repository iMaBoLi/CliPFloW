using System.Windows.Threading;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow;

public partial class App
{
    public TrayService? Tray { get; private set; }
    private readonly DispatcherTimer _maintenance = new() { Interval = TimeSpan.FromHours(1) };

    private void InitTray()
    {
        Tray = new TrayService();
        Monitor!.Captured += item =>
        {
            if (Settings.ShowToast) Views.Toast.Show(item.Kind == ClipKind.Image ? "تصویر ذخیره شد" : "ذخیره شد: " + item.Preview);
        };
        // Age limit and a safety backup while running in the background for days.
        _maintenance.Tick += (_, _) =>
        {
            try { Db.Trim(); Db.Backup(); }
            catch (Exception ex) { Log(ex); }
        };
        _maintenance.Start();
        if (Settings.StartWithWindows) StartupService.Set(true); // follows the exe if it moved
    }
}
