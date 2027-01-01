using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlankLink.Client;

internal static class PhotoFrames
{
    // The WPF window may span a 4K monitor while the JPEG is only 1280px wide.
    // Cache the small header result, never the decoder, stream or source pixels.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> NativeWidths = new();

    internal static int DecodeWidth(int id, int requested)
    {
        if (requested <= PhotoStage.SceneWidth) return requested;
        int native = NativeWidths.GetOrAdd(id, static key =>
        {
            string resource = $"Photos.{key}.jpg";
            using var stream = typeof(PhotoFrames).Assembly.GetManifestResourceStream(resource)
                ?? throw new FileNotFoundException("Ресурс фона не найден", resource);
            var decoder = new JpegBitmapDecoder(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            // Both the scene and the two panoramic extensions use a 16:9 canvas.
            return Math.Max(PhotoStage.SceneWidth, decoder.Frames[0].PixelWidth / 16 * 16);
        });
        return Math.Min(native, requested);
    }

    // WIC decodes straight from the assembly to the requested width. A thumbnail
    // must not keep an open stream or an entire 2560px source alive.
    private static BitmapImage Decode(string resource, int width, int height = 0)
    {
        using var stream = typeof(PhotoFrames).Assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException("Ресурс фона не найден", resource);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.StreamSource = stream;
        bitmap.DecodePixelWidth = width;
        bitmap.DecodePixelHeight = height;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    internal static BitmapSource Read(int id, int width)
    {
        int height = width / 16 * 9;
        var source = Decode($"Photos.{id}.jpg", width);
        // Only the seven panoramic shots need additional pixels. The two
        // generated bands are stored one above the other, without a second copy
        // of the subject. Decode the centre independently, at its own aspect.
        if (height - source.PixelHeight > height * .02)
        {
            int extra = height - source.PixelHeight;
            var bands = Decode($"Margins.{id}.jpg", width, extra);
            var composed = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            int top = extra / 2;
            composed.Lock();
            try
            {
                CopyRows(bands, 0, top, composed, 0);
                CopyRows(source, 0, source.PixelHeight, composed, top);
                CopyRows(bands, top, extra - top, composed, top + source.PixelHeight);
                composed.AddDirtyRect(new Int32Rect(0,0,width,height));
            }
            finally { composed.Unlock(); }
            composed.Freeze();
            return composed;
        }
        // Some cameras add an odd scanline. Fit and centre rather than stretch.
        if (source.PixelHeight == height) return source;
        var fit = source.PixelHeight < height ? Decode($"Photos.{id}.jpg", 0, height) : source;
        var crop = new CroppedBitmap(fit, new Int32Rect((fit.PixelWidth - width) / 2,
            (fit.PixelHeight - height) / 2, width, height));
        crop.Freeze();
        return crop;
    }

    static void CopyRows(BitmapSource src, int first, int count, WriteableBitmap dest, int target)
    {
        if (src.Format != dest.Format)
            src = new FormatConvertedBitmap(src, dest.Format, null, 0);
        int stride = dest.BackBufferStride;
        src.CopyPixels(new Int32Rect(0, first, dest.PixelWidth, count),
            dest.BackBuffer + target * stride, count * stride, stride);
    }
}
