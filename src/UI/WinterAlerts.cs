// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

/// <summary>Counts down to a winter storm. High priority, not critical: it is hard weather, but seldom deadly like a typhoon.</summary>
internal sealed class Alert_WinterStorm : Alert
{
    private readonly WinterAlertRows rows = new();

    public Alert_WinterStorm() => defaultPriority = AlertPriority.High;

    public override AlertReport GetReport() => rows.Collect(warning: true);
    public override string GetLabel() => rows.Label;
    public override TaggedString GetExplanation() => rows.Explanation;
}

internal sealed class Alert_WinterSigns : Alert
{
    private readonly WinterAlertRows rows = new();

    public Alert_WinterSigns() => defaultPriority = AlertPriority.Medium;

    public override AlertReport GetReport() => rows.Collect(warning: false);
    public override string GetLabel() => rows.Label;
    public override TaggedString GetExplanation() => rows.Explanation;
}

internal sealed class WinterAlertRows
{
    private readonly List<GlobalTargetInfo> targets = [];
    private readonly List<string> labels = [], details = [], colonies = [];
    internal string Label => string.Join("\n", labels);
    internal string Explanation => string.Join("\n\n", details);

    internal AlertReport Collect(bool warning)
    {
        labels.Clear();
        details.Clear();
        targets.Clear();
        colonies.Clear();
        if (Current.ProgramState != ProgramState.Playing)
            return false;
        foreach (Map map in Find.Maps)
            if (warning ? Countdown(map) : Hints(map))
                targets.Add(new GlobalTargetInfo(map.Center, map));
        if (!warning && labels.Count > 1)
            for (int i = 0; i < labels.Count; i++)
                labels[i] = $"{colonies[i]} · {labels[i]}";
        return AlertReport.CulpritsAre(targets);
    }

    private bool Countdown(Map map)
    {
        if (WinterNotice.Warning(map) is not var (storm, worst))
            return false;
        long remaining = storm.Arrival - GenTicks.TicksAbs;
        string time = remaining < Hour ? "LocalWeather_UnderHour".Translate() : "LocalWeather_HoursLeft".Translate((remaining + Hour - 1) / Hour);
        string line = "LocalWeather_TyphoonCountdown".Translate("LocalWeather_WinterStorm".Translate(), map.Parent.LabelCap, time);
        labels.Add(line);
        details.Add(line + "\n" + ("LocalWeather_WinterStorm" + Brings(worst)).Translate());
        return true;
    }

    /// <summary>The ending of the text for a storm's worst weather.</summary>
    internal static string Brings(HourKind worst) => worst switch
    {
        HourKind.Blizzard => "Blizzard",
        HourKind.HeavySnow => "HeavySnow",
        HourKind.Snow => "Snow",
        HourKind.Rain or HourKind.Monsoon or HourKind.Thunder => "Rain",
        _ => "Wind",
    };

    private bool Hints(Map map)
    {
        WinterSigns signs = WinterNotice.Signs(map);
        var visible = new List<string>(2);
        var described = new List<string>(2);
        void Show(float weight, string key)
        {
            if (weight < WinterSigns.Seen)
                return;
            visible.Add(key.Translate());
            described.Add((key + "Tip").Translate());
        }
        Show(signs.Ring, TyphoonNotice.Daytime(map, GenTicks.TicksAbs) ? "LocalWeather_SunRing" : "LocalWeather_MoonRing");
        Show(signs.Sunrise, "LocalWeather_RedSunrise");
        if (visible.Count == 0)
            return false;
        string colony = map.Parent.LabelCap;
        colonies.Add(colony);
        labels.Add(string.Join(" · ", visible));
        details.Add(colony + "\n" + string.Join("\n", described));
        return true;
    }
}
