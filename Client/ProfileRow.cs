using System.ComponentModel;

namespace BlankLink.Client;

internal sealed class ProfileRow(Strategy profile) : INotifyPropertyChanged
{
    internal Strategy Profile { get; } = profile;
    public string Name => Profile.Name;
    public int Position { get; internal set; }
    internal Measurement? Result { get; private set; }
    internal SoundCloudStatus? SoundCloud { get; private set; }
    internal string? Error { get; private set; }

    internal static string Duration(double? value) => value.HasValue
        ? value.Value < 1 ? "<1 мс" : $"{value.Value:0} мс"
        : "—";

    public string DiscordResult => Error is not null ? "Ошибка"
        : Result?.Discord == 0 ? "0/4" : Duration(Result?.DiscordTcp);

    public string YouTubeResult => Error is not null ? "Ошибка"
        : Result?.YouTube == 0 ? "0/4" : Duration(Result?.YouTubeMilliseconds);

    public string SoundCloudResult => Error is not null ? "Ошибка"
        : SoundCloud is null ? "—" : $"{SoundCloud.Count}/4";

    public string Hint => Profile.Description
        + (Error is null ? "" : Environment.NewLine + Error)
        + (Result is null ? "" : $"{Environment.NewLine}{Result.Summary}{Environment.NewLine}" +
            $"Discord TCP · {Duration(Result.DiscordTcp)}     YouTube HTTPS · {Duration(Result.YouTubeMilliseconds)}")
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
            Result = Result with { SoundCloud = status };
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    internal static ProfileRow? BestForDiscord(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.Discord > 0)
            .OrderByDescending(row => row.Result!.Discord)
            .ThenBy(row => row.Result!.DiscordTcp ?? double.PositiveInfinity).FirstOrDefault();

    internal static ProfileRow? BestForYouTube(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.YouTube > 0)
            .OrderByDescending(row => row.Result!.YouTube)
            .ThenBy(row => row.Result!.YouTubeMilliseconds ?? double.PositiveInfinity).FirstOrDefault();

    internal static ProfileRow? BestForSoundCloud(IEnumerable<ProfileRow> rows) =>
        rows.Where(row => row.Result?.SoundCloud.Complete == true)
            .OrderBy(row => row.Result!.SoundCloud.ElapsedMs).FirstOrDefault();

    public event PropertyChangedEventHandler? PropertyChanged;
}
