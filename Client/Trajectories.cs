using System.Windows;
using static System.Math;
namespace BlankLink.Client;

// Curves in artwork space, centred at the button. The offline renderer and the
// WPF motion layers share these points so a marker follows the printed trace.
internal static class Trajectories
{
    internal const double Tilt = -0.293;
    internal static Point Ring(double t, double radius, double minor)
    {
        double u=radius*Cos(t),v=minor*Sin(t);
        return new(u*Cos(Tilt)-v*Sin(Tilt),u*Sin(Tilt)+v*Cos(Tilt));
    }
    internal static Point[] Wire(int lane)
    {
        Point[] p = (lane%4) switch
        {
            0 => [new(-303,-84), new(-233,-84),new(-204,-55),new(-151,-55),new(-102,-6)],
            1 => [new(-224,-160),new(-188,-160),new(-126,-98),new(-94,-98),new(-66,-70)],
            2 => [new(-286,53),new(-221,53),new(-186,18),new(-104,18)],
            _ => [new(-257,143),new(-214,143),new(-147,76),new(-94,76),new(-72,54)]
        };
        return lane<4 ? p : p.Select(v=>new Point(-v.X,-v.Y)).ToArray();
    }
    internal static Point Fibre(double t,int row,double f)
    {
        double x=-331+662*t;
        double y=row switch
        {
            0=>-94*Sin(2*PI*(t-.5)) + 48*Sin(4*PI*t+.83) - 25 +
                f*(36*Sin(3*PI*t-1.42)+13) + 10*f*f*Cos(t*4*PI),
            1=>116*Cos(2*PI*(t-.49))+16*Sin(6*PI*t-1.2)+10 +
                f*(21+36*Cos(t*PI*3.1)) + f*f*14,
            _=>-91*Cos(2*PI*(t-.46)) + 49*Sin(4*PI*t-1.2)+18 +
                f*(19+27*Sin(t*PI*4.8+.16))
        };
        return new Point(x,y);
    }
}
