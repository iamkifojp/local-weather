using System;
using System.Linq;
using System.Threading.Tasks;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    private const int Coast = 3331;
    private const int First = 2 * TyphoonSchedule.Year;
    private const int Last = First + 20 * TyphoonSchedule.Year;
    private static TyphoonPass[] coastPlan = [], otherPlan = [];
    private static int otherTile;

    [Given("the typhoon outlook is recorded on the development coast", TimeoutSeconds = 300)]
    public static async Task RecordTyphoons(PickleContext ctx)
    {
        StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, Coast);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        var sites = StormFixtureBaseline.DevSites.Where(s => s.Code is "7" or "1").ToArray();
        StormFixtureBaseline.OpenMaps(ctx, sites);
        NoIncidents();
        otherTile = sites.Single(s => s.Code == "1").TileId;
        var rng = SettlementTimingProbe.getRandState();
        coastPlan = TileTyphoons.Between(new(Coast), First, Last).ToArray();
        otherPlan = TileTyphoons.Between(new(otherTile), First, Last).ToArray();
        ctx.Require(coastPlan.Length > 0, "No typhoon reaches the river coast in 20 years");
        ctx.Assert(rng == SettlementTimingProbe.getRandState(), "Outlook advanced game RNG");
        var p = coastPlan[0];
        Find.TickManager.DebugSetTicksGame((int)(p.Warning - GameOffset));
        Log.Message($"[Typhoon] site 7 count {coastPlan.Length}, site 1 {otherPlan.Length}, first {p}");
    }

    [Then("the typhoon warnings and tracks reconstruct", TimeoutSeconds = 120)]
    public static void CheckTyphoons(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "Typhoon queries require the game thread");
        ctx.Assert(otherPlan.SequenceEqual(TileTyphoons.Between(MapAt(otherTile).Tile, First, Last)) &&
            coastPlan.SequenceEqual(TileTyphoons.Between(MapAt(Coast).Tile, First, Last)), "Calendar changed on reload");
        var p = coastPlan[0];
        foreach (long tick in new[] { p.Warning - 1, p.Warning, p.Arrival, p.Departure - 1, p.Departure, p.Warning })
            ctx.Assert(TileTyphoons.Outlook(new(Coast), tick) == TyphoonSchedule.Outlook([.. coastPlan], tick),
                $"Window mismatch at {tick}");
        var surface = Find.WorldGrid.Surface;
        ctx.Assert(surface.Tiles[p.Source].PrimaryBiome == BiomeDefOf.Ocean, "Non-ocean source");
        bool shared = false;
        for (int i = 0; i < surface.GetTileNeighborCount(new PlanetTile(Coast)); i++)
        {
            var tile = surface.GetTileNeighbor(new PlanetTile(Coast), i);
            if (TileTyphoons.Between(tile, First, Last).Any(q => q.Id == p.Id && q.Arrival != p.Arrival)) shared = true;
        }
        ctx.Assert(shared, "No staggered arrival on adjacent land");
        var track = new TyphoonTrack(1, 2, TyphoonSchedule.Year - Hour, -175, -15, 16, 6, 1);
        var hit = track.Project(169, -29, 0)!.Value;
        ctx.Assert(hit == track.Project(-191, -29, 0) && hit.Arrival == track.Start + Day / 2 &&
            hit.Strength > track.Project(169, -29, .5)?.Strength && track.Project(169, 29, 0) == null &&
            track.Project(160, -29, 0) == null && track.Project(-167, -44, 0)?.Arrival == track.Start + Day,
            "Seam, inland, near miss or recurvature");
        ctx.Assert(hit.At(hit.Warning - 1) == TyphoonStage.None && hit.At(hit.Warning) == TyphoonStage.Warning &&
            hit.At(hit.Arrival) == TyphoonStage.Outer && hit.At(hit.Arrival + 5 * Hour) == TyphoonStage.Core &&
            hit.At(hit.Arrival + 7 * Hour) == TyphoonStage.Eye && hit.At(hit.Arrival + 8 * Hour) == TyphoonStage.Core &&
            hit.At(hit.Arrival + 10 * Hour) == TyphoonStage.Rear && hit.At(hit.Arrival + 15 * Hour) == TyphoonStage.Recovery &&
            hit.At(hit.Departure) == TyphoonStage.None, "Stage boundary or rollover");
        ScheduledWeather.ExtendedTrial = true;
        try
        {
            MeasureCoasts(ctx, 28, 30);
            MeasureCoasts(ctx, 30, 32);
            MeasureCoasts(ctx, 32, 40);
        }
        finally { ScheduledWeather.ExtendedTrial = false; }
    }

    private static void MeasureCoasts(PickleContext ctx, int low, int high)
    {
        var surface = Find.WorldGrid.Surface;
        int count = 0, wet = 0, added = 0, overlap = 0, hits = 0, fronts = 0;
        for (int i = 0; i < surface.TilesCount && count < 16; i++)
        {
            PlanetTile tile = new(i);
            if (surface.Tiles[i].WaterCovered || !TileStormReader.TryRead(tile, out var c, out _) ||
                c.EastOcean != true || c.Moisture < 1 || Math.Abs(c.Belt) < low || Math.Abs(c.Belt) >= high) continue;
            count++;
            var passes = TileTyphoons.Between(tile, First, Last);
            ctx.Require(ScheduledWeather.TryPlan(tile, First, Last, out var episodes), $"Missing plan {i}");
            int autumn = surface.LongLatOf(tile).y > 0 ? 30 : 0;
            for (int year = First; year < Last; year += TyphoonSchedule.Year)
            {
                long start = year + autumn * Day, end = start + 15 * Day;
                var active = episodes.Where(e => e.Start < end && e.End > start).ToList();
                fronts += active.Count(e => e.Type == StormType.Marine && e.Start >= start);
                hits += passes.Count(e => e.Arrival >= start && e.Arrival < end);
                for (long t = start + Hour / 2; t < end; t += Hour)
                {
                    bool rain = StormSchedule.At(active, t)?.Weather is StormWeather.Rain or StormWeather.FoggyRain or StormWeather.RainyThunderstorm;
                    if (rain) wet++;
                    if (TyphoonSchedule.Outlook(passes, t)?.At(t) is TyphoonStage.Outer or TyphoonStage.Core or TyphoonStage.Rear)
                    {
                        if (rain) overlap++;
                        else added++;
                    }
                }
            }
        }
        Log.Message($"[Typhoon] belt {low}-{high} sites {count} autumn totals over 20 years: fronts {fronts}, hits {hits}, wet {wet}h, added {added}h, overlap {overlap}h");
        ctx.Assert(count > 0 && (low < 30 || hits > 0), $"No temperate coverage {low}");
    }
}
