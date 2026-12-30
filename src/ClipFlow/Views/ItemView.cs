using System.Globalization;
using System.Windows.Media.Imaging;
using ClipFlow.Core;

namespace ClipFlow.Views;

/// <summary>What a history card shows.</summary>
public sealed class ItemView
{
    private BitmapImage? _thumbnail;

    public ItemView(ClipItem item) => Item = item;

    public ClipItem Item { get; }
    public string Title => Item.Preview;
    public string Glyph => GlyphFor(Item.Kind);
    public string Meta => string.Join("  |  ", new[] { KindName(Item.Kind), Stamp(Item.CreatedAt), Item.SourceApp, Item.Category }.Where(s => s.Length > 0));
    public string Badges => (Item.Pinned ? "\uE718 " : "") + (Item.Favorite ? "\uE735" : "");
    public string Slot => Item.QuickSlot > 0 ? Item.QuickSlot.ToString() : "";
    public BitmapImage? Thumbnail => Item.Kind == ClipKind.Image ? _thumbnail ??= Services.PasteService.LoadImage(Item, 320) : null;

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

    public static string KindName(ClipKind kind) => kind switch
    {
        ClipKind.Link => "لینک",
        ClipKind.Code => "کد",
        ClipKind.Email => "ایمیل",
        ClipKind.Phone => "تلفن",
        ClipKind.Image => "تصویر",
        ClipKind.File => "فایل",
        _ => "متن"
    };

    public static string Stamp(DateTime date)
    {
        var calendar = new PersianCalendar();
        return $"{calendar.GetYear(date)}/{calendar.GetMonth(date):00}/{calendar.GetDayOfMonth(date):00} {date:HH:mm}";
    }
}
