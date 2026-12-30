using System.Windows.Media.Imaging;

namespace ClipFlow.Views;

/// <summary>Preview of copied files: a picture for image files, otherwise name, size, date and folder.</summary>
internal static class FilePreview
{
    private const long MaxImageBytes = 30 * 1024 * 1024;
    private const int MaxFiles = 100;
    private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico" };

    // Network paths are not touched: an unreachable share would freeze the window.
    private static bool IsNetwork(string path) => path.StartsWith(@"\\");

    public static BitmapImage? Image(string[] files)
    {
        if (files.Length != 1 || IsNetwork(files[0]) || !ImageTypes.Contains(Path.GetExtension(files[0]).ToLowerInvariant())) return null;
        try
        {
            var info = new FileInfo(files[0]);
            if (!info.Exists || info.Length > MaxImageBytes) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad; // do not keep the file locked
            image.DecodePixelWidth = 800;
            image.StreamSource = new MemoryStream(File.ReadAllBytes(info.FullName));
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            App.Log(ex);
            return null;
        }
    }

    public static string Describe(string[] files)
    {
        var lines = files.Take(MaxFiles).Select(Line).ToList();
        if (files.Length > MaxFiles) lines.Add($"and {files.Length - MaxFiles} more");
        return string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    private static string Line(string path)
    {
        var name = Path.GetFileName(path.TrimEnd('\\'));
        string detail;
        if (IsNetwork(path)) detail = "Network path";
        else if (Directory.Exists(path)) detail = "Folder";
        else
        {
            var info = new FileInfo(path);
            detail = info.Exists ? $"{Size(info.Length)}  |  {ItemView.Stamp(info.LastWriteTime)}" : "No longer exists";
        }
        return $"{name}{Environment.NewLine}{detail}{Environment.NewLine}{path}";
    }

    private static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:N1} KB",
        < 1024 * 1024 * 1024 => $"{bytes / 1048576.0:N1} MB",
        _ => $"{bytes / 1073741824.0:N2} GB"
    };
}
