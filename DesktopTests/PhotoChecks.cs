using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static BlankLink.Client.App;

namespace BlankLink.Client;

public partial class App
{
    internal static async Task PhotoChecks(string destination)
    {
        var catalog = WallpaperCatalog.All;
        var expectedIds = Enumerable.Range(5528, 113).Except([5544, 5599]);
        Require(catalog.Select(item => item.Id).Order().SequenceEqual(expectedIds),
            "catalog contains the 111 supplied photos exactly once");
        Require(catalog.All(item => !string.IsNullOrWhiteSpace(item.Title) && !string.IsNullOrWhiteSpace(item.Category)),
            "every wallpaper has a title and category");
        Directory.CreateDirectory(destination);
        foreach (string folder in new[] { "layouts", "scenes", "main" })
            Directory.CreateDirectory(Path.Combine(destination, folder));

        var window = new MainWindow(Edition.Dark) { ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
        try
        {
            await window.CheckPhotoLayouts(Path.Combine(destination, "layouts"));
            await window.CheckEveryPhoto(destination);
        }
        finally
        {
            window.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }
}

public partial class MainWindow
{
    // Measure the real WPF tree without presenting a window or creating a tray icon.
    async Task LayoutPhotoWindow(Size size)
    {
        var root = (FrameworkElement)Content;
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        root.UpdateLayout();
    }

    bool FitsPhotoWindow(FrameworkElement element)
    {
        var root = (FrameworkElement)Content;
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0) return false;
        for (DependencyObject? node = element; node != root; node = VisualTreeHelper.GetParent(node))
            if (node == null || node is UIElement { Visibility: not Visibility.Visible }) return false;
        Rect bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
        Rect viewport = new Rect(root.RenderSize);
        viewport.Inflate(1, 1);
        return viewport.Contains(bounds);
    }

    static Button? FindPhotoButton(DependencyObject root, int id)
    {
        if (root is Button { Name: "Pick", Tag: WallpaperInfo item } button && item.Id == id)
            return button;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var result = FindPhotoButton(VisualTreeHelper.GetChild(root, i), id);
            if (result != null) return result;
        }
        return null;
    }

    async Task CheckHover(Button tile)
    {
        var before = CurrentPhoto;
        int w = (int)tile.ActualWidth, h = (int)tile.ActualHeight;
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        var pixels = new byte[w * h * 4];
        string Capture()
        {
            target.Clear();
            target.Render(tile);
            target.CopyPixels(pixels, w * 4, 0);
            return Convert.ToHexString(SHA256.HashData(pixels));
        }
        var original = Capture();
        PhotoPicker.BeginHover(tile);
        PhotoPicker.AdvanceHover();
        Require(Capture() == original, "quick pointer movement keeps the still thumbnail");
        await Task.Delay(230);
        PhotoPicker.AdvanceHover();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var first = Capture();
        await Task.Delay(420);
        PhotoPicker.AdvanceHover();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(Capture() != first && CurrentPhoto == before, "thumbnail animates without selecting a new photo");
        PhotoPicker.ClearHover();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(Capture() == original, "leaving the tile restores the original bitmap");
    }

    internal async Task CheckPhotoLayouts(string folder)
    {
        Require(preview && !IsVisible && !IsPhotoMode, "preview starts in classic mode without a visible window");
        var catalog = WallpaperCatalog.All;
        var first = catalog[0];
        ChoosePhoto(first);
        foreach (var size in new[] { new Size(980, 660), new Size(1280, 720), new Size(1920, 1080) })
        {
            foreach (var (theme, tab) in new[] { (Edition.Dark, DarkTheme), (Edition.Light, LightTheme), (Edition.Rgb, RgbTheme) })
            {
                string label = $"{theme}-{size.Width}x{size.Height}";
                OpenSettings(true);
                tab.IsChecked = true;
                await LayoutPhotoWindow(size);
                Require(edition == theme && IsPhotoMode && FitsPhotoWindow(PhotoPicker) && FitsPhotoWindow(PhotoPicker.Query) &&
                        FitsPhotoWindow(PhotoPicker.PhotoRows) && FitsPhotoWindow(AnimateButton) && !FitsPhotoWindow(SceneBox) &&
                        !Power.IsHitTestVisible && !Power.Focusable && !Wallpaper.IsHitTestVisible, $"{label} gallery layout");
                Save(this, folder, "settings-" + label);
                OpenSettings(false);
                await LayoutPhotoWindow(size);
                Require(FitsPhotoWindow(Profiles) && FitsPhotoWindow(Power) && FitsPhotoWindow(Metrics) &&
                        Power.IsHitTestVisible && Power.IsEnabled && Profiles.Items.Count == 10 && !engine.Running,
                        $"{label} connection controls and service metrics");
                Save(this, folder, "main-" + label);
            }
        }

        OpenSettings(true);
        DarkTheme.IsChecked = true;
        var standard = new Size(1280, 720);
        var searchTarget = catalog[catalog.Count / 2];
        int CountMatches() => PhotoPicker.PhotoRows.Items.Cast<Array>().Sum(row => row.Length);
        Require(CountMatches() == catalog.Count && PhotoPicker.Categories.Items.Count > 1, "all photos available on entry");
        foreach (var category in catalog.GroupBy(item => item.Category))
        {
            PhotoPicker.Categories.SelectedItem = category.Key;
            if (CountMatches() != category.Count())
                throw new InvalidOperationException($"Wrong photo count for {category.Key}");
        }
        PhotoPicker.Categories.SelectedIndex = 0;
        PhotoPicker.Favorites.IsChecked = true;
        Require((CountMatches() == 0) == (PhotoPicker.Empty.Visibility == Visibility.Visible),
            "favorites filter shows results or an empty state without saving changes");
        PhotoPicker.Favorites.IsChecked = false;
        PhotoPicker.Query.Text = "IMG_0000.JPG";
        await LayoutPhotoWindow(standard);
        Require(CountMatches() == 0 && FitsPhotoWindow(PhotoPicker.Empty), "empty search has a visible recovery action");
        PhotoPicker.Query.Text = $" IMG_{searchTarget.Id}.JPG ";
        await LayoutPhotoWindow(standard);
        var match = FindPhotoButton(PhotoPicker.PhotoRows, searchTarget.Id);
        Require(CountMatches() == 1 && match != null && CurrentPhoto.Id == first.Id,
            "search locates a photo by filename without changing the background");
        await CheckHover(match!);
        Click(match!);
        await LayoutPhotoWindow(standard);
        Require(CurrentPhoto.Id == searchTarget.Id, "gallery click applies the selected photo");
        Click(PhotoPicker.Clear);
        await LayoutPhotoWindow(standard);
        Require(CountMatches() == catalog.Count && CurrentPhoto.Id == searchTarget.Id, "clearing the filter preserves the selection");
        Click(ExpandPhoto);
        await LayoutPhotoWindow(standard);
        Require(FitsPhotoWindow(ReturnToGallery) && !FitsPhotoWindow(PhotoPicker) && FitsPhotoWindow(Wallpaper) &&
                CurrentPhoto.Id == searchTarget.Id, "unobstructed wallpaper preview");
        Save(this, folder, "review");
        Click(ReturnToGallery);
        await LayoutPhotoWindow(standard);
        Require(FitsPhotoWindow(PhotoPicker) && FitsPhotoWindow(ExpandPhoto) && CurrentPhoto.Id == searchTarget.Id,
            "return from full-window preview keeps photo and gallery");
        Click(AnimateButton);
        Require(paused && !Wallpaper.IsAnimating && spinSpeed == 0, "pause stops background and button");
        ChoosePhoto(catalog[^1]);
        Require(CurrentPhoto.Id == catalog[^1].Id && paused && !Wallpaper.IsAnimating, "pause survives wallpaper switch");
        Click(AnimateButton);
        Require(!paused && !Wallpaper.IsAnimating, "hidden preview remains idle after resume");
        Click(ClassicTab);
        await LayoutPhotoWindow(standard);
        Require(!IsPhotoMode && !Wallpaper.IsAnimating && SceneBox.Items.Count == 6 && FitsPhotoWindow(SceneBox) && !FitsPhotoWindow(PhotoPicker),
            "classic design stays available and stops photo rendering");
        Click(PhotosTab);
        OpenSettings(false);
        await LayoutPhotoWindow(standard);
        Require(IsPhotoMode && CurrentPhoto.Id == catalog[^1].Id && FitsPhotoWindow(Wallpaper), "return from classic to selected photo");
    }

    internal async Task CheckEveryPhoto(string destination)
    {
        const int width = 1280, height = 720;
        var size = new Size(width, height);
        var capture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        var first = new byte[width * height * 4];
        var second = new byte[first.Length];
        var hashes = new HashSet<string>();
        var failures = new List<int>();
        int limited = 0;
        using var process = Process.GetCurrentProcess();
        using var report = new StreamWriter(Path.Combine(destination, "photos.csv"), false);
        report.WriteLine("id,sourceWidth,sourceHeight,thumbnailWidth,thumbnailHeight,changedPixels,largestDelta,workingSetMiB,transparentPixels");
        long start = process.WorkingSet64;
        foreach (var item in WallpaperCatalog.All)
        {
            ChoosePhoto(item);
            await LayoutPhotoWindow(size);
            if (!IsPhotoMode || CurrentPhoto.Id != item.Id || PhotoSource is not BitmapSource source ||
                item.Thumbnail is not BitmapSource thumb || thumb.PixelWidth == 0 || thumb.PixelHeight == 0)
                throw new InvalidOperationException($"Missing wallpaper or thumbnail for {item.Id}");

            Require(source.PixelWidth==width && source.PixelHeight==height &&
                thumb.PixelWidth==288 && thumb.PixelHeight==162 &&
                Wallpaper.ActualWidth==width && Wallpaper.ActualHeight==height &&
                item.Layers.Length>=2, $"photo {item.Id} native frame, thumbnail and layered motion");

            int nativeWidth = PhotoFrames.DecodeWidth(item.Id, 2560);
            if (nativeWidth < 2560) limited++;
            var full = nativeWidth == width ? source : PhotoFrames.Read(item.Id, nativeWidth);
            Require(nativeWidth is >= width and <= 2560 && nativeWidth % 16 == 0 &&
                    full.PixelWidth == nativeWidth && full.PixelHeight * 16 == nativeWidth * 9 &&
                    PhotoFrames.DecodeWidth(item.Id, 1920) == Math.Min(nativeWidth, 1920),
                    $"photo {item.Id} high-DPI frame capped at {nativeWidth}px");

            // Compare only the live scene. Changes to labels or progress bars cannot pass this assertion.
            void CaptureScene(double seconds, byte[] pixels)
            {
                Wallpaper.RenderAt(seconds);
                Wallpaper.UpdateLayout();
                var scene = new DrawingVisual();
                var brush = new VisualBrush(Wallpaper)
                {
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(Wallpaper.RenderSize),
                    Stretch = Stretch.UniformToFill
                };
                using (var dc = scene.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(size));
                capture.Clear();
                capture.Render(scene);
                capture.CopyPixels(pixels, width * 4, 0);
            }

            CaptureScene(0.35, first);
            string hash = Convert.ToHexString(SHA256.HashData(first));
            if (!hashes.Add(hash)) throw new InvalidOperationException($"Repeated rendered scene for {item.Id}");
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(capture));
            using (var output = File.Create(Path.Combine(destination, "scenes", item.Id + ".png"))) png.Save(output);
            Save(this, Path.Combine(destination, "main"), item.Id.ToString());
            CaptureScene(2.15, second);

            int changed = 0, largest = 0, transparent = 0;
            for (int i = 0; i < first.Length; i += 4)
            {
                int delta = Math.Max(Math.Abs(first[i] - second[i]), Math.Max(
                    Math.Abs(first[i + 1] - second[i + 1]), Math.Abs(first[i + 2] - second[i + 2])));
                if (delta >= 2) changed++;
                if (first[i + 3] == 0 || second[i + 3] == 0) transparent++;
                largest = Math.Max(largest, delta);
            }
            if (changed < 500 || largest < 5 || transparent > 0) failures.Add(item.Id);
            process.Refresh();
            report.WriteLine($"{item.Id},{source.PixelWidth},{source.PixelHeight},{thumb.PixelWidth},{thumb.PixelHeight}," +
                $"{changed},{largest},{process.WorkingSet64 / 1048576},{transparent}");
            report.Flush();
        }
        process.Refresh();
        Console.WriteLine($"Working set MiB: start {start / 1048576}, end {process.WorkingSet64 / 1048576}, peak {process.PeakWorkingSet64 / 1048576}");
        Require(limited == 86, "avoid redundant high-DPI upscaling for all 86 sub-2560px originals");
        Require(failures.Count == 0, "distinct visible motion with no empty pixels in every photo" +
            (failures.Count > 0 ? " | static IDs " + string.Join(", ", failures) : ""));
        Require(hashes.Count == WallpaperCatalog.All.Count && !Wallpaper.IsAnimating && !engine.Running,
            "every scene is distinct, no background timer or network process started");
    }
}
