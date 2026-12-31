using System.Text.RegularExpressions;

namespace ClipFlow.Core;

/// <summary>Recognizes secrets that must not reach the history: keys, tokens, passwords, one-time codes and bank cards.</summary>
public static class SensitiveDetector
{
    private static readonly Regex KnownSecret = new(
        @"-----BEGIN [A-Z ]*PRIVATE KEY-----|\b(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_\w{40,}|sk-[A-Za-z0-9_-]{20,}|AKIA[0-9A-Z]{16}|AIza[\w-]{35}|xox[abprs]-[\w-]{10,}|eyJ[\w-]{8,}\.eyJ[\w-]{8,}\.[\w-]{8,}|\d{8,10}:AA[\w-]{32,})",
        RegexOptions.Compiled);
    private static readonly Regex Assignment = new(
        @"(password|passwd|pwd|secret|api[_-]?key|access[_-]?token|\u0631\u0645\u0632 \u0639\u0628\u0648\u0631|\u06AF\u0630\u0631\u0648\u0627\u0698\u0647)\s*[:=]\s*\S{4,}|://[^/\s:@]+:[^/\s@]+@",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex OtpMessage = new(
        @"(otp|one[- ]time|verification code|security code|\u0631\u0645\u0632 \u067E\u0648\u06CC\u0627|\u0631\u0645\u0632 \u06CC\u06A9 ?\u0628\u0627\u0631|\u06A9\u062F \u062A\u0627\u06CC\u06CC\u062F|\u06A9\u062F \u062A\u0623\u06CC\u06CC\u062F|\u06A9\u062F \u0648\u0631\u0648\u062F|\u06A9\u062F \u0641\u0639\u0627\u0644)\D{0,60}\d{4,8}|\d{4,8}\D{0,20}(is your .{0,20}code)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool IsSensitive(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 100_000) return false;
        var value = Classifier.NormalizeDigits(text.Trim());
        if (KnownSecret.IsMatch(value) || Assignment.IsMatch(value) || OtpMessage.IsMatch(value)) return true;
        if (Regex.IsMatch(value, @"^\d{6}$")) return true;
        if (IsBankCard(value)) return true;
        return LooksLikePassword(value);
    }

    private static bool IsBankCard(string value)
    {
        if (!Regex.IsMatch(value, @"^(\d[ -]?){12,18}\d$")) return false;
        var digits = value.Where(char.IsDigit).Select(c => c - '0').Reverse().ToArray();
        var sum = digits.Select((d, i) => i % 2 == 0 ? d : d * 2 > 9 ? d * 2 - 9 : d * 2).Sum();
        return sum % 10 == 0;
    }

    /// <summary>One random-looking word mixing upper, lower, digits and symbols.</summary>
    private static bool LooksLikePassword(string value)
    {
        if (value.Length is < 8 or > 64 || value.Any(char.IsWhiteSpace)) return false;
        if (value.Contains("://") || value.Contains('\\') || value.Contains('/') || value.Contains('(')) return false;
        if (Regex.IsMatch(value, @"^[\w.+-]+@[\w-]+\.\w+$")) return false;
        if (!(value.Any(c => c is >= 'A' and <= 'Z') && value.Any(c => c is >= 'a' and <= 'z') && value.Any(c => c is >= '0' and <= '9')
              && value.Any(c => "!@#$%^&*+=?~".Contains(c)))) return false;
        var entropy = value.GroupBy(c => c).Sum(g => -(g.Count() / (double)value.Length) * Math.Log(g.Count() / (double)value.Length, 2));
        return entropy > 2.8;
    }
}
