using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClipFlow.Core;
using Clipboard = System.Windows.Clipboard;
using DataFormats = System.Windows.DataFormats;
using IDataObject = System.Windows.IDataObject;

namespace ClipFlow.Services;

/// <summary>Event driven capture (WM_CLIPBOARDUPDATE), with no polling.</summary>
public sealed class ClipboardMonitor : IDisposable
{
    /// <summary>Marker format on everything ClipFlow writes, so it is not captured again.</summary>
    public const string SelfFormat = "ClipFlow.Self";

    private readonly HwndSource _window;
    private readonly DispatcherTimer _read = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private int _attempts;
    private IntPtr _owner;

    public event Action<ClipItem>? Captured;

    public ClipboardMonitor()
    {
        _window = new HwndSource(new HwndSourceParameters("ClipFlow.Monitor") { ParentWindow = new IntPtr(-3) });
        _window.AddHook(Hook);
        Native.AddClipboardFormatListener(_window.Handle);
        _read.Tick += (_, _) => Read();
    }

    private IntPtr Hook(IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message != 0x031D) return IntPtr.Zero;
        _owner = Native.GetClipboardOwner();
        if (_owner == IntPtr.Zero) _owner = Native.GetForegroundWindow();
        _attempts = 0;
        _read.Stop();
        _read.Start(); // debounce: some apps write several formats in a row
        return IntPtr.Zero;
    }

    private void Read()
    {
        _read.Stop();
        try { Capture(); }
        catch (ExternalException ex)
        {
            if (++_attempts < 6) _read.Start(); // another process holds the clipboard
            else App.Log(ex);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    private void Capture()
    {
        var settings = App.Settings;
        if (settings.Paused) return;
        var data = Clipboard.GetDataObject();
        if (data == null || data.GetDataPresent(SelfFormat) || IsMarkedPrivate(data)) return;
        var source = Native.ProcessName(_owner);
        if (settings.ExcludedApps.Any(a => a.Length > 0 && source.Equals(a.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase), StringComparison.OrdinalIgnoreCase)))
            return;
        var limit = settings.MaxItemMb * 1024L * 1024;
        var item = new ClipItem { SourceApp = source };
        byte[]? image = null;

        if (Clipboard.ContainsFileDropList())
        {
            StringCollection files = Clipboard.GetFileDropList();
            item.Kind = ClipKind.File;
            item.Text = string.Join("\n", files.Cast<string>());
        }
        else if (Clipboard.ContainsText())
        {
            item.Text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(item.Text) || (settings.SkipSensitive && SensitiveDetector.IsSensitive(item.Text))) return;
            item.Kind = Classifier.Classify(item.Text);
            item.Html = data.GetDataPresent(DataFormats.Html) ? data.GetData(DataFormats.Html) as string : null;
            item.Rtf = data.GetDataPresent(DataFormats.Rtf) ? data.GetData(DataFormats.Rtf) as string : null;
        }
        else if (Clipboard.ContainsImage())
        {
            var bitmap = Clipboard.GetImage();
            if (bitmap == null) return;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            image = stream.ToArray();
            item.Kind = ClipKind.Image;
            item.Text = $"{bitmap.PixelWidth} × {bitmap.PixelHeight}";
        }
        else return;

        var bytes = image ?? Encoding.UTF8.GetBytes(item.Text);
        if (limit > 0 && bytes.LongLength > limit) return;
        // Oversized formatting is dropped; the text itself is still kept.
        var rich = (long)((item.Html?.Length ?? 0) + (item.Rtf?.Length ?? 0));
        if (limit > 0 && bytes.LongLength + rich > limit) { item.Html = item.Rtf = null; rich = 0; }
        item.Size = bytes.LongLength + rich;
        item.Hash = (int)item.Kind + ":" + Compat.Hex(Compat.Sha256(bytes));
        if (App.Db.Add(item, image)) Captured?.Invoke(item);
    }

    /// <summary>Password managers and Windows set these formats to opt out of clipboard history.</summary>
    private static bool IsMarkedPrivate(IDataObject data)
    {
        if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || data.GetDataPresent("Clipboard Viewer Ignore")) return true;
        return data.GetData("CanIncludeInClipboardHistory") is MemoryStream flag && flag.Length >= 4 && flag.ToArray()[0] == 0;
    }

    public void Dispose()
    {
        Native.RemoveClipboardFormatListener(_window.Handle);
        _window.Dispose();
    }
}
