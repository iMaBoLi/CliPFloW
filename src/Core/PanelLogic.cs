using System.Text.RegularExpressions;

namespace ClipFlow.Core;

/// <summary>Pure rules behind the panel: search, order, merge and color detection.</summary>
public static class PanelLogic
{
    /// <summary>Treats Arabic and Persian forms of the same letter and digit as equal. Keeps the string length.</summary>
    public static string Fold(string text) => Classifier.NormalizeDigits(text.Replace('\u064A', '\u06CC').Replace('\u0643', '\u06A9'));

    /// <summary>Items containing every word, pinned first, then newest.</summary>
    public static IEnumerable<ClipItem> Search(IEnumerable<ClipItem> items, string query)
    {
        var terms = Fold(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return items
            .Where(i => terms.All(t => Fold(i.Text).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0
                                    || Fold(i.SourceApp).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0))
            .OrderByDescending(i => i.Pinned).ThenByDescending(i => i.CreatedAt);
    }

    /// <summary>Joins text items in the order they were copied.</summary>
    public static string Merge(IEnumerable<ClipItem> items) =>
        string.Join(Environment.NewLine, items.Where(i => i.Kind != ClipKind.Image).OrderBy(i => i.CreatedAt).Select(i => i.Text));

    /// <summary>"#RRGGBB" when the whole text is one hex or rgb() color.</summary>
    public static string? ColorOf(string text)
    {
        if (text.Length > 40) return null;
        var value = text.Trim();
        var hex = Regex.Match(value, "^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$");
        if (hex.Success)
        {
            var digits = hex.Groups[1].Value;
            if (digits.Length == 3) digits = string.Concat(digits.Select(c => new string(c, 2)));
            return "#" + digits.ToUpperInvariant();
        }
        var rgb = Regex.Match(value, @"^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$", RegexOptions.IgnoreCase);
        if (!rgb.Success) return null;
        var parts = Enumerable.Range(1, 3).Select(n => int.Parse(rgb.Groups[n].Value)).ToArray();
        return parts.Any(p => p > 255) ? null : $"#{parts[0]:X2}{parts[1]:X2}{parts[2]:X2}";
    }
}
