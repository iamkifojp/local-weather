using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>A strong rainy-season storm from the real calendar at site 2, through its long heavy band and a reload.</summary>
public static partial class StormScheduleSteps
{
    private static ulong longStorm;
    private static List<StormSegment> longBands = [];

    private static string NameOf(StormWeather weather) => KnownWeather.ForStage(weather)!.defName;

    // Move the clock and the weather's age together, so the jump is not seen as a new start.
    private static void SkipTo(Map map, long tick)
    {
        map.weatherManager.curWeatherAge += (int)(tick - GenTicks.TicksAbs);
        SetAbs(tick);
        Find.TickManager.DoSingleTick();
    }

    [When("a strong rainy season storm reaches its heavy band", TimeoutSeconds = 180)]
    public static void LongStorm(PickleContext ctx)
    {
        Map map = MapAt(riverSouth);
        ScheduledWeather.ExtendedTrial = true;
        long from = GameOffset + 10L * GenDate.TicksPerDay;
        ctx.Require(ScheduledWeather.TryPlan(map.Tile, from, from + 10L * GenDate.TicksPerYear, out var episodes), "No plan.");
        var tally = episodes.Where(e => e.Type == StormType.Monsoon).GroupBy(e => Math.Min(2, (int)(e.Strength * 3))).OrderBy(g => g.Key)
            .Select(g => (All: g.Count(), Thunder: g.Count(e => e.Stages[1].Weather == StormWeather.RainyThunderstorm))).ToList();
        Log.Message($"[Long storm] ten years, thunder in heavy bands by strength: {string.Join(", ", tally.Select(t => $"{t.Thunder}/{t.All}"))}");
        var monsoons = episodes.Where(e => e.Type == StormType.Monsoon).ToList();
        Log.Message($"[Long storm] torrential {monsoons.Count(e => e.Stages[1].Weather == StormWeather.TorrentialRain)} of {monsoons.Count}");
        ctx.Assert(monsoons.All(e => e.Stages[1].Weather == StormWeather.TorrentialRain == e.Strength >= .75f), "Torrential rain outside the strongest storms");
        foreach (var e in episodes.Where(e => e.Type == StormType.Monsoon && e.Stages[1].Weather == StormWeather.TorrentialRain))
        {
            var bands = new List<StormSegment>();
            for (long t = e.Start; t < e.End && StormSchedule.At(episodes, t) is { } s && s.Episode == e.Id; t = s.End) bands.Add(s);
            // Uninterrupted from start to end, with a flood due at its peak.
            if (bands.Count != 3 || bands[0].Start != e.Start || bands[2].End != e.End || StormSchedule.At(episodes, e.Start - 1) != null ||
                bands[1].End - bands[1].Start != e.Stages[1].Ticks ||
                !StormFlood.Floods(e.Id, RiverFlood.ChanceAt(map.Tile, e.Type, e.Strength, (int)bands[1].Peak))) continue;
            (longStorm, longBands) = (e.Id, bands);
            break;
        }
        ctx.Require(longBands.Count == 3, "No strong uninterrupted flooding torrential storm in ten years.");
        Log.Message($"[Long storm] strength {StormSchedule.At(episodes, longBands[0].Start)!.Value.Strength:F2}: " +
            string.Join(", ", longBands.Select(b => $"{b.Weather} {(b.End - b.Start) / 2500f:F1} h")) +
            $", day {(longBands[0].Start - GameOffset) / 60000f:F1}");
        SetAbs(longBands[0].Start - 3);
        Ordinary(map, "Clear");
        RainLock(map.weatherDecider) = 0;
        ScheduledWeather.TrialEnabled = RiverFlood.EpisodeTrialEnabled = true;
        while (GenTicks.TicksAbs < longBands[0].Start) Find.TickManager.DoSingleTick();
        CheckStage(ctx, map, NameOf(longBands[0].Weather), longBands[0].Start, longBands[0].End);
        SkipTo(map, longBands[0].End - 5);
        CheckBand(ctx, map, 0);
        while (GenTicks.TicksAbs < longBands[1].Start) Find.TickManager.DoSingleTick();
        CheckBand(ctx, map, 1);
        ctx.Assert(longBands[1].End - longBands[1].Start >= 6 * GenDate.TicksPerHour, "The heavy band is short.");
        SkipTo(map, longBands[1].Peak - 5);
        ctx.Assert(RiverFloods(map).Count == 0, "Flood before the peak");
        while (GenTicks.TicksAbs < longBands[1].Peak + 500) Find.TickManager.DoSingleTick();
        ctx.Assert(RiverFloods(map).Count == 1, "No flood at the peak");
        riverFloodId = RiverFloods(map).Single().thingIDNumber;
        CheckBand(ctx, map, 1);
    }

    // Consecutive bands can share one weather, which keeps its age. The remaining time must still be exact.
    private static void CheckBand(PickleContext ctx, Map map, int band)
    {
        var s = longBands[band];
        var manager = map.weatherManager;
        ctx.Assert(ScheduledWeather.Current(map) is { } now && now.Episode == longStorm && now.Stage == band, $"Wrong band: {ScheduledWeather.Current(map)}");
        ctx.Assert(manager.curWeather.defName == NameOf(s.Weather) &&
            Duration(map.weatherDecider) - manager.curWeatherAge + 1 == s.End - GenTicks.TicksAbs,
            $"Band {band}: {manager.curWeather.defName} {manager.curWeatherAge}/{Duration(map.weatherDecider)}, expected {s.Weather} until {s.End} at {GenTicks.TicksAbs}");
    }

    [Then("the long storm finishes on time with the same flood", TimeoutSeconds = 180)]
    public static void LongStormEnds(PickleContext ctx)
    {
        NoIncidents();
        Map map = MapAt(riverSouth);
        CheckBand(ctx, map, 1);
        SkipTo(map, longBands[1].End - 5);
        CheckBand(ctx, map, 1);
        var water = DefDatabase<ThingDef>.GetNamed("TorrentialRainFlood");
        ctx.Assert(map.listerThings.ThingsOfDef(water).Count == 1, "Expected one torrential flood after loading");
        while (GenTicks.TicksAbs < longBands[2].Start + 2) Find.TickManager.DoSingleTick();
        ctx.Assert(map.listerThings.ThingsOfDef(water).Count == 0, "Torrential water still rising after the heavy band");
        CheckBand(ctx, map, 2);
        ctx.Assert(RiverFloods(map).Single().thingIDNumber == riverFloodId, "A different or second flood after loading");
        SkipTo(map, longBands[2].End - 5);
        CheckBand(ctx, map, 2);
        while (GenTicks.TicksAbs < longBands[2].End) Find.TickManager.DoSingleTick();
        ctx.Assert(ScheduledWeather.Current(map) is not { } left || left.Episode != longStorm, "The storm ran over.");
        Log.Message($"[Long storm] finished on time, then {map.weatherManager.curWeather.defName}");
    }
}
