using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace BlankLink.Client;

internal enum LinkPhase { Idle, Starting, Running, Testing }

internal static class Motion
{
    internal static void Ease(UIElement control, DependencyProperty property, double from, double to, int ms)
    {
        control.BeginAnimation(property,null);
        if (!SystemParameters.ClientAreaAnimation) return;
        var transition = new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(transition,40);
        control.BeginAnimation(property,transition);
    }
}
