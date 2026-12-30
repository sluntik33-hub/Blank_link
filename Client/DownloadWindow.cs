using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

internal sealed class DownloadWindow : Window
{
    const int Size = 340;
    readonly WriteableBitmap frame = new(Size, Size, 96, 96, PixelFormats.Bgr32, null);
    readonly int[] pixels = new int[Size * Size];
    readonly Grain[] particles = ParticleModel.Create().Take(ParticleModel.Surface)
        .Where(g => g.Seed.Z < .29f).OrderBy(g => g.Point.Y).ToArray();
    readonly TextBlock percent = new() { FontSize = 34, FontWeight = FontWeights.SemiBold, Text = "0%" };
    readonly TextBlock status = new() { FontSize = 14, Foreground = Brushes.LightSteelBlue, Text = "Подключение…" };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    Point cursor = new(-100,-100);
    double target, shown;
    bool complete;
    readonly long[] arrivals;
    bool dirty=true;
    int started;

    internal static async Task Preview(Window owner)
    {
        var demo = new DownloadWindow { Owner = owner, Title = "Предпросмотр обновления" };
        demo.Show();
        for (int step=0; step<100 && demo.IsVisible; step++)
        {
            demo.Update((step,100));
            demo.status.Text = "Предпросмотр";
            await Task.Delay(65);
        }
        if (!demo.IsVisible) return;
        await demo.Complete(CancellationToken.None);
        if (demo.IsVisible) demo.Close();
    }

    internal DownloadWindow()
    {
        arrivals = new long[particles.Length];
        Title = "Обновление Blank_link";
        Width = 400;
        Height = 500;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(10,13,24));
        Foreground = Brushes.White;
        var image = new Image { Cursor = System.Windows.Input.Cursors.Arrow, Source = frame, Width = Size, Height = Size };
        image.MouseMove += (_,e) => { cursor = e.GetPosition(image); Wake(); };
        image.MouseLeave += (_,_) => { cursor = new(-100,-100); Wake(); };
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (FrameworkElement item in new FrameworkElement[] { image, percent, status })
        {
            item.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(item);
        }
        Content = panel;
        timer.Tick += (_,_) => Draw();
        Closed += (_,_) => timer.Stop();
        Draw();
        StateChanged += (_,_) => Wake();
    }

    void Wake()
    {
        dirty=true;
        timer.IsEnabled=IsVisible && WindowState!=WindowState.Minimized;
    }

    internal void Update((long bytes,long? total) value)
    {
        if (complete) return;
        Wake();
        status.Text = $"Загружено {value.bytes / 1048576d:F1} МБ";
        if (value.total is > 0)
        {
            target = Math.Min(.999, (double)value.bytes / value.total.Value);
            percent.Text = $"{(int)(100*target)}%";
        }
        else percent.Text = "…";
    }

    internal async Task Complete(CancellationToken token)
    {
        complete = true;
        Wake();
        target = 1;
        percent.Text = "100%";
        status.Text = "Загружено";
        await Task.Delay(850,token);
    }

    void Draw()
    {
        bool animate = SystemParameters.ClientAreaAnimation;
        shown = animate ? Math.Min(target,shown+.1) : target;
        if (!dirty && shown>=target && (started==0 || Environment.TickCount64-arrivals[started-1]>430))
        {
            timer.Stop();
            return;
        }
        dirty=false;
        Array.Fill(pixels,0x0A0D18);
        int count = (int)(particles.Length * shown);
        long now = Environment.TickCount64;
        while (started<count) arrivals[started++] = now;
        for (int i=0; i<count; i++)
        {
            var grain = particles[i];
            double x = 170 + grain.Point.X*146;
            double y = 170 - grain.Point.Y*146;
            double flight = animate ? Math.Max(0,1-(now-arrivals[i])/380d) : 0;
            double angle = grain.Seed.X * Math.Tau;
            x += Math.Cos(angle)*350*flight*flight;
            y += Math.Sin(angle)*350*flight*flight;
            double dx=x-cursor.X, dy=y-cursor.Y;
            double highlight = Math.Max(0, 1 - (dx*dx + dy*dy)/400);
            if (x<0 || y<0 || x>=Size || y>=Size) continue;
            int index=(int)y*Size+(int)x;
            int light=(int)(45+125*grain.Seed.Y+45*highlight+70*flight);
            int previous=pixels[index];
            pixels[index]=(Math.Min(255,(previous>>16)+light)<<16)
                | (Math.Min(255,((previous>>8)&255)+light+15)<<8)
                | Math.Min(255,(previous&255)+light+60);
        }
        frame.WritePixels(new Int32Rect(0,0,Size,Size),pixels,Size*4,0);
    }
}
