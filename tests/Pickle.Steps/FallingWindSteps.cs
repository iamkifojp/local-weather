// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4D-3: real rain and snow hours on the stormy coast, one in a typhoon, filmed close enough to see the streaks.</summary>
[PickleSteps]
public static class FallingWindSteps
{
    /// <summary>The overlays only move while the game runs, so each tick is run at normal speed.</summary>
    internal static void Tick(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            Find.TickManager.DoSingleTick();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }
    }

    /// <summary>The most open ground, or the view is all rock.</summary>
    internal static IntVec3 Open(Map map)
    {
        IntVec3 open = map.Center;
        int most = -1;
        foreach (IntVec3 c in map.AllCells)
            if (c.x % 6 == 0 && c.z % 6 == 0 && CellRect.CenteredOn(c, 90, 50) is var view && view.InBounds(map))
            {
                int seen = 0;
                foreach (IntVec3 v in view)
                    if ((v.x + v.z) % 3 == 0 && !v.Roofed(map) && !v.Fogged(map) && !v.GetTerrain(map).IsWater)
                        seen++;
                if (seen > most)
                    (open, most) = (c, seen);
            }
        return open;
    }

    [Then("rain and snow lean with the local wind", TimeoutSeconds = 240)]
    public static async Task Lean(PickleContext ctx)
    {
        Map? coast = Find.Maps.Find(m => m.Tile.tileId == 72375);
        ctx.Require(coast != null, "No coast colony.");
        Map map = coast!;
        Current.Game.CurrentMap = map;
        await ctx.WaitFrames(3);
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "No live weather here.");
        int first = (int)((GenTicks.TicksAbs - GenTicks.TicksGame) / 2500) + 2;
        // The daytime hour that scores highest.
        int Best(FallingKind kind, Func<WeatherMoment, float> score)
        {
            int best = -1;
            float most = float.MinValue;
            for (int h = first; h < 1430; h++)
            {
                WeatherMoment m = source!.HourAt(h * 2500L);
                if (m.Falling == kind && m.Sun > .15f && float.IsFinite(m.LocalFrom) && score(m) > most)
                    (best, most) = (h, score(m));
            }
            return best;
        }
        static float East(WeatherMoment m) => -Mathf.Sin(m.LocalFrom * Mathf.Deg2Rad) * m.LocalMs;
        try
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Find.UIRoot.screenshotMode.Active = true;
            Find.Selector.ClearSelection();
            IntVec3 open = Open(map);
            foreach (var (name, hour, snow) in new[]
            {
                ("rain-west", Best(FallingKind.Rain, m => m.InTyphoon ? -99f : East(m)), false), ("rain-calm", Best(FallingKind.Rain, m => -m.LocalMs), false),
                ("typhoon-east", Best(FallingKind.Rain, m => -East(m)), false), ("snow-windy", Best(FallingKind.Snow, m => Mathf.Abs(East(m))), true),
                ("snow-calm", Best(FallingKind.Snow, m => -m.LocalMs), true),
            })
            {
                ctx.Require(hour > 0, $"No hour for {name}.");
                await CloudLiveSteps.GoTo(ctx, map, hour);
                Tick(900);
                await CloudLookSteps.Look(ctx, open, 24f);
                await ctx.WaitFrames(150);
                WeatherMoment now = source!.At(GenTicks.TicksAbs);
                float wanted = FallingLean.At(snow, now.LocalMs, now.LocalFrom).Degrees, shown = snow ? FallingWind.Shown.Snow : FallingWind.Shown.Rain;
                Log.Message($"[4D-3] {name} at hour {hour}: {map.weatherManager.curWeather.defName}, {now.LocalMs:F1} m/s from {now.LocalFrom:F0}, leans {shown:F1}, wanted {wanted:F1}.");
                ctx.Assert(map.weatherManager.curWeather.defName.StartsWith(snow ? "Snow" : "Rain"), $"{name} shows {map.weatherManager.curWeather.defName}.");
                ctx.Assert(Mathf.Abs(shown - wanted) < 1f && FallingWind.Shown.Share == 1f, $"{name} leans {shown}, not {wanted}.");
                for (int i = 0; i < 45; i++)
                {
                    Tick(1);
                    await CloudLookSteps.Shoot(ctx, $"{name}-{i:D3}.jpg");
                }
            }

            // The game's own rain comes back when it takes over, step by step.
            GameCondition_ForceWeather forced = new() { def = new GameConditionDef { defName = "LocalWeather4D_ForcedRain", label = "forced rain", displayOnUI = false },
                weather = DefDatabase<WeatherDef>.GetNamed("Rain"), Permanent = true };
            map.gameConditionManager.RegisterCondition(forced);
            Tick(2);
            await ctx.WaitFrames(20);
            float part = FallingWind.Shown.Share;
            await ctx.WaitFrames(60);
            float gone = FallingWind.Shown.Share;
            forced.End();
            Tick(2);
            ctx.Assert(part is > .2f and < .95f && gone == 0f, $"The game's own rain came back at {part}, then {gone}.");

            var overlay = new WeatherOverlay_Rain();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 200; i++)
                overlay.DrawOverlay(map);
            double cost = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 200;
            Log.Message($"[4D-3] Drawing {cost:F4} ms.");
            ctx.Assert(cost < .1, $"Drawing takes {cost} ms.");
        }
        finally
        {
            Find.UIRoot.screenshotMode.Active = false;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }
    }
}
