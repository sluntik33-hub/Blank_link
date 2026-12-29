using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

// The two original refraction passes are split into individual ray-traced
// quartz pieces. Hit testing uses the visible facets, including after drift.
public sealed class PrismField : Canvas
{
    sealed class Facet
    {
        internal readonly Image Face;
        internal readonly CrystalSpec Model;
        internal readonly ScaleTransform Growth=new();
        internal readonly byte[] Mask;
        internal readonly int Width,Height;
        internal bool Available=true;
        internal Facet(int id,bool rgb)
        {
            Model=CrystalSpec.All[id];
            var source=LivingArt.Read("Crystal"+id+(rgb?"Rgb":""));
            Width=source.PixelWidth;Height=source.PixelHeight;
            var bgra=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            var pixels=new byte[Width*Height*4];bgra.CopyPixels(pixels,Width*4,0);
            Mask=new byte[Width*Height];
            for(int i=0;i<Mask.Length;i++)Mask[i]=pixels[i*4+3];
            int x=Math.Max(0,320+Model.X-Model.Radius),y=Math.Max(0,215+Model.Y-Model.Radius);
            Face=new Image{Source=source,Width=Width*.5,Height=Height*.5,Stretch=Stretch.Fill,
                RenderTransform=Growth,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(Face,BitmapScalingMode.Linear);
            SetLeft(Face,x);SetTop(Face,y);
            double a=Model.Yaw*Math.PI/180, depth=Model.Length>65?Model.Length*.37:0;
            Growth.CenterX=320+Model.X-x-Math.Cos(a)*depth;
            Growth.CenterY=215+Model.Y-y-Math.Sin(a)*depth;
        }

        internal bool Contains(Point p)
        {
            int x=(int)Math.Floor(2*p.X),y=(int)Math.Floor(2*p.Y);
            return (uint)x<(uint)Width && (uint)y<(uint)Height && Mask[y*Width+x]>65;
        }
    }

    sealed class Flight(Facet facet,Image sprite,RotateTransform turn,ScaleTransform scale,
        TranslateTransform pos,Point home,Vector offset,double angular)
    {
        internal readonly Facet Facet=facet;
        internal readonly Image Sprite=sprite;
        internal readonly RotateTransform Turn=turn;
        internal readonly ScaleTransform Scale=scale;
        internal readonly TranslateTransform Position=pos;
        internal readonly Point Home=home;
        internal readonly Vector Offset=offset;
        internal double Spin=angular;
        internal Vector Velocity;
        internal double Age;
    }

    readonly Canvas far=new(){Width=640,Height=430,RenderTransformOrigin=new(.5,.5)};
    readonly Canvas near=new(){Width=640,Height=430,RenderTransformOrigin=new(.5,.5)};
    readonly List<Facet> facets=[];
    readonly List<Flight> flights=[];
    readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(30)};
    readonly Stopwatch clock=new();
    private Canvas? foreground;
    private Flight? held;
    private bool moving,rgb;
    private double lastTick,lastDrag;
    internal bool Holding=>held!=null;
    internal int Whole=>facets.Count(p=>p.Available);
    internal int InFlight=>flights.Count;
    internal bool ClockRunning=>timer.IsEnabled;

    public PrismField()
    {
        Width=640;Height=430;
        Background=Brushes.Transparent;
        Children.Add(far);Children.Add(near);
        timer.Tick+=(_,_)=>{
            double now=clock.Elapsed.TotalSeconds;
            Advance(Math.Clamp(now-lastTick,.001,.05));
            lastTick=now;
        };
        Unloaded+=(_,_)=>Stop();
    }

    private static void Motion(Canvas group,double depth,bool enabled)
    {
        if(group.RenderTransform is TransformGroup old)
        {
            ((RotateTransform)old.Children[0]).BeginAnimation(RotateTransform.AngleProperty,null);
            ((TranslateTransform)old.Children[1]).BeginAnimation(TranslateTransform.YProperty,null);
        }
        if(!enabled){group.RenderTransform=Transform.Identity;return;}
        var turn=new RotateTransform();
        var drift=new TranslateTransform();
        group.RenderTransform=new TransformGroup{Children={turn,drift}};
        static DoubleAnimation Tide(double range,double seconds,double delay)
        {
            var a=new DoubleAnimation(-range,range,TimeSpan.FromSeconds(seconds))
                {AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-delay),
                 EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            Timeline.SetDesiredFrameRate(a,24);
            return a;
        }
        turn.BeginAnimation(RotateTransform.AngleProperty,Tide(2.8*depth,5.1,1.9));
        drift.BeginAnimation(TranslateTransform.YProperty,Tide(6.8*depth,3.8,.69));
    }

    internal void Present(Canvas loose,bool show,bool rainbow,bool animate)
    {
        foreground=loose;
        Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(!show || (facets.Count!=0 && rgb!=rainbow))
        {
            Stop();
            far.Children.Clear();near.Children.Clear();facets.Clear();
        }
        if(!show)return;
        if(facets.Count==0)
        {
            rgb=rainbow;
            for(int i=CrystalSpec.All.Length-1;i>=0;i--)
            {
                var facet=new Facet(i,rgb);
                facets.Add(facet);
                (i<CrystalSpec.Far.Length?far:near).Children.Add(facet.Face);
            }
            facets.Reverse();
            var back=facets.GetRange(0,CrystalSpec.Far.Length);
            facets.RemoveRange(0,back.Count);
            facets.AddRange(back);
        }
        if(animate==moving)return;
        if(!animate){Stop();return;}
        moving=true;
        Motion(far,-.63,true);Motion(near,1.14,true);
    }

    private Facet? Pick(Point p)
    {
        if(!moving||!IsVisible||(p-new Point(320,215)).LengthSquared<102*102)return null;
        foreach(var g in facets)
            if(g.Available && g.Contains(TranslatePoint(p,g.Face)))return g;
        return null;
    }

    internal bool Detach(Point p)
    {
        if(held!=null||foreground==null||Pick(p) is not {} g)return false;
        Vector delta=new(g.Face.Width/2,g.Face.Height/2);
        Point center=g.Face.TranslatePoint(new Point(delta.X,delta.Y),this);
        double angle=(g.Face.Parent as Canvas)?.RenderTransform is TransformGroup gt ?
            ((RotateTransform)gt.Children[0]).Angle:0;
        var turn=new RotateTransform(angle);
        var scale=new ScaleTransform();
        var shift=new TranslateTransform(center.X,center.Y);
        var sprite=new Image{Source=g.Face.Source,Width=g.Face.Width,Height=g.Face.Height,
            Stretch=Stretch.Fill,RenderTransformOrigin=new(.5,.5),IsHitTestVisible=false,
            RenderTransform=new TransformGroup{Children={scale,turn,shift}}};
        SetLeft(sprite,-delta.X);SetTop(sprite,-delta.Y);
        foreground.Children.Add(sprite);
        g.Face.Opacity=0;g.Available=false;
        held=new(g,sprite,turn,scale,shift,center,center-p,g.Model.X>0?82:-82);
        flights.Add(held);
        timer.Interval=TimeSpan.FromMilliseconds(15);
        if(!timer.IsEnabled && moving)
        {
            clock.Restart();lastTick=0;
            timer.Start();
        }
        lastDrag=clock.Elapsed.TotalSeconds;
        Cursor=Cursors.Hand;
        return true;
    }

    internal void DragTo(Point p,double delta)
    {
        if(held is not {} f)return;
        var target=p+f.Offset;
        var movement=target-new Point(f.Position.X,f.Position.Y);
        var speed=movement/Math.Clamp(delta,.008,.075);
        if(speed.Length>1100)speed*=1100/speed.Length;
        f.Velocity=.48*f.Velocity+.52*speed;
        f.Position.X=target.X;f.Position.Y=target.Y;
        f.Spin=Math.Clamp(f.Spin*.7+f.Velocity.X*.25,-380,380);
        f.Turn.Angle+=movement.X*.13-movement.Y*.065;
    }

    internal void ReleaseFacet()
    {
        if(held is not {} f)return;
        held=null;
        timer.Interval=TimeSpan.FromMilliseconds(30);
        if(clock.Elapsed.TotalSeconds-lastDrag>.10)f.Velocity=default;
        if(f.Velocity.Length<34)
        {
            double a=f.Facet.Model.Yaw*Math.PI/180;
            f.Velocity=new Vector(125*Math.Cos(a),110*Math.Sin(a)-50);
        }
        f.Age=0;
        if(!moving)Restore(f);
    }

    private void Restore(Flight f)
    {
        foreground?.Children.Remove(f.Sprite);
        f.Facet.Available=true;
        f.Facet.Face.Opacity=1;
        f.Facet.Growth.ScaleX=f.Facet.Growth.ScaleY=1;
        flights.Remove(f);
    }

    internal void Advance(double dt)
    {
        for(int i=flights.Count-1;i>=0;i--)
        {
            var f=flights[i];
            if(f==held)
            {
                f.Scale.ScaleX=f.Scale.ScaleY=Math.Min(1.075,f.Scale.ScaleX+dt*.72);
                continue;
            }
            f.Age+=dt;
            // A thrown piece keeps its release momentum, with drag and gravity.
            f.Velocity*=Math.Exp(-dt*1.1);
            f.Velocity.Y+=dt*565;
            f.Position.X+=dt*f.Velocity.X;
            f.Position.Y+=dt*f.Velocity.Y;
            f.Turn.Angle+=dt*f.Spin;
            double fade=1-ParticleModel.Smooth(.22f,.86f,(float)f.Age);
            f.Scale.ScaleX=f.Scale.ScaleY=.78+.29*fade;
            f.Sprite.Opacity=fade;
            if(fade==0&&f.Sprite.Parent!=null)foreground?.Children.Remove(f.Sprite);
            float growth=ParticleModel.Smooth(.46f,1.85f,(float)f.Age);
            f.Facet.Growth.ScaleX=f.Facet.Growth.ScaleY=Math.Max(.001,growth);
            f.Facet.Face.Opacity=Math.Min(1,growth*4);
            if(growth>=1)Restore(f);
        }
        if(flights.Count==0){timer.Stop();clock.Stop();}
    }

    private void Stop()
    {
        held=null;
        if(IsMouseCaptured)ReleaseMouseCapture();
        while(flights.Count>0)Restore(flights[^1]);
        timer.Stop();clock.Stop();Cursor=null;
        if(moving){Motion(far,0,false);Motion(near,0,false);}
        moving=false;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if(!Detach(e.GetPosition(this)))return;
        if(!CaptureMouse())ReleaseFacet();
        e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p=e.GetPosition(this);
        if(held!=null)
        {
            double now=clock.Elapsed.TotalSeconds;
            DragTo(p,now-lastDrag);
            lastDrag=now;
        }
        else Cursor=Pick(p)!=null?Cursors.Hand:null;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(held==null)return;
        ReleaseFacet();ReleaseMouseCapture();e.Handled=true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){ReleaseFacet();base.OnLostMouseCapture(e);}
}
