// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static partial class Release6DSteps
{
    private static string Root => GenFilePaths.SaveDataFolderPath;
    private static void Note(string text) => Log.Message("[6D] " + text);
    private static void Pause() => Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

    // The 5E saves predate the model key. Each pair differs only in localWeatherModel.
    private static async Task<double> Load(PickleContext ctx, string name, int model = 12)
    {
        StormSwitches.TestsDecide = false;
        var old = Current.Game;
        var harmony = new Harmony("localweather.pickle.6d");
        var load = AccessTools.Method(typeof(Game), nameof(Game.LoadGame));
        harmony.Patch(load, postfix: new HarmonyMethod(typeof(Release6DSteps), nameof(Pause)));
        try
        {
            long start = Stopwatch.GetTimestamp();
            LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(name + model), "LoadingGame", false, null);
            await ctx.WaitUntil(() => Current.Game != null && Current.Game != old && Current.ProgramState == ProgramState.Playing &&
                !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            ctx.Require(LiveAtmosphere.Active == (model == 12) && ColonyWeather.Chosen == (model == 12), $"Wrong model {name}{model}");
            Note($"{name}{model} {ms:F1} ms seed={Find.World.info.Seed} tick={GenTicks.TicksAbs} maps={string.Join(",", Find.Maps.Select(m => m.Tile))} pawns={Find.Maps.Sum(m => m.mapPawns.AllPawnsSpawned.Count)}");
            return ms;
        }
        finally { harmony.Unpatch(load, HarmonyPatchType.Postfix, harmony.Id); }
    }

    private static WeatherSource Source => AtmosphereColonies.Controls(Find.CurrentMap, out var source)
        ? source : throw new InvalidOperationException("Missing colony weather");

    [Then("I measure paired weather loads and ticks", TimeoutSeconds = 800)]
    public static async Task Measure(PickleContext ctx)
    {
        // Day 45 starts inside the measured interval, so loading cannot prepare the year early.
        foreach (string name in new[] { "start", "storm", "late" })
        {
            (int Tick, int Pawns)? initial = null;
            for (int pair = 0; pair < 4; pair++)
            foreach (int model in pair % 2 == 0 ? new[] { 11, 12 } : new[] { 12, 11 })
            {
                await Load(ctx, name, model);
                ctx.Require(ScheduledWeather.IsActive == (model == 11) && ScheduledWeather.LiveTyphoons == (model == 12), "Storm switches do not match model");
                var state = (GenTicks.TicksAbs, Find.CurrentMap.mapPawns.AllPawnsSpawned.Count);
                initial ??= state;
                ctx.Require(state == initial && Find.Maps.Count == 1 && !WorldRendererUtility.WorldSelected, "Unequal timing fixture");
                Tick(600);
                var times = new double[2500];
                int start = GenTicks.TicksAbs;
                if (model == 12)
                {
                    var weather = Source.HourAt(start);
                    ctx.Require(name == "late" || (name == "storm" ? weather.InTyphoon : !weather.InTyphoon && weather.Mm == 0), "Wrong weather interval");
                    Note($"sample {start} storm={weather.InTyphoon} rain={weather.Mm} wind={weather.LocalMs} next={Source.Covers(3600000)}");
                    ctx.Require(name != "late" || !Source.Covers(3600000), "Year already prepared");
                }
                int gc = GC.CollectionCount(0);
                for (int i = 0; i < times.Length; i++)
                {
                    long from = Stopwatch.GetTimestamp();
                    Find.TickManager.DoSingleTick();
                    times[i] = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                }
                ctx.Require(GenTicks.TicksAbs == start + times.Length, "Time drift");
                Note($"{name} {pair} {model} max={times.Max()} GC={GC.CollectionCount(0)-gc}");
                File.WriteAllLines(Path.Combine(Root, $"{name}-{pair}-{model}.txt"), times.Select(t => t.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                if (model == 12 && name == "late") await ctx.WaitUntil(() => Source.Covers(3600000), 30f);
            }
        }

        await Load(ctx, "start");
        for (int i = 0; i < 2; i++)
        {
            var tile = Enumerable.Range(0, Find.WorldGrid.Surface.TilesCount).Select(n => new PlanetTile(n))
                .First(t => t.Tile is SurfaceTile { WaterCovered: false, hilliness: Hilliness.Flat } && TileFinder.IsValidTileForNewSettlement(t));
            SettleUtility.AddNewHome(tile, Faction.OfPlayer);
            GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(250, 1, 250), null);
        }
        Tick(10);
        GameDataSaveLoader.SaveGame("three12");
        string file = Path.Combine(GenFilePaths.SavedGamesFolderPath, "three12.rws");
        File.WriteAllText(Path.Combine(GenFilePaths.SavedGamesFolderPath, "three11.rws"),
            File.ReadAllText(file).Replace("<localWeatherModel>12</localWeatherModel>", "<localWeatherModel>11</localWeatherModel>"));

        foreach (string name in new[] { "start", "three" })
        for (int repeat = 0; repeat < 3; repeat++)
        foreach (int model in repeat % 2 == 0 ? new[] { 11, 12 } : new[] { 12, 11 })
        {
            long peak = GC.GetTotalMemory(true);
            using var timer = new System.Threading.Timer(_ => System.Threading.Interlocked.Exchange(ref peak, Math.Max(peak, GC.GetTotalMemory(false))), null, 0, 10);
            double ms = await Load(ctx, name, model);
            ctx.Require(Find.Maps.Count == (name == "start" ? 1 : 3), "Wrong map count");
            long ground = GC.GetTotalMemory(true), loadPeak = peak;
            CameraJumper.TryShowWorld();
            await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && (model == 11 || Find.Maps.All(m => WorldCloudLayer.ShowsCircle(m.Tile))), 45f);
            await ctx.WaitFrames(120);
            long world = GC.GetTotalMemory(true);
            Note($"memory {name} {model} {repeat} {ms:F2} {ground} {loadPeak} {world} {peak}");
            CameraJumper.TryHideWorld();
            await ctx.WaitFrames(10);
        }
    }
}
