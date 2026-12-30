using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClipFlow.Core;

public static class TextTools
{
    public sealed record Tool(string Group, string Name, Func<string, string> Apply);

    public static readonly IReadOnlyList<Tool> All = new Tool[]
    {
        new("Case", "UPPERCASE", s => s.ToUpperInvariant()),
        new("Case", "lowercase", s => s.ToLowerInvariant()),
        new("Case", "Title Case", s => Regex.Replace(s.ToLowerInvariant(), @"\b\p{L}", m => m.Value.ToUpperInvariant())),
        new("Programming", "camelCase", s => PerLine(s, w => string.Concat(w.Select((x, i) => i == 0 ? x : Capital(x))))),
        new("Programming", "PascalCase", s => PerLine(s, w => string.Concat(w.Select(Capital)))),
        new("Programming", "snake_case", s => PerLine(s, w => string.Join('_', w))),
        new("Programming", "kebab-case", s => PerLine(s, w => string.Join('-', w))),
        new("Programming", "CONSTANT_CASE", s => PerLine(s, w => string.Join('_', w).ToUpperInvariant())),
        new("Cleanup", "Remove extra spaces", s => Map(s, lines => lines.Select(l => Regex.Replace(l.Trim(), @"[ \t]+", " ")))),
        new("Cleanup", "Remove empty lines", s => Map(s, lines => lines.Where(l => !string.IsNullOrWhiteSpace(l)))),
        new("Cleanup", "Join into one line", s => string.Join(' ', Lines(s).Select(l => l.Trim()).Where(l => l.Length > 0))),
        new("Lines", "Sort A to Z", s => Map(s, lines => lines.OrderBy(l => l, StringComparer.CurrentCultureIgnoreCase))),
        new("Lines", "Sort Z to A", s => Map(s, lines => lines.OrderByDescending(l => l, StringComparer.CurrentCultureIgnoreCase))),
        new("Lines", "Remove duplicate lines", s => Map(s, lines => lines.Distinct())),
        new("Encoding", "Base64 encode", s => Convert.ToBase64String(Encoding.UTF8.GetBytes(s))),
        new("Encoding", "Base64 decode", s => new UTF8Encoding(false, true).GetString(Convert.FromBase64String(s.Trim()))),
        new("Encoding", "URL Encode", Uri.EscapeDataString),
        new("Encoding", "URL Decode", Uri.UnescapeDataString),
        new("Encoding", "HTML Encode", s => System.Net.WebUtility.HtmlEncode(s)),
        new("Encoding", "HTML Decode", s => System.Net.WebUtility.HtmlDecode(s)),
        new("Encoding", "Hex encode", s => Convert.ToHexString(Encoding.UTF8.GetBytes(s))),
        new("Encoding", "Hex decode", s => Encoding.UTF8.GetString(Convert.FromHexString(Regex.Replace(s, @"\s", "")))),
        new("JSON", "Format JSON", s => Json(s, true)),
        new("JSON", "Minify JSON", s => Json(s, false)),
        new("JSON", "Text to JSON string", s => JsonSerializer.Serialize(s, Options(false))),
    };

    public static string Count(string text)
    {
        var words = Regex.Matches(text, @"[\p{L}\p{N}\p{M}\u200c_']+").Count;
        var lines = text.Length == 0 ? 0 : Lines(text).Length;
        return $"{words} words  |  {text.Length} characters  |  {text.Count(c => !char.IsWhiteSpace(c))} without spaces  |  {lines} lines";
    }

    private static string[] Lines(string text) => text.Replace("\r\n", "\n").Split('\n');

    private static string Map(string text, Func<string[], IEnumerable<string>> map) => string.Join(Environment.NewLine, map(Lines(text)));

    private static string Capital(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    private static string PerLine(string text, Func<string[], string> join) => Map(text, lines => lines.Select(line =>
        join(Regex.Matches(line, @"\p{Lu}+(?!\p{Ll})|\p{Lu}?\p{Ll}+|\p{Lo}+|\p{N}+").Select(m => m.Value.ToLowerInvariant()).ToArray())));

    private static JsonSerializerOptions Options(bool indented) => new() { WriteIndented = indented, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Json(string text, bool indented)
    {
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        return JsonSerializer.Serialize(document.RootElement, Options(indented));
    }
}
