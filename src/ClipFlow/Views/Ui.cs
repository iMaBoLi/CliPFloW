using System.Windows;
using System.Windows.Controls;

namespace ClipFlow.Views;

/// <summary>Small builders so code-made controls look like the XAML ones.</summary>
internal static class Ui
{
    public static TextBlock Icon(string glyph, double size = 16)
    {
        var block = new TextBlock { Text = glyph, FontSize = size };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
        block.FontSize = size;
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

    public static Button Button(string glyph, string? label, Action click, string? tooltip = null, bool accent = false)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Icon(glyph, 15));
        if (label != null) panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = panel, ToolTip = tooltip ?? label };
        System.Windows.Automation.AutomationProperties.SetName(button, tooltip ?? label ?? "");
        if (accent) button.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
        button.Click += (_, _) => click();
        return button;
    }
}
