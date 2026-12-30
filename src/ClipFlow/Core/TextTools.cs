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
        new("حروف", "حروف بزرگ", s => s.ToUpperInvariant()),
        new("حروف", "حروف کوچک", s => s.ToLowerInvariant()),
        new("حروف", "Title Case", s => Regex.Replace(s.ToLowerInvariant(), @"\b\p{L}", m => m.Value.ToUpperInvariant())),
        new("برنامه‌نویسی", "camelCase", s => PerLine(s, w => string.Concat(w.Select((x, i) => i == 0 ? x : Capital(x))))),
        new("برنامه‌نویسی", "PascalCase", s => PerLine(s, w => string.Concat(w.Select(Capital)))),
        new("برنامه‌نویسی", "snake_case", s => PerLine(s, w => string.Join('_', w))),
        new("برنامه‌نویسی", "kebab-case", s => PerLine(s, w => string.Join('-', w))),
        new("برنامه‌نویسی", "CONSTANT_CASE", s => PerLine(s, w => string.Join('_', w).ToUpperInvariant())),
        new("پاک‌سازی", "حذف فاصله‌های اضافی", s => Map(s, lines => lines.Select(l => Regex.Replace(l.Trim(), @"[ \t]+", " ")))),
        new("پاک‌سازی", "حذف خطوط خالی", s => Map(s, lines => lines.Where(l => !string.IsNullOrWhiteSpace(l)))),
        new("پاک‌سازی", "تبدیل به یک خط", s => string.Join(' ', Lines(s).Select(l => l.Trim()).Where(l => l.Length > 0))),
        new("خطوط", "مرتب‌سازی صعودی", s => Map(s, lines => lines.OrderBy(l => l, StringComparer.CurrentCultureIgnoreCase))),
        new("خطوط", "مرتب‌سازی نزولی", s => Map(s, lines => lines.OrderByDescending(l => l, StringComparer.CurrentCultureIgnoreCase))),
        new("خطوط", "حذف خطوط تکراری", s => Map(s, lines => lines.Distinct())),
        new("رمزگذاری", "Base64 کردن", s => Convert.ToBase64String(Encoding.UTF8.GetBytes(s))),
        new("رمزگذاری", "باز کردن Base64", s => new UTF8Encoding(false, true).GetString(Convert.FromBase64String(s.Trim()))),
        new("رمزگذاری", "URL Encode", Uri.EscapeDataString),
        new("رمزگذاری", "URL Decode", Uri.UnescapeDataString),
        new("رمزگذاری", "HTML Encode", s => System.Net.WebUtility.HtmlEncode(s)),
        new("رمزگذاری", "HTML Decode", s => System.Net.WebUtility.HtmlDecode(s)),
        new("رمزگذاری", "Hex کردن", s => Convert.ToHexString(Encoding.UTF8.GetBytes(s))),
        new("رمزگذاری", "باز کردن Hex", s => Encoding.UTF8.GetString(Convert.FromHexString(Regex.Replace(s, @"\s", "")))),
        new("JSON", "قالب‌بندی JSON", s => Json(s, true)),
        new("JSON", "فشرده‌سازی JSON", s => Json(s, false)),
        new("JSON", "متن به رشته‌ی JSON", s => JsonSerializer.Serialize(s, Options(false))),
    };

    public static string Count(string text)
    {
        var words = Regex.Matches(text, @"[\p{L}\p{N}\p{M}\u200c_']+").Count;
        var lines = text.Length == 0 ? 0 : Lines(text).Length;
        return $"{words} کلمه  |  {text.Length} کاراکتر  |  {text.Count(c => !char.IsWhiteSpace(c))} بدون فاصله  |  {lines} خط";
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
