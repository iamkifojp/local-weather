// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Real hours of the new weather that call for each of 1.1's storm looks, filmed with the look and once without.</summary>
[PickleSteps]
public static class StormLookSteps
{
    private const int Coast = 72375;
    private static int desert, monsoon, snowy, stormy;

    private static StormLook Plan(WeatherMoment m, StormPlace place, float celsius) => StormLooks.Of(m, m.Falling, place, celsius, false, true);

    /// <summary>The place, out of some spread over the planet, with the most hours of what is wanted later this year.</summary>
    private static int Search(PickleContext ctx, Func<AtmospherePlace, bool> fits, Func<StormLook, bool> wanted, string what)
    {
        var world = (AtmosphereWorld)AccessTools.DeclaredField(typeof(LiveAtmosphere), "atmosphere").GetValue(null)!;
        int year = GenTicks.TicksAbs / 3600000, best = -1, most = 0, tried = 0, first = GenTicks.TicksAbs / 2500 % 1440 + 200;
        var random = new System.Random(7);
        for (int n = 0; n < 200000 && tried < 60; n++)
        {
            int i = random.Next(Find.WorldGrid.TilesCount);
            Tile tile = Find.WorldGrid[new PlanetTile(i)];
            if (tile.WaterCovered || tile.hilliness is not (Hilliness.Flat or Hilliness.SmallHills) || tile.PrimaryBiome?.canBuildBase != true ||
                !PlanetsmithWorldTiles.TrySite(new PlanetTile(i), out var place, out var local) || !fits(place) || !TileFinder.IsValidTileForNewSettlement(new PlanetTile(i)))
                continue;
            tried++;
            StormPlace storm = new((float)place.Dampness, (float)place.Inland, (float)place.Monsoon, (float)place.LatitudeDeg);
            int count = world.Year(place, world.Expected(place), year, local).Skip(first).Take(1420 - first)
                .Count(m => m.Sun > .2f && wanted(Plan(m, storm, 25f)));
            if (count > most)
                (best, most) = (i, count);
        }
        ctx.Require(best >= 0, $"No place with {what} among {tried}.");
        Log.Message($"[4D-3b] {what} at {best}, {Find.WorldGrid.LongLatOf(new PlanetTile(best))}, {Find.WorldGrid[new PlanetTile(best)].PrimaryBiome.defName}: {most} daytime hours, best of {tried}.");
        return best;
    }

    [When("colonies are founded for dust, monsoon, snow and thunder", TimeoutSeconds = 300)]
    public static async Task Found(PickleContext ctx)
    {
        desert = Search(ctx, p => p.Dampness < .3, l => l.Type == StormType.Dust, "Dust");
        monsoon = Search(ctx, p => p.Monsoon >= StormLooks.MonsoonPlace && p.AnnualRainMm > 1500, l => l.Type == StormType.Monsoon, "Monsoon");
        snowy = Search(ctx, p => p.WinterC < -5 && p.SummerC > 10 && p.Dampness > .9, l => l.Weather == StormWeather.SnowHard, "Heavy snow");
        stormy = Search(ctx, p => Math.Abs(p.LatitudeDeg) is > 20 and < 50 && p.Dampness > .7 && p.Monsoon < .3, l => l.Type is StormType.Thunder or StormType.Squall, "Thunder");
        foreach (int tile in new[] { desert, monsoon, snowy, stormy })
            await LocalWindSteps.Found(ctx, tile);
    }

    [Then("each storm look appears in its own weather", TimeoutSeconds = 400)]
    public static async Task Looks(PickleContext ctx)
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings!;
        List<string> missing = [];
        try
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Find.UIRoot.screenshotMode.Active = true;
            Find.Selector.ClearSelection();
            foreach (var (name, tile, type, weather, rare) in new[]
            {
                ("snow-light", snowy, StormType.CoastalSnow, StormWeather.SnowGentle, false),
                ("snow-heavy", snowy, StormType.CoastalSnow, StormWeather.SnowHard, false),
                ("snow-whiteout", Coast, StormType.InlandSnow, StormWeather.SnowHard, false),
                ("coastal-rain", Coast, StormType.Marine, StormWeather.Rain, false),
                ("typhoon", Coast, StormType.Typhoon, StormWeather.RainyThunderstorm, false),
                ("thunderstorm", stormy, StormType.Thunder, StormWeather.RainyThunderstorm, false),
                ("monsoon", monsoon, StormType.Monsoon, StormWeather.Rain, false),
                ("dust-storm", desert, StormType.Dust, StormWeather.Sandstorm, false),
                ("dry-lightning", desert, StormType.DryLightning, StormWeather.DryThunderstorm, true),
            })
            {
                Map map = Find.Maps.First(m => m.Tile.tileId == tile);
                Current.Game.CurrentMap = map;
                await ctx.WaitFrames(3);
                ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), $"No live weather at {tile}.");
                int first = (GenTicks.TicksAbs - GenTicks.TicksGame) / 2500 + 200, hour = -1;
                float most = 0f;
                for (int h = first; h < 1420; h++)
                {
                    WeatherMoment m = source!.HourAt(h * 2500L);
                    // The hour's own temperature, so that the game agrees when it gets there.
                    float celsius = GenTemperature.GetTemperatureFromSeasonAtTile(h * 2500, map.Tile) + m.AnomalyC;
                    StormLook look = Plan(m, source.Place, celsius);
                    if (look.Type == type && look.Weather == weather && (m.Falling == FallingKind.Snow ? celsius <= .5f && (name != "snow-light" || m.Mm is > .5f and < 1.2f) : m.Falling != FallingKind.Rain || celsius > 4f) && m.Sun > .15f && m.Sun + look.Level > most)
                        (hour, most) = (h, m.Sun + look.Level);
                }
                if (hour < 0)
                {
                    Log.Message($"[4D-3b] {name}: no hour at {tile} this year.");
                    if (!rare) missing.Add(name);
                    continue;
                }
                await CloudLiveSteps.GoTo(ctx, map, hour);
                FallingWindSteps.Tick(1250);
                await CloudLookSteps.Look(ctx, FallingWindSteps.Open(map), 24f);
                await ctx.WaitFrames(150);
                StormLook now = LiveStorms.At(map, source!, GenTicks.TicksAbs);
                WeatherMoment at = source!.HourAt(GenTicks.TicksAbs);
                StormVisualSample sample = StormPresentationState.CurrentVisual(map);
                Log.Message($"[4D-3b] {name} at hour {hour}: {map.weatherManager.curWeather.defName}, {now.Type}, {at.Mm:F1} mm, ground wind {at.LocalMs:F1} m/s from {at.LocalFrom:F0}, {map.mapTemperature.OutdoorTemp:F1} C, tint {sample.Tint.BlendWeight:F2}, snow layers {sample.ExtraSnowLayers:F1}, rain layers {sample.ExtraRainLayers:F1}, mist {sample.MistAlpha:F2}, light {sample.GlowMultiplier:F2}, glow {map.skyManager.CurSkyGlow:F2}.");
                ctx.Assert(now.Type == type && map.weatherManager.curWeather == KnownWeather.ForStage(weather), $"{name} shows {map.weatherManager.curWeather.defName} and {now.Type}.");
                ctx.Assert(sample.Tint.BlendWeight > .15f, $"{name} has no colours.");
                settings.StormColours = settings.StormDimming = settings.HeavyThunderRain = false;
                await ctx.WaitFrames(5);
                await CloudLookSteps.Shoot(ctx, $"{name}-plain.jpg");
                double Cost()
                {
                    long start = Stopwatch.GetTimestamp();
                    for (int i = 0; i < 100; i++)
                        map.weatherManager.DrawAllWeather();
                    return Stopwatch.GetElapsedTime(start).TotalMilliseconds / 100;
                }
                double plain = Cost();
                settings.StormColours = settings.StormDimming = settings.HeavyThunderRain = true;
                Cost();
                double cost = Cost() - plain;
                await ctx.WaitFrames(5);
                Log.Message($"[4D-3b] {name}: drawing adds {cost:F4} ms.");
                ctx.Assert(cost < .1, $"{name} adds {cost} ms.");
                // Filmed with the game running, as in play. Some layers move when a frame is drawn, so stepping a paused game holds them still.
                var before = StormSkyPatch.Moved;
                int began = GenTicks.TicksGame;
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                for (int i = 0; i < 45; i++)
                {
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                    await CloudLookSteps.Shoot(ctx, $"{name}-{i:D3}.jpg");
                }
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                var after = StormSkyPatch.Moved;
                int ticks = GenTicks.TicksGame - began;
                float snowCells = (after.Snow - before.Snow).magnitude, rainCells = (after.Rain - before.Rain).magnitude;
                Log.Message($"[4D-3b] {name}: in {ticks} running ticks our snow picture moved {snowCells:F2} and our rain {rainCells:F2} picture widths.");
                ctx.Assert(ticks > 20, $"{name}: the game ran only {ticks} ticks.");
                ctx.Assert(sample.ExtraSnowLayers <= 0f || snowCells > .001f * ticks, $"{name}: our snow stands still.");
                ctx.Assert(sample.ExtraRainLayers <= 0f || rainCells > .001f * ticks, $"{name}: our rain stands still.");
            }
            ctx.Assert(missing.Count == 0, $"Never shown: {string.Join(", ", missing)}.");
        }
        finally
        {
            settings.StormColours = settings.StormDimming = settings.HeavyThunderRain = true;
            Find.UIRoot.screenshotMode.Active = false;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }
    }
}
