// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>W3: one winter storm from the ship to the colony, with its signs, warning, map, damage, reload and clearing.</summary>
[PickleSteps]
public static class WinterW3Steps
{
    private const int Hour = GenDate.TicksPerHour;
    private const string Save = "LW-W3-storm";
    private static PlanetTile site;
    private static ulong storm;
    private static long arrival;
    private static bool lessons;
    private static string folder = "";

    [AfterScenario]
    public static void Cleanup()
    {
        WinterSky.Test = null;
        if (!site.Valid)
            return;
        site = PlanetTile.Invalid;
        Prefs.AdaptiveTrainingEnabled = lessons;
    }

    private static void Say(string text) => Log.Message("[W3] " + text.Replace("\n", " / "));

    private static async Task Shot(PickleContext ctx, string name)
    {
        Messages.Clear();
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
        await ctx.WaitFrames(5);
    }

    private static async Task Ground(PickleContext ctx, Map map, string name)
    {
        if (WorldRendererUtility.WorldSelected)
            CameraJumper.TryHideWorld();
        await ctx.WaitUntil(() => !WorldRendererUtility.WorldSelected, 10f);
        Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 34f);
        // Alerts are looked at in turn, a few each frame.
        await ctx.WaitFrames(150);
        await Shot(ctx, name);
    }

    private static WeatherSource Source(Map map) => AtmosphereColonies.Controls(map, out var source)
        ? source : throw new InvalidOperationException("No live weather");

    // How well each sign should show before a storm, from the hours alone.
    private static (float Streaks, float Ring, bool Dawn) Promise(WeatherSource source, WinterApproach next)
    {
        float streaks = 0, ring = 0;
        bool dawn = false;
        for (int lead = 35; lead > 12; lead--)
        {
            long t = next.Arrival - lead * Hour;
            if (t < next.Passage.Formed || !source.Covers(t) || source.HourAt(t) is not { Falling: FallingKind.None, InTyphoon: false } m || m.Low >= .45f)
                continue;
            if (lead > 24 && m.Sun > .1f)
                streaks = Math.Max(streaks, Mathf.Clamp01((m.High - .08f) / .08f));
            if (lead is < 24 and > 12)
            {
                ring = Math.Max(ring, Mathf.Clamp01((m.High - .32f) / .06f));
                dawn |= m.Sun <= .02f && source.HourAt(t + Hour).Sun > .02f && CloudTypes.Middle(m) != CloudType.Altostratus;
            }
        }
        return (streaks, ring, dawn);
    }

    [Then("the landing screen describes a cold coast with a winter storm on the way", TimeoutSeconds = 280)]
    public static async Task Landing(PickleContext ctx)
    {
        folder = Directory.CreateDirectory($".local/atmosphere/w3/{DateTime.Now:yyyyMMdd-HHmmss}").FullName;
        var coasts = await ColdCoasts(ctx);
        var init = Find.GameInitData;
        var surface = Find.WorldGrid.Surface;
        // The ship describes any coast whose storm is already on its way. The colony goes where the sky shows the signs best.
        PlanetTile soon = PlanetTile.Invalid;
        float best = -1;
        int asked = 0;
        float until = Time.realtimeSinceStartup + 60f;
        foreach (PlanetTile tile in coasts.OrderBy(t => Gen.HashCombineInt(t.tileId, 77)))
        {
            if (Time.realtimeSinceStartup > until || best >= 3.9f && soon.Valid)
                break;
            init.startingTile = tile;
            long now = GenTicks.TicksAbs;
            if (LandingPlanet.Hours(tile, now) is not { } hours)
                continue;
            asked++;
            if (!soon.Valid && WinterApproach.Within(hours, now, TyphoonWorldLayer.MostAhead).Any(a => a.Arrival > now + 12 * Hour))
                soon = tile;
            ulong seen = 0;
            for (long t = (now / Hour + 200) * Hour; hours.Covers(t + 60 * Hour); t += Hour)
            {
                if (hours.HourAt(t).Winter is not { } passage || passage.Id == seen)
                    continue;
                seen = passage.Id;
                WinterApproach next = new(passage, t);
                var (streaks, ring, dawn) = Promise(hours, next);
                float score = streaks + ring + (dawn ? 1 : 0) + (WinterNotice.Worst(tile, hours, next) >= HourKind.HeavySnow ? 1 : 0);
                if (score > best)
                    (best, site, storm, arrival) = (score, tile, passage.Id, t);
            }
            if (asked % 10 == 0)
                await ctx.WaitFrames(1);
        }
        ctx.Require(site.Valid && soon.Valid, $"No cold coast has a winter storm on the way ({coasts.Count} coasts, {asked} asked)");
        init.startingTile = site;
        var at = LandingPlanet.Hours(site, GenTicks.TicksAbs)!;
        WinterApproach chosen = new(at.HourAt(arrival).Winter!, arrival);
        Say($"folder {folder}; tile {site.tileId} at {surface.LongLatOf(site)}, {site.Tile.PrimaryBiome.defName}; storm {storm:X} in {(arrival - GenTicks.TicksAbs) / (float)Hour:F1} h, promise {Promise(at, chosen)}, worst {WinterNotice.Worst(site, at, chosen)}, score {best:F2}; asked {asked} of {coasts.Count} coasts");
        init.startingTile = soon;
        long landing = GenTicks.TicksAbs;
        long due = WinterApproach.Within(LandingPlanet.Hours(soon, landing)!, landing, TyphoonWorldLayer.MostAhead)[0].Arrival;
        string text = new StormPreview(soon).Read();
        Say("ship says: " + text);
        ctx.Assert(text.Contains("LocalWeather_LandingWinter".Translate(((int)(due - landing)).ToStringTicksToPeriod(allowSeconds: false))), "The landing text misses the storm");
        var drawn = LiveTyphoonMap.BeforeLanding(landing)!;
        Say($"ship's map: {drawn.Count(s => s.Winter != null)} winter storms, {drawn.Count(s => s.Winter == null)} typhoons");
        ctx.Assert(drawn.Any(s => s.Winter != null), "No winter storm on the ship's map");
        await Tab(ctx, soon, 300f);
        await ctx.WaitFrames(60);
        await Shot(ctx, "01-ship");
        var low = drawn.First(s => s.Winter != null);
        low.At(landing, out Vector3 middle, out _, out _, out _);
        PlanetTile under = coasts.MaxBy(t => Vector3.Dot(surface.GetTileCenter(t).normalized, middle));
        await Tab(ctx, under, 420f);
        await Shot(ctx, "01b-ship-far");
        init.startingTile = site;
    }

    [Then("the colony there meets the same winter storm from first signs to clearing", TimeoutSeconds = 290)]
    public static async Task Passage(PickleContext ctx)
    {
        await Settle(ctx, site);
        Map map = Find.CurrentMap;
        var source = Source(map);
        var warning = new Alert_WinterStorm();
        var hints = new Alert_WinterSigns();
        var next = WinterApproach.Next(source, arrival - Hour);
        ctx.Require(next is { } same && same.Passage.Id == storm && same.Arrival == arrival, $"The colony's storm is not the ship's: {next?.Arrival}, expected {arrival}");

        Jump(arrival - 36 * Hour - 60);
        ctx.Assert(WinterNotice.Signs(map) == default && WinterNotice.Warning(map) == null, "Signs before 36 hours");
        (float Most, long At) streaks = default, ringDay = default, ringNight = default, dawn = default;
        for (long t = arrival - 36 * Hour + 30; t < arrival - 12 * Hour; t += Hour / 4)
        {
            Jump(t);
            if (t % Hour < Hour / 4)
                Tick(3);
            ctx.Assert(!warning.GetReport().active, $"Warned {(arrival - t) / (float)Hour:F1} h ahead");
            WinterSigns signs = WinterNotice.Signs(map);
            bool day = TyphoonNotice.Daytime(map, GenTicks.TicksAbs);
            float lead = (arrival - t) / (float)Hour;
            ctx.Assert(lead < 24.01f ? signs.Streaks <= .01f : signs is { Ring: 0f, Sunrise: 0f }, $"A sign outside its time, {lead:F1} h ahead: {signs}");
            if (day && signs.Streaks > streaks.Most) streaks = (signs.Streaks, t);
            if (day && signs.Ring > ringDay.Most) ringDay = (signs.Ring, t);
            if (!day && signs.Ring > ringNight.Most) ringNight = (signs.Ring, t);
            if (signs.Sunrise > dawn.Most) dawn = (signs.Sunrise, t);
            if (t % (2 * Hour) < Hour / 4)
            {
                WeatherMoment sky = source.HourAt(t);
                Say($"{lead:F1} h before: {signs}, told {(hints.GetReport().active ? hints.GetLabel() : "nothing")}; {CloudTypes.Leading(sky)}, high {sky.High:F2} at {sky.HighMs:F0} m/s from {sky.HighFrom:F0}, low {sky.Low:F2}, {map.weatherManager.curWeather.defName}");
            }
        }
        Say($"most seen: streaks {streaks}, ring by day {ringDay}, by night {ringNight}, red sunrise {dawn}");
        foreach (var (name, sign) in new[] { ("02-streaks", streaks), ("03-ring-day", ringDay), ("04-ring-night", ringNight), ("05-red-sunrise", dawn) })
            if (sign.Most > .3f)
            {
                Jump(sign.At);
                Tick(200);
                await Ground(ctx, map, name);
                hints.GetReport();
                Say($"{name}: {hints.GetExplanation()}; panel shows {LiveSkyHud.Cloud}");
                if (name.Contains("ring"))
                    ctx.Assert(WinterSky.Signs(map).Ring < WinterSigns.Seen || LiveSkyHud.Cloud == CloudType.Cirrostratus, "The panel does not show the ring");
            }

        Jump(arrival - 12 * Hour - 60);
        ctx.Assert(!warning.GetReport().active, "Warned early");
        Jump(arrival - 12 * Hour);
        ctx.Assert(warning.GetReport().active && !hints.GetReport().active && warning.GetLabel().Contains("12 h"), "No warning at 12 hours");
        Say("warning: " + warning.GetExplanation());
        Say("outlook: " + new StormPreview(site).Read());
        Tick(60);
        await Ground(ctx, map, "06-warning");
        LocalWeatherMod.Settings!.RegionalStorms = false;
        ctx.Assert(!warning.GetReport().active && !Tracked(map).Any(), "Storm events off still warns or draws");
        LocalWeatherMod.Settings.RegionalStorms = true;
        ctx.Assert(Tracked(map).Contains(storm), "The warned storm is not on the world map");
        await Globe(ctx, "07-map-warning");
    }

    private static List<ulong> Tracked(Map map)
    {
        Dictionary<ulong, long> visible = [];
        LiveTyphoonMap.AddTracked(map, visible, []);
        return [.. visible.Keys];
    }

    private static async Task Globe(PickleContext ctx, string name)
    {
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        await Tab(ctx, site, 260f);
        await Shot(ctx, name);
    }

    [Then("the winter storm survives a reload, damages what gales reach, and clears", TimeoutSeconds = 290)]
    public static async Task Reload(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var source = Source(map);
        long last = source.HourAt(arrival).Winter!.LastHour * Hour;
        long peak = Enumerable.Range(0, (int)((last - arrival) / Hour) + 1).Select(i => arrival + i * (long)Hour)
            .Where(t => source.HourAt(t).Winter?.Id == storm).MaxBy(t => source.HourAt(t).Mm + source.HourAt(t).LocalMs / 5);
        Jump(peak - 600);
        Tick(700);
        await Ground(ctx, map, "08-storm");
        (int, ulong?, WeatherMoment, string, string) State(Map m) => (GenTicks.TicksAbs, Source(m).HourAt(GenTicks.TicksAbs).Winter?.Id,
            Source(m).At(GenTicks.TicksAbs) with { Winter = null }, m.weatherManager.curWeather.defName, string.Join(",", Tracked(m)));
        var before = State(map);
        ctx.Assert(before.Item2 == storm && WinterNotice.Warning(map) == null, "Expected the storm, and no warning of it");
        Say($"peak: {before}, last hour {(last - arrival) / Hour} h after arrival; {new StormPreview(site).Read()}");
        GameDataSaveLoader.SaveGame(Save);
        Game old = Current.Game;
        LongEventHandler.QueueLongEvent(() =>
        {
            GameDataSaveLoader.LoadGame(Save);
        }, "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.Game != null && Current.Game != old && Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        await ctx.WaitUntil(() => LiveAtmosphere.Active && AtmosphereColonies.Controls(Find.CurrentMap, out _) && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        map = Find.CurrentMap;
        source = Source(map);
        // Loading lets a few ticks pass before the pause.
        long ran = GenTicks.TicksAbs - before.Item1;
        Jump(before.Item1);
        var after = State(map);
        ctx.Assert(before == after && WinterNotice.Warning(map) == null, $"Reload changed the storm after {ran} ticks: {before} -> {after}");
        Say($"reload kept the storm, {ran} ticks passed while loading");
        await Globe(ctx, "09-map-storm");
        await Ground(ctx, map, "10-storm-reloaded");

        // Real gales here seldom reach the lowest limit, so one hour is made stronger to see that they count.
        LocalWeatherMod.Settings!.TyphoonDamage = WindDamageMode.Realistic;
        int year = (int)(before.Item1 / GenDate.TicksPerYear), at = (int)(before.Item1 / Hour % AtmosphereSystems.YearHours);
        WeatherMoment[] hours = Typhoon5C5Steps.GetYearHours(ctx, site, year);
        var kept = (hours[at], hours[at + 1]);
        int Health() => map.listerThings.AllThings.OfType<Plant>().Where(p => p.def.plant.IsTree).Sum(p => p.HitPoints);
        try
        {
            foreach (float ms in new[] { 20f, 40f })
            {
                (hours[at], hours[at + 1]) = (kept.Item1 with { LocalMs = ms, LocalFrom = 270f }, kept.Item2 with { LocalMs = ms, LocalFrom = 270f });
                Jump((before.Item1 / Hour) * (long)Hour);
                int was = Health();
                for (int i = 0; i < Hour - 1; i++)
                {
                    Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
                    TyphoonWindDamage.Tick(map, source);
                }
                int lost = was - Health();
                Say($"an hour at {ms} m/s: trees lost {lost} of {was} hit points");
                ctx.Assert(ms < 25 ? lost == 0 : lost > 0, $"Wrong damage at {ms} m/s: {lost}");
            }
        }
        finally
        {
            (hours[at], hours[at + 1]) = kept;
            LocalWeatherMod.Settings.TyphoonDamage = WindDamageMode.Balanced;
        }

        // What the player sees while the wind does damage, in daylight during the same storm.
        long bright = arrival;
        for (long t = arrival; t < last; t += Hour)
            if (source.HourAt(t).Winter?.Id == storm && source.HourAt(t).Sun > source.HourAt(bright).Sun)
                bright = t;
        at = (int)(bright / Hour % AtmosphereSystems.YearHours);
        kept = (hours[at], hours[at + 1]);
        try
        {
            foreach (var (ms, from, mode) in new[] { (20f, 270f, WindDamageMode.Balanced), (35f, 270f, WindDamageMode.Balanced), (55f, 215f, WindDamageMode.Realistic), (55f, 0f, WindDamageMode.None) })
            {
                LocalWeatherMod.Settings.TyphoonDamage = mode;
                (hours[at], hours[at + 1]) = (kept.Item1 with { LocalMs = ms, LocalFrom = from }, kept.Item2 with { LocalMs = ms, LocalFrom = from });
                WindStreaks.Clear();
                Jump(bright);
                Tick(60);
                await Ground(ctx, map, $"12-wind-{ms:F0}-from-{from:F0}-{mode}-still");
                int most = 0, hits = 0;
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                for (int i = 0; i < 150; i++)
                {
                    await ctx.WaitFrames(1);
                    (most, hits) = (Math.Max(most, WindStreaks.Shown.All), Math.Max(hits, WindStreaks.Shown.Hits));
                }
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                await Shot(ctx, $"13-wind-{ms:F0}-from-{from:F0}-{mode}");
                Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 20f);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                await ctx.WaitFrames(90);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                await Shot(ctx, $"14-near-{ms:F0}-from-{from:F0}-{mode}");
                Say($"wind {ms} m/s from {from}, {mode}: at most {most} streaks at once, {hits} of them hits, {WindStreaks.Shown} in the picture; light {map.skyManager.CurSkyGlow:F2}");
                ctx.Assert(ms < 33 || mode == WindDamageMode.None ? most == 0 : most > 0, "Streaks without damage, or damage without streaks");
                Tick(1);
                await ctx.WaitFrames(2);
            }
        }
        finally
        {
            (hours[at], hours[at + 1]) = kept;
            LocalWeatherMod.Settings.TyphoonDamage = WindDamageMode.Balanced;
        }

        for (long t = (GenTicks.TicksAbs / Hour + 1) * Hour; t <= last + 2 * Hour; t += Hour)
        {
            Jump(t);
            Tick(2);
            ctx.Assert(WinterNotice.Warning(map)?.Storm.Passage.Id != storm, $"Warned again {(t - arrival) / Hour} h after arrival");
        }
        Jump(last + 2 * Hour);
        Tick(120);
        ctx.Assert(source.HourAt(GenTicks.TicksAbs).Winter?.Id != storm, "The storm has not left");
        await Ground(ctx, map, "11-cleared");
        long gone = GenTicks.TicksAbs;
        while (Tracked(map).Contains(storm) && gone < last + 200 * Hour)
        {
            Jump(gone += Hour);
            Tick(2);
        }
        ctx.Assert(!Tracked(map).Contains(storm), "The storm never leaves the map");
        Say($"off the map {(gone - last) / Hour} h after its last hour; {new StormPreview(site).Read()}");

        // The looks at full strength, whatever this storm's own sky allowed.
        long noon = GenTicks.TicksAbs;
        for (int i = 0; i < 480 && (GenLocalDate.HourOfDay(map) != 10 || source.HourAt(noon) is not { Falling: FallingKind.None, Low: < .3f }); i++)
        {
            Jump(noon += Hour);
            Tick(1);
        }
        Say($"looks at {GenLocalDate.HourOfDay(map)} h, {(noon - last) / Hour} h after the storm, low cloud {source.HourAt(noon).Low:F2}");
        Tick(5000 / 25);
        WinterSky.Test = new(1f, 0f, 0f);
        Tick(1);
        await Ground(ctx, map, "20-panel-cirrus");
        ctx.Assert(LiveSkyHud.Cloud == CloudType.Cirrus, $"The panel shows {LiveSkyHud.Cloud} for the streaks");
        WinterSky.Test = null;
    }

    private static async Task<List<PlanetTile>> ColdCoasts(PickleContext ctx)
    {
        lessons = Prefs.AdaptiveTrainingEnabled;
        Prefs.AdaptiveTrainingEnabled = false;
        var init = Find.GameInitData;
        var surface = Find.WorldGrid.Surface;
        await ctx.WaitUntil(() => LandingPlanet.Ready() != null, 60f);
        // Places much like New York: 32 to 50 degrees from the equator, by the sea, with cold winters.
        var coasts = Enumerable.Range(0, surface.TilesCount).Select(i => new PlanetTile(i)).Where(t =>
            !surface.Tiles[t.tileId].WaterCovered && surface.Tiles[t.tileId].hilliness <= Hilliness.LargeHills &&
            Mathf.Abs(surface.LongLatOf(t).y) is > 32 and < 50 && GenTemperature.MinTemperatureAtTile(t) < 0 &&
            Enumerable.Range(0, surface.GetTileNeighborCount(t)).Any(n => surface.GetTileNeighbor(t, n).Tile.PrimaryBiome == BiomeDefOf.Ocean) &&
            TileFinder.IsValidTileForNewSettlement(t)).ToList();
        init.startingSeason = Season.Winter;
        return coasts;
    }

    [Then("the colony sees cirrus before a winter storm and a blizzard during a different storm", TimeoutSeconds = 300)]
    public static async Task WinterSkyCheck(PickleContext ctx)
    {
        folder = Directory.CreateDirectory($".local/atmosphere/w4/{DateTime.Now:yyyyMMdd-HHmmss}").FullName;
        var coasts = await ColdCoasts(ctx);
        long start = (GenTicks.TicksAbs / Hour + 250L) * Hour;
        long cirrus = 0, snow = 0;
        ulong firstStorm = 0;
        float until = Time.realtimeSinceStartup + 150f;
        int searched = 0;
        foreach (var tile in coasts.OrderBy(t => Gen.HashCombineInt(t.tileId, 77)))
        {
            if (snow != 0 || Time.realtimeSinceStartup > until)
                break;
            if (!PlanetsmithWorldTiles.TrySite(tile, out var place, out _) || place.AnnualRainMm < 500)
                continue;
            Find.GameInitData.startingTile = tile;
            cirrus = 0;
            // Read natural weather in time order. Keep the first clear sign while looking for a later storm.
            for (long year = start / GenDate.TicksPerYear; year < start / GenDate.TicksPerYear + 15 && snow == 0; year++)
            {
                long from = year * GenDate.TicksPerYear;
                if (LandingPlanet.Hours(tile, from) is not { } hours)
                    break;
                searched++;
                for (long t = Math.Max(start, from); hours.Covers(t + Hour); t += Hour)
                {
                    var m = hours.HourAt(t);
                    if (cirrus == 0)
                    {
                        if (m.Winter != null || m.InTyphoon || m.Falling != FallingKind.None || m.Sun < .1f)
                            continue;
                        long mid = t + Hour / 2;
                        var sky = hours.At(mid);
                        if (sky.Low > .36f || sky.High < .15f || sky.Mid > .45f ||
                            WinterApproach.Next(hours, mid) is not { } next || next.Arrival >= from + GenDate.TicksPerYear ||
                            WinterApproach.Fade(mid, next.Signs, next.Rings) < .8f)
                            continue;
                        (cirrus, firstStorm) = (t, next.Passage.Id);
                    }
                    else if (m.Winter is { } low && low.Id != firstStorm && t > cirrus + 36 * Hour &&
                        m.Mm >= 6 && m.LocalMs >= StormLooks.WhiteoutMs && m.Sun > .08f &&
                        GenTemperature.GetTemperatureFromSeasonAtTile((int)t, tile) + hours.At(t + Hour / 2).AnomalyC < -3)
                    {
                        (site, snow, storm) = (tile, t, low.Id);
                        break;
                    }
                }
                if (searched % 5 == 0) await ctx.WaitFrames(1);
            }
        }
        ctx.Require(snow != 0, $"No pair of storms in {searched} site-years");
        Log.Message($"[W4] {searched} site-years, tile {site.tileId}, cirrus {firstStorm:X} at {cirrus}, blizzard {storm:X} at {snow}");
        await Settle(ctx, site);
        Map map = Find.CurrentMap;
        var source = Source(map);
        foreach (var (time, name, id) in new[] { (cirrus, "cirrus", firstStorm), (snow, "blizzard", storm) })
        {
            Jump(time);
            await ctx.WaitUntil(() =>
            {
                LiveAtmosphere.Prepare(map);
                return source.Covers(time + Hour);
            }, 30f);
            Tick(1100);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            await ctx.WaitFrames(120);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            await Ground(ctx, map, name);
            // CaptureScreenshot writes asynchronously. Keep Pickle alive through the final PNG chunk.
            await ctx.WaitUntil(() => CompletePng(Path.Combine(folder, name + ".png")), 15f);
            int now = GenTicks.TicksAbs;
            var m = source.HourAt(now);
            var look = LiveStorms.At(map, source, now);
            Log.Message($"[W4] {folder} {site.tileId} storm {id:X} {name} tick {now} day {GenDate.DaysPassedSinceSettleFloat:F2} {map.mapTemperature.OutdoorTemp:F1} C {m.Mm:F2} mm/h {m.LocalMs:F1} m/s {look} {map.weatherManager.curWeather.defName} {WinterNotice.Signs(map)} panel {LiveSkyHud.Cloud}");
            if (name == "cirrus")
                ctx.Assert(WinterApproach.Next(source, now)?.Passage.Id == id && WinterNotice.Signs(map).Streaks >= WinterSigns.Seen && LiveSkyHud.Cloud == CloudType.Cirrus, "Missing natural cirrus");
            else
                ctx.Assert(m.Winter?.Id == id && id != firstStorm && m.Mm >= 6 && look.Type == StormType.InlandSnow && map.weatherManager.SnowRate > 0, "Missing blizzard");
        }
    }

    private static bool CompletePng(string path)
    {
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (file.Length < 12) return false;
            file.Seek(-12, SeekOrigin.End);
            Span<byte> end = stackalloc byte[12];
            file.ReadExactly(end);
            return end[4..8].SequenceEqual("IEND"u8);
        }
        catch (IOException)
        {
            return false;
        }
    }
}
