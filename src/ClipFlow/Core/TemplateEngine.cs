namespace ClipFlow.Core;

public static class TemplateEngine
{
    /// <summary>Fills {date}, {time}, {datetime} and {clipboard}. {date} is the Persian calendar date.</summary>
    public static string Expand(string body, string clipboard, DateTime now)
    {
        var calendar = new System.Globalization.PersianCalendar();
        var date = $"{calendar.GetYear(now)}/{calendar.GetMonth(now):00}/{calendar.GetDayOfMonth(now):00}";
        var time = now.ToString("HH:mm");
        return body.Replace("{datetime}", date + " " + time).Replace("{date}", date).Replace("{time}", time).Replace("{clipboard}", clipboard);
    }
}
