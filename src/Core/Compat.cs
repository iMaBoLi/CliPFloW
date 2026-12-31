global using ClipFlow.Core;
using System.Security.Cryptography;

namespace ClipFlow.Core;

internal static class CompatExtensions
{
    public static T[] Slice<T>(this T[] source, int start, int? length = null)
    {
        var result = new T[length ?? source.Length - start];
        Array.Copy(source, start, result, 0, result.Length);
        return result;
    }

    public static string[] Split(this string text, char separator, StringSplitOptions options) => text.Split(new[] { separator }, options);

    public static bool Contains(this string text, string value, StringComparison comparison) => text.IndexOf(value, comparison) >= 0;

    public static string Replace(this string text, string find, string with, StringComparison comparison) =>
        System.Text.RegularExpressions.Regex.Replace(text, System.Text.RegularExpressions.Regex.Escape(find), with.Replace("$", "$$"),
            comparison == StringComparison.OrdinalIgnoreCase ? System.Text.RegularExpressions.RegexOptions.IgnoreCase : 0);

    public static string ReplaceLineEndings(this string text, string with = "\r\n") =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", with);

    public static bool StartsWith(this string text, char value) => text.Length > 0 && text[0] == value;
    public static bool EndsWith(this string text, char value) => text.Length > 0 && text[text.Length - 1] == value;

    public static void Deconstruct<TKey, TValue>(this KeyValuePair<TKey, TValue> pair, out TKey key, out TValue value)
    {
        key = pair.Key;
        value = pair.Value;
    }
}

/// <summary>The few newer .NET helpers the app uses, for .NET Framework.</summary>
internal static class Compat
{
    public static byte[] Random(int count)
    {
        var bytes = new byte[count];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        return bytes;
    }

    public static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "");

    /// <exception cref="FormatException">Not an even number of hex digits.</exception>
    public static byte[] FromHex(string hex)
    {
        if (hex.Length % 2 != 0) throw new FormatException("odd number of hex digits");
        var bytes = new byte[hex.Length / 2];
        for (var i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return bytes;
    }

    public static byte[] Sha256(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return sha.ComputeHash(bytes);
    }

    /// <summary>Moves a file over an existing one.</summary>
    public static void Replace(string source, string target)
    {
        if (File.Exists(target)) File.Replace(source, target, null);
        else File.Move(source, target);
    }

    public static string ExePath => System.Reflection.Assembly.GetExecutingAssembly().Location;
}
