using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

namespace BlankLink.Client;

// Small reusable textures. WPF draws them directly onto the transparent details
// visual. The full photo is never read back or filtered on animation ticks.
internal sealed class PhotoBrushes
{
    const int Steps = 32;
    readonly SolidColorBrush[] solid = new SolidColorBrush[Steps+1];
    readonly Brush[] diffuse = new Brush[Steps+1];
    readonly Pen[] lines = new Pen[Steps+1];
    readonly ImageSource[] petals;
    static readonly Lazy<byte[]> Turbulence = new(CloudAlpha);
    const int CloudWidth = 192, CloudHeight = 96;

    internal PhotoBrushes(PhotoCue cue)
    {
        Color color = Color.FromRgb((byte)(cue.Tint>>16), (byte)(cue.Tint>>8), (byte)cue.Tint);
        var sprite = cue.Motion == PhotoMotion.Fog ? Cloud(color) : Halo(color);
        for (int i=0; i<=Steps; i++)
        {
            double weight = i / (double)Steps;
            var shade = new SolidColorBrush(Alpha(color, weight));
            shade.Freeze();
            solid[i] = shade;
            var fill = new ImageBrush(sprite) { Opacity=weight, Stretch=Stretch.Fill };
            fill.Freeze();
            diffuse[i] = fill;
            if (cue.Motion is PhotoMotion.Rain or PhotoMotion.Spray or PhotoMotion.Sparks or PhotoMotion.Tide)
            {
                var stroke = new Pen(shade, .54 + .46 * weight) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
                stroke.Freeze();
                lines[i] = stroke;
            }
        }
        petals = cue.Motion == PhotoMotion.Petals
            ? Enumerable.Range(0,16).Select(n=>Petal(color,n)).ToArray() : [];
    }

    static int Level(double a) => Clamp((int)(a * Steps + .5), 0, Steps);
    internal Brush Ink(double a) => solid[Level(a)];
    internal Pen Stroke(double a) => lines[Level(a)];
    internal Brush Soft(double a) => diffuse[Level(a)];
    internal ImageSource Leaf(int frame) => petals[frame & 15];

    static Color Alpha(Color c,double a) => Color.FromArgb((byte)(a*255),c.R,c.G,c.B);

    static ImageSource Petal(Color c,int pose)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(-10,-10,20,20));
            dc.PushTransform(new RotateTransform(pose * 22.5));
            var deep = Color.FromRgb((byte)(c.R*.61),(byte)(c.G*.52),(byte)(c.B*.56));
            var fill = new LinearGradientBrush(c,deep,82);
            dc.DrawGeometry(fill,null,Geometry.Parse("M -9,0 C -4,-4 3,-6 9,-1 Q 6,5 -1,3 Q -5,2 -9,0 Z"));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(72,255,248,241)),null,
                Geometry.Parse("M -8,0 Q -1,-4 8,-1 Q -2,-1 -8,0 Z"));
            dc.Pop();
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    static BitmapSource Pixels(Color color,byte[] alpha,int width,int height)
    {
        var data=new byte[alpha.Length*4];
        for(int i=0; i<alpha.Length; i++)
        {
            int a=alpha[i];
            data[i*4]=(byte)(color.B*a/255);
            data[i*4+1]=(byte)(color.G*a/255);
            data[i*4+2]=(byte)(color.R*a/255);
            data[i*4+3]=(byte)a;
        }
        var sprite=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,data,width*4);
        sprite.Freeze();
        return sprite;
    }

    static BitmapSource Halo(Color color)
    {
        const int n=64;
        var alpha=new byte[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            double u=(2*x+1d)/n-1, v=(2*y+1d)/n-1;
            double r=Sqrt(u*u+v*v);
            alpha[y*n+x]=(byte)(255*Pow(Max(0,1-r),2.15));
        }
        return Pixels(color,alpha,n,n);
    }

    static BitmapSource Cloud(Color color) => Pixels(color,Turbulence.Value,CloudWidth,CloudHeight);

    // Low-frequency turbulence with finer octaves. Compute once, then let
    // translucent patches travel at independent depths and wind speeds.
    static byte[] CloudAlpha()
    {
        var result=new byte[CloudWidth*CloudHeight];
        var random=new Random(7267);
        var seeds=new double[128*128];
        for(int i=0;i<seeds.Length;i++)seeds[i]=random.NextDouble();
        double Field(double x,double y)
        {
            int ix=(int)x, iy=(int)y;
            double u=x-ix, v=y-iy;
            u=u*u*(3-2*u);
            v=v*v*(3-2*v);
            int i=iy*128+ix;
            return (seeds[i]*(1-u)+seeds[i+1]*u)*(1-v)
                + (seeds[i+128]*(1-u)+seeds[i+129]*u)*v;
        }
        for(int j=0;j<CloudHeight;j++)
        for(int i=0;i<CloudWidth;i++)
        {
            double x=(i+.5)/CloudWidth, y=(j+.5)/CloudHeight;
            double envelope=Pow(Sin(PI*x)*Sin(PI*y),1.4);
            double f=0, factor=.58;
            for(int octave=0;octave<5;octave++)
            {
                double k=1<<octave;
                f+=factor*Field(2+7*k*x,1+5*k*y);
                factor*=.52;
            }
            result[j*CloudWidth+i]=(byte)(255 * envelope * Clamp(f*1.95-.52,0,1));
        }
        return result;
    }
}
