using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ClipFlow.Views;

internal static class Anim
{
    private static bool On => SystemParameters.ClientAreaAnimation;

    /// <summary>Grows into place from slightly smaller.</summary>
    public static void Pop(FrameworkElement element, double from = 0.95, int milliseconds = 220)
    {
        if (!On) return;
        var scale = new ScaleTransform(1, 1);
        element.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        element.RenderTransform = scale;
        var grow = new DoubleAnimation(from, 1, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
    }

    /// <summary>Slides an element out to the side, then runs the action.</summary>
    public static void Leave(FrameworkElement element, Action done)
    {
        if (!On) { done(); return; }
        var move = new TranslateTransform();
        element.RenderTransform = move;
        var time = TimeSpan.FromMilliseconds(160);
        var fade = new DoubleAnimation(0, time);
        fade.Completed += (_, _) => done();
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(80, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
