using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

internal sealed partial class DownloadWindow : Window
{
    const int WidthPx=UpdatePortrait.Width, HeightPx=UpdatePortrait.Height;
    readonly WriteableBitmap frame=new(WidthPx,HeightPx,96,96,PixelFormats.Bgr32,null);
    readonly UpdatePortrait portrait=new();
    readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    readonly Stopwatch clock=new();
    bool paused=Palette.ReadInt("MotionPaused")==1;
    readonly bool preview;
    Vector2? pointer;
    bool closed,complete,unknown=true;
    double target;
    bool paintPending=true;

    internal DownloadWindow(bool preview=false)
    {
        InitializeComponent();
        this.preview=preview;
        if(preview)
        {
            Title="Предпросмотр обновления";
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            DismissButton.ToolTip="Закрыть";
            AutomationProperties.SetName(DismissButton,"Закрыть");
        }
        Figure.Source=frame;
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min((area.Height-8)/Height,(area.Width-8)/Width));
        if(scale is >0 and <1)
        {
            ((FrameworkElement)Content).LayoutTransform=new ScaleTransform(scale,scale);
            Width*=scale;Height*=scale;
        }
        timer.Tick+=(_,_)=>Draw();
        Loaded+=(_,_)=>{
            SystemParameters.StaticPropertyChanged+=MotionChanged;
            clock.Start();
            Draw();
        };
        Activated+=(_,_)=>{
            paused=Palette.ReadInt("MotionPaused")==1;
            RefreshHint(Animate);
            Wake();
        };
        Deactivated+=(_,_)=>{pointer=null;Wake();};
        StateChanged+=(_,_)=>Wake();
        IsVisibleChanged+=(_,_)=>Wake();
        Closed+=(_,_)=>{
            SystemParameters.StaticPropertyChanged-=MotionChanged;
            closed=true;
            timer.Stop();
            clock.Stop();
        };
    }

    bool CanDraw=>!closed && IsVisible && IsActive && WindowState!=WindowState.Minimized;
    bool Animate=>!paused && SystemParameters.ClientAreaAnimation;
    void MotionChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {
        if(e.PropertyName!=nameof(SystemParameters.ClientAreaAnimation))return;
        RefreshHint(Animate);
        Wake();
    }
    void Wake()
    {
        paintPending=true;
        timer.IsEnabled=CanDraw;
    }
    void Dismiss(object sender,RoutedEventArgs args)=>Close();
    void Minimize(object sender,RoutedEventArgs args)=>WindowState=WindowState.Minimized;
    void KeyPressed(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){e.Handled=true;Close();}
    }
    static Vector2 ToCanvas(Point point,double width,double height) =>
        new((float)(point.X*WidthPx/width),(float)(point.Y*HeightPx/height));

    bool ReadPointer()
    {
        if(Figure.ActualWidth<=0 || Figure.ActualHeight<=0 || PresentationSource.FromVisual(Figure) is null)
            return false;
        // The active window can follow the current position across its chrome
        // and beyond its edges without capturing the mouse or installing hooks.
        var screen=System.Windows.Forms.Cursor.Position;
        var local=Figure.PointFromScreen(new Point(screen.X,screen.Y));
        var current=ToCanvas(local,Figure.ActualWidth,Figure.ActualHeight);
        if(pointer==current)return false;
        pointer=current;
        return true;
    }

    internal static async Task Preview(Window owner)
    {
        foreach(Window child in owner.OwnedWindows)
        {
            if(child is not DownloadWindow existing || !existing.preview)continue;
            if(existing.WindowState==WindowState.Minimized)existing.WindowState=WindowState.Normal;
            existing.Activate();
            return;
        }
        var demo=new DownloadWindow(true){Owner=owner};
        void OwnerVisibilityChanged(object sender,DependencyPropertyChangedEventArgs args)
        {
            if(!owner.IsVisible && !demo.closed)demo.Close();
        }
        owner.IsVisibleChanged+=OwnerVisibilityChanged;
        demo.Closed+=(_,_)=>owner.IsVisibleChanged-=OwnerVisibilityChanged;
        demo.Show();
        const int steps=160;
        for(int i=0;i<steps && demo.IsVisible;i++)
        {
            demo.Update((i,steps));
            await Task.Delay(45);
        }
        if(!demo.IsVisible)return;
        // The preview stays interactive until closed. The real updater still
        // uses Complete(token) and continues without waiting for user input.
        demo.MarkComplete();
        demo.Wake();
    }

    internal void Update((long bytes,long? total) value)
    {
        if(complete || closed)return;
        long bytes=Math.Max(0,value.bytes);
        double mb=bytes/1048576d;
        if(value.total is >0)
        {
            unknown=false;
            target=Math.Max(target,Math.Min(.999,bytes/(double)value.total.Value));
            Percent.Text=$"{(int)(100*target)}%";
            Status.Text=preview?"Предпросмотр":bytes>=value.total.Value?"Проверка обновления…":
                $"Загружено {mb:F1} из {value.total.Value/1048576d:F1} МБ";
        }
        else if(unknown)
        {
            Percent.Text="…";
            Status.Text=$"Загружено {mb:F1} МБ";
        }
        Line.Width=276*target;
        Wake();
    }

    void MarkComplete()
    {
        complete=true;
        unknown=false;
        target=1;
        Percent.Text="100%";
        Status.Text="Загружено";
        RefreshHint(Animate);
        Line.Width=276;
    }

    void RefreshHint(bool motion)
    {
        if(complete && preview)
            Status.Text=motion?"Двигайте мышью · Esc, чтобы закрыть":"Анимация отключена · Esc, чтобы закрыть";
    }

    internal async Task Complete(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(closed)return;
        MarkComplete();
        paintPending=true;
        Draw();
        if(CanDraw)
        {
            double remaining=portrait.LastLaunch-clock.Elapsed.TotalSeconds;
            int hold=Animate && IsActive?1060+(int)Math.Clamp(remaining*1000,0,340):280;
            await Task.Delay(hold,token);
        }
    }

    void Draw()
    {
        if(!CanDraw){timer.Stop();return;}
        float now=(float)clock.Elapsed.TotalSeconds;
        bool animate=Animate && IsActive;
        bool moved=animate && ReadPointer();
        // Keep sampling even during a stalled transfer. Once both the pose and
        // particles have settled there is no reason to repaint a static image.
        if(paintPending || moved || portrait.Turning || portrait.InFlight ||
           (unknown && now<2.2f) || now-portrait.LastLaunch<.95f)
        {
            Paint(now,animate);
            paintPending=false;
        }
        timer.IsEnabled=animate;
    }

    void Paint(float time,bool animate)
    {
        portrait.Render(time,target,pointer,animate,unknown && time<2.1f);
        frame.WritePixels(new Int32Rect(0,0,WidthPx,HeightPx),portrait.Pixels,WidthPx*4,0);
    }
}
