using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views;

/// <summary>Suggests what to do based on what the item is.</summary>
public partial class MainWindow
{
    private void InitSmartPaste()
    {
        static Func<List<ClipItem>, bool> One(Func<ClipItem, bool> test) => items => items.Count == 1 && test(items[0]);

        _actions.Add(new ItemAction("باز کردن لینک", "\uE8A7", items => OpenLink(items[0].Text), One(i => i.Kind == ClipKind.Link)));
        _actions.Add(new ItemAction("باز کردن لینک داخل متن", "\uE8A7", items => OpenLink(FirstLink(items[0].Text)!),
            One(i => i.Kind is ClipKind.Text or ClipKind.Code && FirstLink(i.Text) != null)));
        _actions.Add(new ItemAction("کپی دامنه", "\uE774", items =>
        {
            if (Uri.TryCreate(WithScheme(items[0].Text), UriKind.Absolute, out var uri)) PasteService.SetText(uri.Host);
        }, One(i => i.Kind == ClipKind.Link)));
        _actions.Add(new ItemAction("ارسال ایمیل", "\uE715",
            items => Open("mailto:" + Uri.EscapeDataString(items[0].Text.Trim().Replace("mailto:", "")).Replace("%40", "@")), One(i => i.Kind == ClipKind.Email)));
        _actions.Add(new ItemAction("تماس", "\uE717",
            items => Open("tel:" + Regex.Replace(Classifier.NormalizeDigits(items[0].Text), @"[^\d+]", "")), One(i => i.Kind == ClipKind.Phone)));
        _actions.Add(new ItemAction("باز کردن فایل", "\uE8E5", items => Open(items[0].Files[0]),
            One(i => i.Kind == ClipKind.File && i.Files.Length == 1 && (File.Exists(i.Files[0]) || Directory.Exists(i.Files[0])))));
        _actions.Add(new ItemAction("نمایش در پوشه", "\uE8B7", items => Start("explorer.exe", $"/select,\"{items[0].Files[0]}\""),
            One(i => i.Kind == ClipKind.File && i.Files.Length > 0)));
        _actions.Add(new ItemAction("کپی مسیر", "\uE8C8", items => PasteService.SetText(items[0].Text), One(i => i.Kind == ClipKind.File)));
    }

    private static string? FirstLink(string text)
    {
        var match = Regex.Match(text.Length > 20000 ? text[..20000] : text, @"https?://[^\s""'<>]+");
        return match.Success ? match.Value : null;
    }

    private static string WithScheme(string link) => link.Trim().Contains("://") ? link.Trim() : "https://" + link.Trim();

    private static void OpenLink(string link)
    {
        if (Uri.TryCreate(WithScheme(link), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ftp") Open(uri.AbsoluteUri);
    }

    private static void Open(string target)
    {
        // Clipboard content is untrusted: ask before running programs or scripts.
        var risky = new[] { ".exe", ".bat", ".cmd", ".com", ".msi", ".ps1", ".vbs", ".js", ".scr", ".lnk", ".hta", ".reg" };
        if (File.Exists(target) && risky.Contains(Path.GetExtension(target).ToLowerInvariant()) && !Dialogs.Confirm($"این فایل اجرایی است. اجرا شود؟\n{target}")) return;
        Start(target, "");
    }

    private static void Start(string file, string arguments)
    {
        try { Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            App.Log(ex);
            Dialogs.Info("باز کردن این مورد ممکن نشد.");
        }
    }
}
