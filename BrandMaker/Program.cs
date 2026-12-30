using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlankLink.Client;
using System.Text.Json;
using System.IO;
using BlankLink.Brand;

internal static class Program
{
    static readonly BitmapImage Master=new(new Uri(Path.Combine(AppContext.BaseDirectory,"Monogram.png")));
    static Color Color(string rgb)=>(Color)ColorConverter.ConvertFromString("#"+rgb);
    static SolidColorBrush Ink(string rgb)=>new(Color(rgb));
    static readonly Dictionary<string,BitmapSource> images=new();
    static void Emblem(DrawingContext dc,double x,double y,double size)
    {
        foreach(string part in new[]{"Back","Stem","Weave"})
            dc.DrawImage(images[part],new(x-size*.5,y-size*.5,size,size));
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

    static BitmapSource Icon(int size)
    {
        // Render small tray sizes with coverage, not nearest-neighbour scaling.
        int n=Math.Max(size,256);
        var tile=Render(n,n,dc=>{
            dc.PushTransform(new ScaleTransform(n/256d,n/256d));
            var face=new LinearGradientBrush(new GradientStopCollection{
                new(Color("272B34"),0),new(Color("101218"),.42),new(Color("060709"),1)},67);
            dc.DrawRoundedRectangle(face,new Pen(Ink("646973"),1.25),new(1,1,254,254),56,56);
            Emblem(dc,128,128,size<=24?214:198);
            dc.Pop();
        });
        if(n==size)return tile;
        return new TransformedBitmap(tile,new ScaleTransform(size/(double)n,size/(double)n));
    }

    static BitmapSource Avatar(int size)=>Render(size,size,dc=>{
        dc.PushTransform(new ScaleTransform(size/1024d,size/1024d));
        dc.DrawRectangle(Ink("08090D"),null,new Rect(0,0,1024,1024));
        dc.DrawImage(images["Halo"],new(-171,-305,1366,1366));
        Emblem(dc,512,425,545);
        Name(dc,512,815,91,Ink("F4F6FC"));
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
    static void LayerArt()
    {
        foreach(var (name,shape) in new[]{("Back",Logo.Back),("Stem",Logo.Stem),("Weave",Logo.Weave)})
        {
            images[name]=Render(768,768,dc=>{
                dc.PushTransform(new TranslateTransform(-243,-243));
                dc.PushClip(Geometry.Parse(shape));
                dc.DrawImage(Master,new(0,0,1254,1254));
                dc.Pop();dc.Pop();
            });
        }
        images["Sweep"]=Render(768,768,dc=>{
            dc.PushTransform(new TranslateTransform(-243,-243));
            foreach(string shape in new[]{Logo.Back,Logo.Stem,Logo.Weave})
                dc.DrawGeometry(Brushes.White,null,Geometry.Parse(shape));
            dc.Pop();
        });
        images["Word"]=Render(844,152,dc=>Name(dc,422,76,122,Ink("F4F6FC")));
        images["Halo"]=Render(512,512,dc=>{
            var brush=new RadialGradientBrush(new GradientStopCollection{
                new(Color("FF273142"),0),new(Color("DB171D29"),.36),
                new(Color("740E131F"),.70),new(Color("0006080D"),1)});
            dc.DrawRectangle(brush,null,new(0,0,512,512));
        });
        images["Glint"]=Render(256,256,dc=>{
            void Ray(double rx,double ry,string hex)
            {
                var brush=new RadialGradientBrush(Color(hex),Color("00C0E5FF"));
                dc.DrawRectangle(brush,null,new(128-rx,128-ry,rx*2,ry*2));
            }
            Ray(63,63,"66BDDAFF");Ray(22,22,"B8F3FFFF");Ray(128,2,"D3FFFFFF");
            Ray(1.7,44,"CDFFFFFF"); Ray(6,6,"FFFFFFFF");
        });
        // The AE sweep uses a travelling band behind a fixed silhouette matte.
        images["Beam"]=Render(768,768,dc=>{
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection{
                new(Color("00FFFFFF"),.32),new(Color("65F2FAFF"),.46),new(Colors.White,.50),
                new(Color("69D9E7FF"),.526),new(Color("00FFFFFF"),.69)},new(0,.35),new(1,.65)),
                null,new(0,0,768,768));
        });
    }

    [STAThread]
    static void Main(string[] args)
    {
        _=new Application();
        if(args.Length!=3)throw new ArgumentException("Expected brand, client art and After Effects output directories.");
        string dir=Directory.CreateDirectory(args[0]).FullName;
        string art=Directory.CreateDirectory(args[1]).FullName;
        string pack=Directory.CreateDirectory(args[2]).FullName;
        string assets=Directory.CreateDirectory(Path.Combine(pack,"Layers")).FullName;
        string PathOf(string name)=>Path.Combine(dir,name);
        LayerArt();
        foreach(var (key,bmp) in images)
        {
            byte[] png=Encode(bmp);
            if(key!="Beam")File.WriteAllBytes(Path.Combine(art,"Link"+key+".png"),png);
            File.WriteAllBytes(Path.Combine(assets,key+".png"),png);
        }
        string svg="<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"243 243 768 768\">";
        var mark="<path fill=\"currentColor\" fill-rule=\"nonzero\" d=\""+Logo.Data+"\"/></svg>";
        File.WriteAllText(PathOf("mark.svg"),svg+mark);
        File.WriteAllText(PathOf("favicon.svg"),svg+"<style>svg{color:#15181e}@media(prefers-color-scheme:dark){svg{color:#edf1fb}}</style>"+mark);
        File.WriteAllBytes(PathOf("Blank_link.png"),Encode(Icon(512)));
        WriteIcon(PathOf("Blank_link.ico"));
        var avatar=Avatar(1024);
        File.WriteAllBytes(PathOf("Telegram.jpg"),Encode(avatar,true));
        File.WriteAllBytes(PathOf("Telegram.png"),Encode(avatar));
        File.WriteAllBytes(PathOf("Brand.png"),Encode(Render(1240,544,dc=>{
            dc.DrawRectangle(Ink("08090D"),null,new Rect(0,0,1240,544));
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
        foreach(var (theme,ink) in new[]{("dark","F4F6FC"),("light","101218")})
        {
            File.WriteAllBytes(Path.Combine(dir,"brand-"+theme+".png"),Encode(Render(628,128,dc=>{
                dc.DrawImage(Icon(116),new(6,6,116,116));
                Name(dc,380,64,76,Ink(ink));
            })));
        }
        BakeTimeline(pack);
    }

    static void BakeTimeline(string pack)
    {
        object Project(int w,int h,bool dock)
        {
            var poses=new IntroScore.Pose[IntroScore.Names.Length];
            var frames=new List<double[][]>();
            for(int i=0;i<=Math.Round(IntroScore.Duration*IntroScore.Fps);i++)
            {
                double t=i/(double)IntroScore.Fps;
                IntroScore.Compose(t,w,h,48.5,41,poses,dock);
                double Q(double n)=>Math.Round(n,4);
                var rows=poses.Select(p=>new[]{Q(p.X),Q(p.Y),Q(p.Width),Q(p.Height),Q(p.Alpha*100),Q(p.Angle)}).ToList();
                rows.Add([Q(IntroScore.Shine(t)),Q(100*(dock?IntroScore.Background(t):1))]);
                frames.Add(rows.ToArray());
            }
            return new{w,h,dock,frames};
        }
        var data=new{fps=IntroScore.Fps,length=IntroScore.Duration,names=IntroScore.Names,
            scenes=new[]{Project(1152,764,true),Project(1920,1080,false)}};
        string script=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Silver.jsx"))
            .Replace("/*SCORE*/null",JsonSerializer.Serialize(data));
        File.WriteAllText(Path.Combine(pack,"Blank_link.jsx"),script);
    }
}
