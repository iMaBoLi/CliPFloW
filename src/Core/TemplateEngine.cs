namespace ClipFlow.Core;

public static class TemplateEngine
{
    /// <summary>Fills {date}, {time}, {datetime} and {clipboard}. {date} is yyyy-MM-dd.</summary>
    public static string Expand(string body, string clipboard, DateTime now)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var date = now.ToString("yyyy-MM-dd", culture);
        var time = now.ToString("HH:mm", culture);
        return body.Replace("{datetime}", date + " " + time).Replace("{date}", date).Replace("{time}", time).Replace("{clipboard}", clipboard);
    }
}
