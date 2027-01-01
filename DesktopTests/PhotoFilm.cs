using System.Windows;
using System.Windows.Threading;
using static BlankLink.Client.App;

namespace BlankLink.Client;

public partial class App
{
    internal static async Task PhotoFilm(string encoder, string destination)
    {
        var sample=new MainWindow(Edition.Dark){ShowActivated=false,ShowInTaskbar=false,Opacity=0};
        try { await sample.FilmPhotos(encoder,destination); }
        finally
        {
            sample.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }
}

public partial class MainWindow
{
    // Capture only the test UI, without screen recording or a real login.
    internal async Task FilmPhotos(string encoder,string destination)
    {
        if(!preview || engine.Running || account != null)throw new InvalidOperationException();
        var size = new Size(1280,720);
        var view=(FrameworkElement)Content;
        ChoosePhoto(WallpaperCatalog.Default);
        await LayoutPhotoWindow(size);
        using var film=new DemoCapture(view,encoder,destination){Cursor=new Point(1058,483)};
        int start=0;
        void Tick()
        {
            Wallpaper.RenderAt((film.Count-start)/(double)DemoCapture.Rate);
            film.Shot();
        }
        void Hold(int frames)
        {
            for(int i=0;i<frames;i++)Tick();
        }
        void Move(FrameworkElement element,int frames)
        {
            var a=film.Cursor;
            var b=element.TranslatePoint(new Point(element.ActualWidth*.52,element.ActualHeight*.55),view);
            for(int i=1;i<=frames;i++)
            {
                double u=i/(double)frames;
                film.Cursor=a+(b-a)*(u*u*(3-2*u))+new Vector(0,20*Math.Sin(Math.PI*u));
                Tick();
            }
        }
        async Task Tap(System.Windows.Controls.Primitives.ButtonBase element,int frames=16)
        {
            Move(element,frames);
            film.Press();
            Hold(3);
            Click(element);
            film.Release();
            await LayoutPhotoWindow(size);
        }
        async Task Pick(int id,string search)
        {
            Move(PhotoPicker.Query,18);
            film.Press();
            Hold(3);
            film.Release();
            PhotoPicker.Query.Text="";
            foreach(char ch in search)
            {
                PhotoPicker.Query.Text+=ch;
                await LayoutPhotoWindow(size);
                Hold(4);
            }
            var tile=FindPhotoButton(PhotoPicker.PhotoRows,id)
                ?? throw new InvalidOperationException($"Missing gallery tile {id}");
            await Tap(tile,14);
            start=film.Count;
            if(CurrentPhoto.Id!=id)throw new InvalidOperationException("Photo switch failed");
            Hold(29);
        }

        Hold(34);
        await Tap(SettingsButton,23);
        Hold(32);
        await Pick(5618,"клён");
        await Tap(ExpandPhoto,23);
        Hold(54);
        await Tap(ReturnToGallery,24);
        LightTheme.IsChecked=true;
        await LayoutPhotoWindow(size);
        await Pick(5562,"водопад");
        Hold(27);
        RgbTheme.IsChecked=true;
        await LayoutPhotoWindow(size);
        await Pick(5622,"око");
        await Tap(ExpandPhoto,19);
        Hold(44);
        await Tap(ReturnToGallery,24);
        await Tap(PhotoPicker.Clear,15);
        await Tap(SettingsButton,21);
        Hold(44);
    }
}
