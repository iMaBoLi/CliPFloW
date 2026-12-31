using System.Text.RegularExpressions;

namespace ClipFlow.Core;

/// <summary>Reads "#0af", "#7C3AED" and "rgb(1, 2, 3)" so a card can show the color.</summary>
public static class ColorCode
{
    public static bool TryParse(string text, out byte r, out byte g, out byte b)
    {
        r = g = b = 0;
        var value = text.Trim();
        if (value.Length is 0 or > 24) return false;
        var hex = Regex.Match(value, "^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$");
        if (hex.Success)
        {
            var h = hex.Groups[1].Value;
            if (h.Length == 3) h = string.Concat(h[0], h[0], h[1], h[1], h[2], h[2]);
            var n = Convert.ToInt32(h, 16);
            r = (byte)(n >> 16); g = (byte)(n >> 8); b = (byte)n;
            return true;
        }
        var rgb = Regex.Match(value, @"^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
        return rgb.Success && byte.TryParse(rgb.Groups[1].Value, out r) && byte.TryParse(rgb.Groups[2].Value, out g) && byte.TryParse(rgb.Groups[3].Value, out b);
    }
}

/// <summary>Puts the panel under the caret, above it when there is no room, always on screen.</summary>
public static class PanelPlacement
{
    public static (double Left, double Top) Place(double x, double caretTop, double caretBottom, double width, double height,
        double areaLeft, double areaTop, double areaRight, double areaBottom)
    {
        var top = caretBottom + 6;
        if (top + height > areaBottom) top = caretTop - 6 - height;
        return (Math.Max(areaLeft, Math.Min(x, areaRight - width)), Math.Max(areaTop, Math.Min(top, areaBottom - height)));
    }
}

public static class ClipSearch
{
    private static string Fold(string text) => Classifier.NormalizeDigits(text.Replace('\u064A', '\u06CC').Replace('\u0643', '\u06A9'));

    /// <summary>Every typed word must appear. Pinned first, then newest.</summary>
    public static List<ClipItem> Run(IEnumerable<ClipItem> items, string query, int limit)
    {
        var words = Fold(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return items.Where(i =>
            {
                if (words.Length == 0) return true;
                var text = Fold(i.Text);
                return words.All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
            })
            .OrderByDescending(i => i.Pinned).ThenByDescending(i => i.CreatedAt).Take(limit).ToList();
    }
}

public static class ClipMerge
{
    public static string Join(IEnumerable<string> texts) =>
        string.Join(Environment.NewLine, texts.Select(t => t.TrimEnd('\r', '\n')).Where(t => t.Length > 0));
}

public enum KeyAction { Pass, Fire, Swallow }

/// <summary>Decides what the keyboard hook does with each key, so Win+V reaches us and not Windows.</summary>
public sealed class WinVKey
{
    private bool _held;

    public KeyAction Handle(int key, bool down, bool winDown)
    {
        if (key != 0x56) return KeyAction.Pass;
        if (_held)
        {
            if (!down) _held = false;
            return KeyAction.Swallow;
        }
        if (!down || !winDown) return KeyAction.Pass;
        _held = true;
        return KeyAction.Fire;
    }
}
