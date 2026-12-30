using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static BlankLink.Client.App;

namespace BlankLink.Client;

internal static partial class MotionChecks
{
    // All previews are drawn offscreen, never call Show, never start the engine.
    internal static void Run(string mode,string directory)
    {
        Directory.CreateDirectory(directory);
        if(mode.StartsWith("intro"))Intro(mode,directory);
        else if(mode=="portrait")Portrait(directory);
        else if(mode.StartsWith("download")) DownloadWindow.CaptureTest(mode,directory);
        else if(mode.StartsWith("gaze")) DownloadWindow.CheckGaze(mode,directory);
        else if(mode=="master")
        {
            var art=new SilverIntro{Dock=false};
            for(int i=0;i<114;i++)
            {
                art.Seek(i/(double)IntroScore.Fps);
                Capture(art,1920,1080,Path.Combine(directory,$"master{i:D3}.png"));
            }
        }
        else throw new ArgumentOutOfRangeException(nameof(mode));
    }
    static void Portrait(string directory)
    {
        var clock=Stopwatch.StartNew();
        var portrait=new UpdatePortrait();
        Console.WriteLine($"Model {clock.Elapsed.TotalMilliseconds:F1} ms");
        void Shot(string name)
        {
            var image=BitmapSource.Create(UpdatePortrait.Width,UpdatePortrait.Height,96,96,PixelFormats.Bgr32,null,
                portrait.Pixels,UpdatePortrait.Width*4);
            var codec=new PngBitmapEncoder();
            codec.Frames.Add(BitmapFrame.Create(image));
            using var file=File.Create(Path.Combine(directory,name+".png"));
            codec.Save(file);
        }
        for(int i=0;i<274;i++)
        {
            portrait.Render(i/30f,Math.Min(1,i/240d),null,true,i==0);
            if(i%48==0 || i==272)
            {
                Shot($"face{i:D3}");
                Console.WriteLine(i+" sides "+string.Join(" ",portrait.Incoming));
            }
        }
        for(int i=0;i<20;i++)portrait.Render(9.2f+i/30f,1,new(772,252),true);
        Shot("look");
        clock.Restart();
        long baseline=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<120;i++)portrait.Render(10+i/30f,1,null,true);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-baseline;
        Console.WriteLine($"Full portrait {clock.Elapsed.TotalMilliseconds/120:F2} ms/frame, {bytes} B / 120 frames");
    }
    internal static void Capture(FrameworkElement element,int width,int height,string path)
    {
        element.Measure(new Size(width,height));
        element.Arrange(new Rect(0,0,width,height));
        element.UpdateLayout();
        var output=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        output.Render(element);
        var codec=new PngBitmapEncoder();
        codec.Frames.Add(BitmapFrame.Create(output));
        using var file=File.Create(path);
        codec.Save(file);
    }
    static void Intro(string mode,string directory)
    {
        var scene = new MainWindow(Edition.Dark);
        try {
            var root=(FrameworkElement)scene.Content;
            var overlay=scene.EntryForTest(mode!="intro-still");
            Require((overlay is null)==(mode=="intro-still"),"Entry respects animation settings");
            int[] select = [0,6,14,24,34,43,54,62,74,84,94,101,105,106,107,108,109,110,111,112,113,114];
            foreach(int i in mode=="intro-film"?Enumerable.Range(0,139):select)
            {
                overlay?.Seek(i/(double)IntroScore.Fps);
                if(overlay is not null && i>=105)
                {
                    if(scene.HeaderMark.Opacity!=(i>=111?1:0))throw new InvalidDataException("Header handoff");
                }
                Capture(root,1152,764,Path.Combine(directory,$"intro{i:D3}.png"));
            }
            if(overlay is not null)
            {
                int exits=0;
                overlay.Finished+=()=>exits++;
                overlay.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseDownEvent});
                Require(exits==1 && scene.HeaderMark.Opacity==1 && !scene.ShellGrid.Children.Contains(overlay),"Mouse skips entry and restores header");
                overlay.Finish();
                Require(exits==1,"Intro completion idempotent");
            }
            Capture(root,1152,764,Path.Combine(directory,"home.png"));
            var score=new IntroScore.Pose[7];
            for(int i=0;i<115;i++)
            {
                IntroScore.Compose(i/60d,1152,764,48.5,41,score);
                if (score.Any(p=>p.Alpha is <0 or >1.00001 || !double.IsFinite(p.X+p.Y+p.Width+p.Height+p.Angle)))
                    throw new InvalidDataException("Invalid layer opacity or coordinates");
                if(i>=105 && score[1].Alpha!=(i>=111?0:1))throw new InvalidDataException("Entry handoff");
            }
            Require(score[1].Alpha==0 && Math.Abs(score[1].X-48.5)<.1,"Entry lands on brand and clears");
            var signin=new SignIn(null,Edition.Dark);
            Capture((FrameworkElement)signin.Content,(int)signin.Width,(int)signin.Height,Path.Combine(directory,"signin.png"));
            signin.Close();
        }
        finally {scene.Close();}
    }
}

public partial class MainWindow
{
    internal SilverIntro? EntryForTest(bool enabled)
    {
        PrepareEntry(enabled);
        return intro;
    }
}
