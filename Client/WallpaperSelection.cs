using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class MainWindow
{
    public static readonly DependencyProperty IsPhotoModeProperty = DependencyProperty.Register(
        nameof(IsPhotoMode), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
    public static readonly DependencyProperty PhotoSourceProperty = DependencyProperty.Register(
        nameof(PhotoSource), typeof(ImageSource), typeof(MainWindow));
    public static readonly DependencyProperty PhotoTitleProperty = DependencyProperty.Register(
        nameof(PhotoTitle), typeof(string), typeof(MainWindow), new PropertyMetadata(string.Empty));

    public bool IsPhotoMode
    {
        get => (bool)GetValue(IsPhotoModeProperty);
        private set => SetValue(IsPhotoModeProperty, value);
    }
    public ImageSource? PhotoSource
    {
        get => (ImageSource?)GetValue(PhotoSourceProperty);
        private set => SetValue(PhotoSourceProperty, value);
    }
    public string PhotoTitle
    {
        get => (string)GetValue(PhotoTitleProperty);
        private set => SetValue(PhotoTitleProperty, value);
    }

    internal WallpaperInfo CurrentPhoto { get; private set; } = WallpaperCatalog.Default;
    int photoId;
    readonly DispatcherTimer resizePhoto = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(260) };

    void InitializeWallpapers()
    {
        int saved = preview ? (animatePreview ? CurrentPhoto.Id : -CurrentPhoto.Id) :
            Palette.ReadInt("Wallpaper",CurrentPhoto.Id);
        // Keep the last photo when the user explicitly switches to the classic tab.
        CurrentPhoto = WallpaperCatalog.All.FirstOrDefault(p=>p.Id==saved || -p.Id==saved) ?? WallpaperCatalog.Default;
        PhotoTitle = CurrentPhoto.Title;
        IsPhotoMode = saved >= 0;
        PhotoPicker.Chosen += ChoosePhoto;
        Wallpaper.AnimationTick += () =>
        {
            if (settingsOpen && PhotoPicker.IsVisible) PhotoPicker.AdvanceHover();
        };
        resizePhoto.Tick += (_,_) =>
        {
            resizePhoto.Stop();
            if(IsPhotoMode && IsVisible && !closing) PresentWallpaper();
        };
        ShellGrid.SizeChanged += (_,_) => QueuePhotoResize();
        DpiChanged += (_,_) => QueuePhotoResize();
    }

    void QueuePhotoResize()
    {
        if (!IsPhotoMode || preview || !IsVisible || closing) return;
        resizePhoto.Stop();
        resizePhoto.Start();
    }

    void SwitchWallpaperMode(object sender, RoutedEventArgs args)
    {
        if (ReferenceEquals(sender,PhotosTab)) ChoosePhoto(CurrentPhoto);
        else UseClassic();
    }

    internal void ChoosePhoto(WallpaperInfo item)
    {
        bool change = !IsPhotoMode;
        if(!change && CurrentPhoto.Id == item.Id && PhotoSource != null) return;
        CurrentPhoto = item;
        PhotoTitle = item.Title;
        IsPhotoMode = true;
        if(change)
        {
            Palette.Apply(Resources, edition);
            LoadDial();
        }
        if(settingsOpen) PhotoPicker.SelectPhoto(item);
        SyncScene();
        SaveWallpaper();
    }

    internal void UseClassic()
    {
        if (!IsPhotoMode) return;
        IsPhotoMode = false;
        ReleaseWallpaper();
        Palette.Apply(Resources,edition,visualStyle);
        if(settingsOpen) UpdateSamples();
        LoadDial();
        SyncScene();
        SaveWallpaper();
    }

    void SaveWallpaper()
    {
        if(!preview && !Palette.SaveInt("Wallpaper",IsPhotoMode ? CurrentPhoto.Id : -CurrentPhoto.Id))
            SetStatus("Оформление сохранится только до закрытия окна.",true);
    }

    void ReleaseWallpaper()
    {
        resizePhoto.Stop();
        Wallpaper.Release();
        PhotoSource = null;
        photoId = 0;
    }

    void PresentWallpaper()
    {
        if(closing || WindowState==WindowState.Minimized || (!IsVisible && (!preview || animatePreview)))
        {
            ReleaseWallpaper();
            return;
        }
        int width=PhotoStage.SceneWidth;
        if(!preview)
        {
            var dpi=VisualTreeHelper.GetDpi(ShellGrid);
            double needed=Math.Max(ShellGrid.ActualWidth*dpi.DpiScaleX, ShellGrid.ActualHeight*dpi.DpiScaleY*16/9);
            // Quantise size, so dragging the window never decodes an image on every pixel.
            width = Math.Clamp((int)Math.Ceiling(needed/160)*160, PhotoStage.SceneWidth, 2560);
        }
        try
        {
            width = PhotoFrames.DecodeWidth(CurrentPhoto.Id, width);
            if(PhotoSource is not BitmapSource source || photoId != CurrentPhoto.Id || source.PixelWidth != width)
            {
                source=PhotoFrames.Read(CurrentPhoto.Id, width);
                PhotoSource=source;
                photoId=CurrentPhoto.Id;
            }
            Wallpaper.Present(CurrentPhoto,source,MotionEnabled);
        }
        catch(Exception e) when (e is IOException or NotSupportedException or FormatException or ArgumentException)
        {
            UseClassic();
            SetStatus("Фон не удалось открыть. Выберите другую фотографию.",true);
        }
    }
}
