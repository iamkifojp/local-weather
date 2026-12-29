// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4D-4: everything in 4D together, on two colonies.</summary>
[PickleSteps]
public static class CloudFinalSteps
{
    private const int Coast = 72375, Last = 1410;
    private const string SaveName = "LocalWeather 4D final";
    private static int stormy;

    private static Map MapAt(int tile) => Find.Maps.First(m => m.Tile.tileId == tile);

    private static WeatherSource Source(PickleContext ctx, Map map)
    {
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), $"No live weather at {map.Tile}.");
        return source!;
    }

    private static int First => (GenTicks.TicksAbs - GenTicks.TicksGame) / 2500 + 200;

    private static float Celsius(Map map, WeatherSource source, int h) =>
        GenTemperature.GetTemperatureFromSeasonAtTile(h * 2500, map.Tile) + source.HourAt(h * 2500L).AnomalyC;

    private static bool Rains(Map map, WeatherSource source, int h) => source.HourAt(h * 2500L).Falling == FallingKind.Rain && Celsius(map, source, h) > 4f;

    private static async Task Show(PickleContext ctx, Map map, float size = 24f)
    {
        Current.Game.CurrentMap = map;
        await ctx.WaitFrames(3);
        await CloudLookSteps.Look(ctx, FallingWindSteps.Open(map), size);
    }

    private static async Task Film(PickleContext ctx, string name, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            await CloudLookSteps.Shoot(ctx, $"{name}-{i:D3}.jpg");
        }
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
    }

    private static void Quiet(bool on)
    {
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Find.UIRoot.screenshotMode.Active = on;
        Find.Selector.ClearSelection();
    }

    [When("a colony is founded where thunder comes", TimeoutSeconds = 200)]
    public static async Task Found(PickleContext ctx)
    {
        stormy = StormLookSteps.Search(ctx, p => Math.Abs(p.LatitudeDeg) < 15 && p.Dampness > .8 && p.Monsoon < .4, l => l.Type is StormType.Thunder or StormType.Squall, "Thunder");
        await LocalWindSteps.Found(ctx, stormy);
    }

    /// <summary>The model decides how rain starts and ends. One storm that opens as a drizzle and one that opens harder, where there are both.</summary>
    [Then("whole storms pass, however they begin", TimeoutSeconds = 400)]
    public static async Task Storms(PickleContext ctx)
    {
        bool slow = await Storm(ctx, "slow", mm => mm < StormLooks.LightRainMm), quick = await Storm(ctx, "quick", mm => mm >= StormLooks.LightRainMm);
        ctx.Assert(slow || quick, "No whole thunderstorm this year.");
    }

    private static async Task<bool> Storm(PickleContext ctx, string kind, Func<float, bool> opens)
    {
        Map map = MapAt(stormy);
        WeatherSource source = Source(ctx, map);
        // The best lit storm that builds from a dry hour through ordinary rain to thunder and is over within a day.
        int from = -1, until = -1;
        float most = 0f;
        for (int h = First; h < Last - 20; h++)
        {
            if (!Rains(map, source, h) || Rains(map, source, h - 1))
                continue;
            int end = h;
            while (end < Last && Rains(map, source, end))
                end++;
            var hours = Enumerable.Range(h, end - h).Select(k => source.HourAt(k * 2500L)).ToArray();
            var looks = hours.Select(m => StormLookSteps.Plan(m, source.Place, 20f)).ToArray();
            float light = hours.Average(m => m.Sun);
            if (opens(hours[0].Mm) && hours.Length is >= 4 and <= 20 && !hours.Any(m => m.InTyphoon) && looks[0].Weather == StormWeather.Rain && looks[^1].Weather == StormWeather.Rain &&
                looks.Any(l => l.Weather == StormWeather.RainyThunderstorm) && light > most)
                (from, until, most) = (h, end, light);
        }
        if (from < 0)
        {
            string All(int h) => Rains(map, source, h) ? source.HourAt(h * 2500L).Mm.ToString("F0") : "-";
            Log.Message($"[4D-4] No {kind} storm at {stormy} this year. Rain by hour: {string.Join(" ", Enumerable.Range(First, 400).Select(All))}.");
            return false;
        }
        Log.Message($"[4D-4] {kind} storm at {stormy}, hours {from} to {until}, mm: {string.Join(" ", Enumerable.Range(from - 1, until - from + 3).Select(h => source.HourAt(h * 2500L).Mm.ToString("F1")))}.");
        int thunder = Enumerable.Range(from, until - from).First(h => StormLookSteps.Plan(source.HourAt(h * 2500L), source.Place, 20f).Weather == StormWeather.RainyThunderstorm);
        int after = Enumerable.Range(thunder, until - thunder).First(h => StormLookSteps.Plan(source.HourAt(h * 2500L), source.Place, 20f).Weather == StormWeather.Rain);
        var stops = new List<(int Tick, string Name)>
        {
            (from * 2500 - 1000, "before"), (from * 2500 + 1250, "start"), ((thunder + after) * 1250 + 1250, "thunder"),
            (after * 2500 + 1250, "easing"), (until * 2500 - 300, "end"), (until * 2500 + 3500, "dry"),
        };
        try
        {
            Quiet(true);
            Current.Game.CurrentMap = map;
            await CloudLiveSteps.GoTo(ctx, map, from - 1);
            await Show(ctx, map);
            StormVisualSample old = StormPresentationState.CurrentVisual(map);
            float share = 0f, layers = 0f, tint = 0f, light = 0f, glow = map.skyManager.CurSkyGlow;
            int next = 0, seen = 0;
            List<string> line = [];
            while (next < stops.Count)
            {
                int now = GenTicks.TicksAbs;
                if (now >= stops[next].Tick)
                {
                    StormVisualSample s = StormPresentationState.CurrentVisual(map);
                    string name = stops[next].Name;
                    Log.Message($"[4D-4] {name} at {now / 2500f:F2}: {map.weatherManager.CurWeatherPerceived.defName}, rain {map.weatherManager.RainRate:F2}, share {s.RainShare:F2}, layers {s.ExtraRainLayers:F2}, tint {s.Tint.BlendWeight:F2}, sky {source.SkyAt(now).From.Look} to {source.SkyAt(now).To.Look}.");
                    if (name == "start")
                        ctx.Assert(kind == "slow" ? s.RainShare < .97f : s.RainShare > .7f, $"The {kind} storm starts with {s.RainShare} of the rain.");
                    if (name == "thunder")
                    {
                        seen++;
                        ctx.Assert(map.weatherManager.curWeather == KnownWeather.ForStage(StormWeather.RainyThunderstorm) && s.ExtraRainLayers > .9f, $"At its height it is {map.weatherManager.curWeather.defName} with {s.ExtraRainLayers} layers.");
                    }
                    await Film(ctx, $"storm-{kind}-{name}", 45);
                    next++;
                    old = StormPresentationState.CurrentVisual(map);
                    continue;
                }
                FallingWindSteps.Tick(25);
                if (now % 500 < 25)
                    await ctx.WaitFrames(1);
                StormVisualSample at = StormPresentationState.CurrentVisual(map);
                share = Mathf.Max(share, Mathf.Abs(at.RainShare - old.RainShare) * Mathf.Clamp01(map.weatherManager.RainRate));
                layers = Mathf.Max(layers, Mathf.Abs(at.ExtraRainLayers - old.ExtraRainLayers));
                tint = Mathf.Max(tint, Mathf.Abs(at.Tint.BlendWeight - old.Tint.BlendWeight));
                light = Mathf.Max(light, Mathf.Abs(at.GlowMultiplier - old.GlowMultiplier));
                old = at;
            }
            Log.Message($"[4D-4] Largest change in 25 ticks: rain share {share:F3}, layers {layers:F3}, tint {tint:F3}, light {light:F3}.");
            ctx.Assert(seen == 1 && share < .06f && layers < .12f && tint < .06f && light < .06f, "The storm's look jumps.");
            return true;
        }
        finally { Quiet(false); }
    }

    [Then("a sunshower, a front, dusk and night look right", TimeoutSeconds = 200)]
    public static async Task Skies(PickleContext ctx)
    {
        Map map = MapAt(stormy);
        WeatherSource source = Source(ctx, map);
        try
        {
            Quiet(true);
            async Task Take(string name, Func<int, bool> wanted, int more = 1250)
            {
                int hour = Enumerable.Range(First, Last - First).Where(wanted).Append(-1).First();
                if (hour < 0 && map.Tile.tileId == stormy)
                {
                    (map, source) = (MapAt(Coast), Source(ctx, MapAt(Coast)));
                    hour = Enumerable.Range(First, Last - First).Where(wanted).Append(-1).First();
                }
                ctx.Require(hour > 0, $"No {name} this year.");
                Current.Game.CurrentMap = map;
                await CloudLiveSteps.GoTo(ctx, map, hour);
                FallingWindSteps.Tick(more);
                await Show(ctx, map, 40f);
                await ctx.WaitFrames(120);
                await CloudLookSteps.Shoot(ctx, $"final-{name}.jpg");
                Log.Message($"[4D-4] {name} at {map.Tile}, hour {hour}: {map.weatherManager.curWeather.defName}, {source.SkyAt(GenTicks.TicksAbs).From.Look} to {source.SkyAt(GenTicks.TicksAbs).To.Look}, glow {map.skyManager.CurSkyGlow:F2}, sun {source.HourAt(GenTicks.TicksAbs).Sun:F2}.");
                (map, source) = (MapAt(stormy), Source(ctx, MapAt(stormy)));
            }
            SkyChange Mid(int h) => source.SkyAt(h * 2500L + 1250);
            await Take("sunshower", h => Rains(map, source, h) && Mid(h).From.Look == CloudLook.Patches && Mid(h).To.Look == CloudLook.Patches && source.HourAt(h * 2500L).Sun > .4f);
            await Take("front", h => !Rains(map, source, h) && Rains(map, source, h + 1) && Mid(h) is { Arriving: true } s && s.To.Look == CloudLook.Rain && source.HourAt(h * 2500L).Sun > .4f);
            await Take("dusk", h => Mid(h).From.Look is CloudLook.Patches or CloudLook.Patterned && Mid(h).To == Mid(h).From &&
                source.HourAt(h * 2500L).Sun is > .02f and < .3f && source.HourAt((h + 1) * 2500L).Sun < source.HourAt(h * 2500L).Sun);
            await Take("night", h => Mid(h).From.Look is CloudLook.Patches or CloudLook.Patterned && Mid(h).To == Mid(h).From && source.HourAt(h * 2500L).Sun <= 0f && source.HourAt((h - 1) * 2500L).Sun <= 0f);
            ctx.Assert(Find.CurrentMap.skyManager.CurSkyGlow < .3f, $"Shadows would show at night, glow {Find.CurrentMap.skyManager.CurSkyGlow}.");
            await Take("night-rain", h => Rains(map, source, h) && Rains(map, source, h - 1) && source.HourAt(h * 2500L).Sun <= 0f && source.HourAt((h - 1) * 2500L).Sun <= 0f);
        }
        finally { Quiet(false); }
    }

    [Then("two raining colonies each keep their own sky and wind", TimeoutSeconds = 120)]
    public static async Task Two(PickleContext ctx)
    {
        Map one = MapAt(stormy), two = MapAt(Coast);
        WeatherSource a = Source(ctx, one), b = Source(ctx, two);
        static float Lean(WeatherSource s, long tick) => s.At(tick) is var m ? FallingLean.At(false, m.LocalMs, m.LocalFrom).Item1 : 0f;
        int hour = Enumerable.Range(First, Last - First).Where(h => Rains(one, a, h) && Rains(two, b, h) && a.HourAt(h * 2500L).Sun > .2f)
            .OrderByDescending(h => Mathf.Abs(Lean(a, h * 2500L + 1250) - Lean(b, h * 2500L + 1250))).Append(-1).First();
        ctx.Require(hour > 0, "They never rain together by day.");
        try
        {
            Quiet(true);
            await CloudLiveSteps.GoTo(ctx, one, hour);
            FallingWindSteps.Tick(1250);
            foreach (int round in new[] { 0, 1 })
                foreach (Map map in new[] { one, two })
                {
                    await Show(ctx, map);
                    WeatherSource s = map == one ? a : b;
                    float shown = FallingWind.Shown.Rain, wanted = Lean(s, GenTicks.TicksAbs);
                    if (round == 0)
                        await CloudLookSteps.Shoot(ctx, map == one ? "final-two-a.jpg" : "final-two-b.jpg");
                    Log.Message($"[4D-4] Colony {map.Tile}: rain leans {shown:F1}, wanted {wanted:F1}, share {StormPresentationState.CurrentVisual(map).RainShare:F2}, sky {s.SkyAt(GenTicks.TicksAbs).To.Look}.");
                    ctx.Assert(Mathf.Abs(shown - wanted) < 1.5f, $"Rain at {map.Tile} leans {shown}, not {wanted}.");
                }
        }
        finally { Quiet(false); }
    }

    [Then("forced weather gives the game its own rain back", TimeoutSeconds = 120)]
    public static async Task Forced(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        Source(ctx, map);
        // Fades follow the frames drawn, so some are drawn on the way.
        async Task Play()
        {
            for (int i = 0; i < 15; i++)
            {
                FallingWindSteps.Tick(100);
                await ctx.WaitFrames(6);
            }
        }
        GameCondition_ForceWeather forced = new() { def = new GameConditionDef { defName = "LocalWeather4D4_Forced", label = "forced rain", displayOnUI = false },
            weather = KnownWeather.ForStage(StormWeather.Rain), Permanent = true };
        map.gameConditionManager.RegisterCondition(forced);
        await Play();
        StormVisualSample s = StormPresentationState.CurrentVisual(map);
        float ours = FallingWind.Shown.Share, clouds = CloudShadows.Shown;
        forced.End();
        await Play();
        Log.Message($"[4D-4] Forced rain: our lean {ours:F2}, clouds {clouds:F2}, rain share {s.RainShare:F2}, tint {s.Tint.BlendWeight:F2}. After it: lean {FallingWind.Shown.Share:F2}, clouds {CloudShadows.Shown:F2}.");
        ctx.Assert(ours == 0f && clouds == 0f && s.RainShare == 1f && s.ExtraRainLayers == 0f && s.Tint.BlendWeight == 0f, "Forced rain still has our looks.");
        ctx.Assert(FallingWind.Shown.Share == 1f && CloudShadows.Shown == 1f, "Our looks did not come back.");
    }

    [Then("a storm looks the same after a reload", TimeoutSeconds = 200)]
    public static async Task Reload(PickleContext ctx)
    {
        Map map = MapAt(stormy);
        WeatherSource source = Source(ctx, map);
        int hour = Enumerable.Range(First, Last - First).Where(h => Rains(map, source, h) && StormLookSteps.Plan(source.HourAt(h * 2500L), source.Place, 20f).Type is StormType.Thunder or StormType.Squall &&
            source.HourAt(h * 2500L).Sun > .2f).Append(-1).First();
        ctx.Require(hour > 0, "No thunder by day.");
        Current.Game.CurrentMap = map;
        await CloudLiveSteps.GoTo(ctx, map, hour);
        FallingWindSteps.Tick(700);
        await ctx.WaitFrames(3);
        StormVisualSample before = StormPresentationState.CurrentVisual(map);
        SkyChange sky = source.SkyAt(GenTicks.TicksAbs);
        WeatherDef weather = map.weatherManager.curWeather;
        int tick = GenTicks.TicksGame;
        GameDataSaveLoader.SaveGame(SaveName);
        Game? old = Current.Game;
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(SaveName), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, old) && Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && LiveAtmosphere.Active, 90f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        map = MapAt(stormy);
        Current.Game.CurrentMap = map;
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(map, out _), 20f);
        await ctx.WaitFrames(3);
        source = Source(ctx, map);
        StormVisualSample then = StormPresentationState.CurrentVisual(map);
        Log.Message($"[4D-4] Reload at tick {tick} then {GenTicks.TicksGame}: {weather.defName} then {map.weatherManager.curWeather.defName}, layers {before.ExtraRainLayers:F3} then {then.ExtraRainLayers:F3}, tint {before.Tint.BlendWeight:F3} then {then.Tint.BlendWeight:F3}, sky {sky.To.Look} then {source.SkyAt(GenTicks.TicksAbs).To.Look}.");
        ctx.Assert(map.weatherManager.curWeather == weather && Mathf.Abs(before.ExtraRainLayers - then.ExtraRainLayers) < .02f && Mathf.Abs(before.RainShare - then.RainShare) < .02f &&
            Mathf.Abs(before.Tint.BlendWeight - then.Tint.BlendWeight) < .02f && source.SkyAt(GenTicks.TicksAbs) is var s && s.From == sky.From && s.To == sky.To && Mathf.Abs(s.Share - sky.Share) < .02f, "The storm changed on reload.");
    }
}
