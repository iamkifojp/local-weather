using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WeatherOddsSteps
{
    private static readonly AccessTools.FieldRef<WeatherDecider, int> StageDuration =
        AccessTools.FieldRefAccess<WeatherDecider, int>("curWeatherDuration");
    private static Map? stageMap;
    private static int onset;
    private const int StageTicks = 120;

    private static readonly List<string> wetChecks = new();
    private static bool wasChanging;
    private static int joins;

    // The clock supplies onset. A local protection ending supplies a single further opportunity.
    // Leave the original decider running, including on the transition tick.
    private static void StageProbe(Map ___map)
    {
        if (___map != stageMap) return;
        bool changing = ___map.gameConditionManager.BrightnessChanging;
        bool cleared = wasChanging && !changing;
        wasChanging = changing;
        if ((Find.TickManager.TicksGame == onset || cleared) && TryWindow(___map)) joins++;
    }

    [Then("a brightness change cuts a stage short until clearance")]
    public static void CheckQuarterExpiry(PickleContext ctx)
    {
        var map = Find.CurrentMap;
        var manager = map.weatherManager;
        var conditions = map.gameConditionManager;
        var tick = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick));
        var harmony = new Harmony(AuditId);
        manager.TransitionTo(WeatherDefOf.Clear);
        StageDuration(map.weatherDecider) = 10000;
        onset = Find.TickManager.TicksGame + 1;
        stageEnd = onset + StageTicks;
        stageMap = map;
        wasChanging = false;
        joins = 0;
        try
        {
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(StageProbe)));
            Find.TickManager.DoSingleTick();
            ctx.Require(joins == 1 && manager.curWeather.defName == "Rain", "Missing scheduled rain");
            conditions.SetTargetBrightness(0.5f, 0.001f);
            ctx.Require(conditions.BrightnessChanging && !TryWindow(map), "Brightness failed to veto continuation");
            const int cut = (StageTicks - 1) / 4 + 1;
            for (int age = 1; age <= cut + 10; age++)
            {
                Find.TickManager.DoSingleTick();
                ctx.Require(conditions.BrightnessChanging, "Brightness cleared before expiry check");
                ctx.Assert(joins == 1 && manager.curWeatherAge == (age < cut ? age : age - cut),
                    $"Unexpected reset at age {age}, joins={joins}, actual age={manager.curWeatherAge}");
                if (age == cut)
                    ctx.Assert(manager.lastWeather.defName == "Rain" && manager.curWeather.defName != "Rain",
                        "Vanilla did not replace rain at quarter duration");
            }
            ctx.Assert(!TryWindow(map), "Brightness failed to veto a restart");
            // Finish the real tracker deterministically instead of waiting for frame delta time.
            var tracker = AccessTools.Field(typeof(GameConditionManager), "mapBrightnessTracker").GetValue(conditions)!;
            AccessTools.Field(tracker.GetType(), "lerp").SetValue(tracker, 1f);
            Find.TickManager.DoSingleTick();
            int resumed = Find.TickManager.TicksGame;
            ctx.Assert(joins == 2 && manager.curWeather.defName == "Rain" && manager.curWeatherAge == 0 &&
                StageDuration(map.weatherDecider) == stageEnd - resumed - 1, "Clearance did not join remainder");
            for (int t = resumed + 1; t <= stageEnd; t++)
            {
                Find.TickManager.DoSingleTick();
                ctx.Assert(joins == 2 && manager.curWeatherAge == (t == stageEnd ? 0 : t - resumed),
                    $"Unexpected rejoin or expiry at {t}");
            }
            Log.Message($"[Storm timing] onset={onset} cut={onset + cut} resumed={resumed} end={stageEnd} joins={joins}");
        }
        finally
        {
            stageMap = null;
            harmony.Unpatch(tick, HarmonyPatchType.Prefix, harmony.Id);
        }
    }

    [Then("a planned wet stage checks only its own eligibility")]
    public static void CheckWetPlan(PickleContext ctx)
    {
        var map = Find.CurrentMap;
        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        wetChecks.Clear();
        stageEnd = Find.TickManager.TicksGame + StageTicks;
        const string thunder = "RainyThunderstorm";
        ctx.Assert(!TryWindow(map, thunder) && map.weatherManager.curWeather == WeatherDefOf.Clear &&
            wetChecks.SequenceEqual(new[] { thunder }), "Opening veto substituted another weather");
        SetTicks(10 * GenDate.TicksPerDay);
        foreach (string planned in new[] { "Rain", thunder })
        {
            wetChecks.Clear();
            stageEnd = Find.TickManager.TicksGame + StageTicks;
            ctx.Assert(TryWindow(map, planned) && map.weatherManager.curWeather.defName == planned &&
                wetChecks.SequenceEqual(new[] { planned }), $"Unexpected eligibility reads for {planned}");
            Log.Message($"[Storm timing] planned={planned} checked={string.Join(",", wetChecks)}");
            Find.TickManager.DoSingleTick();
        }
    }

    [Then("a test stage interrupts ordinary weather at its scheduled tick")]
    public static void MeasureStage(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var manager = map.weatherManager;
        var tick = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick));
        var harmony = new Harmony(AuditId);
        manager.TransitionTo(WeatherDefOf.Clear);
        StageDuration(map.weatherDecider) = 10000;
        onset = Find.TickManager.TicksGame + 3;
        stageEnd = onset + StageTicks;
        wasChanging = false;
        joins = 0;
        stageMap = map;
        try
        {
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(StageProbe)));
            for (int offset = -2; offset <= StageTicks; offset++)
            {
                Find.TickManager.DoSingleTick();
                ctx.Assert(Find.TickManager.TicksGame == onset + offset, "Unexpected clock change");
                if (offset < 0)
                    ctx.Assert(manager.curWeather == WeatherDefOf.Clear, "Early start");
                else if (offset < StageTicks)
                    ctx.Assert(manager.curWeather.defName == "Rain" && manager.curWeatherAge == offset &&
                        manager.lastWeather == WeatherDefOf.Clear, $"Transition mismatch at {offset}");
                else
                    ctx.Assert(manager.curWeatherAge == 0 && manager.lastWeather.defName == "Rain", "Late expiry");
            }
            Log.Message($"[Storm timing] tile {map.Tile}, start {onset}, expiry {Find.TickManager.TicksGame}, duration {StageTicks}");
        }
        finally
        {
            stageMap = null;
            harmony.Unpatch(tick, HarmonyPatchType.Prefix, harmony.Id);
        }
    }

    private static string? originalQueue;
    private static string QueueSignature(object component) =>
        string.Join(",", Queue(component).Select(e => $"{e.Weather.defName}/{e.Ticks}"));

    [When("a test stage interrupts Predictable Weather")]
    public static void InterruptQueue(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        object component = PredictableComponent(ctx, map);
        AccessTools.Method(component.GetType(), "EnsureForecastLength").Invoke(component, null);
        originalQueue = QueueSignature(component);
        ctx.Require(originalQueue.Length > 0, "Empty forecast");
        map.weatherManager.TransitionTo(DefDatabase<WeatherDef>.GetNamed("Rain"));
        StageDuration(map.weatherDecider) = 5999;
        ctx.Assert(QueueSignature(component) == originalQueue, "Forecast updated on interruption");
    }

    [Then("Predictable Weather resumes its original forecast")]
    public static void ResumeQueue(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        object component = PredictableComponent(ctx, map);
        ctx.Require(QueueSignature(component) == originalQueue, "Saved forecast changed");
        ctx.Assert(map.weatherManager.curWeather.defName == "Rain" && StageDuration(map.weatherDecider) == 5999,
            "Stage lost on reload");
        var next = Queue(component).First();
        map.weatherDecider.StartNextWeather();
        ctx.Assert(map.weatherManager.curWeather == next.Weather && StageDuration(map.weatherDecider) == next.Ticks,
            "Forecast no longer controls the next choice");
        Log.Message($"[Storm timing] reloaded queue {originalQueue}, resumed {next.Weather.defName}/{next.Ticks}");
        originalQueue = null;
    }
}
