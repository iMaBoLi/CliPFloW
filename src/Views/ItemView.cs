using System.Globalization;
using System.Windows.Media.Imaging;
using ClipFlow.Core;

namespace ClipFlow.Views;

/// <summary>How an item is described on screen.</summary>
internal static class ItemView
{
    private static readonly Dictionary<string, BitmapImage> Thumbnails = new();

    public static BitmapImage? Thumbnail(ClipItem item)
    {
        if (item.ImagePath == null) return null;
        if (Thumbnails.TryGetValue(item.ImagePath, out var cached)) return cached;
        var image = Services.PasteService.LoadImage(item, 120);
        if (image == null) return null;
        if (Thumbnails.Count >= 150) Thumbnails.Clear();
        return Thumbnails[item.ImagePath] = image;
    }

    public static void Forget() => Thumbnails.Clear();

    public static string GlyphFor(ClipKind kind) => kind switch
    {
        ClipKind.Link => "\uE71B",
        ClipKind.Code => "\uE943",
        ClipKind.Email => "\uE715",
        ClipKind.Phone => "\uE717",
        ClipKind.Image => "\uE91B",
        ClipKind.File => "\uE8A5",
        _ => "\uE8D2"
    };

    public static string KindName(ClipKind kind) => kind.ToString();

    public static string Stamp(DateTime date) => date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string Ago(DateTime date)
    {
        var age = DateTime.Now - date;
        return age.TotalMinutes < 1 ? "now" : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min ago"
            : age.TotalDays < 1 ? $"{(int)age.TotalHours} h ago" : Stamp(date);
    }

    /// <summary>Heading of the timeline group a day belongs to.</summary>
    public static string Day(DateTime date) =>
        date.Date == DateTime.Today ? "Today" : date.Date == DateTime.Today.AddDays(-1) ? "Yesterday"
        : date.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
}
