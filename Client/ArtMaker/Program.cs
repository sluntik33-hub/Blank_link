global using System.Numerics;
global using System.IO;
global using System.Windows;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using static System.Math;
global using V = System.Numerics.Vector3;
global using P = System.Windows.Point;
global using static Art;
global using static BlankLink.Client.Trajectories;
using System.Diagnostics;

// Design-time tool. The app ships with finished layers and never invokes the renderer.
internal static partial class Art
{
    static string folder = "";
    static bool Day;
    [STAThread]
    static void Main(string[] args)
    {
        folder = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(folder);
        var tasks = new Dictionary<string,Action>
        {
            ["orbit"]=Orbit, ["circuit"]=Circuit, ["prism"]=Prism, ["polar"]=Polar,
            ["flow"]=Flow, ["dials"]=Dials, ["shards"]=Shards
        };
        foreach(var (name,draw) in tasks)
        {
            if(args.Length>1 && !args.Skip(1).Contains(name)) continue;
            var timer=Stopwatch.StartNew();
            Day=false;
            draw();
            if(name!="dials" && name!="shards")
            {
                Day=true;
                draw();
            }
            Console.WriteLine($"{name} · {timer.Elapsed.TotalSeconds:0.00} s");
        }
        if(args.Length==1)Thumbnails();
    }

    internal const double Tau=PI*2;
    internal static V Rgb(int hex) => new((hex>>16)&255,(hex>>8)&255,hex&255);
    internal static readonly V Black = V.Zero, White = new(255);
    internal static V Mix(V a,V b,double t) => V.Lerp(a,b,(float)Sat(t));
    internal static V Mul(V a,double t)=>a*(float)t;
    internal static double Sat(double t) => Clamp(t,0,1);
    internal static double Lerp(double a,double b,double t)=>a+(b-a)*t;
    internal static double S(double a,double b,double t)
    {
        double f=Sat((t-a)/(b-a));
        return f*f*(3-2*f);
    }
    internal static double Sq(double x)=>x*x;
    internal static double G(double x)=>Exp(-x*x);
    internal static double G(double x,double y)=>Exp(-x*x-y*y);
    internal static double Len(double x,double y)=>Sqrt(x*x+y*y);
    internal static double R(double x)=>x-Floor(x);
    internal static double Hash(int x,int y)
    {
        uint h=unchecked((uint)(x*374761393+y*668265263));
        h=(h^(h>>13))*1274126177u;
        return (h^(h>>16))/4294967296.0;
    }
    internal static double Noise(double x,double y)
    {
        int i=(int)Floor(x), j=(int)Floor(y);
        double fx=x-i, fy=y-j;
        fx=fx*fx*(3-2*fx); fy=fy*fy*(3-2*fy);
        return Lerp(Lerp(Hash(i,j),Hash(i+1,j),fx),Lerp(Hash(i,j+1),Hash(i+1,j+1),fx),fy);
    }
    internal static double Fbm(double x,double y,int count=5)
    {
        double sum=0,a=.5;
        for(int i=0;i<count;i++)
        {
            sum += a*Noise(x,y);
            a*=.52;
            (x,y)=(x*1.6+y*1.24+52.7,y*1.6-x*1.24+36.1);
        }
        return sum;
    }
    internal static double Window(double x,double y,double side=86,double top=57)
        => S(0,side,320-Abs(x))*S(0,top,215-Abs(y))*
           S(1.055,.79,Len(x/410,y/275));
    static byte Component(double c)=> (byte)Clamp(c+.5,0,255);

    internal static BitmapSource Pixels(int width,int height,Func<double,double,(V color,double alpha)> at,int scale=2)
    {
        int w=width*scale,h=height*scale;
        byte[] raw=new byte[w*h*4];
        Parallel.For(0,h,iy=>{
            int p=iy*w*4;
            double y=(iy+.5)/scale-.5*height;
            for(int ix=0;ix<w;ix++)
            {
                double x=(ix+.5)/scale-.5*width;
                var (c,opacity)=at(x,y);
                byte a=Component(255*opacity);
                // Dither soft fades just enough to avoid visible quantisation.
                double step=a>0 && a<255 && !Day ? (Hash(ix,iy)-.5)*.69:0;
                raw[p++]=a==0?(byte)0:Component(c.Z+step);
                raw[p++]=a==0?(byte)0:Component(c.Y+step);
                raw[p++]=a==0?(byte)0:Component(c.X+step);
                raw[p++]=a;
            }
        });
        var img=BitmapSource.Create(w,h,96*scale,96*scale,PixelFormats.Bgra32,null,raw,w*4);
        img.Freeze();
        return img;
    }

    static void Export(string name,BitmapSource src)
    {
        Save(name,src);
        if(Day)return;
        Save(name+"Rgb",Lighting(name,src,false));
        if(name.EndsWith("Dial"))Save(name+"Day",Lighting(name,src,true));
    }
    static void Save(string name,BitmapSource src)
    {
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        using var output=File.Create(Path.Combine(folder,name+".png"));
        enc.Save(output);
    }
    static void Canvas(string name,Action<DrawingContext> draw, int w=640,int h=430)
    {
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(w*.5,h*.5));
            draw(dc);
            dc.Pop();
        }
        var bmp=new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);
        bmp.Render(v);
        // Edges of the native Viewbox must disappear into any of the three backgrounds.
        if (w!=640 || h!=430) { Export(name,bmp); return; }
        var buffer=new byte[w*h*16];
        bmp.CopyPixels(buffer,w*8,0);
        for(int j=0;j<h*2;j++)
        for(int i=0;i<w*2;i++)
        {
            double x=(i+.5-w)*.5, y=(j+.5-h)*.5;
            double a=Window(x,y,name=="Flow"?82:57,42);
            if(a>=.9999)continue;
            int p=(j*w*2+i)*4;
            for(int q=p;q<p+4;q++)buffer[q]=Component(buffer[q]*a);
        }
        Export(name+(Day?"Day":""),BitmapSource.Create(2*w,2*h,192,192,PixelFormats.Pbgra32,null,buffer,w*8));
    }
    static void Base(DrawingContext dc,Func<double,double,(V color,double alpha)> at)
    {
        dc.DrawImage(Pixels(640,430,at),new Rect(-320,-215,640,430));
    }
    static Color C(int rgb,double a=1)=>Color.FromArgb(Component(a*255),(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    static SolidColorBrush Paint(int rgb,double a=1)
    {
        var b=new SolidColorBrush(C(rgb,a)); b.Freeze(); return b;
    }
    static void Dot(DrawingContext dc,double x,double y,double r,int color,double a=1)
        =>dc.DrawEllipse(Paint(color,a),null,new(x,y),r,r);
    static void Flare(DrawingContext dc,double x,double y,double w,double h,int color,double a)
    {
        var b=new RadialGradientBrush();
        b.GradientStops.Add(new GradientStop(C(color,a),0));
        b.GradientStops.Add(new GradientStop(C(color,a*.41),.36));
        b.GradientStops.Add(new GradientStop(C(color,0),1));
        dc.DrawEllipse(b,null,new(x,y),w,h);
    }
    static void Star(DrawingContext dc,double x,double y,double r,int color,double a,double stretch=1)
    {
        Flare(dc,x,y,10*r,10*r,color,a*.43);
        Flare(dc,x,y,3.8*r,3.8*r,color,a*.74);
        Flare(dc,x,y,1.1*r,1.1*r,0xffffff,a);
        if(r>1.3)
        {
            Flare(dc,x,y,r*stretch*7,r*.48,0xffffff,a*.9);
            Flare(dc,x,y,r*.58,r*5.7,0xffffff,a*.75);
        }
        Dot(dc,x,y,r*.44,0xffffff,a);
    }
    static void Scatter(DrawingContext dc,int seed,int n,int tint,double low=190)
    {
        var rng=new Random(seed);
        double Next()=>rng.NextDouble();
        for(int i=0;i<n;i++)
        {
            double x=Next()*616-308,y=Next()*(low+200)-200;
            double size=.22+Pow(Next(),14)*1.23;
            double a=Window(x,y)*(.26+.68*Next());
            if(size>1.25) Star(dc,x,y,size,tint,a);
            else Dot(dc,x,y,size,Day?0x5489cc:i%3==0?tint:0xe9f3ff,a);
        }
    }
    static Geometry Poly(IEnumerable<P> pts,bool closed=false)
    {
        var g=new StreamGeometry();
        using(var c=g.Open())
        {
            bool first=true;
            foreach(var p in pts)
            {
                if(first){c.BeginFigure(p,closed,closed);first=false;}
                else c.LineTo(p,true,true);
            }
        }
        g.Freeze();return g;
    }
    static void Stroke(DrawingContext dc,Geometry g,Brush b,double width)
    {
        var pen=new Pen(b,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        dc.DrawGeometry(null,pen,g);
    }
    static void Stroke(DrawingContext dc,Geometry g,int rgb,double width,double a=1)
        =>Stroke(dc,g,Paint(rgb,a),width);
}
