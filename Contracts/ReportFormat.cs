using System.Security.Cryptography;
using System.Text;

namespace BlankLink.Reports;

public static class ReportFormat
{
    const string Prefix="Blank_link · Жалоба №";
    static readonly string[] Fields=[
        "Активный профиль: ", "Windows: ", "Регион Windows: ", "CPU: ", "Память: ", "Графика:",
        "Права администратора: ", "Диск клиента: ", "Драйверы WinDivert: ", "Автоконфигурация прокси: ",
        "Системный прокси Windows: ", "Активные интерфейсы:", "winws2.exe: ", "WinDivert.dll: ",
        "WinDivert64.sys: ", "winws: ", "winws2: ", "soundcloud.com · ", "api-v2.soundcloud.com · ",
        "a-v2.sndcdn.com · ", "playback.media-streaming.soundcloud.cloud · ", "discord.com · ",
        "gateway.discord.gg · ", "www.youtube.com · ", "redirector.googlevideo.com · ",
        "api.telegram.org · ", "github.com · "
    ];

    static string Normalize(string text)=>text.TrimStart('\uFEFF').ReplaceLineEndings("\n").TrimEnd('\n');

    public static string Number(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text))))[..20];

    public static string Wrap(string text)=>Prefix+Number(text)+"\r\n"+text;

    public static bool Read(string text,out string number)
    {
        number="";
        if(text.Any(c=>char.IsControl(c) && c is not ('\r' or '\n' or '\t')))return false;
        string body=Normalize(text);
        bool numbered=body.StartsWith(Prefix,StringComparison.Ordinal);
        if(numbered)
        {
            int split=body.IndexOf('\n');
            if(split<0)return false;
            string header=body[..split];
            body=body[(split+1)..];
            if(header!=Prefix+Number(body))return false;
        }
        var lines=body.Split('\n');
        int i=lines[0].StartsWith("Город / провайдер (со слов пользователя): ",StringComparison.Ordinal)?1:0;
        if(lines.Length<i+1+Fields.Length)return false;
        string version=lines[i].Split(' ')[1..].FirstOrDefault()??"";
        if(!Version.TryParse(version,out var parsed) || parsed.Revision<0 ||
           (numbered ? parsed<new Version(4,5,1,0) : version!="4.5.0.0"))return false;
        string start="Blank_link "+version+" · ";
        if(!lines[i].StartsWith(start,StringComparison.Ordinal) ||
            !DateTimeOffset.TryParseExact(lines[i][start.Length..],"u",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out _))return false;
        i++;
        foreach(string field in Fields)
            if(!lines[i++].StartsWith(field,StringComparison.Ordinal))return false;
        if(i<lines.Length)
        {
            if(!lines[i].StartsWith("Напрямую: ",StringComparison.Ordinal) &&
               !lines[i].StartsWith("Тест профилей: ",StringComparison.Ordinal))return false;
            if(!lines[^1].StartsWith("После проверки: ",StringComparison.Ordinal) || lines.Length-i>14)return false;
        }
        number=Number(body);
        return true;
    }
}
