using System.Windows;
using ClipFlow.Core;

namespace ClipFlow;

public partial class App : System.Windows.Application
{
    private Views.MainWindow? _main;
    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;

    public static AppSettings Settings { get; private set; } = null!;
    public static Database Db { get; private set; } = null!;

    public Services.ClipboardMonitor? Monitor { get; private set; }

    public static new App Current => (App)System.Windows.Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _mutex = new Mutex(true, "ClipFlow.SingleInstance", out var isFirst);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "ClipFlow.Show");
        if (!isFirst)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }
        ThreadPool.RegisterWaitForSingleObject(_showSignal, (_, _) => Dispatcher.Invoke(ShowMain), null, -1, false);
        DispatcherUnhandledException += (_, args) =>
        {
            Log(args.Exception);
            args.Handled = true;
        };
        // Software rendering keeps the graphics driver and its buffers out of this small app.
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        Settings = AppSettings.Load();
        Services.ThemeService.Apply(Settings.Theme);
        Db = new Database(Settings, new PlainProtector());
        Db.Trim();
        Monitor = new Services.ClipboardMonitor();
        Services.ForegroundTracker.Start();
        InitHotkeys();
        InitTray();
        if (!e.Args.Contains("--minimized")) ShowMain();
        else Services.Memory.TrimSoon();
        // [after-main]
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Monitor?.Dispose();
        Hotkeys?.Dispose();
        _winV?.Dispose();
        Tray?.Dispose();
        // [exit]
        if (Db != null)
        {
            Db.Backup();
            Db.Dispose();
        }
        base.OnExit(e);
    }

    public void ShowMain()
    {
        if (_main == null)
        {
            _main = new Views.MainWindow();
            _main.Closed += (_, _) =>
            {
                _main = null;
                if (!Settings.CloseToTray) Shutdown();
            };
        }
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    private static string LogDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipFlow");

    public static void ClearLog()
    {
        if (Directory.Exists(LogDirectory)) File.Delete(Path.Combine(LogDirectory, "error.log"));
    }

    public static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(Path.Combine(LogDirectory, "error.log"), $"{DateTime.Now:s} {ex}{Environment.NewLine}");
        }
        catch (IOException) { }
    }
}
