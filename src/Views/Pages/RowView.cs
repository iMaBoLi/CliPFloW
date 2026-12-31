using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ClipFlow.Core;
using ClipFlow.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views.Pages;

/// <summary>A timeline entry: either a day heading or an item.</summary>
internal sealed record RowModel(string? Header, ClipItem? Item, string[] Terms)
{
    public bool IsHeader => Header != null;
}

/// <summary>Draws one row. Built from the list's item template, so long histories stay virtualized.</summary>
internal sealed class RowView : ContentControl
{
    public RowView()
    {
        Focusable = false;
        DataContextChanged += (_, _) => Content = DataContext switch
        {
            RowModel { Header: { } header } => Heading(header),
            RowModel { Item: { } item } row => Build(item, row.Terms),
            _ => null
        };
    }

    private static UIElement Heading(string text)
    {
        var block = Ui.Text(text, 12, "Muted", true);
        block.Margin = new Thickness(10, 12, 0, 4);
        return block;
    }

    /// <summary>The square in front of a row: picture, color sample or kind icon.</summary>
    public static FrameworkElement Tile(ClipItem item, double size)
    {
        var tile = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center };
        if (item.Kind == ClipKind.Image && ItemView.Thumbnail(item) is { } image)
            tile.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        else if (PanelLogic.ColorOf(item.Text) is { } color)
        {
            tile.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            tile.BorderThickness = new Thickness(1);
            tile.SetResourceReference(Border.BorderBrushProperty, "Muted");
        }
        else
        {
            tile.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
            tile.Child = Ui.Icon(ItemView.GlyphFor(item.Kind), size * 0.44, "Kind" + item.Kind);
        }
        return tile;
    }

    private static UIElement Build(ClipItem item, string[] terms)
    {
        var compact = App.Settings.Compact;
        var row = new DockPanel { MinHeight = compact ? 34 : 52 };

        var spine = new Border { Width = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 6, 8, 6) };
        spine.SetResourceReference(Border.BackgroundProperty, "Kind" + item.Kind);
        row.Docked(spine, Dock.Left);
        var tile = Tile(item, compact ? 24 : 36);
        tile.Margin = new Thickness(0, 0, 10, 0);
        row.Docked(tile, Dock.Left);

        var side = row.Docked(new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) }, Dock.Right);
        if (item.QuickSlot > 0) side.Children.Add(Ui.Text(item.QuickSlot.ToString(), 11, "Primary", true));
        if (item.Favorite) side.Children.Add(Mark("\uE735"));
        if (item.Pinned) side.Children.Add(Mark("\uE840"));
        var copy = Ui.Button("\uE8C8", null, () => PasteService.Copy(item), "Copy", style: "Ghost");
        copy.Focusable = false;
        var hover = new Style(typeof(Button), (Style)System.Windows.Application.Current.FindResource("Ghost"));
        hover.Setters.Add(new Setter(VisibilityProperty, Visibility.Hidden));
        var shown = new DataTrigger { Binding = new System.Windows.Data.Binding("IsMouseOver") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) }, Value = true };
        shown.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible));
        hover.Triggers.Add(shown);
        copy.Style = hover;
        side.Children.Add(copy);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = compact ? TextWrapping.NoWrap : TextWrapping.Wrap, MaxHeight = compact ? 19 : 37, FontSize = 13.5 };
        if (item.Kind == ClipKind.Code) title.SetResourceReference(TextBlock.FontFamilyProperty, "CodeFont");
        Highlight(title, item, terms, compact);
        text.Children.Add(title);
        if (!compact)
        {
            var meta = Ui.Text(string.Join("   ", new[] { item.CreatedAt.ToString("HH:mm"), item.SourceApp, item.Category }.Where(s => s.Length > 0)), 11, "Muted");
            meta.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(meta);
        }
        row.Children.Add(text);
        return row;
    }

    private static TextBlock Mark(string glyph)
    {
        var icon = Ui.Icon(glyph, 12, "Primary");
        icon.Margin = new Thickness(6, 0, 0, 0);
        return icon;
    }

    /// <summary>Marks the matches, showing the part of a long text around the first one.</summary>
    private static void Highlight(TextBlock block, ClipItem item, string[] terms, bool oneLine)
    {
        var text = item.Preview;
        if (terms.Length > 0 && item.Kind is not (ClipKind.Image or ClipKind.File))
        {
            var hit = terms.Select(t => PanelLogic.Fold(item.Text).IndexOf(t, StringComparison.OrdinalIgnoreCase)).Where(n => n >= 0).DefaultIfEmpty(0).Min();
            var start = Math.Max(0, hit - 40);
            text = (start > 0 ? "…" : "") + item.Text.Substring(start, Math.Min(300, item.Text.Length - start)).Trim();
        }
        if (oneLine) text = text.ReplaceLineEndings(" ");
        var folded = PanelLogic.Fold(text);
        var position = 0;
        while (position < text.Length)
        {
            var next = terms.Select(t => (At: folded.IndexOf(t, position, StringComparison.OrdinalIgnoreCase), t.Length))
                .Where(m => m.At >= 0).OrderBy(m => m.At).ThenByDescending(m => m.Length).FirstOrDefault();
            if (next.Length == 0) break;
            block.Inlines.Add(new Run(text[position..next.At]));
            var mark = new Run(text.Substring(next.At, next.Length));
            mark.SetResourceReference(TextElement.BackgroundProperty, "Highlight");
            block.Inlines.Add(mark);
            position = next.At + next.Length;
        }
        block.Inlines.Add(new Run(text[position..]));
    }
}
