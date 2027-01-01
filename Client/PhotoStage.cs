using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

/// <summary>The still image and the moving details have separate retained drawings.</summary>
public sealed class PhotoStage : FrameworkElement
{
    internal const int SceneWidth = 1280, SceneHeight = 720;
    readonly DrawingVisual backdrop = new();
    readonly DrawingVisual details = new();
    readonly DispatcherTimer timer;
    readonly Stopwatch animation = new();
    PhotoLayer[] layers = [];
    WallpaperInfo? current;
    BitmapSource? frame;
    internal event Action? AnimationTick;
    internal bool IsAnimating => timer.IsEnabled;
    internal long FrameCount { get; private set; }

    public PhotoStage()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        AddVisualChild(backdrop);
        AddVisualChild(details);
        RenderOptions.SetBitmapScalingMode(backdrop, BitmapScalingMode.Linear);
        RenderOptions.SetBitmapScalingMode(details, BitmapScalingMode.Linear);
        timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
        timer.Tick += (_, _) =>
        {
            RenderAt(animation.Elapsed.TotalSeconds);
            AnimationTick?.Invoke();
        };
        Unloaded += (_, _) => Play(false);
    }

    protected override int VisualChildrenCount => 2;
    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => backdrop, 1 => details, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        double scale = Math.Max(ActualWidth / SceneWidth, ActualHeight / SceneHeight);
        var transform = new MatrixTransform(scale, 0, 0, scale,
            (ActualWidth - SceneWidth * scale) / 2, (ActualHeight - SceneHeight * scale) / 2);
        transform.Freeze();
        backdrop.Transform = details.Transform = transform;
        AdjustSampling();
    }

    internal void Present(WallpaperInfo photo, BitmapSource source, bool play)
    {
        if (current != photo)
        {
            animation.Reset();
            layers = photo.Layers.Select((cue,i) => new PhotoLayer(cue, photo.Id * 157 + i)).ToArray();
            current = photo;
            RenderAt(0);
        }
        if (!ReferenceEquals(frame, source))
        {
            frame = source;
            AdjustSampling();
            using var dc = backdrop.RenderOpen();
            dc.DrawImage(source, new Rect(0,0,SceneWidth,SceneHeight));
        }
        Play(play);
    }

    void AdjustSampling()
    {
        if (frame == null || ActualWidth < 1 || ActualHeight < 1) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        double width = MaxWidthForFrame(dpi);
        // WIC already decodes to the viewport. Only large reductions, such as a
        // live resize or a lower-DPI screen, benefit from another expensive filter.
        RenderOptions.SetBitmapScalingMode(backdrop, frame.PixelWidth > width * 1.12
            ? BitmapScalingMode.HighQuality : BitmapScalingMode.Linear);
    }

    double MaxWidthForFrame(DpiScale dpi) => Math.Max(ActualWidth * dpi.DpiScaleX,
        ActualHeight * dpi.DpiScaleY * SceneWidth / SceneHeight);

    void Play(bool play)
    {
        if (play)
        {
            // Changing the selected photo resets the scene clock. The dispatcher
            // can still be ticking for the previous one. Start() is idempotent.
            animation.Start();
            if (timer.IsEnabled) return;
            timer.Interval = TimeSpan.FromMilliseconds(RenderCapability.Tier == 0 ? 72 : 40);
            timer.Start();
        }
        else
        {
            timer.Stop();
            animation.Stop();
        }
    }

    internal void RenderAt(double seconds)
    {
        if (current == null) return;
        using var dc = details.RenderOpen();
        foreach (var layer in layers) layer.Draw(dc, seconds);
        FrameCount++;
    }

    internal void Release()
    {
        Play(false);
        if (current == null) return;
        current = null;
        layers = [];
        frame = null;
        using var scenery = backdrop.RenderOpen();
        using var motion = details.RenderOpen();
    }
}
