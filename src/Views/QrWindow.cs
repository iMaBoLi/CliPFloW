using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace ClipFlow.Views;

/// <summary>Shows a text as a QR code, to hand it to a phone without any network.</summary>
public sealed class QrWindow : ThemedWindow
{
    /// <summary>Beyond this a code gets too dense for a phone camera.</summary>
    public const int MaxLength = 1000;

    public QrWindow(string text)
    {
        Title = "QR code";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(new PngByteQRCode(data).GetGraphic(8));
        image.EndInit();
        var picture = new Image { Source = image, Width = 320, Height = 320 };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
        Content = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(16), Margin = new Thickness(20), Padding = new Thickness(8), Child = picture };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
    }
}
