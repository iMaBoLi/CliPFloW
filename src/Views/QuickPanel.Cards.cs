using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ClipFlow.Core;
using ClipFlow.Services;

namespace ClipFlow.Views;

/// <summary>How one item looks in the panel.</summary>
public sealed partial class QuickPanel
{
    private readonly Dictionary<long, ImageSource?> _thumbnails = new();

    private static readonly Dictionary<ClipKind, string> Tints = new()
    {
        [ClipKind.Text] = "#8B5CF6", [ClipKind.Link] = "#0EA5E9", [ClipKind.Code] = "#10B981", [ClipKind.Email] = "#F59E0B",
        [ClipKind.Phone] = "#EC4899", [ClipKind.Image] = "#D946EF", [ClipKind.File] = "#F97316"
    };

    private ListBoxItem Card(ClipItem item, int number)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tint = (Color)ColorConverter.ConvertFromString(Tints[item.Kind]);
        var badge = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        if (item.Kind == ClipKind.Text && ColorCode.TryParse(item.Text, out var r, out var g, out var b))
            badge.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
        else
        {
            badge.Background = new SolidColorBrush(Color.FromArgb(48, tint.R, tint.G, tint.B));
            var glyph = Ui.Icon(ItemView.GlyphFor(item.Kind), 16);
            glyph.Foreground = new SolidColorBrush(tint);
            badge.Child = glyph;
        }
        grid.Children.Add(badge);

        var body = new StackPanel();
        Grid.SetColumn(body, 1);
        if (item.Kind == ClipKind.Image)
        {
            if (!_thumbnails.TryGetValue(item.Id, out var thumbnail)) _thumbnails[item.Id] = thumbnail = PasteService.LoadImage(item, 320);
            body.Children.Add(new Image { Source = thumbnail, MaxHeight = 90, Stretch = Stretch.Uniform, HorizontalAlignment = System.Windows.HorizontalAlignment.Left });
        }
        else
        {
            var preview = new TextBlock { Text = item.Preview.ReplaceLineEndings("\n"), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 56, FontSize = 13 };
            if (item.Kind == ClipKind.Code) preview.SetResourceReference(TextBlock.FontFamilyProperty, "CodeFont");
            body.Children.Add(preview);
        }
        body.Children.Add(Ui.Text($"{ItemView.KindName(item.Kind)}, {ItemView.Stamp(item.CreatedAt)}", 11, "Muted"));
        grid.Children.Add(body);

        var side = new StackPanel { Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        Grid.SetColumn(side, 2);
        var key = Ui.Text(number <= 9 ? "Ctrl " + number : "", 10, "Muted");
        key.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        side.Children.Add(key);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var pin = Small(item.Pinned ? "\uE77A" : "\uE718", item.Pinned ? "Unpin" : "Pin", () => TogglePin(item));
        if (item.Pinned) pin.SetResourceReference(Control.ForegroundProperty, "Accent");
        actions.Children.Add(pin);
        actions.Children.Add(Small("\uE74D", "Delete", () => Remove(new[] { item })));
        side.Children.Add(actions);
        grid.Children.Add(side);

        // Pin and delete appear on the card under the mouse; a pinned card keeps its pin in view.
        if (!item.Pinned)
        {
            var style = new Style(typeof(StackPanel));
            style.Setters.Add(new Setter(VisibilityProperty, Visibility.Hidden));
            var hover = new DataTrigger { Binding = new System.Windows.Data.Binding("IsMouseOver") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) }, Value = true };
            hover.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible));
            style.Triggers.Add(hover);
            actions.Style = style;
        }

        var card = new ListBoxItem { Content = grid, Tag = item };
        card.SetResourceReference(StyleProperty, "PanelCard");
        System.Windows.Automation.AutomationProperties.SetName(card, item.Preview);
        return card;
    }

    private static Button Small(string glyph, string name, Action click)
    {
        var button = Ui.Button(glyph, null, click, name);
        button.Background = Brushes.Transparent;
        button.Padding = new Thickness(5);
        button.MinHeight = 28;
        button.Margin = new Thickness(0);
        button.Focusable = false;
        return button;
    }

    /// <summary>Cards slide in one after another.</summary>
    private static void SlideIn(UIElement card, int index)
    {
        if (!SystemParameters.ClientAreaAnimation || index > 7) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var delay = TimeSpan.FromMilliseconds(28 * index);
        var time = TimeSpan.FromMilliseconds(220);
        var move = new TranslateTransform(28, 0);
        card.RenderTransform = move;
        card.Opacity = 0;
        card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { BeginTime = delay, EasingFunction = ease });
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(28, 0, time) { BeginTime = delay, EasingFunction = ease });
    }

    private static void SlideOut(UIElement card, Action done)
    {
        if (!SystemParameters.ClientAreaAnimation) { done(); return; }
        var time = TimeSpan.FromMilliseconds(160);
        var move = new TranslateTransform();
        card.RenderTransform = move;
        var fade = new DoubleAnimation(0, time);
        fade.Completed += (_, _) => done();
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-60, time));
        card.BeginAnimation(OpacityProperty, fade);
    }
}
