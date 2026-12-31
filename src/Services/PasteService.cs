using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using ClipFlow.Core;
using Clipboard = System.Windows.Clipboard;
using DataObject = System.Windows.DataObject;

namespace ClipFlow.Services;

/// <summary>Writes to the clipboard (marked as our own) and types Ctrl+V into another window.</summary>
public static class PasteService
{
    private const int Shift = 0x10, Control = 0x11, Alt = 0x12, LeftWin = 0x5B, V = 0x56;
    private const uint KeyUp = 2;

    public static bool SetText(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        return Write(data);
    }

    public static bool SetItem(ClipItem item, bool plain = false)
    {
        var data = new DataObject();
        if (item.Kind == ClipKind.Image)
        {
            var image = LoadImage(item, 0);
            if (image == null) return false;
            data.SetImage(image);
        }
        else if (item.Kind == ClipKind.File)
        {
            var files = new StringCollection();
            files.AddRange(item.Files.Where(f => File.Exists(f) || Directory.Exists(f)).ToArray());
            if (files.Count == 0) return false;
            data.SetFileDropList(files);
        }
        else
        {
            data.SetText(item.Text);
            if (!plain && item.Html != null) data.SetData(System.Windows.DataFormats.Html, item.Html);
            if (!plain && item.Rtf != null) data.SetData(System.Windows.DataFormats.Rtf, item.Rtf);
        }
        return Write(data);
    }

    /// <summary>Copies an item again and records the use.</summary>
    public static bool Copy(ClipItem item, bool plain = false)
    {
        if (!SetItem(item, plain)) return false;
        item.UseCount++;
        App.Db.Count("pastes");
        App.Db.Save(new[] { item });
        return true;
    }

    public static async Task PasteAsync(ClipItem item, IntPtr target, bool plain = false)
    {
        if (Copy(item, plain)) await SendPasteAsync(target);
    }

    public static async Task PasteTextAsync(string text, IntPtr target)
    {
        if (SetText(text)) await SendPasteAsync(target);
    }

    private static async Task SendPasteAsync(IntPtr target)
    {
        if (target == IntPtr.Zero || !Native.IsWindow(target)) return;
        Native.SetForegroundWindow(target);
        // Wait for the user to let go of the hotkey's modifiers, up to one second.
        for (var i = 0; i < 40 && new[] { Shift, Control, Alt, LeftWin }.Any(k => Native.GetAsyncKeyState(k) < 0); i++)
            await Task.Delay(25);
        await Task.Delay(60);
        var inputs = new[] { Key(Control, 0), Key(V, 0), Key(V, KeyUp), Key(Control, KeyUp) };
        Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Native.Input>());
    }

    private static Native.Input Key(int key, uint flags) => new()
    {
        Type = 1,
        Data = new Native.InputUnion { Keyboard = new Native.KeyboardInput { Key = (ushort)key, Flags = flags } }
    };

    private static bool Write(DataObject data)
    {
        data.SetData(ClipboardMonitor.SelfFormat, true);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, true);
                return true;
            }
            catch (ExternalException ex)
            {
                if (attempt == 4) App.Log(ex);
                else Thread.Sleep(40);
            }
        }
        return false;
    }

    /// <summary>Decodes a stored image; a positive width makes a small thumbnail.</summary>
    public static BitmapImage? LoadImage(ClipItem item, int decodeWidth)
    {
        var bytes = App.Db.ReadImage(item);
        if (bytes == null) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        if (decodeWidth > 0) image.DecodePixelWidth = decodeWidth;
        image.StreamSource = new MemoryStream(bytes);
        image.EndInit();
        image.Freeze();
        return image;
    }
}
