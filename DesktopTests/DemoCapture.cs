using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Numerics;
using System.IO;

namespace BlankLink.Client;

// A deterministic preview inside the test assembly. Render the WPF design view
// only. Desktop contents, real accounts and the network engine are not used.
public sealed partial class SceneView
{
    internal void FilmFrame(AgentFrame f,byte[] pixels)=>DisplayFrame(f.Width,f.Height,pixels);
}

internal sealed class DemoCapture : IDisposable
{
    internal const int Rate=30;
    readonly Process encoder;
    readonly byte[] pixels;
    readonly RenderTargetBitmap surface;
    readonly DrawingVisual pointer=new();
    readonly Geometry shape=Geometry.Parse("M0,0 L1,19 L5.3,15 L8.6,22 L12.5,20 L9,13 L15.6,13 Z");
    readonly Pen outline=new(Brushes.Black,1.35){LineJoin=PenLineJoin.Round};
    readonly FrameworkElement view;
    readonly int w,h;
    int tick=100;
    internal Point Cursor;
    internal bool Down;
    internal int Count;
    internal DemoCapture(FrameworkElement content,string tool,string path)
    {
        view=content;
        content.UpdateLayout();
        w=(int)content.ActualWidth;h=(int)content.ActualHeight;
        surface=new(w,h,96,96,PixelFormats.Pbgra32);
        pixels=new byte[w*h*4];
        if(!Path.IsPathFullyQualified(tool)||!File.Exists(tool)||!Path.GetFileName(tool).StartsWith("ffmpeg",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Pass an absolute path to the ffmpeg binary.");
        var start=new ProcessStartInfo(tool){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true
        };
        foreach(string arg in new[]{"-nostdin","-loglevel","error","-n","-f","rawvideo","-pix_fmt","bgra",
            "-video_size",w+"x"+h,"-framerate",Rate.ToString(),"-i","pipe:0","-an","-c:v","libx264",
            "-preset","veryfast","-crf","15","-pix_fmt","yuv420p","-threads","4","-movflags","+faststart",Path.GetFullPath(path)})
            start.ArgumentList.Add(arg);
        encoder=Process.Start(start)??throw new InvalidOperationException("FFmpeg");
    }

    internal void Press(){tick=0;Down=true;}
    internal void Release()=>Down=false;
    internal void Shot()
    {
        view.UpdateLayout();
        using(var dc=pointer.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(Cursor.X,Cursor.Y));
            if(tick<10)
            {
                double d=tick/10.0;
                dc.PushOpacity(.83*(1-d));
                dc.DrawEllipse(null,new Pen(Brushes.White,1.8),new(),6+16*d,6+16*d);
                dc.Pop();
            }
            if(Down)dc.PushTransform(new ScaleTransform(.84,.84));
            dc.DrawGeometry(Down?Brushes.LightSkyBlue:Brushes.White,outline,shape);
            if(Down)dc.Pop();
            dc.Pop();
        }
        surface.Clear();
        surface.Render(view);
        surface.Render(pointer);
        surface.CopyPixels(pixels,w*4,0);
        encoder.StandardInput.BaseStream.Write(pixels);
        tick++;Count++;
    }

    public void Dispose()
    {
        encoder.StandardInput.Close();
        encoder.WaitForExit();
        int result=encoder.ExitCode;
        encoder.Dispose();
        if(result!=0)throw new IOException($"Encoder exit {result}");
        Console.WriteLine($"Frames {Count} · {w}x{h} · {Rate} fps");
    }
}

public partial class MainWindow
{
    internal void Record(string tool,string path)
    {
        const float dt=1f/DemoCapture.Rate;
        var view=(FrameworkElement)Content;
        OpenSettings(true);
        SceneBox.SelectedIndex=(int)VisualStyle.Asteroids;
        OpenSettings(false);
        view.UpdateLayout();
        using var film=new DemoCapture(view,tool,path);
        static double Ease(double t)=>t*t*(3-2*t);
        static Point To(Point a,Point b,double t,double bow=0)=>a+(b-a)*t+new System.Windows.Vector(0,bow*Math.Sin(t*Math.PI));
        Point On(FrameworkElement item,double x,double y)=>item.TranslatePoint(new Point(x,y),view);
        Point Center(FrameworkElement item)=>On(item,item.ActualWidth/2,item.ActualHeight/2);
        Point Option(int i)=>Center((FrameworkElement)SceneBox.ItemContainerGenerator.ContainerFromIndex(i));
        void Track(int frames,Point target,Action paint,double bow=0)
        {
            Point start=film.Cursor;
            for(int i=1;i<=frames;i++)
            {
                film.Cursor=To(start,target,Ease((double)i/frames),bow);
                paint();
            }
        }
        void Hold(int frames,Action paint){for(int i=0;i<frames;i++)paint();}
        var orbit=new BeltMotion();
        var orbital=new AgentFrame(1036,696,1.62f,AgentColors.Lunar(edition),AgentMode.Idle,default,false,true,0,dt);
        byte[] sky=new byte[orbital.Width*orbital.Height*4];
        using(var space=new BeltGL())
        {
            void Moon()
            {
                Point p=view.TranslatePoint(film.Cursor,Planet);
                var mp=new Vector2((float)p.X-320,215-(float)p.Y)/BeltFrame.Unit(640,430);
                var state=orbit.Step(dt,mp,p.X is >0 and <640 && p.Y is >0 and <430);
                space.Draw(orbital,state,sky);
                Planet.FilmFrame(orbital,sky);
                film.Shot();
            }
            film.Cursor=new(586,492);
            Hold(19,Moon);
            Track(26,Center(SettingsButton),Moon,-51);
            film.Press();
            Hold(3,Moon);
            OpenSettings(true);view.UpdateLayout();film.Release();
        }
        using(var agent=new ParticleGL(ParticleModel.Create()))
        {
            var motion=new ParticleMotion();
            int aw=(int)(Agent.ActualWidth*1.32),ah=(int)(Agent.ActualHeight*1.32);
            var f=new AgentFrame(aw,ah,1.32f,AgentColors.From(edition,visualStyle),mode,default,true,true,0,dt);
            int pulse=0;
            byte[] cloud=new byte[aw*ah*4];
            void Bust()
            {
                Point p=view.TranslatePoint(film.Cursor,Agent);
                var mp=new Vector2((float)p.X*1.32f-.5f*aw,.521f*ah-(float)p.Y*1.32f)/f.Unit;
                var frame=f with {Pointer=mp,Mode=mode,Pulse=pulse};
                motion.Update(frame);
                agent.Draw(frame,motion,cloud);
                Agent.FilmFrame(frame,cloud);
                film.Shot();
            }
            Track(33,On(Agent,83,115),Bust,-32);
            Track(22,On(Agent,Agent.ActualWidth*.5,Agent.ActualHeight*.32),Bust,27);
            film.Press();pulse++;Hold(4,Bust);film.Release();
            Track(25,On(Agent,Agent.ActualWidth-62,124),Bust,-53);
            Track(20,Center(ShowBackground),Bust,-9);
            film.Press();Hold(3,Bust);film.Release();
            ShowBackground.IsChecked=true;view.UpdateLayout();
        }
        using(var space=new BeltGL())
        {
            float u=BeltFrame.Unit(640,430);
            Vector2 Pointer()
            {
                Point p=view.TranslatePoint(film.Cursor,Planet);
                return new Vector2((float)p.X-320,215-(float)p.Y)/u;
            }
            Point Screen(Vector2 q)=>On(Planet,320+q.X*u,215-q.Y*u);
            void Belt()
            {
                var mp=Pointer();
                if(orbit.Tracking)orbit.Drag(mp,dt);
                var state=orbit.Step(dt,mp,Math.Abs(mp.X)<2.95 && Math.Abs(mp.Y)<1.99);
                space.Draw(orbital,state,sky);
                Planet.FilmFrame(orbital,sky);
                film.Shot();
            }
            var (id,_)=FrontStone(orbit.Frame);
            var stone=BeltModel.Shared.Value.Rocks[id];
            Point Find()=>Screen(BeltFrame.Screen(stone.Center(orbit.Frame)));
            var first=film.Cursor;
            for(int i=1;i<=27;i++)
            {
                film.Cursor=To(first,Find(),Ease(i/27d),-20);
                Belt();
            }
            film.Cursor=Find();
            film.Press();orbit.Press(Pointer());
            if(!orbit.Holding)throw new InvalidOperationException("stone");
            Track(34,Screen(new(-1.72f,.95f)),Belt,-48);
            Hold(8,Belt);
            Track(18,Screen(new(-.05f,.17f)),Belt,-25);
            Hold(8,Belt);
            film.Release();orbit.Release();
            Track(25,Screen(new(-2f,1.35f)),Belt,34);
            film.Press();orbit.Press(Pointer());
            if(orbit.Holding)throw new InvalidOperationException("sky");
            Track(30,Screen(new(-1.15f,-.2f)),Belt);
            Track(25,Screen(new(-1.85f,1.6f)),Belt);
            orbit.Release();film.Release();
            Track(27,Option((int)VisualStyle.Prism),Belt,-24);
            film.Press();Hold(3,Belt);
        }
        SceneBox.SelectedIndex=(int)VisualStyle.Prism;
        view.UpdateLayout();
        Crystals.Present(Loose,true,false,true);
        film.Release();
        void Shards()
        {
            if(Crystals.Holding)Crystals.DragTo(view.TranslatePoint(film.Cursor,Crystals),dt);
            Crystals.Advance(dt);
            film.Shot();
        }
        void Grab(double x,double y)
        {
            Track(20,On(Crystals,x,y),Shards,-32);
            film.Press();
            if(!Crystals.Detach(view.TranslatePoint(film.Cursor,Crystals)))throw new InvalidOperationException("facet");
        }
        Grab(162,213);
        Track(24,On(Crystals,115,74),Shards,-21);
        Hold(5,Shards);
        Track(8,On(Crystals,133,109),Shards);
        Crystals.ReleaseFacet();film.Release();
        Grab(487,189);
        Track(21,On(Crystals,484,83),Shards,-11);
        Track(8,On(Crystals,512,126),Shards);
        Crystals.ReleaseFacet();film.Release();
        Track(26,On(Crystals,585,187),Shards);
        Hold(38,Shards);
        if(Crystals.Whole!=19)throw new InvalidOperationException("growth");
        Track(24,Center(RgbTheme),Shards,51);
        film.Press();RgbTheme.IsChecked=true;view.UpdateLayout();
        Hold(4,Shards);
        film.Release();
        Track(23,Option((int)VisualStyle.Asteroids),Shards,8);
        film.Press();
        SceneBox.SelectedIndex=(int)VisualStyle.Asteroids;
        view.UpdateLayout();
        orbital=orbital with {Colors=AgentColors.Lunar(edition)};
        using(var space=new BeltGL())
        {
            void Finale()
            {
                var state=orbit.Step(dt,default,false);
                space.Draw(orbital,state,sky);
                Planet.FilmFrame(orbital,sky);
                film.Shot();
            }
            Hold(4,Finale);film.Release();
            Track(18,new(535,584),Finale);
            Hold(26,Finale);
        }
    }
}
