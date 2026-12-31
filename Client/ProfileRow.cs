using System.ComponentModel;

namespace BlankLink.Client;

internal sealed class ProfileRow(Strategy profile) : INotifyPropertyChanged
{
    internal Strategy Profile { get; private set; } = profile;
    private readonly Dictionary<Strategy, (Measurement? Result, string? Error)> measured = new();
    public string Variant => Profile.Code;
    internal void Remember(Strategy choice, Measurement? result, string? error = null)
    {
        if(choice.Name != Name) throw new ArgumentException("Вариант другого профиля.");
        measured[choice] = (result,error);
    }
    internal void Select(Strategy choice)
    {
        if(choice.Name != Name) throw new ArgumentException("Вариант другого профиля.");
        Profile = choice;
        var last=measured.GetValueOrDefault(choice);
        Update(last.Result,last.Error);
    }
    internal void Reset()
    {
        measured.Clear();
        Update(null);
    }
    internal string StatusOf(Strategy choice) =>
        measured.TryGetValue(choice,out var last) ? last.Result?.Summary ?? last.Error ?? "" : "";
    internal string? DetailOf(Strategy choice)
    {
        if (!measured.TryGetValue(choice,out var item) || item.Result is not { } m) return null;
        return $"Discord TCP · {Duration(m.DiscordTcp)}     YouTube HTTPS · {Duration(m.YouTubeMilliseconds)}\n" +
               $"{m.Stability}\nSoundCloud · {m.SoundCloud.Detail} · {Duration(m.SoundCloud.ElapsedMs)}";
    }
    internal string ReportLine()
    {
        string Describe(Strategy option)
        {
            var item=measured[option];
            var result=item.Result;
            string summary=result?.Summary ?? item.Error ?? "нет ответа";
            string heading=option==Profile ? summary+" · выбран "+option.Code : option.Code+" · "+summary;
            if(result==null)return heading;
            return $"{heading} · {result.EndpointDetail} · {result.Stability} · Discord TCP {Duration(result.DiscordTcp)} · YouTube HTTPS {Duration(result.YouTubeMilliseconds)} · {result.SoundCloud.ProbeDetails}";
        }
        return Name+": "+string.Join(" / ",measured.Keys.OrderByDescending(option=>option==Profile).Select(Describe));
    }
    internal void SelectBest()
    {
        var pool=measured.Select(pair=>{
            var row=new ProfileRow(pair.Key);
            row.Update(pair.Value.Result,pair.Value.Error);
            return row;
        }).ToArray();
        if(pool.Any(r=>r.Result?.Total>0))Select(Ranking.Sort(pool)[0].Profile);
        else if(measured.Count>0)Select(measured.Keys.First());
    }
    public string Name => Profile.Name;
    public int Position { get; internal set; }
    internal Measurement? Result { get; private set; }
    internal SoundCloudStatus? SoundCloud { get; private set; }
    internal string? Error { get; private set; }

    internal static string Duration(double? value) => value.HasValue
        ? value.Value < 1 ? "<1 мс" : $"{value.Value:0} мс"
        : "—";

    public string DiscordResult => Error is not null ? "Ошибка"
        : Result is { DiscordReady: false } ? $"{Result.Discord}/4" : Duration(Result?.DiscordTcp);

    public string YouTubeResult => Error is not null ? "Ошибка"
        : Result is { YouTube: < 3 } ? $"{Result.YouTube}/4" : Duration(Result?.YouTubeMilliseconds);

    public string SoundCloudResult => Error is not null ? "Ошибка"
        : SoundCloud is null ? "—" : $"{SoundCloud.Count}/4";

    public string Hint => Profile.Description
        + (Error is null ? "" : Environment.NewLine + Error)
        + (Result is null ? "" : $"{Environment.NewLine}{Result.Summary}{Environment.NewLine}" +
            $"Discord TCP · {Duration(Result.DiscordTcp)}     YouTube HTTPS · {Duration(Result.YouTubeMilliseconds)}\n" +
            Result.Stability)
        + (SoundCloud is null ? "" : $"{Environment.NewLine}SoundCloud · {SoundCloud.Detail} · {Duration(SoundCloud.ElapsedMs)}");

    internal void Update(Measurement? measurement, string? error = null)
    {
        Result = measurement;
        SoundCloud = measurement?.SoundCloud;
        Error = error;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    internal void UpdateSoundCloud(SoundCloudStatus status)
    {
        Error = null;
        SoundCloud = status;
        if (Result is not null)
        {
            Result = Result with { SoundCloud = status };
            Remember(Profile,Result);
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    internal static ProfileRow? BestForDiscord(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.DiscordReady == true)
            .OrderByDescending(row => row.Result!.Discord)
            .ThenBy(row => row.Result!.DiscordScore).FirstOrDefault();

    internal static ProfileRow? BestForYouTube(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.YouTube >= 3)
            .OrderByDescending(row => row.Result!.YouTube)
            .ThenBy(row => row.Result!.YouTubeScore).FirstOrDefault();

    internal static ProfileRow? BestForSoundCloud(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.SoundCloud.Complete == true)
            .OrderBy(row => row.Result!.SoundCloud.ElapsedMs).FirstOrDefault();

    public event PropertyChangedEventHandler? PropertyChanged;
}
