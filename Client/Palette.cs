using Microsoft.Win32;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;

namespace BlankLink.Client;

internal enum Edition { Dark, Light, Rgb }

internal static class Palette
{
    private const string Settings = @"HKEY_CURRENT_USER\Software\Rezon";
    internal static int ReadInt(string key,int fallback=0)
    {
        try
        {
            if (Registry.GetValue(Settings, key, fallback) is int value) return value;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) { }
        return fallback;
    }

    internal static Edition Read()
    {
        var theme=(Edition)ReadInt("Theme");
        return Enum.IsDefined(theme) ? theme : Edition.Dark;
    }

    internal static bool Save(Edition theme) => SaveInt("Theme",(int)theme);

    internal static bool SaveInt(string key,int value)
    {
        try
        {
            Registry.SetValue(Settings, key, value, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }


    internal static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);

    internal static LinearGradientBrush Fade(double angle, params string[] stops)
    {
        var brush = new LinearGradientBrush(ColorOf(stops[0]),ColorOf(stops[^1]),angle);
        brush.GradientStops.Clear();
        for (int i=0; i<stops.Length; i++)
            brush.GradientStops.Add(new GradientStop(ColorOf(stops[i]), i / (stops.Length - 1d)));
        brush.Freeze();
        return brush;
    }

    internal static void Apply(ResourceDictionary resources, Edition theme, StyleInfo? scene=null)
    {
        bool light = theme == Edition.Light, rgb = theme == Edition.Rgb;
        string Pick(string dark, string day, string spectrum) => light ? day : rgb ? spectrum : dark;
        void Define(string key, string dark, string day, string spectrum)
        {
            var brush = new SolidColorBrush(ColorOf(Pick(dark,day,spectrum)));
            brush.Freeze();
            resources[key] = brush;
        }

        Define("Canvas",     "090A0E", "EBEFF7", "09080F");
        Define("Frame",      "2D303A", "B4BFD1", "322B3B");
        Define("Ink",        "F5F6F9", "111B32", "FCF8FF");
        Define("Sub",        "A2A8B7", "515F79", "B0AABD");
        Define("Divider",    "25D7E0FF", "22354C75", "29E4D9F9");
        Define("Line",       "454954", "9DAAC0", "52495F");
        Define("Faint",      "818896", "64748B", "93899F");
        Define("Hover",      "12FFFFFF", "110743AA", "15F6E5FF");
        Define("Accent",     "8DB8FF", "174FC9", "F0ADFF");
        Define("Status",     "79B4FF", "1353C7", "84E2FF");
        Define("Alert",      "FFA393", "AB2831", "FFA491");
        Define("Discord",    "929DFF", "5359D9", "959DFF");
        Define("Video",      "FF454D", "E8162D", "FF4156");
        Define("SoundCloud", "FF823A", "E55300", "FF8D40");
        Define("Track",      "05070BB4", "DEE4F1", "08070F");
        Define("TrackBack",  "0C0D12", "DCE2ED", "0F0C16");
        Define("Radio",      "666D7B", "8A96AA", "746B84");
        Define("Chosen",     "FFFFFF", "1948AD", "FFFFFF");
        Define("ChosenSub",  "D4E5FF", "1D4AA3", "FFE1F4");
        Define("TestText",   "F6F8FF", "FFFFFF", "FFF8FF");
        Define("Plate",      "16171D", "FFFFFF", "1B1722");
        Define("Tip",        "262932", "FFFFFF", "272130");
        Define("Shadow",     "BB000000", "24304B7A", "C0000000");
        Define("PowerInk",   "F6FAFF", "FFFFFF", "FFF8FF");
        Define("Focus",      "ACCDFF", "1252C6", "EFB1FF");
        resources["ShadowColor"] = ColorOf(light ? "455D8A" : "000000");
        resources["GlowColor"] = ColorOf(Pick("5292FF","2569DD","F191FC"));
        resources["HeaderShade"] = light ? Fade(90,"EAF7FAFF","D8F7FAFF","9EF7FAFF","36F7FAFF","00F7FAFF") :
            Fade(90,"D0080B12","B6080B12","7F080B12","2E080B12","00080B12");
        resources["GlassWash"] = light ? Fade(68,"D5FFFFFF","C0F3F8FF","B8EDF4FF") :
            rgb ? Fade(70,"B2141023","A60E0D20","AF0B152C") : Fade(70,"B00B101B","A5080D18","B009101B");
        resources["GlassRim"] = light ? Fade(61,"FFFFFFFF","CBFFFFFF","4BFFFFFF","97FFFFFF") :
            rgb ? Fade(65,"C2FFF0EB","6EE99DD8","38AA92FF","7A8EEAFF") : Fade(65,"AAFFFFFF","50F3F7FF","1BDCEAFA","64FFFFFF");
        resources["GlassLens"] = rgb ? Fade(70,"B690649A","A329193B","B016192E","9834658C") :
            Fade(70,"9569778C","9C1D2639","AA0B1221","86152033");
        resources["LensRim"] = rgb ? Fade(54,"FFFDEB","FC94B9","A09B89FF","62E2FF","FFFFFF") :
            Fade(54,"FFFFFF","D4FFFFFF","53E4F6FF","A7E6EFFF","FAFFFFFF");
        resources["Surface"] = light ? Fade(80,"FFFFFF","F8FAFF") :
            rgb ? Fade(75,"211C2A","141218","121117") : Fade(78,"1F2027","16171C","131419");
        resources["Edge"] = light ? Fade(100,"FFFFFF","F1F4FA","D5DDEA") :
            Fade(95,"46FFFFFF","17E5EAFF","0DF1F4FF","22ECF2FF");
        resources["ActiveTheme"] = light ? Fade(90,"FFFFFF","F8FAFF") :
            rgb ? Fade(90,"493451","312439") : Fade(90,"3D404A","292C36");
        resources["Stage"] = light ? Fade(65,"EBF0F9","E6ECF7","F7FAFF") :
            rgb ? Fade(56,"08080A","0F0B16","0A0910") : Fade(61,"09090B","090A0E","10131C");
        resources["Selected"] = light ? Fade(12,"BED6FF","E4EDFF") :
            rgb ? Fade(12,"683063","422650","21243B") : Fade(12,"214888","1C335B","192844");
        resources["SelectedEdge"] = light ? Fade(35,"88B4FF","BFD6FF") :
            rgb ? Fade(12,"D6739E","A376DF","517AA7") : Fade(12,"4B91FF","426AB0","304979");
        resources["Action"] = light ? Fade(90,"3775EE","1950C7") :
            rgb ? Fade(85,"493351","242439") : Fade(90,"373B46","252933");
        resources["Mark"] = light ? Fade(72,"3C8DF9","1A4FD8") :
            rgb ? Fade(52,"FF8584","ED65FF","65DBFF") : Fade(65,"81CBFF","3580FF","355AEC");
        resources["Card"] = light ? Fade(95,"FFFFFF","F5F8FF") :
            rgb ? Fade(76,"241C27","17141E","161924") : Fade(86,"20222C","181A22","13151C");
        resources["Chip"] = light ? Fade(70,"DDEBFF","EAF2FF") :
            rgb ? Fade(70,"49304B","332944") : Fade(70,"223454","1E2A44");
        resources["Spectrum"] = Fade(45,"FF7166","FFD05F","66FFF5","5496FF","E474FF");
        Define("HoverPlate", "242B3A","FFFFFF","30283B");
        Define("InputEdge", "39445D","C6D4EB","504461");
        Define("ToolFill", "1AFFFFFF","6DFFFFFF","1FFFF4FF");
        if (scene is null)
        {
            // Secondary information must stay legible on a bright sky or dark mountain.
            Define("Sub", "D6DFEE", "354361", "E8E2F3");
            Define("Radio", "88ECF3FF", "88465878", "8DF7E6FF");
            Define("TrackBack", "720A101A", "70FFFFFF", "660F0C1B");
            Define("Divider", "37E9F0FF", "34475A77", "3AEDE4FF");
            Define("Status", "A6D4FF", "103F94", "A7EFFF");
            Define("Alert", "FFC9B9", "8F1727", "FFC2DF");
            resources["Selected"] = light ? Fade(12,"EFBAD6FF","C6EAF3FF") :
                rgb ? Fade(12,"DB6D326F","C2472F60","B121304C") : Fade(12,"DE28549B","C629467F","B51F3458");
        }
        if (scene is not null)
            scene.Apply(resources,theme);
        foreach (var key in new[] { "Tip", "Ink", "Edge" })
            Application.Current.Resources[key] = resources[key];
    }
}
