using System.Windows;
using System.Windows.Media;

namespace ClipFlow.Services;

/// <summary>Color palettes layered over the light or dark theme. Teal is the theme itself.</summary>
public static partial class ThemeService
{
    public static readonly (string Id, string Name)[] Palettes =
    {
        ("teal", "فیروزه‌ای"), ("blue", "آبی"), ("violet", "بنفش"), ("rose", "سرخ")
    };

    private static readonly string[] PaletteKeys = { "Bg", "SurfaceAlt", "Surface", "Fg", "Line", "Primary", "OnPrimary", "Selected" };

    private static ResourceDictionary? PaletteFor(string id, bool dark)
    {
        string[]? colors = (id, dark) switch
        {
            ("blue", false) => new[] { "#F3F7FF", "#E6EDF8", "#FFFFFF", "#172554", "#CBD9F5", "#1D4ED8", "#FFFFFF", "#DBEAFE" },
            ("blue", true) => new[] { "#0D1526", "#1F2D49", "#16223A", "#EAF1FF", "#2E4066", "#60A5FA", "#061A3A", "#1E3A6E" },
            ("violet", false) => new[] { "#F8F5FF", "#EEE9F8", "#FFFFFF", "#2E1065", "#DDD3F5", "#6D28D9", "#FFFFFF", "#EDE9FE" },
            ("violet", true) => new[] { "#141022", "#2A2343", "#1E1934", "#F1ECFF", "#3D3361", "#A78BFA", "#1E0A45", "#3B2A72" },
            ("rose", false) => new[] { "#FFF5F6", "#F8E9EC", "#FFFFFF", "#4C0519", "#F5CDD5", "#BE123C", "#FFFFFF", "#FFE4E6" },
            ("rose", true) => new[] { "#1F0F13", "#3D2028", "#2C171D", "#FFEDEF", "#5A2E39", "#FB7185", "#3B0612", "#6B1D30" },
            _ => null
        };
        if (colors == null) return null;
        var dictionary = new ResourceDictionary();
        for (var n = 0; n < PaletteKeys.Length; n++) dictionary[PaletteKeys[n]] = Brush(colors[n]);
        var background = ((SolidColorBrush)dictionary["Bg"]).Color;
        dictionary["Glass"] = new SolidColorBrush(Color.FromArgb(dark ? (byte)0xCC : (byte)0xD9, background.R, background.G, background.B));
        return dictionary;
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}
