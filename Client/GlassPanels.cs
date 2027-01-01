using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlankLink.Client;

/// <summary>Frosted glass sampling the corresponding area of a centred, UniformToFill photo.</summary>
public sealed class GlassPane : Border
{
    private static readonly ConditionalWeakTable<BitmapSource, BitmapSource> Frost = new();
    private static readonly Brush Glaze = Palette.Fade(76, "20FFFFFF", "06FFFFFF", "00FFFFFF", "0AFFFFFF");
    private static readonly Brush Reflection = Palette.Fade(71, "81FFFFFF", "2AFFFFFF", "00FFFFFF", "00FFFFFF");
    private static readonly Brush Refraction = Palette.Fade(50, "68FFFFFF", "00FFFFFF", "05FFFFFF", "00FFFFFF", "46FFFFFF");
    private static readonly Brush Inside = Palette.Fade(64, "8DFFFFFF", "0CFFFFFF", "58F8FCFF");

    private static DependencyProperty RenderProperty(string name, Type type, object? fallback = null) =>
        DependencyProperty.Register(name, type, typeof(GlassPane),
            new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    // Track layout changes only. A constantly running LayoutUpdated callback would
    // compute six visual transforms even on frames that only animated the photo.
    private static DependencyProperty LayoutSource(string name) =>
        DependencyProperty.Register(name, typeof(FrameworkElement), typeof(GlassPane),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) =>
            {
                var pane = (GlassPane)d;
                if (e.OldValue is FrameworkElement old) old.SizeChanged -= pane.Realign;
                if (e.NewValue is FrameworkElement next) next.SizeChanged += pane.Realign;
            }));

    public static readonly DependencyProperty StageProperty = LayoutSource(nameof(Stage));
    public static readonly DependencyProperty ViewportProperty = LayoutSource(nameof(Viewport));
    public static readonly DependencyProperty TintProperty = RenderProperty(nameof(Tint), typeof(Brush));
    public static readonly DependencyProperty RimProperty = RenderProperty(nameof(Rim), typeof(Brush));
    public static readonly DependencyProperty LensProperty = RenderProperty(nameof(Lens), typeof(bool), false);
    public static readonly DependencyProperty PhotographProperty = RenderProperty(nameof(Photograph), typeof(ImageSource));

    public FrameworkElement? Stage { get => (FrameworkElement?)GetValue(StageProperty); set => SetValue(StageProperty, value); }
    public FrameworkElement? Viewport { get => (FrameworkElement?)GetValue(ViewportProperty); set => SetValue(ViewportProperty, value); }
    public ImageSource? Photograph { get => (ImageSource?)GetValue(PhotographProperty); set => SetValue(PhotographProperty, value); }
    public Brush? Tint { get => (Brush?)GetValue(TintProperty); set => SetValue(TintProperty, value); }
    public Brush? Rim { get => (Brush?)GetValue(RimProperty); set => SetValue(RimProperty, value); }
    public bool Lens { get => (bool)GetValue(LensProperty); set => SetValue(LensProperty, value); }

    private void Realign(object sender, SizeChangedEventArgs e)
    {
        if (Photograph != null && Visibility == Visibility.Visible) InvalidateVisual();
    }

    private Rect GetSample(BitmapSource photo)
    {
        if (Stage is not { ActualWidth: > 0, ActualHeight: > 0 } stage ||
            ActualWidth <= 0 || ActualHeight <= 0 || !stage.IsAncestorOf(this))
            return Rect.Empty;

        var pane = TransformToAncestor(stage).TransformBounds(new Rect(RenderSize));
        double scale = Math.Max(stage.ActualWidth / photo.Width, stage.ActualHeight / photo.Height);
        double w = photo.Width * scale, h = photo.Height * scale;
        if (Lens) pane.Inflate(-pane.Width * .045, -pane.Height * .045);
        return new Rect((pane.X + (w - stage.ActualWidth) / 2) / w, (pane.Y + (h - stage.ActualHeight) / 2) / h,
                        pane.Width / w, pane.Height / h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Photograph is not BitmapSource photo || GetSample(photo) is not { IsEmpty: false } sample)
        {
            base.OnRender(dc);
            return;
        }

        var area = new Rect(RenderSize);
        double radius = CornerRadius.TopLeft;
        var image = new ImageBrush(Frost.GetValue(photo, Blur)) { Viewbox = sample, Stretch = Stretch.Fill };
        image.Freeze();
        dc.DrawRoundedRectangle(image, null, area, radius, radius);
        dc.DrawRoundedRectangle(Tint, null, area, radius, radius);
        double thickness = Lens ? 1.8 : 1;
        area.Inflate(-thickness / 2, -thickness / 2);
        dc.DrawRoundedRectangle(Lens ? Reflection : Glaze, new Pen(Rim, thickness), area, radius, radius);
        if (!Lens) return;
        area.Inflate(-3, -3);
        dc.DrawRoundedRectangle(null, new Pen(Refraction, 5), area, radius, radius);
        area.Inflate(-2.5, -2.5);
        dc.DrawRoundedRectangle(null, new Pen(Inside, 1), area, radius, radius);
    }

    // One small, shared bitmap per open photo. No compositor feedback or live blur of the animation.
    private static BitmapSource Blur(BitmapSource source)
    {
        double scale = Math.Min(1, 256d / Math.Max(source.PixelWidth, source.PixelHeight));
        var reduced = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        var pixels = new FormatConvertedBitmap(reduced, PixelFormats.Bgra32, null, 0);
        int w = pixels.PixelWidth, h = pixels.PixelHeight, stride = w * 4;
        var data = new byte[h * stride];
        var temp = new byte[data.Length];
        pixels.CopyPixels(data, stride, 0);
        for (int pass = 0; pass < 3; pass++)
        {
            Sweep(data, temp, w, h, 4, stride);
            Sweep(temp, data, h, w, stride, 4);
        }
        var frozen = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, data, stride);
        frozen.Freeze();
        return frozen;
    }

    private static void Sweep(byte[] from, byte[] to, int length, int lines, int step, int pitch)
    {
        const int radius = 3, size = 2 * radius + 1;
        for (int line = 0; line < lines; line++)
        for (int channel = 0; channel < 4; channel++)
        {
            int start = line * pitch + channel;
            int sum = from[start] * radius;
            for (int j = 0; j <= radius; j++) sum += from[start + Math.Min(length - 1, j) * step];
            for (int j = 0; j < length; j++)
            {
                to[start + j * step] = (byte)((sum + radius) / size);
                sum += from[start + Math.Min(length - 1, j + radius + 1) * step]
                       - from[start + Math.Max(0, j - radius) * step];
            }
        }
    }
}
