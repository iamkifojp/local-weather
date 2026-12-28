// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4D-2: the live weather's own clouds on a flat tropical map, with a real storm.</summary>
[PickleSteps]
public static class CloudLiveSteps
{
    internal static async Task GoTo(PickleContext ctx, Map map, int hour)
    {
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + hour * 2500 - GenTicks.TicksAbs);
        Find.World.tileTemperatures.ClearCaches();
        Find.TickManager.DoSingleTick();
        map.weatherManager.lastWeather = map.weatherManager.curWeather;
        map.weatherManager.curWeatherAge = 4000;
        map.weatherManager.ResetSkyTargetLerpCache();
        await ctx.WaitFrames(3);
    }

    private static async Task Film(PickleContext ctx, string name, int frames, int ticks)
    {
        for (int i = 0; i < frames; i++)
        {
            for (int k = 0; k < ticks; k++)
                Find.TickManager.DoSingleTick();
            await CloudLookSteps.Shoot(ctx, $"{name}-{i:D3}.jpg");
        }
    }

    [Then("live clouds follow the weather over a flat tropical colony", TimeoutSeconds = 300)]
    public static async Task Live(PickleContext ctx)
    {
        Map twin = Find.CurrentMap;
        // The wettest of the ten measured places, where storms are common.
        int found = -1;
        float nearest = 5f;
        for (int i = 0; i < Find.WorldGrid.TilesCount; i++)
        {
            PlanetTile at = new(i);
            Tile tile = Find.WorldGrid[at];
            if (tile.PrimaryBiome.defName == "TropicalRainforest" && tile.hilliness <= Hilliness.SmallHills && !tile.IsCoastal &&
                TileFinder.IsValidTileForNewSettlement(at))
                if (Vector2.Distance(Find.WorldGrid.LongLatOf(at), new Vector2(-128.77f, 6f)) is var far && far < nearest)
                    (found, nearest) = (i, far);
        }
        ctx.Require(found >= 0, "No flat tropical tile.");
        PlanetTile site = new(found);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        SettleUtility.AddNewHome(site, Faction.OfPlayer);
        Map map = GetOrGenerateMapUtility.GetOrGenerateMap(site, new IntVec3(250, 1, 250), null);
        Current.Game.CurrentMap = map;
        Find.TickManager.DoSingleTick();
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(map, out _), 20f);
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "No live weather here.");
        CloudShadows.Test = null;
        try
        {
            Find.UIRoot.screenshotMode.Active = true;
            Find.Selector.ClearSelection();
            await CloudLookSteps.Look(ctx, map.Center, 60f);
            int first = (int)((GenTicks.TicksAbs - GenTicks.TicksGame) / 2500) + 2;
            SkyChange Mid(int h) => source!.SkyAt(h * 2500L + 1250);
            bool Day(int h) => source!.HourAt(h * 2500L).Sun > .45f;
            int Find1(Func<int, bool> match)
            {
                for (int h = first; h < 1430; h++)
                    if (match(h))
                        return h;
                return -1;
            }

            // A storm's edge, from the hour before it until its rain.
            int storm = Find1(h => Day(h) && Day(h + 1) && Mid(h) is { HasEdge: true, Arriving: true } s && s.To == CloudSky.Of(source!.HourAt((h + 1) * 2500L)));
            ctx.Require(storm > 0, "No daytime storm this year.");
            await GoTo(ctx, map, storm);
            WeatherMoment before = source!.HourAt(GenTicks.TicksAbs), then = source.HourAt(GenTicks.TicksAbs + 2500);
            Log.Message($"[4D-2] Storm at {site} from hour {storm}: {Mid(storm).From} to {Mid(storm).To}, wind {before.WindMs:F1} m/s from {before.WindFrom:F0}, then {then.Mm:F0} mm.");
            await Film(ctx, "live-storm", 130, 25);
            ctx.Assert(map.weatherManager.curWeather.rainRate > .1f, $"After the edge the weather is {map.weatherManager.curWeather.defName}.");

            // An ordinary morning in which heaps appear.
            int heaps = Find1(h => Day(h) && Day(h + 2) && Mid(h).To.Look == CloudLook.Patches && Mid(h).From != Mid(h).To && Mid(h).Arriving && source.HourAt(h * 2500L) is { WindMs: > 1.5f } && float.IsFinite(source.HourAt((h + 1) * 2500L).WindFrom) &&
                source.HourAt(h * 2500L).Falling == FallingKind.None && source.HourAt((h + 1) * 2500L).Falling == FallingKind.None);
            ctx.Require(heaps > 0, "No dry day with growing cumulus.");
            await GoTo(ctx, map, heaps);
            Log.Message($"[4D-2] Heaps from hour {heaps}: {Mid(heaps).From} to {Mid(heaps).To}, wind {source.HourAt(heaps * 2500L).WindMs:F1} m/s from {source.HourAt(heaps * 2500L).WindFrom:F0}.");
            await Film(ctx, "live-cumulus", 130, 35);

            // Shadows drift with the wind.
            Vector2 from = CloudShadows.Moved;
            WeatherMoment now = source.At(GenTicks.TicksAbs);
            for (int i = 0; i < 60; i++)
                Find.TickManager.DoSingleTick();
            await ctx.WaitFrames(2);
            Vector2 went = CloudShadows.Moved - from;
            float off = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(-went.x, -went.y) * Mathf.Rad2Deg, now.WindFrom));
            ctx.Assert(off < 5f, $"Shadows moved {went}, wind from {now.WindFrom:F0}, {off:F1} degrees apart.");

            int calm = Find1(h => !float.IsFinite(source.HourAt(h * 2500L).WindFrom) && !float.IsFinite(source.HourAt((h + 1) * 2500L).WindFrom));
            if (calm > 0)
            {
                await GoTo(ctx, map, calm);
                from = CloudShadows.Moved;
                for (int i = 0; i < 60; i++)
                    Find.TickManager.DoSingleTick();
                await ctx.WaitFrames(2);
                float crept = (CloudShadows.Moved - from).magnitude;
                ctx.Assert(crept is > .4f and < .7f, $"In still air shadows moved {crept} cells in 60 ticks.");
            }
            Log.Message($"[4D-2] Drift {off:F1} degrees from the wind. Still air at hour {calm}.");

            // Glow is the game's with our hooks on or off.
            float with = WeatherDefOf.Clear.Worker.CurSkyTarget(map).glow, without;
            AtmospherePatches.Remove();
            try { without = WeatherDefOf.Clear.Worker.CurSkyTarget(map).glow; }
            finally { AtmospherePatches.Install(); }
            ctx.Assert(with == without, $"Glow {with} with clouds, {without} without.");

            // Cost of drawing, with a change of sky under way.
            await GoTo(ctx, map, storm);
            for (int i = 0; i < 1250; i++)
                Find.TickManager.DoSingleTick();
            CloudShadows.Draw(map);
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 200; i++)
                CloudShadows.Draw(map);
            double still = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 200;
            double moving = 0;
            for (int i = 0; i < 200; i++)
            {
                Find.TickManager.DoSingleTick();
                start = Stopwatch.GetTimestamp();
                CloudShadows.Draw(map);
                moving += Stopwatch.GetElapsedTime(start).TotalMilliseconds / 200;
            }
            Log.Message($"[4D-2] Drawing {still:F4} ms a frame paused, {moving:F4} ms with a storm edge moving.");
            ctx.Assert(still < .1 && moving < .1, $"Drawing takes {moving:F4} ms a frame.");

            // The game takes over: shadows fade out and come back.
            GameCondition_ForceWeather forced = new() { def = new GameConditionDef { defName = "LocalWeather4D_Forced", label = "forced clear", displayOnUI = false },
                weather = WeatherDefOf.Clear, Permanent = true };
            map.gameConditionManager.RegisterCondition(forced);
            async Task<float> After(int count)
            {
                for (int i = 0; i < count; i++)
                    Find.TickManager.DoSingleTick();
                await ctx.WaitFrames(2);
                return CloudShadows.Shown;
            }
            await After(1);
            float half = await After(150), gone = await After(200);
            forced.End();
            await After(1);
            await After(175);
            float back = await After(175);
            ctx.Assert(half is > .3f and < .7f && gone == 0f && back == 1f, $"Fading: {half} then {gone}, back to {back}.");

            // Each colony has its own sky, also straight after switching.
            ctx.Require(AtmosphereColonies.Controls(twin, out var other), "The first colony lost its weather.");
            int differ = Find1(h => Day(h) && Mid(h).From.Look == CloudLook.Patches && Mid(h).To.Look == CloudLook.Patches &&
                other!.SkyAt(h * 2500L + 1250) is var o && o.From.Look != CloudLook.Patches && o.To.Look != CloudLook.Patches);
            ctx.Require(differ > 0, "The two skies never differ.");
            await GoTo(ctx, map, differ);
            Current.Game.CurrentMap = twin;
            await ctx.WaitFrames(3);
            SkyChange there = other!.SkyAt(GenTicks.TicksAbs);
            await CloudLookSteps.Shoot(ctx, "live-twin.png");
            ctx.Assert(there != source.SkyAt(GenTicks.TicksAbs), $"Both colonies have {there}.");
            Log.Message($"[4D-2] At hour {differ} the tropics have {source.SkyAt(GenTicks.TicksAbs)} and the twin {there}.");
        }
        finally
        {
            Find.UIRoot.screenshotMode.Active = false;
            CloudShadows.Test = null;
        }
    }

    [Then("clearing the new weather box removes the cloud shadows")]
    public static void Off(PickleContext ctx)
    {
        LocalWeatherMod.Settings!.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        ctx.Assert(!LiveAtmosphere.Active && !AtmospherePatches.Installed, "The new weather's hooks are still there.");
    }
}
