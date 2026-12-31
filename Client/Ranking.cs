using Microsoft.Win32;
using System.IO;
using System.Security;

namespace BlankLink.Client;

internal static class Ranking
{
    private const string Key = @"HKEY_CURRENT_USER\Software\Rezon";
    private const string Value = "Order48";

    private static double Ms(double? ms) => ms is double value && double.IsFinite(value) && value >= 0
        ? value : double.PositiveInfinity;

    private static double[] Times(Measurement? m) =>
    [
        Ms(m?.DiscordReady == true ? m.DiscordScore : null),
        Ms(m?.YouTube >= 3 ? m.YouTubeScore : null),
        Ms(m?.SoundCloud.Complete == true ? m.SoundCloud.ElapsedMs : null)
    ];

    // A healthy Discord result requires a real Gateway Hello and repeated TCP probes.
    internal static bool Available(Measurement? m) =>
        m is { DiscordReady: true, YouTube: >= 3, SoundCloud.Complete: true, YouTubeMilliseconds: not null };

    internal static ProfileRow[] Sort(ProfileRow[] rows)
    {
        var pool = rows.Select(row => new { row, m = row.Result, times = Times(row.Result) }).ToArray();
        // Compare ranks within the same availability tier. Each service gets one equal vote.
        return pool.Select(item =>
        {
            int weakest = item.m is { } m ? Math.Min(m.Discord, Math.Min(m.YouTube, m.SoundCloud.Count)) : -1;
            return new { item.row, ok = Available(item.m), weakest, total = item.m?.Total ?? -1, item.times };
        })
        .GroupBy(x => (x.ok,x.weakest,x.total))
        .OrderByDescending(group => group.Key.ok)
        .ThenByDescending(group => group.Key.weakest)
        .ThenByDescending(group => group.Key.total)
        .SelectMany(group => group.Select(entry =>
        {
            var ranks = Enumerable.Range(0,3).Select(i => group.Count(p => p.times[i] < entry.times[i])).ToArray();
            return new { entry.row, sum = ranks.Sum(), worst = ranks.Max() };
        }).OrderBy(x => x.sum).ThenBy(x => x.worst))
        .Select(x => x.row).ToArray();
    }

    internal static bool Save(ProfileRow[] rows)
    {
        try
        {
            Registry.SetValue(Key,Value,rows.Select(x => x.Name + "|" + x.Variant).ToArray(), RegistryValueKind.MultiString);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        { return false; }
    }

    internal static ProfileRow[] Restore(ProfileRow[] defaults, Strategy[] candidates)
    {
        try
        {
            if (Registry.GetValue(Key,Value,null) is not string[] values || values.Length!=defaults.Length)
                return defaults;
            var options=candidates.ToDictionary(p=>p.Name+"|"+p.Code,StringComparer.Ordinal);
            if(!values.All(options.ContainsKey))return defaults;
            var selected=values.Select(value=>options[value]).ToArray();
            if(selected.Select(p=>p.Name).Distinct().Count()!=defaults.Length)return defaults;
            return selected.Select(p=>new ProfileRow(p)).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { }
        return defaults;
    }
}
