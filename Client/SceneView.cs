using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

public sealed partial class SceneView : FrameworkElement
{
    // On Windows a request for 33 ms can land on the third 15.6 ms tick.
    // Keep the system clock resolution unchanged and use two ticks at rest.
    readonly DispatcherTimer clock=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(30)};
    readonly DispatcherTimer retire=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(650)};
    readonly Stopwatch animation=new();
    readonly Stopwatch drag=new();
    BeltMotion orbit=new();
    ParticleMotion pose=new();
    WriteableBitmap? bitmap;
    SceneWorker? worker;
    TaskCompletionSource? waiter;
    AgentColors colors;
    AgentMode mode;
    Vector2 pointer;
    bool enabled,animate,inside,busy,scheduled;
    int revision,shown=-1,pulse;
    double last;
    Exception? failure;
    public bool IsBelt {get;set;}
    internal bool Running=>clock.IsEnabled;
    internal bool Ready=>shown==revision&&bitmap!=null;
    internal bool HasWorker=>worker!=null;
    internal bool Software=>worker?.Software==true;
    internal BeltMotion Orbit=>orbit;
    internal int DrawnFrames{get;private set;}
    internal Vector2 Pointer=>pointer;
    internal bool Tracks=>inside;

    public SceneView()
    {
        ClipToBounds=true;
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);
        Loaded+=(_,_)=>Schedule();
        SizeChanged+=(_,_)=>Remeasure();
        Unloaded+=(_,_)=>HideScene();
        clock.Tick+=(_,_)=>Draw();
        retire.Tick+=(_,_)=>{retire.Stop();if(!animate&&!busy)Retire();};
    }

    protected override void OnRender(DrawingContext dc)
    {
        var area=new Rect(RenderSize);
        dc.DrawRectangle(Brushes.Transparent,null,area);
        if(bitmap!=null)dc.DrawImage(bitmap,area);
    }

    internal void Present(bool visible,bool motion,AgentColors palette,AgentMode selection=AgentMode.Idle)
    {
        Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(!visible){if(enabled)HideScene();return;}
        bool change=!enabled||palette!=colors||selection!=mode;
        if(!change&&motion==animate)return;
        enabled=true;
        colors=palette;mode=selection;
        bool grabbed=orbit.Tracking||orbit.Frame.Pick>=0||orbit.Frame.Highlight>=0;
        if(!motion)
        {
            clock.Stop();
            animation.Stop();
            if(IsMouseCaptured)ReleaseMouseCapture();
            if(grabbed){orbit.CancelGesture();change=true;}
            if(!IsBelt && animate && animation.Elapsed.TotalSeconds<.8)change=true;
            inside=false;
        }
        else if(!animate)
        {
            animation.Restart();
            last=0;
            retire.Stop();
        }
        animate=motion;
        Cursor=motion?IsBelt?Cursors.SizeAll:Cursors.Hand:null;
        if(change||!Ready){revision++;failure=null;}
        if(!motion&&Ready)RetireAfterPause();
        else Schedule();
    }

    private void HideScene()
    {
        enabled=animate=inside=false;
        if(IsMouseCaptured)ReleaseMouseCapture();
        clock.Stop();animation.Stop();retire.Stop();
        Retire();
        orbit=new();
        // Retired workers only share the current pose after an idle pause.
        // A hidden scene may still be completing a draw with its old pose.
        pose=new();
        bitmap=null;
        shown=-1;
        revision++;
        waiter?.TrySetCanceled();
        waiter=null;
        InvalidateVisual();
    }

    private void RetireAfterPause()
    {
        if(worker==null)return;
        retire.Stop();
        retire.Start();
    }
    private void Retire()
    {
        worker?.Stop();
        worker=null;
        busy=false;
    }

    internal void Remeasure()
    {
        if(!enabled)return;
        revision++;
        Schedule();
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi,newDpi);
        Remeasure();
    }
    private void Schedule()
    {
        if(!enabled||scheduled||!IsLoaded)return;
        scheduled=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{
            scheduled=false;
            if(enabled && (animate||!Ready))Draw();
        });
    }

    private void Draw()
    {
        if(!enabled||!IsVisible||busy||ActualWidth<2||ActualHeight<2||(!animate&&Ready))return;
        double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
        if(Window.GetWindow(this) is {} owner && owner.IsAncestorOf(this))
        {
            var t=TransformToAncestor(owner);
            scale*=(t.Transform(new Point(1,0))-t.Transform(new Point())).Length;
        }
        // Render above the display resolution to keep the dithered rocks and
        // small points legible. Cap the surface even on a large 4K monitor.
        double max=Software?720:IsBelt?1280:1060;
        double multiplier=Math.Min(scale*(IsBelt?1.62:1.32),max/Math.Max(ActualWidth,ActualHeight));
        int w=Math.Max(2,(int)Math.Round(ActualWidth*multiplier));
        int h=Math.Max(2,(int)Math.Round(ActualHeight*multiplier));
        double now=animation.Elapsed.TotalSeconds;
        float dt=animate?(float)Math.Clamp(now-last,.001,.067):0;
        last=now;
        if(last<.002&&animate)dt=.033f;
        var frame=new AgentFrame(w,h,(float)Math.Max(.55,multiplier),colors,mode,pointer,inside,animate,pulse,dt);
        var belt=IsBelt?orbit.Step(dt,pointer,inside):default;
        if(IsBelt&&animate&&!orbit.Tracking)
            Cursor=belt.Highlight>=0?Cursors.Hand:Cursors.SizeAll;
        worker??=new SceneWorker(IsBelt,pose,Dispatcher,Completed);
        busy=true;
        worker.Submit(new(frame,belt,revision));
    }

    private void Completed(SceneWorker sender,RenderJob job,byte[] pixels,Exception? error)
    {
        if(sender!=worker)return;
        busy=false;
        if(error!=null)
        {
            Trace.WriteLine("Scene: "+error.Message);
            failure=error;
            clock.Stop();
            Retire();
            waiter?.TrySetException(error);
            waiter=null;
            return;
        }
        if(!enabled)return;
        if(job.Revision!=revision){Schedule();return;}
        DisplayFrame(job.Frame.Width,job.Frame.Height,pixels);
        shown=revision;
        DrawnFrames++;
        waiter?.TrySetResult();
        waiter=null;
        if(!animate){RetireAfterPause();return;}
        if(!clock.IsEnabled)
        {
            SetCadence();
            clock.Start();
        }
    }

    private void DisplayFrame(int w,int h,byte[] pixels)
    {
        if(bitmap==null||bitmap.PixelWidth!=w||bitmap.PixelHeight!=h)
        {
            bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
            InvalidateVisual();
        }
        bitmap.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);
    }

    internal Task WaitForFrame()
    {
        if(!enabled||Ready)return Task.CompletedTask;
        if(failure!=null)return Task.FromException(failure);
        waiter??=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Schedule();
        return waiter.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private Vector2 ToScene(Point p)
    {
        float w=(float)ActualWidth,h=(float)ActualHeight;
        if(w<1||h<1)return default;
        if(IsBelt)return new Vector2((float)p.X-w*.5f,h*.5f-(float)p.Y)/BeltFrame.Unit(w,h);
        return new Vector2((float)p.X-w*.5f,h*.521f-(float)p.Y)/MathF.Min(h*.428f,w*.413f);
    }

    internal void Follow(Point? p)
    {
        if(!enabled||!animate)return;
        inside=p.HasValue;
        if(p.HasValue)pointer=ToScene(p.Value);
    }

    internal void Press(Point position)
    {
        if(!enabled||!animate)return;
        Follow(position);
        if(IsBelt)
        {
            orbit.Press(pointer);
            drag.Restart();
            SetCadence();
            Cursor=orbit.Holding?Cursors.Hand:Cursors.SizeAll;
        }
        else pulse++;
    }

    internal void MoveTo(Point position)
    {
        Follow(position);
        if(!orbit.Tracking)return;
        orbit.Drag(pointer,(float)drag.Elapsed.TotalSeconds);
        drag.Restart();
    }

    internal void Release()
    {
        if(!orbit.Tracking)return;
        orbit.Release();
        drag.Stop();
        SetCadence();
        Cursor=animate?Cursors.SizeAll:null;
    }

    private void SetCadence()
        =>clock.Interval=TimeSpan.FromMilliseconds(Software?60:orbit.Tracking?15:30);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(IsBelt)MoveTo(e.GetPosition(this));
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if(IsBelt&&!IsMouseCaptured)Follow(null);
        base.OnMouseLeave(e);
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if(!animate)return;
        Press(e.GetPosition(this));
        if(IsBelt&&!CaptureMouse())Release();
        e.Handled=true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(!IsMouseCaptured)return;
        Release();
        ReleaseMouseCapture();
        e.Handled=true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        Release();
        if(!IsMouseOver)Follow(null);
        base.OnLostMouseCapture(e);
    }
}
