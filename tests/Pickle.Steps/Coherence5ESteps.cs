// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorld.SketchGen;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class Coherence5ESteps
{
    private const int Hour = GenDate.TicksPerHour;
    private const string Start = "LW-5E-start", PassageSave = "LW-5E-storm";
    private static PlanetTile coast, inland;
    private static ulong storm;
    private static long arrival;
    private static string folder = "";
    private static readonly HashSet<string> tips = [];

    private static void Note(string text) => Log.Message("[5E] " + text.Replace("\n", " / "));

    private static async Task Shot(PickleContext ctx, string name)
    {
        Note($"{name} tick {GenTicks.TicksAbs}");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
        await ctx.WaitFrames(4);
    }

    // Record what the game actually registers on the two columns without moving the desktop cursor.
    private static void ReadTip(Rect rect, TipSignal tip)
    {
        if (!string.IsNullOrEmpty(tip.text) && rect.height >= 80)
            tips.Add($"{rect} {tip.text}");
    }

    // Pause at the end of loading. Waiting for the next Pickle frame allows several simulation ticks.
    private static void PauseLoadedGame() => Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

    private static async Task Load(PickleContext ctx, string name, bool on)
    {
        Game old = Current.Game;
        var harmony = new Harmony("localweather.pickle.5e.pause");
        var load = AccessTools.Method(typeof(Game), nameof(Game.LoadGame));
        harmony.Patch(load, postfix: new HarmonyMethod(typeof(Coherence5ESteps), nameof(PauseLoadedGame)));
        try
        {
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(name), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && Current.Game != old && Current.ProgramState == ProgramState.Playing &&
                !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
            if (ColonyWeather.Chosen != on) ColonyWeather.Switch(on);
            await ctx.WaitUntil(() => LiveAtmosphere.Active == on && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        }
        finally
        {
            harmony.Unpatch(load, HarmonyPatchType.Postfix, harmony.Id);
        }
        if (on) await ctx.WaitUntil(() => AtmosphereColonies.Controls(Find.CurrentMap, out _), 30f);
        await ctx.WaitFrames(5);
        ctx.Require(!WorldRendererUtility.WorldSelected && Find.CurrentMap.Tile == coast && LiveAtmosphere.Active == on, "Wrong timing view or model");
    }

    [Then("I compare pinned sites and time both models from one save", TimeoutSeconds = 400)]
    public static async Task Compare(PickleContext ctx)
    {
        folder = Directory.CreateDirectory($".local/atmosphere/5e/{DateTime.Now:yyyyMMdd-HHmmss}").FullName;
        (coast, storm, arrival) = await ChooseCoast(ctx);
        Note($"folder {folder}, seed {Find.World.info.Seed}, coast {coast}, storm {storm}, arrival {arrival}");
        var season = Find.GameInitData.startingSeason;
        await Tab(ctx, coast, 300f);
        WeatherTab tab = Find.WorldInterface.inspectPane.CurTabs.OfType<WeatherTab>().Single();
        tab.TogglePin();
        var harmony = new Harmony("localweather.pickle.5e");
        var method = AccessTools.Method(typeof(TooltipHandler), "TipRegion", [typeof(Rect), typeof(TipSignal)]);
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(Coherence5ESteps), nameof(ReadTip)));
        try
        {
            foreach (int tile in new[] { 1276, 391 })
            {
                await Tab(ctx, new(tile), 300f);
                tips.Clear();
                await ctx.WaitFrames(10);
                File.WriteAllLines(Path.Combine(folder, $"tips-{tile}.txt"), tips);
                Note($"pin {coast} selected {tile}, {tips.Count} tooltip regions");
                await Shot(ctx, $"pin-{tile}");
            }
        }
        finally
        {
            harmony.Unpatch(method, HarmonyPatchType.Prefix, harmony.Id);
            tab.TogglePin();
            (Find.GameInitData.startingSeason, Find.GameInitData.startingTile) = (season, coast);
        }
        await Settle(ctx);
        Tick(600);
        var start = Counts();
        GameDataSaveLoader.SaveGame(Start);
        foreach (bool on in new[] { false, true })
        {
            await Load(ctx, Start, on);
            Note($"on={on}, tick/maps/pawns {Counts()}, saved {start}, scheduled={ScheduledWeather.IsActive}");
            ctx.Require(Counts() == start && ScheduledWeather.IsActive != on, "Start or weather mode differs");
            Tick(600);
            var times = new double[2500];
            for (int i = 0; i < times.Length; i++)
            {
                long from = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                times[i] = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            }
            File.WriteAllLines(Path.Combine(folder, $"ticks-{on}.txt"), times.Select(t => t.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            Array.Sort(times);
            Note($"on={on} median={times[1250]:F5}, p95={times[2374]:F5}, max={times[^1]:F5} ms, end {GenTicks.TicksAbs}");
        }

        static (int, int, int) Counts() => (GenTicks.TicksAbs, Find.Maps.Count, Find.Maps.Sum(m => m.mapPawns.AllPawnsSpawned.Count));
    }

    private static WeatherSource Source(Map map) => AtmosphereColonies.Controls(map, out var source)
        ? source : throw new InvalidOperationException($"No live weather for {map.Tile}");

    private static async Task World(PickleContext ctx, PlanetTile tile, float height)
    {
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = tile.Layer;
        Find.WorldCameraDriver.JumpTo(tile);
        await ctx.WaitFrames(10);
        Find.WorldCameraDriver.altitude = height;
        AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, height);
        await ctx.WaitFrames(120);
    }

    private static async Task Ground(PickleContext ctx, Map map)
    {
        CameraJumper.TryHideWorld();
        await ctx.WaitUntil(() => !WorldRendererUtility.WorldSelected, 10f);
        Current.Game.CurrentMap = map;
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 30f);
        await ctx.WaitFrames(40);
    }

    private static (int Tick, ulong Id, float Wind, float Rain, Vector3 Centre, string Weather, string Outlook) Snapshot(Map map)
    {
        int now = GenTicks.TicksAbs;
        WeatherMoment m = Source(map).At(now);
        Dictionary<ulong, MapStorm> tracks = [];
        LiveTyphoonMap.AddTracked(map, [], tracks);
        if (!tracks.TryGetValue(storm, out var track) || !track.At(now, out var centre, out _, out _, out _))
            throw new InvalidOperationException($"Storm {storm} absent from the map at {now}");
        string outlook = new StormPreview(map.Tile).Read();
        string hud = (string)AccessTools.Method(typeof(LiveSkyHud), "SkyTip").Invoke(null, null)!;
        Note($"tick {now}, storm {m.Passage?.Id}, {centre}, {m.LocalMs:F3} m/s from {m.LocalFrom:F1}, {m.Mm:F3} mm/h, {map.weatherManager.curWeather.defName}, {outlook}, HUD {hud}");
        return (now, m.Passage?.Id ?? 0, m.LocalMs, m.Mm, centre, map.weatherManager.curWeather.defName, outlook);
    }

    [Then("the typhoon survives a reload and clears without another warning", TimeoutSeconds = 240)]
    public static async Task ReloadStorm(PickleContext ctx)
    {
        Map home = Find.CurrentMap;
        Jump(arrival - 12 * Hour);
        ctx.Assert(TyphoonNotice.Read(home).Warning?.Id == storm, "Wrong warning at the coast");
        Note($"warning at {GenTicks.TicksAbs}, {new StormPreview(coast).Read()}");
        var source = Source(home);
        long last = arrival;
        for (long t = arrival; t < arrival + 14 * 24 * Hour && source.Covers(t); t += Hour)
            if (source.HourAt(t) is { InTyphoon: true, Passage: { } p } && p.Id == storm) last = t;
        long peak = Enumerable.Range(0, (int)((last - arrival) / Hour) + 1).Select(i => arrival + i * Hour)
            .Where(t => source.HourAt(t).Passage?.Id == storm).MaxBy(t => source.HourAt(t).LocalMs);
        Jump(peak);
        Tick(400);
        await Ground(ctx, home);
        await Shot(ctx, "storm-before");
        var before = Snapshot(home);
        ctx.Require(before.Id == storm && TyphoonNotice.Read(home).Warning == null, "Expected passage, no warning");
        GameDataSaveLoader.SaveGame(PassageSave);
        await Load(ctx, PassageSave, true);
        home = Find.CurrentMap;
        await Ground(ctx, home);
        await Shot(ctx, "storm-after");
        var after = Snapshot(home);
        ctx.Assert(before == after && TyphoonNotice.Read(home).Warning == null, $"Reload drift {before} -> {after}");
        await World(ctx, coast, 130);
        await Tab(ctx, coast, 170);
        await Shot(ctx, "storm-outlook");
        Find.WorldInterface.inspectPane.CloseOpenTab();
        bool dayNight = Find.PlaySettings.usePlanetDayNightSystem;
        Find.PlaySettings.usePlanetDayNightSystem = false;
        foreach (var (name, height) in new[] { ("near", 130f), ("far", 350f) })
        {
            await World(ctx, coast, height);
            await ctx.WaitUntil(() => WorldCloudLayer.ShowsCircle(coast), 15f);
            var previous = WorldCloudLayer.Took;
            await Shot(ctx, name + "-1");
            Jump(GenTicks.TicksAbs + Hour);
            Tick(2);
            await ctx.WaitUntil(() => WorldCloudLayer.Took != previous, 10f);
            var m = Source(home).At(GenTicks.TicksAbs);
            Note($"{name} altitude {Find.WorldCameraDriver.AltitudePercent:F3}, regional {m.WindMs:F1} m/s from {m.WindFrom:F1}, {CloudTypes.Leading(m)}");
            await ctx.WaitFrames(40);
            await Shot(ctx, name + "-2");
            await ctx.WaitFrames(90);
            await Shot(ctx, name + "-3");
        }
        Find.PlaySettings.usePlanetDayNightSystem = dayNight;
        await Ground(ctx, home);
        for (long t = GenTicks.TicksAbs + Hour; t <= last + 2 * Hour; t += Hour)
        {
            Jump(t);
            Tick(3);
            ctx.Assert(TyphoonNotice.Read(home).Warning?.Id != storm, $"Repeated warning at {t}");
        }
        Jump(last + 2 * Hour);
        Tick(120);
        Note($"last local hour {last}, after {GenTicks.TicksAbs}: {new StormPreview(coast).Read()}");
        ctx.Assert(Source(home).At(GenTicks.TicksAbs).Passage?.Id != storm && TyphoonNotice.Read(home).Warning?.Id != storm, "Storm returned");
        // The jumps above draw nothing, so the sky panel only starts its 0.8 s fade now.
        await ctx.WaitFrames(120);
        await Shot(ctx, "clearing");
    }

    [Then("two colonies and a crewed gravship see their own weather coverage", TimeoutSeconds = 220)]
    public static async Task Coverage(PickleContext ctx)
    {
        Map home = Find.CurrentMap;
        inland = Enumerable.Range(0, Find.WorldGrid.Surface.TilesCount).Select(i => new PlanetTile(i))
            .First(t => t.Tile is SurfaceTile { WaterCovered: false, hilliness: Hilliness.Flat } &&
                TileStormReader.TryRead(t, out var inputs, out _) && TornadoProfile.SupercellPotential(inputs, 1f) > .4f &&
                TileFinder.IsValidTileForNewSettlement(t));
        SettleUtility.AddNewHome(inland, Faction.OfPlayer);
        Map other = GetOrGenerateMapUtility.GetOrGenerateMap(inland, new IntVec3(250, 1, 250), null);
        Tick(2);
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(other, out _), 30f);
        bool Both() => WorldCloudLayer.ShowsCircle(coast) && WorldCloudLayer.ShowsCircle(inland);
        foreach (var tile in new[] { coast, inland })
        {
            await World(ctx, tile, 145);
            await ctx.WaitUntil(Both, 15f);
            await Shot(ctx, $"home-{tile.tileId}");
        }
        await Ground(ctx, home);
        PlanetLayer orbit = Find.WorldGrid.PlanetLayers.Values.First(l => l.Def.isSpace);
        PlanetTile empty = Enumerable.Range(0, orbit.TilesCount).Select(i => new PlanetTile(i, orbit)).First(t => !Find.WorldObjects.AnyMapParentAt(t));
        var asteroid = DefDatabase<WorldObjectDef>.GetNamed("AsteroidBasic");
        Map space = GetOrGenerateMapUtility.GetOrGenerateMap(empty, asteroid.overrideMapSize ?? new IntVec3(250, 1, 250), asteroid);
        Sketch ship = new();
        new SketchResolver_Gravship().Resolve(new SketchResolveParams { sketch = ship });
        // Use an empty patch of space. Ordinary construction checks on the asteroid can skip
        // pieces of the Odyssey sketch, and the engine lookup caches misses for a whole tick.
        IntVec3 origin = space.AllCells.First(c => c.x > 8 && c.z > 8 && c.x < space.Size.x - 20 && c.z < space.Size.z - 20 &&
            ship.Terrain.All(t => (c + t.pos).GetEdifice(space) == null && space.terrainGrid.UnderTerrainAt(c + t.pos) == null));
        foreach (var t in ship.Terrain)
            space.terrainGrid.SetFoundation(origin + t.pos, t.def);
        foreach (var part in ship.Things.OrderBy(t => t.SpawnOrder))
        {
            Thing thing = part.Instantiate();
            if (thing.def.CanHaveFaction)
                thing.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(thing, origin + part.pos, space, part.rot, WipeMode.VanishOrMoveAside);
        }
        ctx.Require(space.listerThings.ThingsOfDef(ThingDefOf.GravEngine).OfType<Building_GravEngine>()
            .Any(e => e.Spawned && e.Faction == Faction.OfPlayer), "Missing grav engine in orbit");
        IntVec3 centre = origin + new IntVec3(5, 0, 4);
        Pawn crew = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        IntVec3 deck = GenRadial.RadialCellsAround(centre, 6f, true).First(c => c.Standable(space) && space.terrainGrid.FoundationAt(c)?.IsSubstructure == true);
        GenSpawn.Spawn(crew, deck, space);
        space.fogGrid.ClearAllFog();
        await Ground(ctx, space);
        Find.CameraDriver.SetRootPosAndSize(centre.ToVector3Shifted(), 13f);
        await ctx.WaitFrames(30);
        await Shot(ctx, "crew");
        Note($"orbit {empty}, deck {deck}, free crew {space.mapPawns.FreeColonistsSpawnedCount}");
        await World(ctx, coast, 700);
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 45f);
        await ctx.WaitFrames(90);
        await Shot(ctx, "global");
        crew.DeSpawn();
        await ctx.WaitUntil(Both, 15f);
        await ctx.WaitFrames(60);
        await Shot(ctx, "local-again");
        await Ground(ctx, other);
    }

    [Then("a storm tornado stays through weaker wind and fades in clearing weather", TimeoutSeconds = 100)]
    public static async Task Funnel(PickleContext ctx)
    {
        if (folder.Length == 0)
            folder = Directory.CreateDirectory($".local/atmosphere/5e/{DateTime.Now:yyyyMMdd-HHmmss}").FullName;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Map map = Find.CurrentMap;
        var settings = LocalWeatherMod.Settings!;
        var settle = AccessTools.FieldRefAccess<TickManager, int>("lastSettleTicksInt");
        var fade = AccessTools.FieldRefAccess<Tornado, int>("leftFadeOutTicks");
        var old = (settings.RegionalStorms, settings.Tornadoes, settle(Find.TickManager));
        int year = GenTicks.TicksAbs / GenDate.TicksPerYear;
        var hours = Typhoon5C5Steps.GetYearHours(ctx, map.Tile, year);
        var saved = (WeatherMoment[])hours.Clone();
        try
        {
            settings.RegionalStorms = settings.Tornadoes = true;
            Typhoon5C5Steps.ClearConditions(map);
            float potential = TyphoonTornado.SupercellPotential(map);
            ctx.Require(potential > .1f, $"Unsuitable supercell site {map.Tile} potential {potential}");
            long start = year * (long)GenDate.TicksPerYear;
            int first = Math.Min(GenTicks.TicksAbs / Hour % hours.Length + 2, hours.Length - 100);
            int h = Enumerable.Range(first, hours.Length - first - 5)
                .Where(i => TyphoonTornado.Draw(start + i * Hour, map, StormType.Squall, 1) < .15 * potential)
                .OrderByDescending(i => GenTemperature.GetTemperatureFromSeasonAtTile((int)start + i * Hour, map.Tile)).First();
            long trigger = start + (h + 1) * Hour;
            WeatherMoment rain = new(FallingKind.Rain, "rain", -1, 25f, 24f, 8f, 270f, 1f, 0f, 0f, 1f, .8f, 1f, 1f, .8f, .7f, 8f, 270f, false, 10f);
            WeatherMoment clear = new(FallingKind.None, "clear", -1, 0, 0, 2, 270, 0, 0, 0, 0, 0, 0, 0, .8f, 0, 2, 270);
            hours[h - 1] = hours[h + 3] = hours[h + 4] = clear;
            hours[h] = hours[h + 1] = rain;
            hours[h + 2] = rain with { WindMs = 2f, LocalMs = 2f };
            Jump(trigger - 150);
            settle(Find.TickManager) = GenTicks.TicksGame - 12 * GenDate.TicksPerDay;
            Tick(155);
            var list = map.listerThings.ThingsOfDef(TyphoonTornado.Def!).OfType<Tornado>().ToList();
            Note($"staged {map.Tile}, potential {potential}, trigger {trigger}, {LiveStorms.At(map, Source(map), trigger)}, {map.weatherManager.curWeather.defName}, count {list.Count}");
            ctx.Require(list.Count == 1 && TyphoonTornado.TryGetProfile(list[0], out var profile) && profile.Kind == TornadoKind.Supercell, "Missing storm tornado");
            Tornado tornado = list[0];
            Tick(200);
            await Focus("funnel");
            Jump(trigger + Hour - 2);
            Tick(65);
            Note($"weaker wind {Source(map).At(GenTicks.TicksAbs).WindMs:F1}, {LiveStorms.At(map, Source(map), GenTicks.TicksAbs)}, fade {fade(tornado)}");
            ctx.Assert(tornado.Spawned && fade(tornado) <= 0, "Faded while still thundering");
            await Focus("funnel-weaker");
            Jump(trigger + 2 * Hour - 2);
            Tick(10);
            Note($"clearing, fade {fade(tornado)}");
            ctx.Assert(fade(tornado) > 0, "No fade at end of thunderstorm");
            // Manual ticks do not render. Let the camera draw the half-faded and empty scenes.
            Tick(52);
            await ctx.WaitFrames(12);
            await Shot(ctx, "funnel-fading");
            Tick(73);
            ctx.Assert(!tornado.Spawned, "Funnel remains after fade");
            await ctx.WaitFrames(65);
            await Shot(ctx, "funnel-ended");

            async Task Focus(string name)
            {
                Find.CameraDriver.SetRootPosAndSize(tornado.Position.ToVector3Shifted(), 19f);
                await ctx.WaitFrames(35);
                await Shot(ctx, name);
            }
        }
        finally
        {
            Array.Copy(saved, hours, hours.Length);
            (settings.RegionalStorms, settings.Tornadoes, settle(Find.TickManager)) = old;
        }
    }
}
