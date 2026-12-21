using System;
using System.Collections.Generic;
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
    // A flat river coast facing the open sea. Site 7 lies on a narrow one, where typhoons no longer form.
    private const int Coast = 284348;
    // Tile numbers mean other places on the full planet.
    private const int FullPlanetStart = 3331;
    private const int First = 2 * TyphoonSchedule.Year;
    private const int Last = First + 20 * TyphoonSchedule.Year;
    private static TyphoonPass[] coastPlan = [], otherPlan = [];
    private static int otherTile;
    private static long[] contactEnds = [];

    [Given("the typhoon outlook is recorded on the development coast", TimeoutSeconds = 300)]
    public static async Task RecordTyphoons(PickleContext ctx)
    {
        StormFixtureBaseline.RequireValidatedProfileTag(ctx);
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        await StormFixtureSteps.GenerateWorldAndStart(ctx, StormFixtureBaseline.DevWorldSeed,
            StormFixtureBaseline.DevWorldCoverage, Coast);
        if (!UnityData.IsInMainThread) await ctx.WaitFrames(1);
        StormFixtureBaseline.SiteSpec[] sites = [new("coast", "typhoon", Coast), StormFixtureBaseline.DevSites.Single(s => s.Code == "1")];
        StormFixtureBaseline.OpenMaps(ctx, sites);
        NoIncidents();
        otherTile = sites.Single(s => s.Code == "1").TileId;
        var rng = SettlementTimingProbe.getRandState();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        coastPlan = TileTyphoons.Between(new(Coast), First, Last).ToArray();
        var first = clock.Elapsed.TotalMilliseconds;
        for (int i = 0; i < 1000; i++) TileTyphoons.Outlook(new(Coast), First);
        Log.Message($"[Typhoon] first 20-year query {first:F1} ms, outlook {(clock.Elapsed.TotalMilliseconds - first) / 1000:F4} ms");
        otherPlan = TileTyphoons.Between(new(otherTile), First, Last).ToArray();
        contactEnds = coastPlan.Select(pass => TileTyphoons.TrackUntil(new(Coast), pass)).ToArray();
        ctx.Require(coastPlan.Length > 0, "No typhoon reaches the river coast in 20 years");
        ctx.Assert(rng == SettlementTimingProbe.getRandState(), "Outlook advanced game RNG");
        var p = coastPlan[0];
        Find.TickManager.DebugSetTicksGame((int)(p.Warning - GameOffset));
        Log.Message($"[Typhoon] coast count {coastPlan.Length}, site 1 {otherPlan.Length}, first {p}");
    }

    [Then("the typhoon warnings and tracks reconstruct", TimeoutSeconds = 120)]
    public static void CheckTyphoons(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "Typhoon queries require the game thread");
        ctx.Assert(otherPlan.SequenceEqual(TileTyphoons.Between(MapAt(otherTile).Tile, First, Last)) &&
            coastPlan.SequenceEqual(TileTyphoons.Between(MapAt(Coast).Tile, First, Last)), "Calendar changed on reload");
        ctx.Assert(contactEnds.SequenceEqual(coastPlan.Select(pass => TileTyphoons.TrackUntil(new(Coast), pass))) &&
            coastPlan.Select((pass, i) => contactEnds[i] >= pass.Departure).All(ok => ok), "Tracking changed on reload or lost a local passage");
        Log.Message($"[Typhoon] tracked after passage: {coastPlan.Where((pass, i) => contactEnds[i] > pass.Departure).Count()}/{coastPlan.Length}");
        NoTwoStormsStayTogether(ctx);
        ForestRainCounts(ctx);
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
        var open = Sea(0, 0, 30);
        var track = Track(open);
        var hit = track.Project(169, -29, 0)!.Value;
        ctx.Assert(hit == track.Project(-191, -29, 0) && hit.Arrival == track.Start + 5 * Day - 15 * Hour / 2 && hit.Formed == track.Start &&
            hit.Strength > track.Project(169, -29, .5)?.Strength && track.Project(169, 29, 0) == null &&
            track.Project(160, -29, 0) == null && track.Project(-179.8, -44, 0)?.Arrival == track.Start + 13 * Day / 2 - 15 * Hour / 2,
            "Seam, inland, near miss or recurvature");
        // It starts as little more than rain, cannot have a core before it matures, and is never announced before it forms.
        var young = track.Project(-175, -15, 0)!.Value;
        ctx.Assert(young.Strength < .25f && young.Arrival == track.Start && young.Warning == track.Start && hit.Warning == hit.Arrival - 12 * Hour &&
            TyphoonSchedule.Grown(1.99, 2) < .4 && TyphoonSchedule.Grown(2, 2) == .4 &&
            Enumerable.Range(0, 18).SelectMany(x => Enumerable.Range(0, 30).Select(y => track.Project(-175 - x, -14 - y, 0)))
                .All(p => p is not { Strength: >= .4f } q || q.Arrival + 15 * Hour / 2 >= track.Start + 2 * Day), $"Growth {young}");
        // Its reach follows its strength: a place 5.5 degrees from the line feels the grown storm and not the young one.
        ctx.Assert(track.Project(-175, -9.5, 0) == null && track.Project(169 - 5 / Math.Cos(29 * Math.PI / 180), -29, 0) != null, "Reach does not follow strength");
        // A tile of land takes 7%. An island costs some strength, a continent kills the storm, and cool sea fades it.
        double island = Track(Sea(25, 26, 30)).Project(169, -29, 0)?.Strength ?? 0;
        ctx.Assert(Math.Abs(TyphoonSchedule.Advance(1, 1, 1, double.NaN, .3, .3, .1) - .93) < 1e-9 &&
            track.Reached == 1 && island > .4 && island < hit.Strength && Track(Sea(21, 35, 30)).Reached < .7 &&
            Track(Sea(0, 0, 20)).Reached < 1 &&
            !(Track(Sea(0, 0, 20)).Project(169, -29, 0)?.Strength >= hit.Strength), $"Land or cool sea, island {island}");
        // Straight belts turn storms evenly. A dip draws the turn to its east side, in its own hemisphere only.
        double Turn(TyphoonSurface s, double belt) => Enumerable.Range(0, 100).Average(i => s.TurnWest(0, belt, (i + .5) / 100));
        var dipped = Sea(0, 0, 30);
        dipped.SetBelts(south: false, [.. Enumerable.Range(0, 360).Select(i => -8 * MathF.Exp(-(i - 160) * (i - 160) / 32f))]);
        ctx.Assert(Math.Abs(Turn(open, 15) - 11) < .01 && Turn(dipped, 15) > 13 && Math.Abs(Turn(dipped, -15) - 11) < .01,
            $"Dip pull {Turn(open, 15)}, {Turn(dipped, 15)}, {Turn(dipped, -15)}");
        // Warmth alone decides when. The same spring phase forms storms over warm sea and none over cool sea.
        int Formed(double sea) => Enumerable.Range(0, 2000).Count(d =>
            TyphoonSchedule.Roll(1, 2, 3, 0, -15, d, -.3f, sea, open) != null);
        ctx.Assert(Formed(30) > Formed(26.5) && Formed(26.5) > 0 && Formed(25.9) == 0, "Formation does not follow the sea");
        // The centre follows the path and fades with the storm. No storm forms within 1,500 km of a living one's centre.
        TyphoonTrack At(ulong id, double days, double longitude) => new(id, 2, track.Start + (long)(days * Day), longitude, -15, 16, 6, 1, 0, 2, open);
        ctx.Assert(track.CentreAt(track.Start - 1) == null && track.CentreAt(track.Start) is { Longitude: -175, Belt: -15 } &&
            track.CentreAt(track.Start + 5 * Day) is { } turn && Math.Abs(turn.Belt + 29) < .01 && Math.Abs(turn.Longitude - 169) < .01 &&
            track.CentreAt(track.Start + 6 * Day) != null && track.CentreAt(track.Start + TyphoonTrack.Days * Day) == null, "The centre left its path");
        var kept = TyphoonSchedule.Spaced([At(5, 6, -175), At(4, 1, -160), At(3, .5, -170), track], []).Select(t => t.Id).ToList();
        ctx.Assert(kept.SequenceEqual([1UL, 4UL, 5UL]) && TyphoonSchedule.Spaced([At(3, .5, -170)], [track]).Count == 0,
            $"Storms formed too close together: {string.Join(" ", kept)}");
        // Where two meet, the weaker (younger) dies there. Equals go by ID, and a dead storm ends no other.
        List<TyphoonTrack> crowd = [At(1, 0, -175), At(2, .5, -170), At(3, 1, -164), At(9, 20, -175), At(8, 20, -170)];
        var met = TyphoonSchedule.Met(crowd);
        ctx.Assert(string.Join(" ", met.Select((s, i) => s == crowd[i] ? "on" : "ends")) == "on ends on ends on" &&
            met[1].CentreAt(track.Start + Day) == null && met[1].Id == 2, $"Wrong storms ended: {string.Join(" ", met.Select((s, i) => s == crowd[i] ? "on" : "ends"))}");
        // The calendar runs below zero on the first days of a game. Whole hours must still be found there.
        TyphoonTrack Early(ulong id, double days, double longitude) => new(id, 2, -20 * Day + 700 + (long)(days * Day), longitude, -15, 16, 6, 1, 0, 2, open);
        var early = TyphoonSchedule.Met([Early(1, 0, -175), Early(2, .5, -170)])[1];
        long firstHour = -(-early.Start / Hour) * Hour;
        ctx.Assert(early.Start < 0 && firstHour > early.Start && early.CentreAt(firstHour - 1) != null && early.CentreAt(firstHour) == null, "An early meeting missed its hour");
        ctx.Assert(open.At(0, double.NaN, 0) is (0, double.NaN) && open.At(0, 500, 0) is (0, double.NaN), "A bad place was read from the map");
        // A small warm sea shut in by land never forms one.
        TyphoonSurface lagoon = new(.29);
        for (int x = -10; x <= 10; x++)
            for (int y = 8; y < 25; y++)
                if (Math.Abs(x) <= 1 && Math.Abs(y - 15) <= 1) lagoon.AddOcean(x + .5, y + .5, 30, 30); else lagoon.AddLand(x + .5, y + .5);
        ctx.Assert(lagoon.Openness(.5, 15.5) == 0 && open.Openness(.5, -15.5) == 1 && Enumerable.Range(0, 2000).All(d =>
            TyphoonSchedule.Roll(1, 2, 3, .5, 15.5, d, 0, 30, lagoon) == null), "A lagoon formed a typhoon");
        TyphoonPass strong = new(1, 2, Day, .9f, false), weak = new(2, 2, Day + 16 * Hour, .3f, false);
        ctx.Assert(TyphoonSchedule.Outlook([strong, weak], Day + 10 * Hour) == new TyphoonOutlook(strong, weak) &&
            TyphoonSchedule.Outlook([strong, weak], weak.Arrival) == new TyphoonOutlook(weak, null),
            "A storm hid another one's warning or rain");
var plain = hit with { Eye = false };
        ctx.Assert(hit.Eye && hit.At(hit.Warning - 1) == TyphoonStage.None && hit.At(hit.Warning) == TyphoonStage.Warning &&
            hit.At(hit.Arrival) == TyphoonStage.Outer && hit.At(hit.Arrival + 5 * Hour) == TyphoonStage.Core &&
            hit.At(hit.Arrival + 7 * Hour) == TyphoonStage.Eye && hit.At(hit.Arrival + 9 * Hour) == TyphoonStage.Core &&
            hit.At(hit.Arrival + 12 * Hour) == TyphoonStage.Rear && hit.At(hit.Arrival + 15 * Hour) == TyphoonStage.Recovery &&
            hit.At(hit.Departure) == TyphoonStage.None && plain.At(hit.Arrival + 10 * Hour) == TyphoonStage.Rear &&
            (plain with { Strength = .3f }).At(hit.Arrival + 5 * Hour) == TyphoonStage.Rear, "Stage boundary or rollover");
        ScheduledWeather.ExtendedTrial = true;
        try
        {
            MeasureCoasts(ctx, 28, 30);
            MeasureCoasts(ctx, 30, 32);
            MeasureCoasts(ctx, 32, 40);
        }
        finally { ScheduledWeather.ExtendedTrial = false; }
    }

    /// <summary>A synthetic planet of sea at one temperature, with land filling the belts from low up to high.</summary>
    private static TyphoonSurface Sea(int low, int high, float temperature)
    {
        TyphoonSurface surface = new(.29);
        for (int x = -180; x < 180; x++)
            for (int y = 0; y < 64; y++)
                if (y >= low && y < high) surface.AddLand(x + .5, -y - .5);
                else surface.AddOcean(x + .5, -y - .5, temperature, temperature);
        return surface;
    }

    private static TyphoonTrack Track(TyphoonSurface surface) =>
        new(1, 2, TyphoonSchedule.Year - Hour, -175, -15, 16, 6, 1, 0, 2, surface);

    private static void MeasureCoasts(PickleContext ctx, int low, int high)
    {
        var surface = Find.WorldGrid.Surface;
        int count = 0, wet = 0, added = 0, overlap = 0, hits = 0, fronts = 0;
        var coasts = Enumerable.Range(0, surface.TilesCount).Where(i => !surface.Tiles[i].WaterCovered && TileStormReader.TryRead(new(i), out var c, out _) &&
            c.EastOcean == true && c.Moisture >= 1 && Math.Abs(c.Belt) >= low && Math.Abs(c.Belt) < high)
            .OrderBy(i => surface.LongLatOf(new PlanetTile(i)).x).ToList();
        ctx.Require(coasts.Count > 0, $"No moist east coast at {low}-{high}");
        // Spread around the planet, because one narrow sea gets no typhoons.
        foreach (int i in Enumerable.Range(0, 16).Select(k => coasts[k * coasts.Count / 16]).Distinct())
        {
            PlanetTile tile = new(i);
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
                    if (TyphoonSchedule.Outlook(passes, t).Current?.At(t) is TyphoonStage.Outer or TyphoonStage.Core or TyphoonStage.Rear)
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

    /// <summary>Over 40 years of the real calendar, living centres stay apart, and only the weaker of a meeting pair ends.</summary>
    private static void NoTwoStormsStayTogether(PickleContext ctx)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var storms = Enumerable.Range(0, 40).SelectMany(y => TileTyphoons.FormedIn(y)).OrderBy(s => s.Start).ToList();
        long took = watch.ElapsedMilliseconds;
        int ended = 0;
        for (int i = 0; i < storms.Count; i++)
            for (int j = i + 1; j < storms.Count && storms[j].Start < storms[i].EndTick; j++)
                for (long t = (storms[j].Start / Hour + 1) * Hour; storms[i].CentreAt(t - 1) is { } a && storms[j].CentreAt(t - 1) is { } b; t += Hour)
                {
                    bool close = TyphoonSchedule.Degrees(a.Longitude, a.Belt, b.Longitude, b.Belt) < TyphoonSchedule.Meeting;
                    bool first = storms[i].CentreAt(t) != null, second = storms[j].CentreAt(t) != null;
                    if (!close) continue;
                    ctx.Assert(first != second && (first ? a.Strength >= b.Strength : b.Strength >= a.Strength),
                        $"Storms {storms[i].Id} and {storms[j].Id} stayed together or the stronger one ended");
                    ended++;
                }
        Log.Message($"[Typhoon meetings] {storms.Count} storms in 40 years, {ended} ended by a stronger one, calendar {took} ms");
        ctx.Assert(ended > 0, "No storms met in 40 years");
    }

    /// <summary>The rain estimate must find a weather of the biome's own for our torrential bands in temperate forest.</summary>
    private static void ForestRainCounts(PickleContext ctx)
    {
        bool trial = ScheduledWeather.TrialEnabled, extended = ScheduledWeather.ExtendedTrial;
        ScheduledWeather.TrialEnabled = ScheduledWeather.ExtendedTrial = true;
        try
        {
            int torrential = 0;
            var tiles = Find.WorldGrid.Surface.Tiles;
            for (int i = 0; i < tiles.Count && torrential == 0; i += 7)
            {
                if (tiles[i].WaterCovered || tiles[i].PrimaryBiome?.defName != "TemperateForest" ||
                    !TileStormReader.TryRead(new(i), out var inputs, out _) || !inputs.Supported.HasFlag(StormPotential.Torrential) ||
                    !ScheduledWeather.TryPlan(new(i), First, First + 10 * 60 * Day, out var plan)) continue;
                torrential = plan.Sum(e => e.Stages.Count(s => s.Weather == StormWeather.TorrentialRain));
                if (torrential == 0) continue;
                var counted = KnownWeather.AskFor(KnownWeather.ForStage(StormWeather.TorrentialRain)!, tiles[i].PrimaryBiome);
                var year = TileRain.ForTile(new(i));
                Log.Message($"[Typhoon forest rain] tile {i}: {torrential} torrential bands in 10 years count as {counted}, " +
                    $"rain with storms {year?.Local.Average(p => p.Rain):P1}, without {year?.WithoutEpisodes?.Average(p => p.Rain):P1}");
                ctx.Assert(tiles[i].PrimaryBiome.baseWeatherCommonalities.Any(r => r.weather == counted && r.commonality > 0) && year != null, "The bands are missing from the estimate");
            }
            ctx.Assert(torrential > 0, "No temperate forest has a torrential band");
        }
        finally { (ScheduledWeather.TrialEnabled, ScheduledWeather.ExtendedTrial) = (trial, extended); }
    }
}
