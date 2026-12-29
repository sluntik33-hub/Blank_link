internal static partial class Art
{
    // The light and spectrum passes are part of the asset build, never a UI frame.
    static BitmapSource Lighting(string name,BitmapSource original,bool day)
    {
        var src=new FormatConvertedBitmap(original,PixelFormats.Bgra32,null,0);
        int w=src.PixelWidth, h=src.PixelHeight;
        byte[] raw=new byte[w*h*4];
        src.CopyPixels(raw,4*w,0);
        bool cap=name.Contains("Dial");
        string family=name.Replace("Dial","").Replace("Far","").Replace("Near","");
        V[] ink=(family switch
        {
            "Orbit"=>new[]{0xff6598,0xed3cf6,0x7142ff,0x299fff,0x3cfff6},
            "Circuit"=>new[]{0xff9621,0xff425a,0xff46d0,0x7854ff,0x3aeaff},
            "Prism"=>new[]{0xff936a,0xfb51c7,0x9256ff,0x2698fc,0x2dffcb},
            "Polar" or "Curtain"=>new[]{0x8266ff,0xf462ff,0x536dff,0x2687ff,0x38ffdb},
            _=>new[]{0xff9337,0xff4987,0xbc3fff,0x3967ff,0x26ffec}
        }).Select(Rgb).ToArray();
        Parallel.For(0,h,iy=>{
            double y=2.0*iy/h-1;
            for(int j=0;j<w;j++)
            {
                int p=4*(iy*w+j);
                byte a=raw[p+3];if(a<=1)continue;
                double x=2.0*j/w-1;
                V source=new(raw[p+2],raw[p+1],raw[p]);
                double r=Len(x,y);
                double white=Min(Min(source.X,source.Y),source.Z);
                double lum=Max(Max(source.X,source.Y),source.Z);
                V c;
                if(day)
                {
                    if(a<235){raw[p+3]=Component(a*.69);continue;}
                    var rim=G((r-.625)/.11)*.53;
                    c=Mix(source,new V(202,225,255),rim*.46);
                    c+=Mul(Rgb(0x224d82),G(x/.58,(y+.34)/.41)*.32);
                    if(family=="Circuit")c=Mix(source,Rgb(0xd9e4f1),S(.634,.738,r)*.42);
                    if(family=="Prism")c=Mix(source,Rgb(0xfffcfa),.14);
                }
                else
                {
                    double t=x*.7+y*.34+.13*Sin(3*y+2*x);
                    if(family=="Flow")t=x*.71+.36*y+.27*Sin(4.5*y-x);
                    if(family=="Circuit"&&!cap)t=x*.69+y*.53;
                    if(family=="Curtain")t=x*.84-.18*Cos(13*x);
                    double k=Sat((t+1)*.5)*3.99999;int n=(int)k;
                    V tint=Mix(ink[n],ink[n+1],k-n);
                    V rainbow=new V((float)white)+Mul(tint,(lum-white)/255);
                    double amount=family switch{
                        "Prism"=>.68,
                        "Polar" when !cap=>.48,
                        "Curtain"=>.96,
                        "Orbit"=>.94,
                        _=>.94};
                    if(family=="Circuit" && cap && r<.648)
                    {
                        rainbow=Mix(Rgb(0xffb64a),Rgb(0xff6abb),S(-.45,.54,x+y*.3));
                        rainbow+=new V((float)((source.Y-127)*.58));
                        amount=.93;
                    }
                    c=Mix(source,rainbow,amount);
                    if(family=="Prism" && cap)c=Mix(c,White,.17);
                }
                raw[p]=Component(c.Z);raw[p+1]=Component(c.Y);raw[p+2]=Component(c.X);
            }
        });
        return BitmapSource.Create(w,h,192,192,PixelFormats.Bgra32,null,raw,4*w);
    }
    static void Thumbnails()
    {
        foreach(string style in new[]{"Orbit","Circuit","Prism","Polar","Flow"})
        foreach(string suffix in new[]{"","Day","Rgb"})
        {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
            {
                void Add(string layer,bool dial=false)
                {
                    var src=new BitmapImage(new Uri(Path.Combine(folder,layer+".png")));
                    dc.DrawImage(src,nullRect(dial));
                }
                Rect nullRect(bool dial)=>dial?new Rect(169,64,302,302):new Rect(0,0,640,430);
                dc.PushTransform(new ScaleTransform(.3256,.3256));
                Add(style+suffix);
                string overlay=suffix=="Rgb"?"Rgb":"";
                if(style=="Prism"){Add("PrismFar"+overlay);Add("PrismNear"+overlay);}
                if(style=="Polar")Add("Curtain"+overlay);
                Add(style+"Dial"+suffix,true);
                dc.Pop();
            }
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            var shot=new RenderTargetBitmap(208,140,96,96,PixelFormats.Pbgra32);
            shot.Render(visual);Save(style+"Thumb"+suffix,shot);
        }
    }
}
