using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.IO;
using BlankLink.Brand;

internal static class Program
{
    static Geometry Mark=Geometry.Parse(Logo.Data);
    static Color Color(string rgb)=>(Color)ColorConverter.ConvertFromString("#"+rgb);
    static SolidColorBrush Ink(string rgb)=>new(Color(rgb));
    static Brush Blue()=>new LinearGradientBrush(new GradientStopCollection{
        new(Color("558AFF"),0),new(Color("205FFF"),.38),new(Color("293AC7"),1)},65);
    static void DrawMark(DrawingContext dc,double cx,double cy,double s,Brush color)
    {
        dc.PushTransform(new TranslateTransform(cx-s*.478,cy-s*.5));
        dc.PushTransform(new ScaleTransform(s/32,s/32));
        dc.DrawGeometry(color,null,Mark);
        dc.Pop();dc.Pop();
    }
    static void Name(DrawingContext dc,double cx,double cy,double size,Brush ink)
    {
        var face=new GlyphTypeface(new Uri(Path.Combine(AppContext.BaseDirectory,"Fonts","Unbounded-600.ttf")));
        var g=new GeometryGroup{FillRule=FillRule.Nonzero};
        double x=0;
        foreach(char letter in Logo.Name)
        {
            var id=face.CharacterToGlyphMap[letter];
            var part=face.GetGlyphOutline(id,size,size).Clone();
            part.Transform=new TranslateTransform(x,0);
            g.Children.Add(part);
            x+=size*(face.AdvanceWidths[id]-.018);
        }
        dc.PushTransform(new TranslateTransform(cx-g.Bounds.X-g.Bounds.Width*.5,cy-g.Bounds.Y-g.Bounds.Height*.5));
        dc.DrawGeometry(ink,null,g);
        dc.Pop();
    }
    static RenderTargetBitmap Render(int w,int h,Action<DrawingContext> fn)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())fn(dc);
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.Freeze();
        return bmp;
    }
    static BitmapSource Icon(int size)=>Render(size,size,dc=>{
        dc.DrawRoundedRectangle(Blue(),null,new(0,0,size,size),size*.266,size*.266);
        DrawMark(dc,size*.507,size*.5,size*(size<=24?.839:.776),Brushes.White);
    });
    static BitmapSource Avatar(int size)=>Render(size,size,dc=>{
        dc.PushTransform(new ScaleTransform(size/1024d,size/1024d));
        dc.DrawRectangle(Blue(),null,new Rect(0,0,1024,1024));
        dc.PushTransform(new RotateTransform(-28,512,512));
        foreach(double y in new[]{-84d,1120d})
        {
            for(int i=0;i<17;i++)
            {
                double d=159+i*12+Math.Pow(i,1.52)*1.5;
                dc.DrawEllipse(null,new Pen(Ink("22BDDFFF"),1.8),new Point(514,y),965,d);
            }
        }
        dc.Pop();
        DrawMark(dc,510,407,570,Brushes.White);
        Name(dc,512,779,97,Brushes.White);
        dc.Pop();
    });
    static byte[] Encode(BitmapSource bmp,bool jpg=false)
    {
        using var buffer=new MemoryStream();
        BitmapEncoder enc=jpg ? new JpegBitmapEncoder{QualityLevel=97}:new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        enc.Save(buffer);return buffer.ToArray();
    }
    static void WriteIcon(string file)
    {
        var layers=new[]{16,20,24,32,40,48,64,96,128,256}.Select(s=>(s,b:Encode(Icon(s)))).ToArray();
        using var w=new BinaryWriter(File.Create(file));
        w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)layers.Length);
        int start=6+16*layers.Length;
        foreach(var (s,b) in layers)
        {
            w.Write((byte)s);w.Write((byte)s);w.Write((ushort)0);
            w.Write((ushort)1);w.Write((ushort)32);w.Write(b.Length);w.Write(start);start+=b.Length;
        }
        foreach(var item in layers)w.Write(item.b);
    }
    [STAThread]
    static void Main(string[] args)
    {
        _=new Application();
        string dir=Directory.CreateDirectory(args[0]).FullName;
        string PathOf(string name)=>Path.Combine(dir,name);
        var svg="<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 32 32\">";
        var mark="<path fill=\"currentColor\" d=\""+Logo.Data+"\"/></svg>";
        File.WriteAllText(PathOf("mark.svg"),svg+mark);
        File.WriteAllText(PathOf("favicon.svg"),svg+"<style>svg{color:#2357ea}@media(prefers-color-scheme:dark){svg{color:#95caff}}</style>"+mark);
        File.WriteAllBytes(PathOf("Blank_link.png"),Encode(Icon(1024)));
        WriteIcon(PathOf("Blank_link.ico"));
        var avatar=Avatar(1024);
        File.WriteAllBytes(PathOf("Telegram.jpg"),Encode(avatar,true));
        File.WriteAllBytes(PathOf("Telegram.png"),Encode(avatar));
        File.WriteAllBytes(PathOf("Brand.png"),Encode(Render(1240,544,dc=>{
            dc.DrawRectangle(Ink("0D1019"),null,new Rect(0,0,1240,544));
            dc.DrawImage(Icon(144),new(72,172,144,144));
            Name(dc,446,244,61,Brushes.White);
            for(int i=0;i<5;i++)
            {
                int s=new[]{16,20,24,32,48}[i];
                dc.DrawImage(Icon(s),new(160+i*95-s/2,397-s/2,s,s));
            }
            dc.DrawRectangle(Ink("252D42"),null,new(721,90,1,364));
            dc.PushClip(new EllipseGeometry(new Point(975,272),190,190));
            dc.DrawImage(avatar,new(785,82,380,380));
            dc.Pop();
        })));
        Contact(dir);
    }
    static void Contact(string dir)
    {
        string[] variants=[Logo.Data,
            "M12 5Q15 1 21 1Q31 1 31 11Q31 15 28 18L23 23L19 19L24 14Q27 11 24 8Q21 5 18 8L13 13L9 9Z M19 19L23 23L18 28Q15 31 10 31Q1 31 1 22Q1 17 4 14L9 9L13 13L8 18Q5 21 8 24Q11 27 14 24Z M9 19L19 9L23 13L13 23Z",
            "M1 2H17C26 2 29 10 24 16L21 19H9V24H24V30H2V13H17Q21 13 21 10Q21 8 17 8H1Z M26 19H31V30H26Z",
            "M0 16L10 3H17L7.5 16L12.5 22L9 27Z M32 16L22 29H15L24.5 16L19.5 10L23 5Z M12 14H20V18H12Z",
            "M4 3H19C31 3 32 12 25 16C32 20 30 30 19 30H4V19H11V24H18Q22 24 22 21Q22 18 17 18H9L15 12H18Q22 12 22 10Q22 8 18 8H11V12L4 18Z"];
        File.WriteAllBytes(Path.Combine(dir,"Marks.png"),Encode(Render(1500,650,dc=>{
            dc.DrawRectangle(Ink("0d1019"),null,new Rect(0,0,1500,650));
            for(int i=0;i<5;i++)
            {
                Mark=Geometry.Parse(variants[i]);
                int x=150+i*300;
                dc.DrawImage(Icon(154),new(x-77,62,154,154));
                dc.PushClip(new EllipseGeometry(new Point(x,383),120,120));
                dc.DrawImage(Avatar(512),new(x-120,263,240,240));
                dc.Pop();
                dc.DrawImage(Icon(16),new(x-41,560,16,16));dc.DrawImage(Icon(32),new(x+10,552,32,32));
                var text=new FormattedText($"0{i+1}",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),19,Ink("B6D7FF"),1);
                dc.DrawText(text,new(x-text.Width/2,602));
            }
        })));
    }
}
