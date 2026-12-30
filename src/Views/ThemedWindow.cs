using System.Windows;
using System.Windows.Media;

namespace ClipFlow.Views;

/// <summary>Shared window look: theme colors, acrylic backdrop, left-to-right layout.</summary>
public class ThemedWindow : Window
{
    public ThemedWindow()
    {
        FlowDirection = System.Windows.FlowDirection.LeftToRight;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Fg");
        SetResourceReference(FontFamilyProperty, "UiFont");
        FontSize = 14;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/clipflow.ico"));
        SourceInitialized += (_, _) => Services.ThemeService.ApplyBackdrop(this);
        // Every window and panel eases in each time it is shown.
        IsVisibleChanged += (_, _) => { if (IsVisible && Content is UIElement content) Motion.Enter(content); };
    }
}
