using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class App
{
    // Do not call RenderAt here. Changing the selected photo must advance the
    // real dispatcher clock, even when the previous photo was already playing.
    // The test uses an unattached visual. It never shows a window or starts a profile.
    static async Task LivePhotoChecks(string path)
    {
        const int width = PhotoStage.SceneWidth, height = PhotoStage.SceneHeight;
        var stage = new PhotoStage();
        stage.Measure(new Size(width, height));
        stage.Arrange(new Rect(0, 0, width, height));
        stage.UpdateLayout();

        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        var a = new byte[width * height * 4];
        var b = new byte[a.Length];
        void Capture(byte[] buffer)
        {
            target.Clear();
            target.Render(stage);
            target.CopyPixels(buffer, width * 4, 0);
        }
        async Task AwaitFrames(int minimum)
        {
            var start = Stopwatch.GetTimestamp();
            long count = stage.FrameCount;
            while (stage.FrameCount - count < minimum)
            {
                if (Stopwatch.GetElapsedTime(start).TotalSeconds > 5)
                    throw new TimeoutException("Wallpaper timer did not tick.");
                await Task.Delay(28);
                await Dispatcher.Yield(DispatcherPriority.Background);
            }
        }
        int Difference()
        {
            int changes = 0;
            for (int i = 0; i < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) >= 2 || Math.Abs(a[i+1] - b[i+1]) >= 2 ||
                    Math.Abs(a[i+2] - b[i+2]) >= 2) changes++;
            return changes;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var report = new StreamWriter(path, false) { AutoFlush = true };
        report.WriteLine("photo,frames,changedPixels");
        try
        {
            var first = WallpaperCatalog.Default;
            var frame = PhotoFrames.Read(first.Id, width);
            stage.Present(first, frame, true);
            await AwaitFrames(2);
            foreach (var photo in WallpaperCatalog.All)
            {
                var image = PhotoFrames.Read(photo.Id, width);
                stage.Present(photo, image, true);
                await AwaitFrames(1);
                long before = stage.FrameCount;
                Capture(a);
                await AwaitFrames(7);
                Capture(b);
                var changes = Difference();
                report.WriteLine($"{photo.Id},{stage.FrameCount - before},{changes}");
                Require(changes > 0 && stage.IsAnimating, $"photo {photo.Id} advances after hot switch ({changes} pixels)");
            }
            stage.Present(first, frame, false);
            var stopped = stage.FrameCount;
            await Task.Delay(220);
            Require(!stage.IsAnimating && stage.FrameCount == stopped, "paused selection consumes no ticks");
            stage.Present(first, frame, true);
            await AwaitFrames(1);
            Capture(a);
            await AwaitFrames(7);
            Capture(b);
            Require(Difference() > 0, "paused selection resumes");
            stage.Release();
            stopped = stage.FrameCount;
            await Task.Delay(220);
            Require(!stage.IsAnimating && stage.FrameCount == stopped, "no ticks after releasing the photo");
            stage.Present(first, frame, true);
            await AwaitFrames(1);
            Capture(a);
            await AwaitFrames(7);
            Capture(b);
            Require(Difference() > 0, "motion after reloading the photo");
        }
        finally { stage.Release(); }
    }
}
