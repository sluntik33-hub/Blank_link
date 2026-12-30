namespace BlankLink.Client;

// A single score drives the live WPF drawing and the After Effects keyframes.
// All sprite positions refer to the centre, in logical screen pixels.
internal static class IntroScore
{
    internal const double Duration = 1.90;
    internal const double Handoff = 1.84;
    internal const int Fps = 60;
    internal static readonly string[] Names =
        ["Halo","Back","Stem","Weave","Sweep","Glint","Word"];
    internal readonly record struct Pose(double X, double Y, double Width, double Height, double Alpha, double Angle = 0);
    static double Unit(double x) => Math.Clamp(x,0,1);
    static double Ramp(double t,double a,double b) => Unit((t-a)/(b-a));
    static double Ease(double x) => 1-Math.Pow(1-x,4);
    static double Blend(double x) => x*x*x*(10+x*(-15+6*x));
    internal static double Background(double t) => 1-Blend(Ramp(t,1.42,Handoff));

    internal static void Compose(double t,double width,double height,double iconX,double iconY,
                                 Span<Pose> poses,bool dock = true)
    {
        double join = dock ? Blend(Ramp(t,1.31,Handoff-.025)) : 0;
        // A single frame switches ownership at exactly the same bounds.
        // Overlapping fades on two moving copies leave a double image.
        double alpha = dock && t>=Handoff ? 0 : 1;
        double size = Math.Clamp(Math.Min(width/5.5,height*.226),112,216);
        double k = size/172;
        double x = width*.5 + (iconX-width*.5)*join;
        double y = (height*.5-29*k)*(1-join)+iconY*join-28*k*4*join*(1-join);
        double s = (size*(1-join)+(39*198/256d)*join)*(1+.11*(1-Ease(Ramp(t,0,.92))));
        double b = Ease(Ramp(t,0,.79)), l = Ease(Ramp(t,.095,.85));
        double w = Ease(Ramp(t,.37,.93)), name = Ease(Ramp(t,.45,1.05));
        double sweep = Ramp(t,.53,1.235);
        double sparkle = Math.Pow(Math.Sin(Math.PI*Ramp(t,.742,1.095)),6);
        double wordAlpha = dock ? 1-Blend(Ramp(t,1.29,1.615)) : 1;
        double halo = (.47+.53*Blend(Ramp(t,0,.90)))*(1-join);
        poses[0] = new(width*.5,height*.5-20*k,770*k,570*k,halo);
        poses[1] = new(x-139*k*(1-b),y-37*k*(1-b),s,s,alpha*Ramp(t,0,.23),-13*(1-b));
        poses[2] = new(x+57*k*(1-l),y+138*k*(1-l),s,s,alpha*Ramp(t,.095,.343),9*(1-l));
        poses[3] = new(x+100*k*(1-w),y+6*k*(1-w),s,s,alpha*Ramp(t,.37,.606),-7*(1-w));
        poses[4] = new(x,y,s,s,.94*Math.Sin(Math.PI*sweep),0);
        poses[5] = new(x+.051*s,y-.005*s,s*.46,s*.46,sparkle*.95,-13);
        poses[6] = new(width*.5,height*.5+(92+16*(1-name))*k,211*k,38*k,
            wordAlpha*Blend(Ramp(t,.425,.812)));
    }

    // Centre of the diagonal specular reflection in sprite coordinates.
    internal static double Shine(double t) => -.48 + 1.98*Ramp(t,.53,1.235);
}
