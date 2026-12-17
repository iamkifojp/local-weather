using System;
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

    // Disposable timing experiment only. Force a known eligible fixture, without a schedule or odds patch.
    private static bool StageProbe(Map ___map, ref int ___curWeatherDuration)
    {
        if (___map != stageMap || Find.TickManager.TicksGame != onset ||
            ___map.weatherDecider.ForcedWeather != null) return true;
        ___map.weatherManager.TransitionTo(DefDatabase<WeatherDef>.GetNamed("Rain"));
        ___curWeatherDuration = StageTicks - 1;
        return false;
    }

    [Then("a test stage interrupts ordinary weather at its scheduled tick")]
    public static void MeasureStage(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var manager = map.weatherManager;
        var tick = AccessTools.Method(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick));
        var harmony = new Harmony(TestHarmonyId + ".stage");
        manager.TransitionTo(WeatherDefOf.Clear);
        StageDuration(map.weatherDecider) = 10000;
        onset = Find.TickManager.TicksGame + 3;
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
