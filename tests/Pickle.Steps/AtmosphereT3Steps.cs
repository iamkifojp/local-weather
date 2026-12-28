// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class AtmosphereT3Steps
{
    private const int Site = 314338;
    private const int TicksPerHour = 2500;

    private static int firstSnowTick;
    private static bool origTestsDecide;
    private static bool origDevMode;
    private static float origUiScale;
    private static bool savedPrefs;
    private static GameCondition_ForceWeather? activeForced;
    private static readonly List<Thing> spawnedFires = [];
    private static readonly FieldInfo? DurationField = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration");
    private static readonly AccessTools.FieldRef<FireWatcher, float> FireDangerRef =
        AccessTools.FieldRefAccess<FireWatcher, float>("fireDanger");

    private static Map Map => Find.CurrentMap;

    private static TrialReplay Replay(PickleContext ctx)
    {
        ctx.Require(AtmosphereTrial.Controls(Map, out var replay), "The trial does not control this map.");
        return replay!;
    }

    private static void SavePrefs()
    {
        if (savedPrefs)
            return;
        origTestsDecide = StormSwitches.TestsDecide;
        origDevMode = Prefs.DevMode;
        origUiScale = Prefs.UIScale;
        savedPrefs = true;
    }

    private static void RestorePrefs()
    {
        if (!savedPrefs)
            return;
        Prefs.UIScale = origUiScale;
        StormSwitches.TestsDecide = origTestsDecide;
        Prefs.DevMode = origDevMode;
        savedPrefs = false;
    }

    private static void SetAbsTick(int targetAbsTick)
    {
        Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + targetAbsTick - GenTicks.TicksAbs);
    }

    private static void SettleWeather(WeatherDef weather)
    {
        WeatherManager wm = Map.weatherManager;
        wm.curWeather = weather;
        wm.lastWeather = weather;
        wm.curWeatherAge = 4000;
        wm.ResetSkyTargetLerpCache();
    }

    private static void LogState(string tag, TrialReplay replay)
    {
        int abs = GenTicks.TicksAbs;
        int hour = abs / TicksPerHour;
        int tickInHour = abs % TicksPerHour;
        WeatherMoment m = replay.HourAt(abs);
        WeatherMoment mi = replay.At(abs);
        TrialText tx = AtmosphereTrialHud.Words(Map, replay.TextOf(mi));
        WeatherManager wm = Map.weatherManager;
        Log.Message($"[T3] {tag}: h={hour}+{tickInHour} sign={m.Sign} ph={m.Falling} mm={m.Mm:F2} cov={mi.Cover:F2} sh={mi.Shade:F2} sun={mi.Sun:F2} " +
            $"title='{tx.Title}' wind='{tx.Wind}' above='{tx.Above}' | " +
            $"cur={wm.curWeather.defName} last={wm.lastWeather.defName} perc={wm.CurWeatherPerceived.defName} " +
            $"lerp={wm.TransitionLerpFactor:F2} age={wm.curWeatherAge} rain={wm.RainRate:F2} snow={wm.SnowRate:F2} " +
            $"held={AtmosphereTrial.Held} yield={AtmosphereTrial.Yielding} temp={Map.mapTemperature.OutdoorTemp:F1}C ws={Map.windManager.WindSpeed:F2}");
    }

    private static void AdvanceTo(int targetAbsTick, TrialReplay replay, bool logTransitions = false)
    {
        int start = GenTicks.TicksAbs;
        string prevPerc = Map.weatherManager.CurWeatherPerceived.defName;
        string prevCur = Map.weatherManager.curWeather.defName;
        while (GenTicks.TicksAbs < targetAbsTick)
        {
            Find.TickManager.DoSingleTick();
            if (logTransitions)
            {
                WeatherManager wm = Map.weatherManager;
                string cur = wm.curWeather.defName;
                string perc = wm.CurWeatherPerceived.defName;
                if (cur != prevCur)
                {
                    Log.Message($"[T3]   transition cur {prevCur}->{cur} at h={GenTicks.TicksAbs / TicksPerHour}+{GenTicks.TicksAbs % TicksPerHour} (rain={wm.RainRate:F2}, snow={wm.SnowRate:F2})");
                    prevCur = cur;
                }
                if (perc != prevPerc)
                {
                    Log.Message($"[T3]   perceived {prevPerc}->{perc} at h={GenTicks.TicksAbs / TicksPerHour}+{GenTicks.TicksAbs % TicksPerHour} (lerp={wm.TransitionLerpFactor:F2}, rain={wm.RainRate:F2}, snow={wm.SnowRate:F2})");
                    prevPerc = perc;
                }
            }
        }
        Map.skyManager.SkyManagerUpdate();
        Log.Message($"[T3]   advanced {targetAbsTick - start} continuous ticks");
    }

    [Given("I load the saved Beijing twin colony and start the trial", TimeoutSeconds = 180)]
    public static async Task LoadAndStart(PickleContext ctx)
    {
        SavePrefs();
        Prefs.DevMode = true;
        StormSwitches.TestsDecide = false;
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("T2 Beijing twin"), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);
        ctx.Require(Map.Tile.tileId == Site, $"Expected tile {Site}, got {Map.Tile.tileId}.");
        ctx.Assert(!AtmosphereTrial.IsEnabled && !AtmospherePatches.Installed, "Trial should start off after load.");
        ctx.Require(AtmosphereTrial.TryEnable(Map.Tile, out _), "AtmosphereTrial.TryEnable failed on T2 Beijing twin.");
        ctx.Assert(AtmosphereTrial.Controls(Map, out _), "Trial does not control the loaded map.");
        Log.Message($"[T3] Loaded T2 Beijing twin at h={GenTicks.TicksAbs / TicksPerHour}+{GenTicks.TicksAbs % TicksPerHour} ({GenTicks.TicksAbs}), cur={Map.weatherManager.curWeather.defName}");
    }

    [When("I observe the 2 Jugust landing ramp")]
    public static void ObserveLandingRamp(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        AdvanceTo(GenTicks.TicksAbs + 1000, replay, logTransitions: true);
        LogState("t3-01-rain-ramp", replay);
    }

    [When("I observe the 2 Jugust rain ending across hour 401 to 402")]
    public static void ObserveRainEnding(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(401 * TicksPerHour + 2000);
        SettleWeather(DefDatabase<WeatherDef>.GetNamed("Rain"));
        Find.TickManager.DoSingleTick();
        int target = 402 * TicksPerHour + 1500;
        int flippedClearAt = -1;
        int dryAt = -1;
        while (GenTicks.TicksAbs < target)
        {
            Find.TickManager.DoSingleTick();
            WeatherManager wm = Map.weatherManager;
            if (flippedClearAt < 0 && wm.CurWeatherPerceived == WeatherDefOf.Clear)
                flippedClearAt = GenTicks.TicksAbs;
            if (dryAt < 0 && wm.RainRate <= 0.05f)
                dryAt = GenTicks.TicksAbs;
        }
        Map.skyManager.SkyManagerUpdate();
        Log.Message($"[T3] rain-end lag: flippedClear={flippedClearAt / TicksPerHour}+{flippedClearAt % TicksPerHour} " +
            $"(after h402: {(flippedClearAt < 0 ? -1 : flippedClearAt - 402 * TicksPerHour)}t), " +
            $"rain<=0.05={dryAt / TicksPerHour}+{dryAt % TicksPerHour}");
        LogState("t3-02-rain-end-lag", replay);
    }

    [When("I start continuous play at hour {int} and advance to hour {int} plus {int} ticks")]
    public static void StartBlockAndAdvance(PickleContext ctx, int startHour, int targetHour, int offsetTicks)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(startHour * TicksPerHour + 100);
        WeatherMoment m = replay.HourAt(GenTicks.TicksAbs);
        WeatherDef initial = m.Falling == FallingKind.Rain ? DefDatabase<WeatherDef>.GetNamed("Rain")
            : m.Falling == FallingKind.Snow ? DefDatabase<WeatherDef>.GetNamed("SnowGentle")
            : WeatherDefOf.Clear;
        SettleWeather(initial);
        Find.TickManager.DoSingleTick();
        AdvanceTo(targetHour * TicksPerHour + offsetTicks, replay, logTransitions: true);
        LogState($"h{targetHour}+{offsetTicks}", replay);
    }

    [When("I continue playing to hour {int} plus {int} ticks")]
    public static void ContinueTo(PickleContext ctx, int targetHour, int offsetTicks)
    {
        TrialReplay replay = Replay(ctx);
        AdvanceTo(targetHour * TicksPerHour + offsetTicks, replay, logTransitions: true);
        LogState($"h{targetHour}+{offsetTicks}", replay);
    }

    [When("I observe the one-hour snow spell at hour 2558")]
    public static void ObserveOneHourSnow(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(2557 * TicksPerHour + 100);
        SettleWeather(WeatherDefOf.Clear);
        Find.TickManager.DoSingleTick();
        int shotAt = 2558 * TicksPerHour + 2400;
        firstSnowTick = -1;
        while (GenTicks.TicksAbs < shotAt)
        {
            Find.TickManager.DoSingleTick();
            if (firstSnowTick < 0 && Map.weatherManager.CurWeatherPerceived.defName == "SnowGentle")
                firstSnowTick = GenTicks.TicksAbs;
        }
        Map.skyManager.SkyManagerUpdate();
        ctx.Require(firstSnowTick >= 0 && Map.weatherManager.CurWeatherPerceived.defName == "SnowGentle",
            "Expected perceived snow at the screenshot.");
        LogState("t3-16-one-hour-snow", replay);
    }

    [Then("I track the snow until the fade completes")]
    public static void FinishSnow(PickleContext ctx)
    {
        WeatherManager wm = Map.weatherManager;
        // Pickle can advance a few ticks while capturing. Measure by absolute timestamps.
        ctx.Require(GenTicks.TicksAbs < 2559 * TicksPerHour && wm.curWeather.defName == "SnowGentle",
            "Screenshot advanced past the snow changeover.");
        LogState("t3-16-after-capture", Replay(ctx));
        int perceivedEnd = -1;
        float peakLerp = wm.TransitionLerpFactor;
        float peakSnow = wm.SnowRate;
        while (GenTicks.TicksAbs < 2561 * TicksPerHour)
        {
            float before = wm.SnowRate;
            WeatherDef previous = wm.curWeather;
            Find.TickManager.DoSingleTick();
            if (wm.curWeather != previous)
                Log.Message($"[T3] {previous.defName}->{wm.curWeather.defName} at {GenTicks.TicksAbs}: snow={before:F4}->{wm.SnowRate:F4}");
            if (wm.curWeather.defName == "SnowGentle")
                peakLerp = Math.Max(peakLerp, wm.TransitionLerpFactor);
            peakSnow = Math.Max(peakSnow, wm.SnowRate);
            if (perceivedEnd < 0 && wm.CurWeatherPerceived == WeatherDefOf.Clear)
                perceivedEnd = GenTicks.TicksAbs;
            if (perceivedEnd >= 0 && wm.SnowRate == 0f)
                break;
        }
        ctx.Require(perceivedEnd > firstSnowTick && wm.SnowRate == 0f, "Snow fade did not finish by hour 2561.");
        Log.Message($"[T3] 1h snow: peakLerp={peakLerp:F3} peakSnowRate={peakSnow:F3} " +
            $"perceived=[{firstSnowTick},{perceivedEnd}) perceivedSnowTicks={perceivedEnd - firstSnowTick} dryAt={GenTicks.TicksAbs}");
    }

    [When("I trigger forced fog during snow at hour 2720")]
    public static void TriggerForcedFog(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(2720 * TicksPerHour + 1200);
        SettleWeather(DefDatabase<WeatherDef>.GetNamed("SnowGentle"));
        Find.TickManager.DoSingleTick();
        var def = new GameConditionDef { defName = "LocalWeatherT3_Forced", label = "forced fog test", displayOnUI = false };
        activeForced = new GameCondition_ForceWeather
        {
            def = def,
            weather = DefDatabase<WeatherDef>.GetNamed("Fog"),
            Permanent = true,
        };
        Map.gameConditionManager.RegisterCondition(activeForced);
        for (int i = 0; i < 10; i++)
            Find.TickManager.DoSingleTick();
        Map.skyManager.SkyManagerUpdate();
        TrialText tx = AtmosphereTrialHud.Words(Map, replay.TextOf(replay.HourAt(GenTicks.TicksAbs)));
        LogState("t3-17-forced-fog", replay);
        ctx.Assert(AtmosphereTrial.Yielding && !AtmosphereTrial.Held,
            $"Expected Yielding=true Held=false during forced fog, got Yielding={AtmosphereTrial.Yielding} Held={AtmosphereTrial.Held}.");
        string expectedTitle = Map.weatherManager.CurWeatherPerceived.LabelCap;
        ctx.Assert(tx.Title == expectedTitle,
            $"Expected HUD title '{expectedTitle}', got '{tx.Title}'.");
    }

    [Then("ending forced fog resumes snow")]
    public static void EndForcedFog(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        ctx.Require(activeForced != null, "No active forced condition.");
        activeForced!.End();
        activeForced = null;
        for (int i = 0; i < 10; i++)
            Find.TickManager.DoSingleTick();
        LogState("forced-fog-ended", replay);
        ctx.Assert(!AtmosphereTrial.Yielding && Map.weatherManager.curWeather.defName == "SnowGentle",
            $"Expected Yielding=false and SnowGentle after forced fog ended, got Yielding={AtmosphereTrial.Yielding} cur={Map.weatherManager.curWeather.defName}.");
    }

    [When("I trigger a live large fire during clear hour 413")]
    public static void TriggerLargeFire(PickleContext ctx)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(413 * TicksPerHour + 1200);
        SettleWeather(WeatherDefOf.Clear);
        Find.TickManager.DoSingleTick();
        spawnedFires.Clear();

        IntVec3 center = Map.Center;
        int placed = 0;
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, 25f, true))
        {
            if (placed >= 60)
                break;
            if (!cell.InBounds(Map) || !cell.Standable(Map) || cell.Fogged(Map) || cell.Roofed(Map))
                continue;
            if (cell.GetFirstPawn(Map) != null || cell.GetFirstThing(Map, ThingDefOf.Fire) != null)
                continue;
            Thing fuel = ThingMaker.MakeThing(ThingDefOf.WoodLog);
            fuel.stackCount = 75;
            GenSpawn.Spawn(fuel, cell, Map);
            spawnedFires.Add(fuel);
            Fire fire = (Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
            fire.fireSize = 1.75f;
            GenSpawn.Spawn(fire, cell, Map);
            spawnedFires.Add(fire);
            placed++;
        }
        ctx.Require(placed >= 60, $"Only placed {placed} fires.");

        // Hold fireDanger above 90 (matching StormScheduleSteps.HoldFire) so FireWatcher does not drop below threshold on desert sand.
        for (int i = 0; i < 10; i++)
        {
            FireDangerRef(Map.fireWatcher) = 120f;
            Find.TickManager.DoSingleTick();
        }
        Log.Message($"[T3] large fire check: fires={placed} danger={Map.fireWatcher.FireDanger:F1} large={Map.fireWatcher.LargeFireDangerPresent} yield={AtmosphereTrial.Yielding} held={AtmosphereTrial.Held}");
        ctx.Assert(Map.fireWatcher.LargeFireDangerPresent && AtmosphereTrial.Yielding && !AtmosphereTrial.Held,
            $"Expected LargeFireDangerPresent=true Yielding=true Held=false, got large={Map.fireWatcher.LargeFireDangerPresent} yield={AtmosphereTrial.Yielding} held={AtmosphereTrial.Held}.");

        string startWeather = Map.weatherManager.curWeather.defName;
        int changes = 0;
        int pinnedCount = 0;
        int minDur = int.MaxValue;
        int maxDur = int.MinValue;
        string prev = startWeather;
        for (int i = 0; i < 2000; i++)
        {
            FireDangerRef(Map.fireWatcher) = 120f;
            Find.TickManager.DoSingleTick();
            int dur = (int)DurationField!.GetValue(Map.weatherDecider)!;
            if (dur < minDur) minDur = dur;
            if (dur > maxDur) maxDur = dur;
            if (dur == Map.weatherManager.curWeatherAge + TicksPerHour)
                pinnedCount++;
            if (Map.weatherManager.curWeather.defName != prev)
            {
                changes++;
                prev = Map.weatherManager.curWeather.defName;
            }
        }
        Log.Message($"[T3] large fire 2000t: start={startWeather} end={prev} weatherChanges={changes} durRange=[{minDur},{maxDur}] pinnedToAgePlusHour={pinnedCount}");
        ctx.Assert(pinnedCount == 0, $"curWeatherDuration was pinned to curWeatherAge+2500 on {pinnedCount} ticks during fire.");
        ctx.Assert(changes <= 2, $"Weather re-rolled too many times ({changes}) during fire.");
    }

    [Then("clearing the fire resumes clear weather")]
    public static void ClearFire(PickleContext ctx)
    {
        RemoveFires();
        for (int i = 0; i < 10; i++)
            Find.TickManager.DoSingleTick();
        Log.Message($"[T3] fire cleared: danger={Map.fireWatcher.FireDanger:F1} large={Map.fireWatcher.LargeFireDangerPresent} yield={AtmosphereTrial.Yielding} cur={Map.weatherManager.curWeather.defName}");
        ctx.Assert(!Map.fireWatcher.LargeFireDangerPresent && !AtmosphereTrial.Yielding && Map.weatherManager.curWeather == WeatherDefOf.Clear,
            $"Expected fire gone and Clear, got large={Map.fireWatcher.LargeFireDangerPresent} yield={AtmosphereTrial.Yielding} cur={Map.weatherManager.curWeather.defName}.");
    }

    private static void RemoveFires()
    {
        foreach (Thing t in spawnedFires)
            if (!t.Destroyed)
                t.Destroy();
        spawnedFires.Clear();
        FireDangerRef(Map.fireWatcher) = 0f;
    }

    [When("I set UI scale to {float} at veil hour 628 plus 1250")]
    public static async Task SetUiScaleAtVeil(PickleContext ctx, float scale)
    {
        TrialReplay replay = Replay(ctx);
        SetAbsTick(628 * TicksPerHour + 1250);
        SettleWeather(WeatherDefOf.Clear);
        Find.TickManager.DoSingleTick();
        Map.skyManager.SkyManagerUpdate();
        Prefs.UIScale = scale;
        await ctx.WaitTicks(2);
        LogState($"scale-{scale:F2}", replay);
    }

    [Then("I log HUD tooltips, test drag reset, and benchmark tick cost")]
    public static void LogTooltipsDragAndCost(PickleContext ctx)
    {
        Prefs.UIScale = origUiScale;
        TrialReplay replay = Replay(ctx);
        foreach (var (label, h) in new[] { ("veil", 628), ("rain", 492), ("snow", 2720) })
        {
            TrialText tx = replay.TextOf(replay.HourAt(h * (long)TicksPerHour));
            Log.Message($"[T3] tooltip[{label}]: title='{tx.Title}' | wind='{tx.Wind}' | above='{tx.Above}' | watch='{tx.Watch}' | change='{tx.Change}'");
        }
        // Test drag state fields and ResetDrag()
        FieldInfo? grabbedField = AccessTools.Field(typeof(AtmosphereTrialHud), "grabbed");
        ctx.Require(grabbedField != null, "Could not find AtmosphereTrialHud.grabbed.");
        grabbedField!.SetValue(null, (Vector2?)new Vector2(10f, 10f));
        AtmosphereTrialHud.ResetDrag();
        ctx.Assert(grabbedField.GetValue(null) == null, "ResetDrag() did not clear grabbed.");
        Log.Message("[T3] drag reset check: ResetDrag() cleared grabbed OK");
        // Benchmark tick cost ON vs OFF
        SetAbsTick(413 * TicksPerHour + 1200);
        SettleWeather(WeatherDefOf.Clear);
        for (int i = 0; i < 500; i++) Find.TickManager.DoSingleTick();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5000; i++) Find.TickManager.DoSingleTick();
        sw.Stop();
        double onMs = sw.Elapsed.TotalMilliseconds;
        AtmosphereTrial.Disable();
        ctx.Assert(!AtmospherePatches.Installed, "Trial hooks stayed installed after Disable().");
        for (int i = 0; i < 500; i++) Find.TickManager.DoSingleTick();
        sw.Restart();
        for (int i = 0; i < 5000; i++) Find.TickManager.DoSingleTick();
        sw.Stop();
        double offMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        float sink = 0f;
        for (int i = 0; i < 100000; i++)
            sink += replay.At(i * 37L).AnomalyC;
        sw.Stop();
        double atMs = sw.Elapsed.TotalMilliseconds;
        Log.Message($"[T3] perf 5000 ticks: trial_ON={onMs:F2} ms ({onMs / 5000.0 * 1000.0:F1} us/t), " +
            $"trial_OFF={offMs:F2} ms ({offMs / 5000.0 * 1000.0:F1} us/t), " +
            $"delta={(onMs - offMs):+0.00;-0.00} ms ({(offMs > 0 ? (onMs - offMs) / offMs * 100.0 : 0):+0.0;-0.0}%), " +
            $"100k Replay.At={atMs:F2} ms ({atMs * 10.0:F2} ns/call, sink={sink:F0})");
    }

    [AfterScenario("@atmosphere-t3")]
    public static void Cleanup()
    {
        try
        {
            AtmosphereTrial.Disable();
            if (activeForced != null)
            {
                activeForced.End();
                activeForced = null;
            }
            if (spawnedFires.Count > 0)
                RemoveFires();
        }
        finally
        {
            RestorePrefs();
        }
        Log.Message("[T3] Scenario cleanup complete.");
    }
}
