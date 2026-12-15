using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WeatherOddsSteps
{
    private const string ProbeId = "iamkifojp.planetsmithlocalweather.tests.live";
    private static readonly List<(WeatherDef Weather, float Control, float Actual)> opening = [];
    private static PlanetTile target;
    private static float outdoor;
    private static int openingTick;
    private static int strikes;
    private static int liveWeights;
    private static int changedWeights;
    private static int mismatches;

    // Enabled only around full ticks. Do not call CheckOdds here, since that invokes this same method.
    private static void ObserveDraw(WeatherDecider __instance, Map ___map, WeatherDef __0, float __result)
    {
        if (___map.Tile != target)
            return;

        float original = Unpatched(__instance, __0);
        liveWeights++;
        if (!WeatherOdds.TryGetModifiers(___map, __0, out var modifier) ||
            __result != (original > 0f ? original * modifier.WeatherFactor : original))
            mismatches++;
        if (original != __result)
            changedWeights++;
    }

    // TryRandomElementByWeight totals the whole list, then scans again up to the chosen def.
    private static int WeightCalls(WeatherDef chosen) =>
        DefDatabase<WeatherDef>.DefCount + DefDatabase<WeatherDef>.AllDefsListForReading.IndexOf(chosen) + 1;

    // Observe the actual weights while the decider still has no current weather.
    [HarmonyPriority(Priority.Last)]
    private static void ObserveOpening(WeatherDecider __instance, Map ___map, WeatherDef __0, float __result)
    {
        if (UnityData.IsInMainThread || ___map.Tile != target || ___map.weatherManager.curWeather != null)
            return;

        opening.Add((__0, Unpatched(__instance, __0), __result));
        outdoor = ___map.mapTemperature.OutdoorTemp;
        openingTick = GenTicks.TicksAbs;
    }

    [Then("settling and camping use normal opening weather and resume local effects", TimeoutSeconds = 240)]
    public static async Task CaravanArrival(PickleContext ctx)
    {
        var probe = new Harmony(ProbeId);
        try
        {
            probe.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(ObserveOpening)));
            foreach (bool camp in new[] { false, true })
            {
                target = BestTile(false, RainNames, ClimateFields.MonsoonShare, c => c.MonsoonShare);
                ctx.Require(target.Valid, "Missing vacant monsoon tile.");
                var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                var caravan = CaravanMaker.MakeCaravan([pawn], Faction.OfPlayer, target, true);
                GoToWarmestMonth(Find.CurrentMap, Find.TickManager.TicksGame);
                opening.Clear();
                if (camp)
                {
                    var command = (Command_Action)SettleInEmptyTileUtility.SetupCamp(caravan);
                    ctx.Require(!command.Disabled, "Camp unavailable on this tile.");
                    command.action();
                }
                else
                    SettleInEmptyTileUtility.Settle(caravan);

                await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting && pawn.Spawned, 90f);
                Map map = pawn.Map;
                var manager = map.weatherManager;
                ctx.Require(map.Tile == target && (camp ? map.Parent.def == WorldObjectDefOf.Camp : map.IsPlayerHome),
                    $"Unexpected destination {map.Parent} for camp={camp}.");
                ctx.Require(opening.Count == WeightCalls(manager.curWeather) + WeightCalls(manager.lastWeather),
                    $"Observed {opening.Count} worker odds on {target}.");
                ctx.Assert(opening.All(x => x.Control == x.Actual) &&
                    opening.Any(x => x.Control > 0 && RainNames.Contains(x.Weather.defName)) &&
                    opening.Any(x => x.Control > 0 && x.Weather == manager.curWeather) &&
                    opening.Any(x => x.Control > 0 && x.Weather == manager.lastWeather),
                    $"Unexpected opening odds or selection on {target}.");
                float vanilla = ExpectedOutdoor(map, openingTick, 1f);
                ctx.Assert(Math.Abs(outdoor - vanilla) < 0.001f, $"Worker temperature {outdoor}, expected {vanilla}.");

                // Allow the game's 60-tick cache to turn over without clearing it.
                float factor = TemperatureSwing.ForTile(target).Factor;
                bool refreshed = false;
                for (int i = 0; i <= 60; i++)
                {
                    int now = GenTicks.TicksAbs;
                    float actual = map.mapTemperature.OutdoorTemp;
                    if (Math.Abs(actual - ExpectedOutdoor(map, now, factor)) < 0.001f &&
                        Math.Abs(actual - ExpectedOutdoor(map, now, 1f)) > 0.01f)
                    {
                        refreshed = true;
                        break;
                    }
                    if (i < 60)
                        Find.TickManager.DoSingleTick();
                }
                ctx.Assert(refreshed && GenTicks.TicksAbs - openingTick <= 60, $"No local temperature after cache refresh, swing {factor}.");
                CheckOdds(ctx, map, "after caravan entry");
                ctx.Assert(RainNames.Select(WeatherDef.Named).Any(w => Odds(map, w) > 0 &&
                    Odds(map, w) != Unpatched(map.weatherDecider, w)), $"No local rain weight at {target}.");
                Log.Message($"[Live weather] {map.Parent.def} {target} {Find.WorldGrid.LongLatOf(target)} " +
                    $"{opening.Count} worker weights, {manager.lastWeather} -> {manager.curWeather}, " +
                    $"{outdoor:F3} C, swing x{factor:F4}, refresh at +{GenTicks.TicksAbs - openingTick} ticks.");
            }
        }
        finally
        {
            probe.UnpatchAll(ProbeId);
            opening.Clear();
        }
    }

    private static float ExpectedOutdoor(Map map, int tick, float factor)
    {
        float day = GenDate.DayPercent(tick, Find.WorldGrid.LongLatOf(map.Tile).x);
        float sun = MathF.Cos(MathF.PI * 2f * (day + 0.32f)) * 7f;
        return map.TileInfo.temperature + GenTemperature.OffsetFromSeasonCycle(tick, map.Tile) +
            (Find.World.tileTemperatures.OffsetFromDailyRandomVariation(map.Tile, tick) + sun * factor);
    }

    private static void StrikeCompleted(Map __1)
    {
        if (__1.Tile == target && __1.weatherManager.curWeather.defName == "RainyThunderstorm")
            strikes++;
    }

    [Then("temperature expires incompatible weather early and a live storm brings lightning", TimeoutSeconds = 240)]
    public static void LiveStorm(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var clock = Find.TickManager;
        var manager = map.weatherManager;
        var storm = WeatherDef.Named("RainyThunderstorm");
        var snow = WeatherDef.Named("SnowHard");
        var duration = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration");
        int Duration() => (int)duration.GetValue(map.weatherDecider)!;
        // Lift the eight-day restriction without skipping colony ticks.
        AccessTools.Field(typeof(TickManager), "lastSettleTicksInt").SetValue(clock, -10 * GenDate.TicksPerDay);
        CheckOdds(ctx, map, "before snow");
        float stormBase = Unpatched(map.weatherDecider, storm);
        float stormLive = Odds(map, storm);
        ctx.Require(stormLive > 0 && stormLive != stormBase, $"Need adjusted storm odds, got {stormLive}.");
        manager.TransitionTo(snow);
        ctx.Require(!snow.temperatureRange.Includes(map.mapTemperature.OutdoorTemp) &&
            !map.fireWatcher.LargeFireDangerPresent && map.weatherDecider.ForcedWeather == null,
            "Need temperature alone to expire snow.");
        int limit = Duration() / 4;
        for (int i = 0; i < limit; i++)
            clock.DoSingleTick();
        ctx.Assert(manager.curWeather == snow && manager.curWeatherAge == limit, $"Snow ended before {limit}.");
        clock.DoSingleTick();
        ctx.Assert(manager.lastWeather == snow && manager.curWeather != snow && manager.curWeatherAge == 0,
            $"Snow did not expire at {limit + 1}.");
        CheckOdds(ctx, map, "early expiry");
        target = map.Tile;
        strikes = 0;
        var probe = new Harmony(ProbeId);
        try
        {
            probe.Patch(AccessTools.Method(typeof(WeatherEvent_LightningStrike), "DoStrike"),
                postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(StrikeCompleted)));
            // Select a reproducible draw, leaving the game's chooser, duration, workers and events intact.
            if (manager.curWeather != storm)
            {
                ctx.Require(Odds(map, storm) > 0 && Odds(map, storm) != Unpatched(map.weatherDecider, storm),
                    $"Expected adjusted storm odds, got {Odds(map, storm)}.");
                int seed = Enumerable.Range(5122, 10000).First(s =>
                {
                    Rand.PushState(s);
                    try { return Choose(map) == storm; }
                    finally { Rand.PopState(); }
                });
                Log.Message($"[Live weather] Storm draw seed {seed}.");
                Rand.PushState(seed);
                try { map.weatherDecider.StartNextWeather(); }
                finally { Rand.PopState(); }
            }
            ctx.Require(manager.curWeather == storm, "Chooser did not start a storm.");
            int length = Duration();
            ctx.Require(length >= 4000, $"Storm too short for interpolation checks: {length}.");
            int start = clock.TicksGame;
            liveWeights = changedWeights = mismatches = 0;
            probe.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(ObserveDraw))
                { priority = Priority.Last });
            for (int age = 1; age <= length + 1; age++)
            {
                clock.DoSingleTick();
                if (manager.curWeatherAge == 0)
                    break;
                if (age == 2000 || age == 4000)
                {
                    float expected = manager.lastWeather.rainRate +
                        (storm.rainRate - manager.lastWeather.rainRate) * (age / 4000f);
                    ctx.Assert(Math.Abs(manager.RainRate - expected) < 0.001f, $"Unexpected rain at {age}.");
                }
            }
            ctx.Assert(clock.TicksGame - start == length + 1,
                $"Storm ended at {clock.TicksGame - start}, expected {length + 1}.");
            ctx.Assert(liveWeights == WeightCalls(manager.curWeather) && changedWeights > 0 && mismatches == 0,
                $"Live draw: {liveWeights} weights, {changedWeights} adjusted, {mismatches} mismatched.");
            Log.Message($"[Live weather] {target} {Find.WorldGrid.LongLatOf(target)} snow expired at {limit + 1}, " +
                $"storm odds {stormBase} -> {stormLive}, duration {length}, {strikes} strikes, " +
                $"next {manager.curWeather}, {changedWeights}/{liveWeights} adjusted.");
            ctx.Assert(strikes > 0 && manager.lastWeather == storm && manager.curWeather != storm && manager.curWeatherAge == 0,
                $"Expected completed strikes and storm expiry, got {strikes} strikes and age {manager.curWeatherAge}.");
        }
        finally { probe.UnpatchAll(ProbeId); }
    }
}
