using System.Windows;
using System.Windows.Controls;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipFlow.Views;

/// <summary>Builders for the shared components. Their look lives in Themes/Styles.xaml.</summary>
internal static class Ui
{
    public static TextBlock Icon(string glyph, double size = 16, string? brush = null)
    {
        var block = new TextBlock { Text = glyph };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
        block.FontSize = size;
        if (brush != null) block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    public static TextBlock Text(string text, double size = 14, string brush = "Fg", bool bold = false)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    /// <summary>A page or section heading.</summary>
    public static TextBlock Title(string text, double size = 22)
    {
        var block = Text(text, size, "Fg", true);
        block.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        return block;
    }

    public static Button Button(string glyph, string? label, Action click, string? tooltip = null, bool accent = false, string? style = null)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Icon(glyph, 15));
        if (label != null) panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = panel, ToolTip = tooltip ?? label };
        System.Windows.Automation.AutomationProperties.SetName(button, tooltip ?? label ?? "");
        if (accent) style = "AccentButton";
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>A full-width row: icon, label and, on the right, a key hint or count.</summary>
    public static Button Row(string glyph, string label, string hint, Action click, string? glyphBrush = null)
    {
        var panel = new DockPanel();
        var icon = Icon(glyph, 15, glyphBrush);
        icon.Width = 22;
        DockPanel.SetDock(icon, Dock.Left);
        panel.Children.Add(icon);
        var side = Text(hint, 11.5, "Muted");
        side.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(side, Dock.Right);
        panel.Children.Add(side);
        var name = new TextBlock { Text = label, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        panel.Children.Add(name);
        var button = new Button { Content = panel };
        System.Windows.Automation.AutomationProperties.SetName(button, label);
        button.SetResourceReference(FrameworkElement.StyleProperty, "Row");
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>Shows the wait cursor while a slow operation runs.</summary>
    public static T Busy<T>(Func<T> work)
    {
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try { return work(); }
        finally { System.Windows.Input.Mouse.OverrideCursor = null; }
    }

    public static void Busy(Action work) => Busy(() => { work(); return true; });

    public static ContextMenu Menu() => new() { FlowDirection = System.Windows.FlowDirection.LeftToRight };

    public static void Entry(ContextMenu menu, string glyph, string title, Action click, string keys = "")
    {
        var entry = new MenuItem { Header = title, Icon = Icon(glyph), InputGestureText = keys };
        entry.Click += (_, _) => click();
        menu.Items.Add(entry);
    }

    public static T Docked<T>(this DockPanel panel, T child, Dock dock) where T : UIElement
    {
        DockPanel.SetDock(child, dock);
        panel.Children.Add(child);
        return child;
    }

    public static T Fill<T>(this Panel panel, T child) where T : UIElement
    {
        panel.Children.Add(child);
        return child;
    }

    public static Border Card(UIElement child, double padding = 16)
    {
        var card = new Border { Child = child, Padding = new Thickness(padding), CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 0, 12) };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        return card;
    }

    public static ScrollViewer Scroll(UIElement content) =>
        new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };

    public static UIElement Empty(string glyph, string title, string advice)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(24), IsHitTestVisible = false };
        panel.Children.Add(Icon(glyph, 40, "Muted"));
        var head = Title(title, 16);
        head.HorizontalAlignment = HorizontalAlignment.Center;
        head.Margin = new Thickness(0, 12, 0, 4);
        panel.Children.Add(head);
        var body = Text(advice, 12.5, "Muted");
        body.TextAlignment = TextAlignment.Center;
        body.MaxWidth = 280;
        panel.Children.Add(body);
        return panel;
    }
}
