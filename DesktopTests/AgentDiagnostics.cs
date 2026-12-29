using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Diagnostics;
using System.Numerics;
using System.IO;
using System.Runtime.InteropServices;

namespace BlankLink.Client;

internal static class AgentDiagnostics
{
    internal static void Save(int w,int h,byte[] pixels,string name)
    {
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=new FileStream(name,FileMode.CreateNew);
        encoder.Save(output);
    }
    internal static void Preview(int w,int h,byte[] pixels,string name,bool light=false)
    {
        var opaque=(byte[])pixels.Clone();
        int bg=light?245:9;
        for(int i=0;i<opaque.Length;i+=4)
        {
            int fill=(255-opaque[i+3])*bg/255;
            for(int j=0;j<3;j++)opaque[i+j]=(byte)Math.Min(255,opaque[i+j]+fill);
            opaque[i+3]=255;
        }
        Save(w,h,opaque,name);
    }
    internal static void Run(string folder,string backend)
    {
        Directory.CreateDirectory(folder);
        if(backend.StartsWith("belt")){Belt(folder,backend);return;}
        var time=Stopwatch.StartNew();
        var grains=ParticleModel.Create();
        App.Require(grains.Length==72400 && Marshal.SizeOf<Grain>()==40 &&
            grains.All(p=>float.IsFinite(p.Point.Length()) && Math.Abs(p.Normal.Length()-1)<.001f),"valid surface normals");
        Console.WriteLine($"Model {time.Elapsed.TotalMilliseconds:F1} ms");
        using IParticleRenderer render=backend=="cpu"?new ParticleCpu(grains):new ParticleGL(grains);
        var frame=new AgentFrame(720,580,1.25f,AgentColors.From(Edition.Dark,StyleInfo.All[0]),
            AgentMode.Idle,Vector2.Zero,false,false,0,.033f);
        var pixels=new byte[frame.Width*frame.Height*4];
        var motion=new ParticleMotion();
        foreach(AgentMode id in Enum.GetValues<AgentMode>())
        {
            motion.Update(frame with {Mode=id});
            render.Draw(frame,motion,pixels);
            App.Require(pixels.Count(x=>x!=0)>40000,"visible "+id);
            Preview(frame.Width,frame.Height,pixels,Path.Combine(folder,id+".png"));
        }
        frame=frame with {Tracking=true,Pointer=new(1.3f,.6f),Animate=true,Colors=AgentColors.From(Edition.Rgb,StyleInfo.All[0])};
        time.Restart();
        for(int i=0;i<80;i++){motion.Update(frame);render.Draw(frame,motion,pixels);}
        Console.WriteLine($"Render {time.Elapsed.TotalMilliseconds/80:F2} ms/frame, 720x580");
        Preview(frame.Width,frame.Height,pixels,Path.Combine(folder,"Pointer.png"));
    }

    private static void Belt(string folder,string backend)
    {
        var clock=Stopwatch.StartNew();
        using IBeltRenderer render=backend=="beltcpu"?new BeltCpu():new BeltGL();
        Console.WriteLine($"Orbit init {clock.Elapsed.TotalMilliseconds:F1} ms");
        var f=new AgentFrame(1000,672,1.25f,AgentColors.Lunar(Edition.Dark),
            AgentMode.Idle,Vector2.Zero,false,false,0,.033f);
        var pixels=new byte[f.Width*f.Height*4];
        foreach(Edition theme in Enum.GetValues<Edition>())
        {
            var frame=f with {Colors=AgentColors.Lunar(theme)};
            render.Draw(frame,BeltFrame.Pose(0,0,default),pixels);
            Save(f.Width,f.Height,pixels,Path.Combine(folder,theme+".png"));
            Preview(f.Width,f.Height,pixels,Path.Combine(folder,theme+"View.png"),theme==Edition.Light);
            var source=BitmapSource.Create(f.Width,f.Height,96,96,PixelFormats.Pbgra32,null,pixels,f.Width*4);
            var encoder=new PngBitmapEncoder();
            var small=new TransformedBitmap(source,new ScaleTransform(.208,.208));
            encoder.Frames.Add(BitmapFrame.Create(small));
            using var output=new FileStream(Path.Combine(folder,"AsteroidsThumb"+
                (theme==Edition.Light?"Day":theme==Edition.Rgb?"Rgb":"")+".png"),FileMode.CreateNew);
            encoder.Save(output);
        }
        clock.Restart();
        for(int i=0;i<100;i++)
            render.Draw(f,BeltFrame.Pose(i*.1f,(i-50)*.29f,new(.5f,.5f)),pixels);
        Console.WriteLine($"Orbit {clock.Elapsed.TotalMilliseconds/100:F2} ms/frame, 1000x672");
        Save(f.Width,f.Height,pixels,Path.Combine(folder,"Spin.png"));
        Preview(f.Width,f.Height,pixels,Path.Combine(folder,"SpinView.png"));
    }
}
