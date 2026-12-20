// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

// RimWorld discovers concrete Alert subclasses and handles the bell, pulse and click cycling.
internal sealed class Alert_TyphoonWarning : Alert_Critical
{
    private readonly TyphoonAlertRows rows = new();

    public override AlertReport GetReport() => rows.Collect(critical: true);
    public override string GetLabel() => rows.Label;
    public override TaggedString GetExplanation() => rows.Explanation;
}

internal sealed class Alert_TyphoonSigns : Alert
{
    private readonly TyphoonAlertRows rows = new();

    public Alert_TyphoonSigns() => defaultPriority = AlertPriority.Medium;

    public override AlertReport GetReport() => rows.Collect(critical: false);
    public override string GetLabel() => rows.Label;
    public override TaggedString GetExplanation() => rows.Explanation;
}

internal sealed class TyphoonAlertRows
{
    private readonly List<GlobalTargetInfo> targets = [];
    private readonly List<string> labels = [], details = [], colonies = [];
    internal string Label => string.Join("\n", labels);
    internal string Explanation => string.Join("\n\n", details);

    internal AlertReport Collect(bool critical)
    {
        labels.Clear();
        details.Clear();
        targets.Clear();
        colonies.Clear();
        if (Current.ProgramState != ProgramState.Playing) return false;
        foreach (var map in Find.Maps)
        {
            var (warning, signs) = TyphoonNotice.Read(map);
            if (critical && warning is { } pass)
                Countdown(map, pass);
            else if (!critical && signs != TyphoonSigns.None)
                Hints(map, signs);
            else continue;
            targets.Add(new GlobalTargetInfo(map.Center, map));
        }
        if (!critical && labels.Count > 1)
            for (int i = 0; i < labels.Count; i++)
                labels[i] = $"{colonies[i]} · {labels[i]}";
        return AlertReport.CulpritsAre(targets);
    }

    private void Countdown(Map map, TyphoonPass pass)
    {
        long remaining = pass.Arrival - GenTicks.TicksAbs;
        string time = remaining < Hour ? "LocalWeather_UnderHour".Translate() :
            "LocalWeather_HoursLeft".Translate((remaining + Hour - 1) / Hour);
        bool core = pass.Rain.CoreStart < pass.Rain.CoreEnd;
        string strength = (core ? "LocalWeather_StrongTyphoon" : "LocalWeather_WeakTyphoon").Translate();
        string line = "LocalWeather_TyphoonCountdown".Translate(strength, map.Parent.LabelCap, time);
        labels.Add(line);
        string advice = (pass.Eye ? "LocalWeather_WarningEye" :
            core ? "LocalWeather_WarningCore" : "LocalWeather_WarningBands").Translate();
        details.Add(line + "\n" + advice);
    }

    private void Hints(Map map, TyphoonSigns signs)
    {
        // The alert column is narrow, so it names each sign and the hover box describes it.
        var visible = new List<string>(3);
        var described = new List<string>(3);
        void Show(TyphoonSigns sign, string key)
        {
            if ((signs & sign) == 0) return;
            visible.Add(key.Translate());
            described.Add((key + "Tip").Translate());
        }
        Show(TyphoonSigns.Swells, "LocalWeather_Swells");
        Show(TyphoonSigns.Cirrus, "LocalWeather_Cirrus");
        Show(TyphoonSigns.Sunset, "LocalWeather_RedSunset");
        string line = string.Join(" · ", visible);
        string colony = map.Parent.LabelCap;
        colonies.Add(colony);
        labels.Add(line);
        details.Add(colony + "\n" + string.Join("\n", described));
    }
}
