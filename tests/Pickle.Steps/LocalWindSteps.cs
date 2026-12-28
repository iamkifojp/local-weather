// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4B-3: local wind in real colonies. The marks are in docs/atmosphere/4b-local-winds.md.</summary>
[PickleSteps]
public static class LocalWindSteps
{
    private const int Twin = 314338, Coast = 72375, YearHours = 1440;
    private const string Folder = "LocalWind";
    private static int edge;
    private static (float Wind, float Storm)[] before = [];
    private static WeatherMoment[][] noted = [];

    private static readonly MethodInfo BaseWind = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]);

    private static Map MapAt(PickleContext ctx, int tile)
    {
        Map? map = Find.Maps.Find(m => m.Tile.tileId == tile && !m.IsPocketMap);
        ctx.Require(map != null, $"No colony at {tile}.");
        return map!;
    }

    private static WeatherSource Source(PickleContext ctx, int tile)
    {
        ctx.Require(AtmosphereColonies.Controls(MapAt(ctx, tile), out var source), $"The new weather does not control {tile}.");
        return source!;
    }

    private static float Wind(Map map, int tick) => (float)BaseWind.Invoke(map.windManager, [tick])!;

    private static WeatherMoment[] Year(WeatherSource source) => [.. Enumerable.Range(0, YearHours).Select(h => source.HourAt(h * 2500L))];

    private static (float Wind, float Storm)[] OldWind(Map map) =>
        [.. Enumerable.Range(0, 60).Select(i => (Wind(map, i * 7919), StormPresentationState.CurrentWindFactor(map, i * 7919)))];

    [Given("I note the 1.1 wind at the twin")]
    public static void NoteOld(PickleContext ctx) => before = OldWind(MapAt(ctx, Twin));

    [When("a colony is founded on the stormy coast", TimeoutSeconds = 180)]
    public static Task FoundCoast(PickleContext ctx) => Found(ctx, Coast);

    /// <summary>The nearest open tile to the twin with mountains on one side and low ground on another, away from the sea.</summary>
    [When("a colony is founded at the foot of the nearest mountains", TimeoutSeconds = 180)]
    public static Task FoundEdge(PickleContext ctx)
    {
        var grid = Find.WorldGrid;
        List<PlanetTile> around = [];
        edge = Enumerable.Range(0, grid.TilesCount).Where(i => i != Twin && Low(grid[new PlanetTile(i)]) && grid[new PlanetTile(i)].PrimaryBiome?.canBuildBase == true)
            .OrderBy(i => grid.ApproxDistanceInTiles(new PlanetTile(Twin), new PlanetTile(i))).ThenBy(i => i).Take(20000).FirstOrDefault(i =>
            {
                grid.GetTileNeighbors(new PlanetTile(i), around);
                return around.Count(t => grid[t].hilliness is Hilliness.Mountainous or Hilliness.Impassable) >= 2 && around.Count(t => Low(grid[t])) >= 2 &&
                    around.All(t => !grid[t].WaterCovered) && TileFinder.IsValidTileForNewSettlement(new PlanetTile(i));
            }, -1);
        ctx.Require(edge >= 0, "No mountain edge near the twin.");
        grid.GetTileNeighbors(new PlanetTile(edge), around);
        Log.Message($"[4B-3] Mountain edge {edge} at {grid.LongLatOf(new PlanetTile(edge))}, {grid[new PlanetTile(edge)].hilliness}, beside {string.Join(", ", around.Select(t => grid[t].hilliness))}.");
        return Found(ctx, edge);

        static bool Low(Tile t) => !t.WaterCovered && t.hilliness is Hilliness.Flat or Hilliness.SmallHills;
    }

    internal static async Task Found(PickleContext ctx, int tile)
    {
        PlanetTile at = new(tile);
        SettleUtility.AddNewHome(at, Faction.OfPlayer);
        GetOrGenerateMapUtility.GetOrGenerateMap(at, new IntVec3(150, 1, 150), null);
        Find.TickManager.DoSingleTick();
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(MapAt(ctx, tile), out _), 20f);
    }

    [Then("each colony's wind is shaped by its own surroundings")]
    public static void Shaped(PickleContext ctx)
    {
        foreach (int tile in new[] { Coast, edge })
        {
            WeatherSource source = Source(ctx, tile);
            LiveAtmosphereSteps.Save(ctx, Folder, tile, source, tile == Coast);
            WeatherMoment[] year = Year(source);
            // Steady hours without a typhoon, by where the region's wind comes from.
            var steady = year.Where(m => m.WindMs is > 1.5f and < 12f && float.IsFinite(m.WindFrom)).ToArray();
            var sides = steady.GroupBy(m => (int)MathF.Round(m.WindFrom / 45f) % 8).Where(g => g.Count() >= 20).OrderBy(g => g.Key)
                .Select(g => (Side: new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[g.Key], Share: g.Sum(m => m.LocalMs) / g.Sum(m => m.WindMs), Hours: g.Count())).ToArray();
            int changed = year.Count(m => Math.Abs(m.LocalMs - m.WindMs) > .05f);
            Log.Message($"[4B-3] {tile}: region {year.Average(m => m.WindMs):F2} m/s, ground {year.Average(m => m.LocalMs):F2}, changed in {changed} of {YearHours} hours. Share of the region's wind by side: {string.Join(", ", sides.Select(s => $"{s.Side} {s.Share:P0} ({s.Hours} h)"))}.");
            ctx.Assert(changed > YearHours / 2, $"{tile}: the ground wind differs from the region's in only {changed} hours.");
            if (tile == edge)
                ctx.Assert(sides.Length > 1 && sides.Max(s => s.Share) - sides.Min(s => s.Share) > .1f, "The mountains shelter no side more than another.");
        }
    }

    /// <summary>Compares the game's own wind call with and without the hooks, at 400 moments of the year.</summary>
    [Then("the map wind follows the wind on the ground")]
    public static void MapWind(PickleContext ctx)
    {
        foreach (int tile in new[] { Coast, edge })
        {
            Map map = MapAt(ctx, tile);
            WeatherSource source = Source(ctx, tile);
            int[] ticks = [.. Enumerable.Range(0, 400).Select(i => i * 8999)];
            AtmospherePatches.Remove();
            float[] plain;
            try { plain = [.. ticks.Select(t => Wind(map, t))]; }
            finally { AtmospherePatches.Install(); }
            float worst = 0, apart = 0;
            for (int i = 0; i < ticks.Length; i++)
            {
                WeatherMoment m = source.At(ticks[i]);
                float actual = Wind(map, ticks[i]), noise = .7f + .3f * plain[i];
                worst = Math.Max(worst, Math.Abs(actual - Mathf.Clamp(m.LocalMs / 4f * noise, .04f, 2f)));
                apart = Math.Max(apart, Math.Abs(actual - Mathf.Clamp(m.WindMs / 4f * noise, .04f, 2f)));
            }
            Log.Message($"[4B-3] {tile}: map wind within {worst:E1} of the ground wind, up to {apart:F2} from the region's.");
            ctx.Assert(worst < 1e-4f && apart > .1f, $"{tile}: off by {worst}, and only {apart} from the region's wind.");
        }
    }

    [When("I note the wind to come")]
    public static void Note(PickleContext ctx) => noted = [Year(Source(ctx, Coast)), Year(Source(ctx, edge))];

    [Then("the loaded colonies have the same wind to come", TimeoutSeconds = 60)]
    public static async Task AfterLoad(PickleContext ctx)
    {
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
        ctx.Assert(noted[0].SequenceEqual(Year(Source(ctx, Coast))) && noted[1].SequenceEqual(Year(Source(ctx, edge))), "A loaded game has different wind.");
        Log.Message("[4B-3] Wind and weather are the same after loading.");
    }

    /// <summary>Before any reload, because the game gives a map new wind noise each time it is loaded.</summary>
    [Then("clearing the box for a moment gives the twin its 1.1 wind back", TimeoutSeconds = 60)]
    public static async Task OldAgain(PickleContext ctx)
    {
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        var now = OldWind(MapAt(ctx, Twin));
        ctx.Assert(Harmony.GetPatchInfo(BaseWind)?.Postfixes.All(p => p.PatchMethod.DeclaringType != typeof(AtmospherePatches)) != false, "The new wind hook is still there.");
        // A 1.1 storm may have come or gone, so only moments with the same storm wind are compared.
        var pairs = before.Zip(now, (a, b) => (a, b)).Where(p => p.a.Storm == p.b.Storm).ToArray();
        float worst = pairs.Length == 0 ? 0 : pairs.Max(p => Math.Abs(p.a.Wind - p.b.Wind));
        Log.Message($"[4B-3] 1.1 wind at the twin within {worst:E1} at {pairs.Length} of {before.Length} moments.");
        ctx.Assert(pairs.Length >= 30 && worst < 1e-4f, $"1.1 wind differs by {worst} at {pairs.Length} comparable moments.");
        LocalWeatherMod.Settings.NewWeather = true;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 40f);
    }
}
