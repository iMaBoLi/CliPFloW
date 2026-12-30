using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ClipFlow.Views;

/// <summary>Short entrance motion. Off when Windows animations are turned off.</summary>
internal static class Motion
{
    public static void Enter(UIElement element, double rise = 8, int milliseconds = 170)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var time = TimeSpan.FromMilliseconds(milliseconds);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
        if (rise == 0) return;
        var move = new TranslateTransform();
        element.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(rise, 0, time) { EasingFunction = ease });
    }
}
