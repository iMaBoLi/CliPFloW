namespace ClipFlow.Core;

public enum ClipKind { Text, Link, Code, Email, Phone, Image, File }

public sealed class ClipItem
{
    public long Id { get; set; }
    public ClipKind Kind { get; set; }
    /// <summary>Text content; for files, one path per line.</summary>
    public string Text { get; set; } = "";
    public string? ImagePath { get; set; }
    /// <summary>Formatting that came with the text, so a normal paste keeps it.</summary>
    public string? Html { get; set; }
    public string? Rtf { get; set; }
    public string SourceApp { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int UseCount { get; set; }
    public bool Pinned { get; set; }
    public bool Favorite { get; set; }
    public string Category { get; set; } = "";
    public int QuickSlot { get; set; }
    public string Hash { get; set; } = "";
    public long Size { get; set; }
    public HashSet<long> Collections { get; } = new();

    public string[] Files => Kind == ClipKind.File ? Text.Split('\n', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();

    public string Preview
    {
        get
        {
            if (Kind == ClipKind.Image) return "Image";
            if (Kind == ClipKind.File) return string.Join(", ", Files.Select(Path.GetFileName));
            var head = Text.Length > 300 ? Text[..300] : Text;
            return head.Trim();
        }
    }
}

public sealed record ClipCollection(long Id, string Name);

public sealed record ClipTemplate(long Id, string Title, string Body);
