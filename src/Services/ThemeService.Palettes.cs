using System.Windows;
using System.Windows.Media;

namespace ClipFlow.Services;

/// <summary>Color palettes layered over the light or dark theme. Teal is the theme itself.</summary>
public static partial class ThemeService
{
    public static readonly (string Id, string Name)[] Palettes =
    {
        ("teal", "Aurora"), ("blue", "Blue"), ("violet", "Violet"), ("rose", "Rose")
    };

    private static readonly string[] PaletteKeys = { "Primary", "OnPrimary", "Selected" };

    private static ResourceDictionary? PaletteFor(string id, bool dark)
    {
        string[]? colors = (id, dark) switch
        {
            ("blue", false) => new[] { "#1D4ED8", "#FFFFFF", "#DBEAFE" },
            ("blue", true) => new[] { "#60A5FA", "#061A3A", "#1E3A6E" },
            ("violet", false) => new[] { "#6D28D9", "#FFFFFF", "#EDE9FE" },
            ("violet", true) => new[] { "#A78BFA", "#1E0A45", "#3B2A72" },
            ("rose", false) => new[] { "#BE123C", "#FFFFFF", "#FFE4E6" },
            ("rose", true) => new[] { "#FB7185", "#3B0612", "#6B1D30" },
            _ => null
        };
        if (colors == null) return null;
        var dictionary = new ResourceDictionary();
        for (var n = 0; n < PaletteKeys.Length; n++) dictionary[PaletteKeys[n]] = Brush(colors[n]);
        dictionary["Aurora"] = Brush(colors[0]);
        return dictionary;
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}
