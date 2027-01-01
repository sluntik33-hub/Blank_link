using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static BlankLink.Client.App;

namespace BlankLink.Client;

public partial class App
{
    internal static async Task PhotoPerformance(string path)
    {
        string destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var window = new MainWindow(Edition.Dark, animatePreview: true)
        {
            Title = "Blank_link · Photo performance",
            ShowInTaskbar = false
        };
        using var lifetime = new CancellationTokenSource();
        window.Closed += (_, _) => lifetime.Cancel();
        try
        {
            await window.MeasurePhotoPerformance(destination, lifetime.Token);
        }
        finally
        {
            if (!lifetime.IsCancellationRequested) window.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }
}

public partial class MainWindow
{
    // Measure process CPU across all of its threads. DWM and GPU time are outside this measurement.
    private sealed record PhotoSample(
        string Phase, int PhotoId, string Status, string? Reason,
        double Seconds, double CpuMs, double CpuPercentOfMachine, double CpuPercentOfOneCore,
        long WorkingSetStartBytes, long WorkingSetEndBytes, long PrivateStartBytes, long PrivateEndBytes,
        bool Visible, bool Active, bool Paused, bool SystemAnimation, bool TimerStart, bool TimerEnd,
        long Frames, double FramesPerSecond);

    internal async Task MeasurePhotoPerformance(string destination, CancellationToken token)
    {
        const int seconds = 10;
        using var process = Process.GetCurrentProcess();
        var samples = new List<PhotoSample>();
        var photos = new[] { 5623, 5618, 5537 }.Select(id => WallpaperCatalog.All.Single(p => p.Id == id)).ToArray();
        int focusChanges = 0;
        Activated += (_, _) => focusChanges++;
        Deactivated += (_, _) => focusChanges++;

        void CheckIsolation()
        {
            if (!preview || engine.Running || shell != null || account != null || checkTimer != null)
                throw new InvalidOperationException("The performance test requires an isolated, offline preview.");
        }

        async Task Sample(string phase, WallpaperInfo photo)
        {
            // Let WPF finish layout, focus transitions and the final repaint before taking the baseline.
            await Task.Delay(1000, token);
            CheckIsolation();
            if (!IsPhotoMode || CurrentPhoto.Id != photo.Id || paused != (phase == "paused") || IsVisible != (phase != "hidden"))
                throw new InvalidOperationException($"Unexpected preview state in {phase} for {photo.Id}");
            if (phase is "hidden" or "minimized" && PhotoSource != null)
                throw new InvalidOperationException("Hidden window still holds the wallpaper.");
            int focus = focusChanges;
            bool active = IsActive, animation = SystemParameters.ClientAreaAnimation;
            bool timer = Wallpaper.IsAnimating;
            long frame = Wallpaper.FrameCount;
            process.Refresh();
            long working = process.WorkingSet64, memory = process.PrivateMemorySize64;
            TimeSpan cpu = process.TotalProcessorTime;
            long start = Stopwatch.GetTimestamp();
            await Task.Delay(TimeSpan.FromSeconds(seconds), token);
            double elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
            process.Refresh();
            double cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
            double oneCore = cpuMs / (10 * elapsed);
            long frames = Wallpaper.FrameCount - frame;
            bool motion = phase is "active" or "restored";
            bool stable = focus == focusChanges && animation == SystemParameters.ClientAreaAnimation;
            string? unavailable = !stable && (motion || phase == "unfocused") ? "Focus or system animation setting changed during measurement" :
                motion && !active ? "Windows did not activate this preview" :
                motion && !animation ? "Windows client area animation is disabled" :
                phase == "unfocused" && active ? "Windows activated the non-activating preview" : null;
            bool shouldRun = motion && active && animation;
            bool stopped = !timer && !Wallpaper.IsAnimating && frames == 0 && spinSpeed == 0;
            bool valid = shouldRun ? timer && Wallpaper.IsAnimating && frames > 0 : stopped;
            // Losing focus makes a foreground benchmark inconclusive, but a stable inactive window must still stop.
            bool failed = !valid && (unavailable == null || (stable && motion));
            string status = failed ? "fail" : unavailable != null ? "unavailable" : "pass";
            string? reason = failed ? (shouldRun ? "Animation did not advance" : "Animation still running") : unavailable;
            samples.Add(new(phase, photo.Id, status, reason, elapsed, cpuMs, oneCore / Environment.ProcessorCount,
                oneCore, working, process.WorkingSet64, memory, process.PrivateMemorySize64,
                IsVisible, active, paused, animation, timer, Wallpaper.IsAnimating, frames, frames / elapsed));
            Console.WriteLine($"{phase} {photo.Id} {status} CPU {oneCore / Environment.ProcessorCount:F2}% " +
                $"WS {process.WorkingSet64 / 1048576} MiB private {process.PrivateMemorySize64 / 1048576} MiB " +
                $"{frames / elapsed:F2} fps timer {timer}/{Wallpaper.IsAnimating} {reason}");
            CheckIsolation();
        }

        CheckIsolation();
        ShellGrid.IsHitTestVisible = false;
        FitDisplay();
        ChoosePhoto(photos[0]);
        Show();
        Activate();
        foreach (var photo in photos)
        {
            if (CurrentPhoto.Id != photo.Id) ChoosePhoto(photo);
            await Sample("active", photo);
        }
        Click(AnimateButton);
        await Sample("paused", photos[^1]);
        Click(AnimateButton);
        Hide();
        await Sample("hidden", photos[^1]);
        Show();
        WindowState = WindowState.Minimized;
        await Sample("minimized", photos[^1]);
        WindowState = WindowState.Normal;
        // ShowActivated=false is only honoured on first Show. Move focus
        // explicitly to another test window; never interact with other apps.
        var focusTarget = new Window
        {
            ShowInTaskbar = false, Title = "Проверка фонового режима", Width = 360, Height = 112,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new TextBlock {Text = "Проверяем остановку анимации…", Margin = new Thickness(18), FontSize = 15},
        };
        try
        {
            focusTarget.Show();
            focusTarget.Activate();
            await Sample("unfocused", photos[^1]);
        }
        finally { focusTarget.Close(); }
        Activate();
        await Sample("restored", photos[^1]);

        // Keep this deterministic, software-only measurement out of the live CPU and memory intervals.
        Click(AnimateButton);
        var offline = photos.Select(MeasurePhotoFrames).ToArray();
        CheckIsolation();
        var report = new
        {
            LogicalProcessors = Environment.ProcessorCount, Interactive = Environment.UserInteractive,
            RenderTier = RenderCapability.Tier >> 16, Dpi = VisualTreeHelper.GetDpi(this).PixelsPerInchX,
            Width = ActualWidth, Height = ActualHeight, SampleSeconds = seconds,
            Samples = samples, SoftwareRender = offline
        };
        File.WriteAllText(destination, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Photo performance report " + destination);
        if (samples.Any(sample => sample.Status == "fail"))
            throw new InvalidOperationException("Wallpaper timer or frame count did not match the preview state.");
        Console.WriteLine(samples.All(sample => sample.Status == "pass") ? "PASS photo performance" : "PARTIAL photo performance");
    }

    private object MeasurePhotoFrames(WallpaperInfo photo)
    {
        ChoosePhoto(photo);
        Wallpaper.UpdateLayout();
        if (!paused || Wallpaper.IsAnimating || PhotoSource == null)
            throw new InvalidOperationException($"Offline scene {photo.Id} was not ready");
        int width = (int)Wallpaper.ActualWidth, height = (int)Wallpaper.ActualHeight;
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        double[] times = new double[20];
        for (int i = -1; i < times.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Wallpaper.RenderAt((i + 1) * 0.125);
            Wallpaper.UpdateLayout();
            target.Clear();
            target.Render(Wallpaper);
            if (i >= 0) times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(times);
        return new { PhotoId = photo.Id, Width = width, Height = height, Frames = times.Length,
            MedianMs = (times[9] + times[10]) / 2, P95Ms = times[18] };
    }
}
