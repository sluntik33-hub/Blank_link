using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static System.Math;
using static BlankLink.Client.Palette;
using static BlankLink.Client.Trajectories;

namespace BlankLink.Client;

// Retained WPF scene. Crops, refraction, metallic surfaces and mountains are
// baked at release time. No frame timer and no animation of layout properties.
public sealed partial class LivingArt : Canvas
{
    private readonly List<Track> tracks=[];
    private VisualStyle? loaded;
    private Edition theme;
    private double rate;
    private sealed record Track(IAnimatable Target, DependencyProperty Property, AnimationTimeline Curve)
    {
        internal AnimationClock? Clock;
        public void Run(double speed)
        {
            if(Clock is not null && speed>0)
            {
                Clock.Controller!.SpeedRatio=speed;
                return;
            }
            if(Clock is not null)
            {
                Clock.Controller?.Remove();
                Target.ApplyAnimationClock(Property,null);
                Clock=null;
            }
            if(speed<=0)return;
            Clock=Curve.CreateClock();
            Clock.Controller!.SpeedRatio=speed;
            Target.ApplyAnimationClock(Property,Clock,HandoffBehavior.SnapshotAndReplace);
        }
    }

    private void Add(IAnimatable target,DependencyProperty property,AnimationTimeline curve,double seconds,double delay=0,bool reverse=false)
    {
        curve.Duration=TimeSpan.FromSeconds(seconds);
        curve.RepeatBehavior=RepeatBehavior.Forever;
        curve.AutoReverse=reverse;
        curve.BeginTime=TimeSpan.FromSeconds(-delay*seconds);
        Timeline.SetDesiredFrameRate(curve,24);
        tracks.Add(new(target,property,curve));
    }

    private void Tide(IAnimatable item,DependencyProperty key,double min,double max,double seconds,double shift=0)
        =>Add(item,key,new DoubleAnimation
        {
            From=min,To=max,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        },seconds,shift,true);

    internal static BitmapSource Read(string name)
    {
        // Only names from the local style enum reach this resource lookup.
        var uri=new Uri("pack://application:,,,/Art/"+name+".png",UriKind.Absolute);
        using var input=Application.GetResourceStream(uri).Stream;
        var frame=BitmapFrame.Create(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }

    private Image Layer(string name)
    {
        var image=new Image{Source=Read(name),Width=640,Height=430,Stretch=Stretch.Fill,RenderTransformOrigin=new(.5,.5)};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.Linear);
        Children.Add(image);
        return image;
    }

    private static RadialGradientBrush Spark(string tint, double intensity=1)
    {
        var brush=new RadialGradientBrush{Opacity=intensity};
        brush.GradientStops.Add(new GradientStop(Colors.White,0));
        brush.GradientStops.Add(new GradientStop(Colors.White,.115));
        brush.GradientStops.Add(new GradientStop(ColorOf(tint),.24));
        brush.GradientStops.Add(new GradientStop(ColorOf("44"+tint),.58));
        brush.GradientStops.Add(new GradientStop(ColorOf("00"+tint),1));
        brush.Freeze();
        return brush;
    }

    private void Beacon(double x,double y,string tint,double w,double h,double seconds,double shift)
    {
        var e=new Ellipse{Width=w,Height=h,Fill=Spark(tint),Opacity=.59};
        SetLeft(e,x+320-w*.5); SetTop(e,y+215-h*.5);
        Children.Add(e);
        Tide(e,OpacityProperty,.04,.96,seconds,shift);
    }

    private void RunLine(IEnumerable<Point> points,string color,double seconds,double at,double size,double length,bool loop=false)
    {
        var p=points.ToArray();
        var g=new PathGeometry([new PathFigure(p[0],[new PolyLineSegment(p.Skip(1),true)],false)]);
        g.Freeze();
        g.GetPointAtFractionLength(at,out Point first,out Point tangent);
        var m=Matrix.Identity;
        m.Rotate(Atan2(tangent.Y,tangent.X)*180/PI);
        m.Translate(first.X,first.Y);
        var transform=new MatrixTransform(m);
        var spark=new Canvas{Width=1,Height=1,RenderTransform=transform};
        SetLeft(spark,320); SetTop(spark,215);
        var tail=new LinearGradientBrush(ColorOf("00"+color),Colors.White,0);
        tail.GradientStops.Add(new GradientStop(ColorOf("A0"+color),.77));
        var streak=new Ellipse{Width=length,Height=size*.14,Fill=tail};
        SetLeft(streak,-length);SetTop(streak,-size*.07);
        var glow=new Ellipse{Width=size,Height=size,Fill=Spark(color)};
        SetLeft(glow,-size*.5);SetTop(glow,-size*.5);
        spark.Children.Add(streak);
        spark.Children.Add(glow);
        Children.Add(spark);
        Add(transform,MatrixTransform.MatrixProperty,
            new MatrixAnimationUsingPath{PathGeometry=g,DoesRotateWithTangent=true},seconds,at);
        if(loop)return;
        Add(spark,OpacityProperty,new DoubleAnimationUsingKeyFrames
        {
            KeyFrames={
                new LinearDoubleKeyFrame(0,KeyTime.FromPercent(0)),
                new LinearDoubleKeyFrame(1,KeyTime.FromPercent(.15)),
                new LinearDoubleKeyFrame(1,KeyTime.FromPercent(.85)),
                new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1))
            }
        },seconds,at);
    }

    private void Compose(VisualStyle style)
    {
        if(style==VisualStyle.Asteroids)return;
        bool rgb=theme==Edition.Rgb;
        string extra=rgb?"Rgb":"";
        Layer(style+(theme==Edition.Light?"Day":extra));
        switch(style)
        {
            case VisualStyle.Orbit:
                foreach(var (a,b,sec,pos,diameter) in new[]{
                    (276,119,9.0,.429,22d),(245,102,7.6,.894,16d),(176,154,11.3,.118,18d)})
                    RunLine(Enumerable.Range(0,241).Select(j=>Ring(j*Tau/240,a,b)),"6DD9FF",sec,pos,diameter,29,true);
                Beacon(-90,-77,"D1F8FF",104,8,2.23,.47);
                break;
            case VisualStyle.Circuit:
                for(int i=0;i<8;i++)
                {
                    var trace=Wire(i);
                    var prev=trace[^2];
                    var end=trace[^1];
                    double f=.0;
                    while(f<1 && (prev+(end-prev)*f-new Point()).Length>143)f+=.025;
                    trace[^1]=prev+(end-prev)*f;
                    RunLine(trace,rgb&&i>=4?"69ECFF":"FFAC4B",2.32+.31*(i%3),(.11+.369*i)%1,15,20);
                }
                break;
            case VisualStyle.Prism:
                Beacon(-145,48,"FF82F2",34,27,1.43,.162);
                Beacon(137,-82,"A5F1FF",42,28,2.04,1.1);
                Beacon(73,-143,"F6BEFF",22,28,1.89,.67);
                break;
            case VisualStyle.Polar:
                var sky=Layer("Curtain"+extra);
                var drift=new TranslateTransform();
                var span=new ScaleTransform();
                sky.RenderTransform=new TransformGroup{Children={span,drift}};
                Tide(drift,TranslateTransform.XProperty,-17,18,6.5,.4);
                Tide(span,ScaleTransform.ScaleXProperty,.968,1.053,4.7,.3);
                Tide(span,ScaleTransform.ScaleYProperty,.94,1.085,5.42,.61);
                Tide(sky,OpacityProperty,.68,1,3.26,.36);
                Beacon(-170,117,"90EBFF",56,2,2.34,.74);
                Beacon(42,153,"6AF8FF",114,2.4,1.98,.16);
                Beacon(174,-107,"AEFBFF",17,17,2.31,.45);
                break;
            case VisualStyle.Flow:
                for(int i=0;i<6;i++)
                {
                    int row=i%3;
                    double f=i<3?-.2826:.4348;
                    var curve=Enumerable.Range(0,161).Select(j=>Fibre(.044+.912*j/160,row,f)).ToArray();
                    if(row==1)Array.Reverse(curve);
                    RunLine(curve,row==1?"CB93FF":row==0?"FFB586":"FF6ABA",4.4+.34*i,(.16+i*.439)%1,20,28);
                }
                break;
        }
    }

    internal void ReleaseLayers()
    {
        if (loaded == null) return;
        foreach (var item in tracks) item.Run(0);
        tracks.Clear();
        Children.Clear();
        loaded = null;
        rate = 0;
    }

    internal void Update(VisualStyle style,Edition edition,LinkPhase phase,bool animate)
    {
        double next=!animate?0:phase switch{LinkPhase.Idle=>1,LinkPhase.Running=>1.35,_=>1.64};
        if(style==loaded && rate==next && theme==edition)return;
        if(style!=loaded || theme!=edition)
        {
            theme=edition;
            ReleaseLayers();
            Compose(style);
            loaded=style;
        }
        foreach(var item in tracks)item.Run(next);
        rate=next;
    }
}
