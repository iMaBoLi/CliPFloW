using System.Text.RegularExpressions;

namespace ClipFlow.Core;

public static class Classifier
{
    private static readonly Regex Email = new(@"^(mailto:)?[\w.+-]+@[\w-]+(\.[\w-]+)+$", RegexOptions.Compiled);
    private static readonly Regex Phone = new(@"^(\+|00)?[\d\s().-]{7,20}$", RegexOptions.Compiled);
    private static readonly Regex Domain = new(@"^(www\.)[\w-]+(\.[\w-]+)+(/\S*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Keyword = new(
        @"^\s*(using\s+[\w.]+;|import\s+[\w.{*]|from\s+[\w.]+\s+import|def\s+\w+\(|class\s+\w+|public\s|private\s|function\s+\w*\(|const\s+\w+\s*=|let\s+\w+\s*=|var\s+\w+\s*=|#include|SELECT\s.+\sFROM|INSERT\s+INTO|<\?php|<!DOCTYPE|</?\w+[^>]*>)",
        RegexOptions.Compiled | RegexOptions.Multiline);

    /// <summary>Converts Persian and Arabic digits to ASCII.</summary>
    public static string NormalizeDigits(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            chars[i] = c is >= '\u06F0' and <= '\u06F9' ? (char)('0' + c - '\u06F0') : c is >= '\u0660' and <= '\u0669' ? (char)('0' + c - '\u0660') : c;
        }
        return new string(chars);
    }

    public static ClipKind Classify(string text)
    {
        var value = text.Trim();
        if (value.Length == 0) return ClipKind.Text;
        if (!value.Contains('\n'))
        {
            if (IsLink(value)) return ClipKind.Link;
            if (Email.IsMatch(value)) return ClipKind.Email;
            var digits = NormalizeDigits(value);
            var count = digits.Count(char.IsDigit);
            if (count is >= 7 and <= 15 && Phone.IsMatch(digits) && !Regex.IsMatch(digits, @"^\d{4}[-.]\d{1,2}[-.]\d{1,2}$"))
                return ClipKind.Phone;
        }
        return IsCode(value) ? ClipKind.Code : ClipKind.Text;
    }

    public static bool IsLink(string value) =>
        !value.Any(char.IsWhiteSpace) &&
        (Domain.IsMatch(value) || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ftp"));

    private static bool IsCode(string value)
    {
        if (value.Length > 20000) value = value[..20000];
        var lines = value.Split('\n');
        var score = 0;
        if (Keyword.IsMatch(value)) score += 2;
        if (lines.Count(l => l.TrimEnd().EndsWith(';') || l.TrimEnd().EndsWith('{') || l.Trim() == "}") >= Math.Max(2, lines.Length / 4)) score += 2;
        if (Regex.IsMatch(value, @"=>|->|::|===|!==|&&|\|\|")) score += 1;
        if (lines.Length > 2 && lines.Count(l => l.StartsWith("    ") || l.StartsWith('\t')) > lines.Length / 3) score += 1;
        if ((value.StartsWith('{') && value.EndsWith('}') || value.StartsWith('[') && value.EndsWith(']')) && value.Contains("\":")) score += 2;
        return score >= 2;
    }
}
