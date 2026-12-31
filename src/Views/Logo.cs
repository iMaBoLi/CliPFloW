using System.Windows;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;

namespace ClipFlow.Views;

/// <summary>The mark: two sheets with their shared part cut out.</summary>
internal static class Logo
{
    public static Path Create(double size)
    {
        var shape = new CombinedGeometry(GeometryCombineMode.Xor,
            new RectangleGeometry(new Rect(0, 0, 178, 178), 38, 38),
            new RectangleGeometry(new Rect(66, 66, 178, 178), 38, 38));
        var path = new Path { Data = shape, Stretch = Stretch.Uniform, Width = size, Height = size };
        path.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Primary");
        return path;
    }
}
