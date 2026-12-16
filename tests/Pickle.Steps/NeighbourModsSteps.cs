using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

// Weather mods that Local Weather is meant to sit alongside. Read by reflection only, so the steps build without them.
public static partial class WeatherOddsSteps
{
    private const string TestHarmonyId = "iamkifojp.planetsmithlocalweather.tests.neighbours";

    private static MethodBase?[] LocalWeatherTargets() =>
    [
        oddsMethod,
        AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle", [typeof(int), typeof(PlanetTile)]),
        AccessTools.DeclaredMethod(typeof(WeatherManager), "DoWeatherGUI", [typeof(Rect)]),
        AccessTools.DeclaredMethod(typeof(WITab_Terrain), "ListTemperatureDetails"),
        AccessTools.DeclaredMethod(typeof(WITab_Terrain), "DrawScrollContents"),
        AccessTools.DeclaredMethod(typeof(TickManager), nameof(TickManager.DoSingleTick), Type.EmptyTypes),
        AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt"),
    ];

    [Then("the patches owned by {string} are recorded and none touch Local Weather's hooks")]
    public static void RecordPatches(PickleContext ctx, string owner)
    {
        var owned = Harmony.GetAllPatchedMethods().Select(m => (Method: m, Info: Harmony.GetPatchInfo(m)))
            .Where(p => p.Info != null && p.Info.Owners.Any(o => o.Contains(owner, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        ctx.Assert(owned.Length > 0, $"No Harmony patches found for an owner containing \"{owner}\". Is the mod loaded?");
        foreach (var (method, info) in owned)
        {
            static string Kinds(Patches i, string id) => string.Join("+", new[]
            {
                i.Prefixes.Any(p => p.owner == id) ? "prefix" : null,
                i.Postfixes.Any(p => p.owner == id) ? "postfix" : null,
                i.Transpilers.Any(p => p.owner == id) ? "transpiler" : null,
                i.Finalizers.Any(p => p.owner == id) ? "finalizer" : null,
            }.Where(k => k != null));
            string id = info.Owners.First(o => o.Contains(owner, StringComparison.OrdinalIgnoreCase));
            Log.Message($"[Neighbour mods] {id} {Kinds(info, id)} {method.DeclaringType?.FullName}.{method.Name}");
        }

        foreach (MethodBase? target in LocalWeatherTargets().Where(t => t != null))
        {
            var info = Harmony.GetPatchInfo(target);
            string others = info == null ? "none" : string.Join(", ", info.Owners.Where(o => !o.StartsWith("iamkifojp.")));
            Log.Message($"[Neighbour mods] Local Weather hook {target!.DeclaringType?.Name}.{target.Name} other owners: {(others.Length == 0 ? "none" : others)}");
            ctx.Assert(info == null || !info.Owners.Any(o => o.Contains(owner, StringComparison.OrdinalIgnoreCase)),
                $"{owner} also patches {target.DeclaringType?.Name}.{target.Name}.");
        }
    }

    [Then("Local Weather's rain numbers stay on")]
    public static void RainNumbersOn(PickleContext ctx)
    {
        var compatibility = RainCompatibility.Inspect();
        ctx.Assert(string.IsNullOrEmpty(compatibility.Blockers), $"Rain numbers are off. Blockers: {compatibility.Blockers}");
    }

    // Predictable Weather rolls its queue through the game's own ChooseNextWeather, which reads the patched odds.
    [Then("Predictable Weather rolls its forecast with Local Weather's odds", TimeoutSeconds = 60)]
    public static void ForecastUsesOdds(PickleContext ctx)
    {
        PrepareControl();
        Map map = Find.CurrentMap;
        object comp = PredictableComponent(ctx, map);
        var seen = new List<(WeatherDef Weather, float Odds)>();
        var harmony = new Harmony(TestHarmonyId);
        var recorder = new HarmonyMethod(typeof(WeatherOddsSteps), nameof(RecordOdds));
        int start = Find.TickManager.TicksGame;
        try
        {
            harmony.Patch(oddsMethod, postfix: recorder);
            foreach (bool warm in new[] { true, false })
            {
                if (warm) GoToWarmestMonth(map, start); else GoToColdestMonth(map, start);
                recorded = seen;
                seen.Clear();
                AccessTools.Method(comp.GetType(), "RegenerateAll").Invoke(comp, null);
                recorded = null;

                ctx.Assert(seen.Count > 0, "Regenerating the forecast never asked for the weather odds.");
                WeatherModifiers rain = Modifiers(ctx, map, "Rain");
                ctx.Assert(rain.Reason == FactorReason.Applied && (warm ? rain.WeatherFactor > 1.2f : rain.WeatherFactor < 0.8f),
                    $"Expected Local Weather to {(warm ? "favour" : "disfavour")} rain. {rain}");
                int checkedRain = 0;
                foreach (var (weather, odds) in seen)
                {
                    float expected = Odds(map, weather);
                    ctx.Assert(Mathf.Abs(odds - expected) <= 1e-5f * Mathf.Max(1f, expected),
                        $"{weather.defName}: the forecast saw {odds}, the game gives {expected}.");
                    if (weather.defName != "Rain") continue;
                    float control = Unpatched(map.weatherDecider, weather);
                    if (!(control > 0f)) continue;
                    ctx.Assert(Mathf.Abs(odds - control * rain.WeatherFactor) <= 1e-4f * Mathf.Max(1f, odds),
                        $"Rain in the forecast: {odds}, game without patches {control} × factor {rain.WeatherFactor}.");
                    checkedRain++;
                }
                ctx.Assert(checkedRain > 0, "Rain was never rolled with positive odds, so the factor was not checked.");
                var queue = Queue(comp);
                Log.Message($"[Neighbour mods] {(warm ? "warmest" : "coldest")} month: {seen.Count} odds reads, rain factor {rain.WeatherFactor:F3}, " +
                            $"queue {string.Join(", ", queue.Select(e => $"{e.Weather.defName} {e.Ticks / 2500f:F1} h"))}");
            }
        }
        finally
        {
            recorded = null;
            harmony.Unpatch(oddsMethod, HarmonyPatchType.Postfix, TestHarmonyId);
            SetTicks(start);
            AccessTools.Method(comp.GetType(), "RegenerateAll").Invoke(comp, null);
        }
    }

    private static List<(WeatherDef, float)>? recorded;

    private static void RecordOdds(WeatherDef weather, float __result) => recorded?.Add((weather, __result));

    private static readonly List<(object Entry, int Tick)> rolls = [];
    private static readonly List<(object Entry, int Tick)> consumed = [];

    private static void RecordRoll(object __result)
    {
        if (__result != null) rolls.Add((__result, Find.TickManager.TicksGame));
    }

    private static void RecordConsume(object __result)
    {
        if (__result != null) consumed.Add((__result, Find.TickManager.TicksGame));
    }

    // Each queued weather is rolled when it joins the queue and plays later. Local Weather's seasonal factor applies at the roll.
    [Then("I measure how far ahead Predictable Weather rolls weather over {int} days of play", TimeoutSeconds = 900)]
    public static async Task MeasureLag(PickleContext ctx, int days)
    {
        Map map = Find.CurrentMap;
        object comp = PredictableComponent(ctx, map);
        Type generator = AccessTools.TypeByName("PredictableWeather.ForecastGenerator");
        var harmony = new Harmony(TestHarmonyId);
        var roll = AccessTools.Method(generator, "GenerateForecastForMap");
        var consume = AccessTools.Method(comp.GetType(), "GetNextForecastEntry");
        rolls.Clear();
        consumed.Clear();
        try
        {
            harmony.Patch(roll, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(RecordRoll)));
            harmony.Patch(consume, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(RecordConsume)));
            AccessTools.Method(comp.GetType(), "RegenerateAll").Invoke(comp, null);
            int end = Find.TickManager.TicksGame + days * GenDate.TicksPerDay;
            while (Find.TickManager.TicksGame < end)
            {
                for (int i = 0; i < 2500 && Find.TickManager.TicksGame < end; i++)
                    Find.TickManager.DoSingleTick();
                await ctx.WaitFrames(1);
            }
        }
        finally
        {
            harmony.Unpatch(roll, HarmonyPatchType.Postfix, TestHarmonyId);
            harmony.Unpatch(consume, HarmonyPatchType.Postfix, TestHarmonyId);
        }

        int forecastDays = ForecastDays();
        int firstRoll = rolls.Count == 0 ? 0 : rolls[0].Tick;
        var lags = consumed.Select(c => (c.Tick, Roll: rolls.FirstOrDefault(r => ReferenceEquals(r.Entry, c.Entry))))
            .Where(p => p.Roll.Entry != null && p.Roll.Tick > firstRoll)
            .Select(p => (p.Tick - p.Roll.Tick) / (float)GenDate.TicksPerDay).ToArray();
        Log.Message($"[Neighbour mods] forecast setting {forecastDays} days, {rolls.Count} rolled, {consumed.Count} played, " +
                    $"{lags.Length} rolled during play then played. Lag days: {string.Join(", ", lags.Select(l => l.ToString("F2")))}");
        ctx.Assert(consumed.Count >= 3, $"Only {consumed.Count} weathers played in {days} days.");
        ctx.Assert(lags.Length > 0, "No weather was both rolled and played during the run.");
        float longestWeather = DefDatabase<WeatherDef>.AllDefs.Max(w => w.durationRange.max) / (float)GenDate.TicksPerDay;
        ctx.Assert(lags.All(l => l >= 0f && l <= forecastDays + longestWeather + 0.01f),
            $"A lag fell outside 0 to {forecastDays} days plus the longest weather.");
        Log.Message($"[Neighbour mods] mean lag {lags.Average():F2} days = {lags.Average() / GenDate.DaysPerYear * 360f:F0}° of the local season.");
    }

    private static readonly List<(WeatherDef? Weather, bool MainThread, bool MapReady)> settleRolls = [];

    private static void RecordSettleRoll(Map map, object __result)
    {
        if (map?.Tile != target || __result == null) return;
        var weather = (WeatherDef?)AccessTools.Field(__result.GetType(), "weather").GetValue(__result);
        settleRolls.Add((weather, UnityData.IsInMainThread, map.weatherManager.curWeather != null));
    }

    // A new map's first queue is rolled while the map is built. Check it comes from the biome's own weather.
    [Then("a newly settled map opens with weather from its biome", TimeoutSeconds = 240)]
    public static async Task SettledOpening(PickleContext ctx)
    {
        Type generator = AccessTools.TypeByName("PredictableWeather.ForecastGenerator");
        var roll = AccessTools.Method(generator, "GenerateForecastForMap");
        var harmony = new Harmony(TestHarmonyId);
        settleRolls.Clear();
        try
        {
            harmony.Patch(roll, postfix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(RecordSettleRoll)));
            target = BestTile(false, RainNames, ClimateFields.MonsoonShare, c => c.MonsoonShare);
            ctx.Require(target.Valid, "Missing vacant monsoon tile.");
            var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            var caravan = CaravanMaker.MakeCaravan([pawn], Faction.OfPlayer, target, true);
            GoToWarmestMonth(Find.CurrentMap, Find.TickManager.TicksGame);
            SettleInEmptyTileUtility.Settle(caravan);
            await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting && pawn.Spawned, 90f);
        }
        finally
        {
            harmony.Unpatch(roll, HarmonyPatchType.Postfix, TestHarmonyId);
        }

        Map map = Find.Maps.Single(m => m.Tile == target);
        var biome = map.Biome.baseWeatherCommonalities.Where(r => r.commonality > 0f).Select(r => r.weather).ToHashSet();
        Log.Message($"[Neighbour mods] settled {target}: opening {map.weatherManager.lastWeather} -> {map.weatherManager.curWeather}. Rolls: " +
                    string.Join(", ", settleRolls.Select(r => $"{r.Weather?.defName ?? "null"}{(r.MainThread ? "" : " (worker)")}{(r.MapReady ? "" : " (before opening)")}")));
        ctx.Assert(settleRolls.Count > 0, "Predictable Weather rolled nothing for the new map.");
        ctx.Assert(biome.Contains(map.weatherManager.curWeather) && settleRolls.All(r => r.Weather != null && biome.Contains(r.Weather)),
            "A rolled or opening weather is not in the biome's own list, so Predictable Weather used its fallback.");
        var rainAfter = Modifiers(ctx, map, "Rain");
        Log.Message($"[Neighbour mods] {settleRolls.Count(r => !r.MainThread)} of {settleRolls.Count} rolled on the generation thread, " +
                    $"where Local Weather leaves the odds at the game's values. Rain factor once playing: {rainAfter.WeatherFactor:F3}.");
    }

    private static int ForecastDays()
    {
        Type mod = AccessTools.TypeByName("PredictableWeather.PredictableWeatherMod");
        object instance = AccessTools.Field(mod, "instance").GetValue(null)!;
        object settings = (AccessTools.Property(mod, "Settings")?.GetValue(instance) ?? AccessTools.Field(mod, "Settings").GetValue(instance))!;
        return (int)AccessTools.Field(settings.GetType(), "forecastDays").GetValue(settings)!;
    }

    private static object PredictableComponent(PickleContext ctx, Map map)
    {
        object? comp = map.components.FirstOrDefault(c => c.GetType().FullName == "PredictableWeather.MapComponent_PredictableWeather");
        ctx.Require(comp != null, "Predictable Weather has no component on this map.");
        return comp!;
    }

    private static List<(WeatherDef Weather, int Ticks)> Queue(object comp)
    {
        var list = (IEnumerable)AccessTools.Method(comp.GetType(), "GetForecastEntries").Invoke(comp, null)!;
        return list.Cast<object>().Select(e => ((WeatherDef)AccessTools.Field(e.GetType(), "weather").GetValue(e)!,
            (int)AccessTools.Field(e.GetType(), "durationTicks").GetValue(e)!)).ToList();
    }

    // Dynamic Atmosphere draws its own jet streams. Record its direction over the colony beside Planetsmith's.
    [Then("Dynamic Atmosphere's wind over the colony is recorded beside Planetsmith's prevailing wind")]
    public static async Task RecordAtmosphereWind(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        PrevailingWind? ours = TileWindReader.Read(map.Tile);
        Log.Message($"[Neighbour mods] Planetsmith prevailing wind on {map.Tile}: from octant {ours?.FromOctant.ToString() ?? "none"} (0 = N, clockwise)");
        Assembly? da = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DynamicAtmosphere");
        ctx.Require(da != null, "Dynamic Atmosphere is not loaded.");
        foreach (Type type in AccessTools.GetTypesFromAssembly(da!))
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(m => m.Name is "PlanetWindAt" or "get_WindAngle" or "get_Wind" or "get_WindSpeed"))
            {
                string signature = $"{type.FullName}.{method.Name}({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name))}) : {method.ReturnType.Name}";
                string value = "not read";
                try
                {
                    object? target = method.IsStatic ? null : FindInstance(type, map);
                    if (method.IsStatic || target != null)
                    {
                        object?[]? args = method.GetParameters().Length == 0 ? [] : Arguments(method, map);
                        if (args != null) value = Describe(method.Invoke(target, args), map);
                    }
                }
                catch (Exception e)
                {
                    value = $"threw {e.InnerException?.GetType().Name ?? e.GetType().Name}";
                }
                Log.Message($"[Neighbour mods] {signature} = {value}");
            }
        await new UiSteps().TakeScreenshot(ctx, "dynamic-atmosphere-colony");
    }

    private static object? FindInstance(Type type, Map map) =>
        (object?)map.components.FirstOrDefault(type.IsInstanceOfType) ??
        (object?)Find.World.components.FirstOrDefault(type.IsInstanceOfType) ??
        Current.Game.components.FirstOrDefault(type.IsInstanceOfType);

    private static object?[]? Arguments(MethodInfo method, Map map)
    {
        var layer = map.Tile.Layer;
        return method.GetParameters().Select(p => p.ParameterType switch
        {
            var t when t == typeof(PlanetTile) => (object)map.Tile,
            var t when t == typeof(int) => map.Tile.tileId,
            var t when t == typeof(Vector3) => layer.GetTileCenter(map.Tile),
            var t when t == typeof(Vector2) => layer.LongLatOf(map.Tile),
            var t when t == typeof(Map) => map,
            _ => null,
        }).ToArray() is var args && args.All(a => a != null) ? args : null;
    }

    // Vectors are reported as the compass direction they point toward, using the tile's east and north.
    private static string Describe(object? value, Map map)
    {
        if (value is Vector3 v3)
        {
            Vector3 center = map.Tile.Layer.GetTileCenter(map.Tile).normalized;
            Vector3 east = Vector3.Cross(center, Vector3.up).normalized;
            Vector3 north = Vector3.Cross(east, center);
            float bearing = Mathf.Atan2(Vector3.Dot(v3, east), Vector3.Dot(v3, north)) * Mathf.Rad2Deg;
            return $"{v3} toward {(bearing + 360f) % 360f:F0}° (from {(bearing + 540f) % 360f:F0}°)";
        }
        if (value is Vector2 v2)
            return $"{v2} (x east, y north: toward {(Mathf.Atan2(v2.x, v2.y) * Mathf.Rad2Deg + 360f) % 360f:F0}°, if that convention holds)";
        return value?.ToString() ?? "null";
    }
}
