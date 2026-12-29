using System.Windows;
using System.ComponentModel;
using System.Windows.Media;
using static BlankLink.Client.Palette;

namespace BlankLink.Client;

internal enum VisualStyle { Orbit, Circuit, Prism, Polar, Flow, Asteroids }
internal sealed record StyleInfo(VisualStyle Id, string Title, string Bright, string Shadow, string Day,
    string Tint, string Ink, string Mark, string Shape):INotifyPropertyChanged
{
    internal static readonly StyleInfo[] All =
    [
        new(VisualStyle.Orbit, "Орбита", "86C9FF", "235FB7","124EBC","5DADFF","F9FDFF",
            "M16.5,10 A6.5,6.5 0 1 1 3.5,10 A6.5,6.5 0 1 1 16.5,10 M3.5,10 C-7,18 18,13 19,7 Q19,5.6 16,6.4",
            "M3 21 L48 3 Q53 1 51 7 L37 49 Q36 53 33 49 L24 34 L42 12 L18 29 L3 25 Q0 23 3 21 Z M18 34 L24 41 L18 47 Z"),
        new(VisualStyle.Circuit, "Контур", "FFAA68", "9B3B16","983805","FF7F25","2C1108",
            "M6,1 V4 M10,1 V4 M14,1 V4 M6,16 V19 M10,16 V19 M14,16 V19 M1,6 H4 M1,10 H4 M1,14 H4 M16,6 H19 M16,10 H19 M16,14 H19 M4,4 H16 V16 H4 Z M8,8 H12 V12 H8 Z",
            "M26,2 V24 M14,8 A22,22 0 1 0 38,8"),
        new(VisualStyle.Prism, "Призма", "D1ABFF", "603FBC","6131A7","AF73FF","321954",
            "M1,7 L5,2 H15 L19,7 L10,18 Z M1,7 H19 M5,2 L10,18 L15,2",
            "M20,14 L27,7 A13,13 0 0 1 45,25 L38,32 M32,38 L25,45 A13,13 0 0 1 7,27 L14,20 M17,35 L35,17"),
        new(VisualStyle.Polar, "Полюс", "87F0ED", "195370","09516D","48D6FA","F0FFFF",
            "M2,10 A8,8 0 1 0 18,10 A8,8 0 1 0 2,10 M6,14 L8,8 L14,6 L12,12 Z",
            "F0 M5,47 L17,17 L47,5 L35,35 Z M21,21 L31,31 L39,13 Z"),
        new(VisualStyle.Flow, "Поток", "FF9BBE", "922651","9B1C54","FF6198","FFFBFE",
            "M1,12 C6,-2 10,20 19,6 M1,8 C6,-6 10,16 19,2 M1,16 C6,2 10,24 19,10",
            "M7,6 L26,26 L7,46 M30,6 L49,26 L30,46"),
        new(VisualStyle.Asteroids, "Астероиды", "E2E9F9", "465273","344675","91ABE2","F9FAFF",
            "M10,3 A7,7 0 1 0 17,10 M1,17 L19,3 M16,15 L19,15 M17.5,13.5 L17.5,16.5",
            "M26,4 V24 M13,10 A20,20 0 1 0 39,10")
    ];

    // WPF indexes selected items by hash. Loading new thumbnails and
    // attaching property listeners must never change a style's identity.
    public bool Equals(StyleInfo? other) => other?.Id == Id;
    public override int GetHashCode() => (int)Id;
    public string Name => Title;
    public ImageSource? Sample {get; private set;}
    public event PropertyChangedEventHandler? PropertyChanged;
    private Edition? loaded;
    public void ShowSample(Edition edition)
    {
        if(loaded==edition)return;
        Sample=LivingArt.Read(Id+"Thumb"+(edition==Edition.Light?"Day":edition==Edition.Rgb?"Rgb":""));
        loaded=edition;
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Sample)));
    }
    public Geometry SmallIcon { get; } = Geometry.Parse(Mark);
    internal Geometry Symbol {get;} = Geometry.Parse(Shape);
    internal static readonly Geometry Stop=Geometry.Parse("M13,5 H39 Q47,5 47,13 V39 Q47,47 39,47 H13 Q5,47 5,39 V13 Q5,5 13,5 Z");
    internal static readonly Geometry Hour=Geometry.Parse("M26,3 A23,23 0 1 1 25.99,3 M26,12 V26 L36,33");

    internal void Apply(ResourceDictionary r,Edition theme)
    {
        bool day=theme==Edition.Light;
        r["PowerInk"]=new SolidColorBrush(ColorOf(Ink));
        r["GlowColor"]=ColorOf(Tint);
        r["DialGlow"]=new SolidColorBrush(ColorOf(Tint));
        if(theme==Edition.Rgb)
        {
            var (left,mid,right)=Id switch
            {
                VisualStyle.Circuit=>("FF935A","FF60B7","71D0FF"),
                VisualStyle.Prism=>("FF99AF","B983FF","8CF7ED"),
                VisualStyle.Polar=>("D790FF","8A9BFF","57F4FF"),
                VisualStyle.Flow=>("FFA07A","EF67D7","89C7FF"),
                _=>("FF8FBB","BD8AFF","68EEFF")
            };
            r["Mark"]=Fade(51,left,mid,right);
            r["SelectedEdge"]=Fade(15,"BA"+left,"AC"+mid,"94"+right);
            r["Selected"]=Fade(8,"47"+left,"45"+mid,"27"+right);
            r["Accent"]=new SolidColorBrush(ColorOf(Id==VisualStyle.Polar?right:"FFD0F1"));
            r["GlowColor"]=ColorOf(mid);
            r["Status"]=new SolidColorBrush(ColorOf(right));
            r["Stage"]=Fade(58,"09090E","100E19","101321");
            return;
        }
        var accent=new SolidColorBrush(ColorOf(day?Day:Bright));
        r["Accent"]=r["Focus"]=r["Status"]=accent;
        r["Mark"]=day?Fade(62,Tint,Day):Fade(70,Bright,Tint,Shadow);
        r["SelectedEdge"]=day?Fade(7,"CC"+Tint,"66"+Tint):Fade(7,"CB"+Tint,"9F"+Shadow);
        r["Selected"]=day?Fade(6,"51"+Tint,"17"+Tint):Fade(8,"C1"+Shadow,"75"+Shadow,"2F"+Tint);
        r["ChosenSub"]=r["Chosen"]=day ? new SolidColorBrush(ColorOf("17213B")):Brushes.White;
        r["Chip"]=day?Fade(37,"23"+Tint,"11"+Tint):Fade(20,"54"+Shadow,"26"+Tint);
        if(day) r["Action"]=Fade(90,Day,Shadow);
    }
}
