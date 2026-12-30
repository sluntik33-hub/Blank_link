using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class Welcome : Window
{
    readonly DispatcherTimer pulse = new() { Interval = TimeSpan.FromMilliseconds(90) };
    int frame, beats;
    public Welcome()
    {
        InitializeComponent();
        Palette.Apply(Resources,Palette.Read(),StyleInfo.All.FirstOrDefault(x=>(int)x.Id==Palette.ReadInt("Scene"))??StyleInfo.All[0]);
        DrawMound();
        pulse.Tick += (_, _) => { frame++; DrawMound(); if (--beats <= 0) pulse.Stop(); };
        Closed += (_, _) => pulse.Stop();
        Loaded += (_, _) =>
        {
            if (SystemParameters.ClientAreaAnimation)
            {
                Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
                    new DoubleAnimation(94,0,TimeSpan.FromMilliseconds(560)) { BeginTime=TimeSpan.FromMilliseconds(260),
                        EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut } });
                Form.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(320))
                    { BeginTime=TimeSpan.FromMilliseconds(620) });
                beats=11; pulse.Start();
            }
            else { Slide.Y=0; Form.Opacity=1; }
            Nick.Focus();
        };
    }

    void DrawMound()
    {
        string[] lines = new string[5];
        const string glyphs = "·:+*#";
        for (int y=0;y<5;y++)
        {
            char[] row = new char[13];
            for(int x=0;x<row.Length;x++)
            {
                double d=(x-6)/5.5;
                double height=4.4*Math.Exp(-2*d*d)+.32*Math.Sin(frame*.8+x);
                row[x]=height>=4.5-y ? glyphs[(x*3+y+frame)%glyphs.Length] : ' ';
            }
            lines[y]=new string(row);
        }
        Mound.Text=string.Join("\n",lines);
    }

    internal string DisplayName => Nick.Text.Trim();
    void Typed(object sender, RoutedEventArgs e)
    {
        if(ContinueButton==null)return;
        ContinueButton.IsEnabled=LocalSession.ValidDisplayName(DisplayName);
        Placeholder.Visibility=Nick.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        if(SystemParameters.ClientAreaAnimation){
            beats=5; pulse.Start();
            if(Nick.Text.Length>0){
                var chars=System.Globalization.StringInfo.ParseCombiningCharacters(Nick.Text);
                Flight.Text=Nick.Text[chars[^1]..];
                Fly.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty,new DoubleAnimation(30,72,TimeSpan.FromMilliseconds(240)));
                Flight.BeginAnimation(OpacityProperty,new DoubleAnimation(.8,0,TimeSpan.FromMilliseconds(240)));
            }
        }
    }
    void Accept(object sender,RoutedEventArgs e){if(LocalSession.ValidDisplayName(DisplayName))DialogResult=true;}
}
