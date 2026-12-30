using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace BlankLink.Client;

internal sealed class SilverIntro : FrameworkElement
{
    static readonly SolidColorBrush Graphite = new(Color.FromRgb(6,8,13));
    readonly BitmapSource[] layers = IntroScore.Names.Select(Load).ToArray();
    readonly ImageBrush matte;
    readonly Stopwatch clock = new();
    readonly FrameworkElement? target;
    double time;
    bool subscribed;
    internal bool Dock { get; set; } = true;
    internal event Action? Finished;

    internal SilverIntro(FrameworkElement? target = null)
    {
        this.target = target;
        matte = new ImageBrush(layers[4]); matte.Freeze();
        ClipToBounds = true;
        Cursor = Cursors.Arrow;
        WindowChrome.SetIsHitTestVisibleInChrome(this,true);
        AutomationProperties.SetName(this,"Blank_link. Пропустить заставку — Esc");
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        MouseDown += (_,args) => { args.Handled=true; Finish(); };
        Unloaded += (_,_) => Finish();
        if(target is not null)target.Opacity=0;
    }

    static BitmapSource Load(string name)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri($"pack://application:,,,/Art/Link{name}.png");
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if(name is "Back" or "Stem" or "Weave" or "Sweep") bitmap.DecodePixelWidth=480;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    internal void Start()
    {
        if (subscribed || !IsVisible || !SystemParameters.ClientAreaAnimation) { Finish(); return; }
        clock.Restart();
        CompositionTarget.Rendering += Tick;
        subscribed=true;
    }

    void Tick(object? sender, EventArgs e)
    {
        double seconds=clock.Elapsed.TotalSeconds;
        if (seconds>=IntroScore.Duration || !IsVisible || !SystemParameters.ClientAreaAnimation) { Finish(); return; }
        if (seconds-time >= 1d/IntroScore.Fps-.001) Seek(seconds);
    }

    internal void Finish()
    {
        if(subscribed) CompositionTarget.Rendering -= Tick;
        subscribed=false;
        clock.Stop();
        if(target is not null)target.Opacity=1;
        var action=Finished;
        Finished=null;
        action?.Invoke();
    }

    internal void Seek(double seconds)
    {
        time=seconds;
        if(target is not null)target.Opacity=seconds>=IntroScore.Handoff ? 1 : 0;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width=ActualWidth, height=ActualHeight;
        if(width<=0 || height<=0)return;
        var end=target?.TranslatePoint(new Point(target.ActualWidth*.5,target.ActualHeight*.5),this)??new Point(48.5,41);
        Span<IntroScore.Pose> poses=stackalloc IntroScore.Pose[7];
        IntroScore.Compose(time,width,height,end.X,end.Y,poses,Dock);
        dc.PushOpacity(Dock?IntroScore.Background(time):1);
        dc.DrawRectangle(Graphite,null,new Rect(0,0,width,height));
        dc.Pop();
        for(int i=0;i<poses.Length;i++)
        {
            var p=poses[i];
            if(p.Alpha<.001)continue;
            var bounds=new Rect(p.X-p.Width/2,p.Y-p.Height/2,p.Width,p.Height);
            dc.PushOpacity(Math.Min(p.Alpha,1));
            if(p.Angle!=0)dc.PushTransform(new RotateTransform(p.Angle,p.X,p.Y));
            if(i==4)
            {
                double offset=IntroScore.Shine(time)-.5;
                var band=new LinearGradientBrush(new GradientStopCollection{
                    new(Color.FromArgb(0,255,255,255),.32),new(Color.FromArgb(101,242,250,255),.46),
                    new(Colors.White,.50),new(Color.FromArgb(105,217,231,255),.526),
                    new(Color.FromArgb(0,255,255,255),.69)}, new Point(offset,.35),new Point(1+offset,.65));
                dc.PushOpacityMask(matte);
                dc.DrawRectangle(band,null,bounds);
                dc.Pop();
            }
            else dc.DrawImage(layers[i],bounds);
            if(p.Angle!=0)dc.Pop();
            dc.Pop();
        }
    }
}

public partial class MainWindow
{
    SilverIntro? intro;

    private void PrepareEntry(bool animationsAllowed)
    {
        if (!paused && animationsAllowed)
        {
            try
            {
                var overlay=new SilverIntro(HeaderMark);
                Grid.SetRowSpan(overlay,2);
                overlay.Finished+=RemoveEntry;
                ShellGrid.Children.Add(overlay);
                intro=overlay;
                Deactivated+=InterruptEntry;
                Closed+=InterruptEntry;
                StateChanged+=InterruptEntry;
                IsVisibleChanged+=VisibilityDuringEntry;
            }
            catch(Exception ex) when (ex is System.IO.IOException or FormatException or NotSupportedException)
            {
                // A missing cosmetic resource must never block access to the application.
                intro=null;
            }
        }
        ContentRendered+=FirstFrame;
    }

    void FirstFrame(object? sender,EventArgs args)
    {
        ContentRendered-=FirstFrame;
        if(intro is null) CheckStartupConflicts(this,EventArgs.Empty);
        else if(IsActive) intro.Start();
        else intro.Finish();
    }

    void InterruptEntry(object? sender, EventArgs args) => intro?.Finish();
    void VisibilityDuringEntry(object sender, DependencyPropertyChangedEventArgs args)
    {
        if(!IsVisible)intro?.Finish();
    }

    void RemoveEntry()
    {
        if (intro is null) return;
        ContentRendered-=FirstFrame;
        var old=intro;
        intro=null;
        Deactivated-=InterruptEntry;
        Closed-=InterruptEntry;
        StateChanged-=InterruptEntry;
        IsVisibleChanged-=VisibilityDuringEntry;
        ShellGrid.Children.Remove(old);
        if (!IsVisible || closing) return;
        SyncScene();
        if (IsLoaded && IsActive) Dispatcher.BeginInvoke(() => CheckStartupConflicts(this,EventArgs.Empty));
    }
}
