namespace ClipFlow;

public partial class App
{
    /// <summary>Starts a fresh instance, used after the data folder or all data changes.</summary>
    public void Restart()
    {
        _mutex?.Dispose();
        _mutex = null;
        System.Diagnostics.Process.Start(Environment.ProcessPath!)?.Dispose();
        Shutdown();
    }
}
