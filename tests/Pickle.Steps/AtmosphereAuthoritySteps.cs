// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>4C-2: per-map authority, protections, external mod yield, and transition fixes.</summary>
[PickleSteps]
public static class AtmosphereAuthoritySteps
{
    private const int Twin = 314338, Coast = 72375, YearHours = 1440;
    private const string FadeSave = "4C-2 fade";

    private static readonly FieldInfo FireDangerField = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly FieldInfo DurationField = AccessTools.DeclaredField(typeof(WeatherDecider), "curWeatherDuration");
    private static readonly FieldInfo RainLockField = AccessTools.DeclaredField(typeof(WeatherDecider), "ticksWhenRainAllowedAgain");
    private static readonly MethodInfo ChooseNextWeather = AccessTools.DeclaredMethod(typeof(WeatherDecider), "ChooseNextWeather", Type.EmptyTypes);

    private sealed class BlockRainCondition : GameCondition
    {
        public override float WeatherCommonalityFactor(WeatherDef weather, Map map) =>
            weather.rainRate > 0.1f ? 0f : 1f;
    }

    /// <summary>Puts the outdoor temperature at an exact value for a snow hour.</summary>
    private sealed class OffsetCondition : GameCondition
    {
        internal float Offset;
        public override float TemperatureOffset() => Offset;
    }

    private static void ExternalNoOp() { }

    /// <summary>Ticks with a large fire. The watcher recounts real fires every 426 ticks, so it is set again each tick.</summary>
    private static void Burn(Map map, int count)
    {
        for (int i = 0; i < count; i++)
        {
            FireDangerField.SetValue(map.fireWatcher, 120f);
            Find.TickManager.DoSingleTick();
            FireDangerField.SetValue(map.fireWatcher, 120f);
        }
    }

    /// <summary>Whether our hooks change this colony's clear sky and its wind right now.</summary>
    private static (bool Sky, bool Wind) HooksChange(Map map)
    {
        MethodInfo windAt = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]);
        (Color Sky, float Wind) Look() => (WeatherDefOf.Clear.Worker.CurSkyTarget(map).colors.sky,
            (float)windAt.Invoke(map.windManager, [GenTicks.TicksAbs])!);
        var with = Look();
        AtmospherePatches.Remove();
        try
        {
            var without = Look();
            return (Mathf.Abs(with.Sky.r - without.Sky.r) > 1e-4f, Mathf.Abs(with.Wind - without.Wind) > 1e-4f);
        }
        finally { AtmospherePatches.Install(); }
    }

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

    private static void Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            Find.TickManager.DoSingleTick();
    }

    private static int MinSafeHour => (int)((GenTicks.TicksAbs - GenTicks.TicksGame) / 2500) + 1;

    private static void JumpToHour(int hour)
    {
        int nextGame = GenTicks.TicksGame + hour * 2500 + 1200 - GenTicks.TicksAbs;
        if (nextGame < 0)
            throw new InvalidOperationException($"JumpToHour({hour}) would set TicksGame={nextGame} < 0.");
        Find.TickManager.DebugSetTicksGame(nextGame);
        Find.World.tileTemperatures.ClearCaches();
    }

    private static int FindHour(WeatherSource source, int fromHour, Func<WeatherMoment, int, bool> match)
    {
        int start = Math.Max(fromHour, MinSafeHour);
        for (int h = start; h < YearHours - 1; h++)
            if (match(source.HourAt(h * 2500L), h))
                return h;
        return -1;
    }

    private static float TempAt(Map map, int hour)
    {
        int absTick = hour * 2500 + 1200;
        return Find.World.tileTemperatures.OutdoorTemperatureAt(map.Tile, absTick);
    }

    private static void ClearConditions(Map map)
    {
        foreach (GameCondition c in map.gameConditionManager.ActiveConditions.ToList())
            c.End();
        foreach (GameCondition c in Find.World.gameConditionManager.ActiveConditions.ToList())
            c.End();
        RainLockField.SetValue(map.weatherDecider, 0);
        FireDangerField.SetValue(map.fireWatcher, 0f);
    }

    [Then("forced weather and Anomaly brightness yield only the affected colony")]
    public static void ForcedAndAnomaly(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin), coast = MapAt(ctx, Coast);
        WeatherSource twinSrc = Source(ctx, Twin), coastSrc = Source(ctx, Coast);
        int overcast = FindHour(twinSrc, 1, (m, h) => m.Cover >= 0.5f && m.Shade > 0.1f && m.Sun > 0.2f && coastSrc.HourAt(h * 2500L).Shade > 0.1f);
        ctx.Require(overcast > 0, "No daytime hour with cloud at both colonies.");
        JumpToHour(overcast);
        Ticks(2);

        GameConditionDef forceDef = new() { defName = "LocalWeather4C_Forced", label = "forced clear", displayOnUI = false };
        GameCondition_ForceWeather forced = new() { def = forceDef, weather = WeatherDefOf.Clear, Permanent = true };
        twin.gameConditionManager.RegisterCondition(forced);
        try
        {
            Ticks(5);
            AuthoritySnapshot tAuth = AtmosphereAuthority.Read(twin);
            AuthoritySnapshot cAuth = AtmosphereAuthority.Read(coast);
            ctx.Assert(tAuth.Mode == AuthorityMode.Yielding && tAuth.Reason == AuthorityReason.ForcedWeather,
                $"Twin expected Yielding/ForcedWeather, got {tAuth.Mode}/{tAuth.Reason}.");
            ctx.Assert(cAuth.Mode == AuthorityMode.Controlled,
                $"Coast should stay Controlled while Twin is forced, got {cAuth.Mode}/{cAuth.Reason}.");

            SkyTarget withHooks = WeatherDefOf.Clear.Worker.CurSkyTarget(twin);
            SkyTarget withoutHooks;
            AtmospherePatches.Remove();
            try { withoutHooks = WeatherDefOf.Clear.Worker.CurSkyTarget(twin); }
            finally { AtmospherePatches.Install(); }
            ctx.Assert(Mathf.Abs(withHooks.colors.sky.r - withoutHooks.colors.sky.r) < 1e-4f &&
                       Mathf.Abs(withHooks.colors.sky.g - withoutHooks.colors.sky.g) < 1e-4f &&
                       Mathf.Abs(withHooks.colors.sky.b - withoutHooks.colors.sky.b) < 1e-4f &&
                       Mathf.Abs(withHooks.colors.saturation - withoutHooks.colors.saturation) < 1e-4f,
                "ShadeSky altered Clear sky while Twin was yielding to ForcedWeather.");

            ctx.Assert(HooksChange(coast).Sky, "Coast lost its cloud shading while only Twin was forced.");

            // NameOvercast should return true (not relabel Clear as "Cloudy") while yielding.
            twin.weatherManager.curWeather = WeatherDefOf.Clear;
            twin.weatherManager.lastWeather = WeatherDefOf.Clear;
            twin.weatherManager.curWeatherAge = 4000;
            MethodInfo nameOvercast = AccessTools.DeclaredMethod(typeof(AtmospherePatches), "NameOvercast");
            bool ranVanilla = (bool)nameOvercast.Invoke(null, [twin.weatherManager, new Rect(0, 0, 120, 24)])!;
            ctx.Assert(ranVanilla, "NameOvercast still intercepted Clear label while yielding.");
        }
        finally
        {
            forced.End();
        }

        if (ModsConfig.AnomalyActive)
        {
            foreach (string name in new[] { "BloodRain", "DeathPall", "UnnaturalDarkness" })
            {
                GameConditionDef? def = DefDatabase<GameConditionDef>.GetNamedSilentFail(name);
                if (def == null)
                    continue;
                GameCondition cond = GameConditionMaker.MakeCondition(def, 5000);
                twin.gameConditionManager.RegisterCondition(cond);
                try
                {
                    Ticks(3);
                    if (twin.weatherDecider.ForcedWeather != null || twin.gameConditionManager.BrightnessChanging)
                    {
                        AuthoritySnapshot snap = AtmosphereAuthority.Read(twin);
                        ctx.Assert(snap.Mode == AuthorityMode.Yielding && snap.Reason is AuthorityReason.ForcedWeather or AuthorityReason.AnomalyBrightness,
                            $"{name}: expected Yielding/ForcedWeather or AnomalyBrightness, got {snap.Mode}/{snap.Reason}.");
                    }
                }
                finally
                {
                    cond.End();
                }
            }

            twin.gameConditionManager.SetTargetBrightness(0.5f, 5f);
            try
            {
                Ticks(2);
                AuthoritySnapshot snap = AtmosphereAuthority.Read(twin);
                ctx.Assert(snap.Mode == AuthorityMode.Yielding && snap.Reason == AuthorityReason.AnomalyBrightness,
                    $"BrightnessChanging: expected Yielding/AnomalyBrightness, got {snap.Mode}/{snap.Reason}.");
            }
            finally
            {
                twin.gameConditionManager.SetTargetBrightness(1f, 600f);
                object? tracker = AccessTools.DeclaredField(typeof(GameConditionManager), "mapBrightnessTracker").GetValue(twin.gameConditionManager);
                AccessTools.DeclaredField(tracker!.GetType(), "lerp").SetValue(tracker, 1f);
                AccessTools.DeclaredField(tracker.GetType(), "brightness").SetValue(tracker, 1f);
                AccessTools.DeclaredField(tracker.GetType(), "targetBrightness").SetValue(tracker, 1f);
            }
        }

        Ticks(3);
        ctx.Assert(AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled, "Twin did not resume Controlled after forced conditions ended.");
        Log.Message("[4C-2] Multi-colony isolation, ForceWeather, Anomaly conditions, ShadeSky/NameOvercast skip all passed.");
    }

    [Then("large fire protection yields only dry hours and honours its setting")]
    public static void LargeFire(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin);
        WeatherSource src = Source(ctx, Twin);
        bool origProtect = LocalWeatherMod.Settings.ProtectLargeFires;
        try
        {
            ClearConditions(twin);
            int dry = FindHour(src, 1, (_, h) =>
            h + 2 < YearHours &&
            src.HourAt(h * 2500L).Falling == FallingKind.None &&
            src.HourAt((h + 1) * 2500L).Falling == FallingKind.None &&
            src.HourAt((h + 2) * 2500L).Falling == FallingKind.None);
            ctx.Require(dry > 0, "No dry hour at Twin.");
            JumpToHour(dry);
            twin.weatherManager.curWeather = WeatherDefOf.Clear;
            twin.weatherManager.lastWeather = WeatherDefOf.Clear;
            twin.weatherManager.curWeatherAge = 100;
            LocalWeatherMod.Settings.ProtectLargeFires = true;
            Ticks(3);
            while (GenTicks.TicksGame % 426 >= 400 || GenTicks.TicksGame % 426 == 0)
                Ticks(1);
            int pinned = twin.weatherManager.curWeatherAge + 2500;
            FireDangerField.SetValue(twin.fireWatcher, 120f);
            Ticks(10);
            AuthoritySnapshot drySnap = AtmosphereAuthority.Read(twin);
            int durationDuringFire = (int)DurationField.GetValue(twin.weatherDecider)!;
            ctx.Assert(drySnap.Mode == AuthorityMode.Yielding && drySnap.Reason == AuthorityReason.LargeFire,
                $"Dry fire: expected Yielding/LargeFire, got {drySnap.Mode}/{drySnap.Reason}.");
            ctx.Assert(durationDuringFire == pinned,
                $"Dry fire: curWeatherDuration changed ({durationDuringFire} vs pinned {pinned}).");

            // Turning ProtectLargeFires off keeps Controlled even with large fire danger.
            while (GenTicks.TicksGame % 426 >= 400 || GenTicks.TicksGame % 426 == 0)
                Ticks(1);
            FireDangerField.SetValue(twin.fireWatcher, 120f);
            LocalWeatherMod.Settings.ProtectLargeFires = false;
            Ticks(3);
            ctx.Assert(AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled,
                "ProtectLargeFires=false should keep Controlled.");

            // Active live rain keeps fighting the fire even with ProtectLargeFires=true.
            LocalWeatherMod.Settings.ProtectLargeFires = true;
            int rain = FindHour(src, 1, (m, h) => m.Falling == FallingKind.Rain && TempAt(twin, h) > 2f);
            ctx.Require(rain > 0, "No warm rain hour at Twin.");
            JumpToHour(rain);
            twin.weatherManager.curWeather = KnownWeather.ForStage(StormWeather.Rain)!;
            twin.weatherManager.lastWeather = twin.weatherManager.curWeather;
            twin.weatherManager.curWeatherAge = 4000;
            while (GenTicks.TicksGame % 426 >= 400 || GenTicks.TicksGame % 426 == 0)
                Ticks(1);
            FireDangerField.SetValue(twin.fireWatcher, 120f);
            Ticks(5);
            AuthoritySnapshot rainSnap = AtmosphereAuthority.Read(twin);
            ctx.Assert(rainSnap.Mode == AuthorityMode.Controlled,
                $"Active rain during fire should stay Controlled, got {rainSnap.Mode}/{rainSnap.Reason}.");

            // Planned rain starts during a fire even though the map is still dry.
            JumpToHour(rain);
            twin.weatherManager.curWeather = twin.weatherManager.lastWeather = WeatherDefOf.Clear;
            twin.weatherManager.curWeatherAge = 4000;
            Burn(twin, 2);
            ctx.Assert(AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled && twin.weatherManager.curWeather.defName == "Rain",
                $"Planned rain did not start during a fire: {AtmosphereAuthority.Read(twin).Mode}/{twin.weatherManager.curWeather}.");

            // Rain the game itself picks in a dry hour must last.
            JumpToHour(dry);
            twin.weatherManager.curWeather = twin.weatherManager.lastWeather = WeatherDefOf.Clear;
            twin.weatherManager.curWeatherAge = 4000;
            int picks = 0;
            while (picks < 1000 && twin.weatherManager.curWeather.rainRate <= 0.1f)
            {
                DurationField.SetValue(twin.weatherDecider, 0);
                Burn(twin, 1);
                picks++;
            }
            WeatherDef relief = twin.weatherManager.curWeather;
            ctx.Require(relief.rainRate > 0.1f, "The game never picked rain for the fire.");
            DurationField.SetValue(twin.weatherDecider, 20000);
            Burn(twin, 600);
            AuthoritySnapshot reliefSnap = AtmosphereAuthority.Read(twin);
            ctx.Assert(twin.weatherManager.curWeather == relief && twin.weatherManager.curWeatherAge >= 600 &&
                reliefSnap.Mode == AuthorityMode.Yielding && reliefSnap.Reason == AuthorityReason.LargeFire,
                $"Relief rain was stopped: {relief} became {twin.weatherManager.curWeather}, {reliefSnap.Mode}/{reliefSnap.Reason}.");
            FireDangerField.SetValue(twin.fireWatcher, 0f);
            Ticks(2);
            ctx.Assert(AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled && twin.weatherManager.curWeather == WeatherDefOf.Clear,
                "The planned dry hour did not return after the fire.");
            Log.Message($"[4C-2] Large fire protection passed. The game's {relief} lasted 600 ticks after {picks} pick(s), and planned rain started during a fire.");
        }
        finally
        {
            FireDangerField.SetValue(twin.fireWatcher, 0f);
            LocalWeatherMod.Settings.ProtectLargeFires = origProtect;
            ClearConditions(twin);
        }
    }

    [Then("rain bans, drought and condition vetoes hold rain while keeping the sky")]
    public static void BansAndDrought(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin);
        WeatherSource src = Source(ctx, Twin);
        bool origDrought = LocalWeatherMod.Settings.ProtectDroughts;
        try
        {
            int rain = FindHour(src, 1, (m, h) => m.Falling == FallingKind.Rain && m.Shade > 0.1f && m.Sun > 0.2f && TempAt(twin, h) > 2f);
            ctx.Require(rain > 0, "No warm daytime rain hour at Twin.");
            JumpToHour(rain);
            ClearConditions(twin);
            Ticks(3);
            ctx.Require(twin.weatherManager.curWeather.defName == "Rain", "Expected Rain before bans.");

            // 1. DisableRainFor
            twin.weatherDecider.DisableRainFor(20);
            Ticks(2);
            AuthoritySnapshot ban = AtmosphereAuthority.Read(twin);
            ctx.Assert(ban.Mode == AuthorityMode.Held && ban.Reason == AuthorityReason.RainBan && twin.weatherManager.curWeather == WeatherDefOf.Clear,
                $"DisableRainFor: expected Held/RainBan/Clear, got {ban.Mode}/{ban.Reason}/{twin.weatherManager.curWeather}.");
            var (sky, wind) = HooksChange(twin);
            ctx.Assert(sky && wind, $"While rain was held, cloud shading was {sky} and live wind was {wind}.");
            RainLockField.SetValue(twin.weatherDecider, 0);
            Ticks(2);
            ctx.Assert(twin.weatherManager.curWeather.defName == "Rain" && AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled,
                "Rain did not resume after DisableRainFor ended.");

            // 2. Drought
            LocalWeatherMod.Settings.ProtectDroughts = true;
            if ((GenTicks.TicksGame + 1) % 60 == 0)
                Ticks(1);
            GameConditionDef droughtDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("Drought") ??
                new GameConditionDef { defName = "LocalWeatherTest_Drought", label = "test drought", preventRain = true, displayOnUI = false };
            GameCondition_Drought drought = new() { def = droughtDef, Permanent = true };
            twin.gameConditionManager.RegisterCondition(drought);
            try
            {
                Ticks(65);
                AuthoritySnapshot dSnap = AtmosphereAuthority.Read(twin);
                bool stillActive = twin.gameConditionManager.GetActiveCondition<GameCondition_Drought>() != null;
                ctx.Assert(stillActive && dSnap.Mode == AuthorityMode.Held && dSnap.Reason == AuthorityReason.Drought && twin.weatherManager.curWeather == WeatherDefOf.Clear,
                    $"Drought: active={stillActive}, {dSnap.Mode}/{dSnap.Reason}/{twin.weatherManager.curWeather}.");
            }
            finally
            {
                drought.End();
            }
            Ticks(2);
            ctx.Assert(twin.weatherManager.curWeather.defName == "Rain", "Rain did not resume after Drought ended.");

            // 3. World-level preventRain condition
            GameConditionDef worldBanDef = new()
            {
                defName = "LocalWeatherTest_WorldNoRain", label = "world no rain",
                preventRain = true, displayOnUI = false, canAffectAllPlanetLayers = true,
            };
            GameCondition worldBan = GameConditionMaker.MakeCondition(worldBanDef, 5000);
            Find.World.gameConditionManager.RegisterCondition(worldBan);
            try
            {
                Ticks(2);
                AuthoritySnapshot wSnap = AtmosphereAuthority.Read(twin);
                ctx.Assert(wSnap.Mode == AuthorityMode.Held && wSnap.Reason == AuthorityReason.RainBan && twin.weatherManager.curWeather == WeatherDefOf.Clear,
                    $"World preventRain: expected Held/RainBan/Clear, got {wSnap.Mode}/{wSnap.Reason}/{twin.weatherManager.curWeather}.");
            }
            finally
            {
                worldBan.End();
            }
            Ticks(2);
            ctx.Assert(twin.weatherManager.curWeather.defName == "Rain", "Rain did not resume after world preventRain ended.");

            // 4. Condition WeatherCommonalityFactor == 0
            GameConditionDef vetoDef = new()
            {
                defName = "LocalWeatherTest_VetoRain", label = "veto rain",
                conditionClass = typeof(BlockRainCondition), displayOnUI = false,
            };
            BlockRainCondition veto = new() { def = vetoDef, Permanent = true };
            twin.gameConditionManager.RegisterCondition(veto);
            try
            {
                Ticks(2);
                AuthoritySnapshot vSnap = AtmosphereAuthority.Read(twin);
                ctx.Assert(vSnap.Mode == AuthorityMode.Held && vSnap.Reason == AuthorityReason.ConditionVeto && twin.weatherManager.curWeather == WeatherDefOf.Clear,
                    $"ConditionVeto: expected Held/ConditionVeto/Clear, got {vSnap.Mode}/{vSnap.Reason}/{twin.weatherManager.curWeather}.");
            }
            finally
            {
                veto.End();
            }
            Ticks(2);
            ctx.Assert(twin.weatherManager.curWeather.defName == "Rain", "Rain did not resume after ConditionVeto ended.");
            Log.Message("[4C-2] DisableRainFor, Drought, world preventRain, and WeatherCommonalityFactor veto all passed.");
        }
        finally
        {
            LocalWeatherMod.Settings.ProtectDroughts = origDrought;
            ClearConditions(twin);
        }
    }

    [Then("temperature incidents switch live rain and snow at freezing")]
    public static void TemperatureIncidents(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin), coast = MapAt(ctx, Coast);
        (Map Map, int Hour) FindCandidate(Func<WeatherMoment, float, bool> pred)
        {
            foreach (Map map in new[] { twin, coast })
            {
                WeatherSource src = Source(ctx, map.Tile.tileId);
                int h = FindHour(src, 1, (m, hr) => pred(m, TempAt(map, hr)));
                if (h > 0)
                    return (map, h);
            }
            return (twin, -1);
        }

        // ColdSnap: cool rain (1.5..8 C) -> snow.
        var (coldMap, coldHour) = FindCandidate((m, t) => m.Falling == FallingKind.Rain && t is > 1.5f and < 8f);
        if (coldHour > 0)
        {
            ClearConditions(coldMap);
            JumpToHour(coldHour);
            Ticks(65);
            ctx.Require(coldMap.weatherManager.curWeather.defName == "Rain", $"Expected Rain before ColdSnap at {coldMap.Tile}.");
            GameCondition snap = GameConditionMaker.MakeCondition(GameConditionDefOf.ColdSnap, 60000);
            coldMap.gameConditionManager.RegisterCondition(snap);
            snap.startTick = GenTicks.TicksGame - 20000;
            try
            {
                Ticks(65);
                float outdoor = coldMap.mapTemperature.OutdoorTemp;
                ctx.Assert(outdoor <= 1f && coldMap.weatherManager.curWeather.snowRate > 0f,
                    $"ColdSnap: outdoor {outdoor:F1} C, weather {coldMap.weatherManager.curWeather}.");
                Log.Message($"[4C-2] ColdSnap switched live Rain -> {coldMap.weatherManager.curWeather} at {outdoor:F1} C.");
            }
            finally
            {
                snap.End();
            }
            Ticks(65);
            ctx.Assert(coldMap.weatherManager.curWeather.defName == "Rain", "Rain did not resume after ColdSnap ended.");
        }
        else
        {
            Log.Message("[4C-2] SKIP ColdSnap live check: no rain hour in 2..15 C window.");
        }

        // HeatWave: mild snow (-8..0 C) -> rain.
        var (heatMap, heatHour) = FindCandidate((m, t) => m.Falling == FallingKind.Snow && t is > -8f and <= 0f);
        if (heatHour > 0)
        {
            ClearConditions(heatMap);
            JumpToHour(heatHour);
            Ticks(65);
            ctx.Require(heatMap.weatherManager.curWeather.snowRate > 0f,
                $"Expected Snow before HeatWave at {heatMap.Tile}, got {heatMap.weatherManager.curWeather} at {heatMap.mapTemperature.OutdoorTemp:F1} C.");
            GameCondition wave = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 60000);
            heatMap.gameConditionManager.RegisterCondition(wave);
            wave.startTick = GenTicks.TicksGame - 20000;
            try
            {
                Ticks(65);
                float outdoor = heatMap.mapTemperature.OutdoorTemp;
                ctx.Assert(outdoor > 1f && heatMap.weatherManager.curWeather.defName == "Rain",
                    $"HeatWave: outdoor {outdoor:F1} C, weather {heatMap.weatherManager.curWeather}.");
                Log.Message($"[4C-2] HeatWave switched live Snow -> {heatMap.weatherManager.curWeather} at {outdoor:F1} C.");
            }
            finally
            {
                wave.End();
            }
            Ticks(65);
            ctx.Assert(heatMap.weatherManager.curWeather.snowRate > 0f, "Snow did not resume after HeatWave ended.");
        }
        else
        {
            Log.Message("[4C-2] SKIP HeatWave live check: no snow hour in -15..0 C window.");
        }

        // Near freezing: snow must neither vanish (-0.5..0 C) nor turn to rain (0..1 C).
        var (snowMap, snowHour) = FindCandidate((m, _) => m.Falling == FallingKind.Snow);
        ctx.Require(snowHour > 0, "No snow hour at either colony.");
        ClearConditions(snowMap);
        foreach (float target in new[] { -0.3f, 0.5f })
        {
            JumpToHour(snowHour);
            OffsetCondition offset = new()
            {
                def = new() { defName = "LocalWeatherTest_Offset", label = "test offset", displayOnUI = false },
                Offset = target - TempAt(snowMap, snowHour), Permanent = true,
            };
            snowMap.gameConditionManager.RegisterCondition(offset);
            try
            {
                Ticks(65);
                float outdoor = snowMap.mapTemperature.OutdoorTemp;
                ctx.Require(target < 0f ? outdoor is > -0.5f and < 0f : outdoor is > 0f and < 1f, $"Wanted about {target} C, got {outdoor:F2} C.");
                ctx.Assert(snowMap.weatherManager.curWeather.snowRate > 0f && AtmosphereAuthority.Read(snowMap).Mode == AuthorityMode.Controlled,
                    $"Snow at {outdoor:F2} C became {snowMap.weatherManager.curWeather}, {AtmosphereAuthority.Read(snowMap).Mode}.");
                Log.Message($"[4C-2] {snowMap.weatherManager.curWeather} falls at {outdoor:F2} C.");
            }
            finally
            {
                offset.End();
            }
        }
    }

    [Then("an external weather mod takes control until removed")]
    public static void ExternalWeatherMod(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin);
        ClearConditions(twin);
        Harmony external = new("test.localweather.external");
        MethodInfo postfix = AccessTools.DeclaredMethod(typeof(AtmosphereAuthoritySteps), nameof(ExternalNoOp));
        try
        {
            external.Patch(ChooseNextWeather, postfix: new HarmonyMethod(postfix));
            AtmosphereAuthority.InvalidateExternalOwnerCache();
            Ticks(1);
            AuthoritySnapshot snap = AtmosphereAuthority.Read(twin);
            ctx.Assert(snap.Mode == AuthorityMode.Yielding && snap.Reason == AuthorityReason.ExternalWeatherMod,
                $"External mod: expected Yielding/ExternalWeatherMod, got {snap.Mode}/{snap.Reason}.");
            Ticks(130);      // two more owner checks
            int warnings = Log.Messages.Where(m => m.text.Contains("test.localweather.external")).Sum(m => m.repeats);
            ctx.Assert(warnings == 1, $"The external mod warning appeared {warnings} times.");
        }
        finally
        {
            external.Unpatch(ChooseNextWeather, postfix);
            AtmosphereAuthority.InvalidateExternalOwnerCache();
        }
        Ticks(2);
        ctx.Assert(AtmosphereAuthority.Read(twin).Mode == AuthorityMode.Controlled,
            "Twin did not resume Controlled after external weather patch was removed.");
        Log.Message("[4C-2] External weather mod yield and recovery passed.");
    }

    [Then("wet-to-dry transitions never jump and finish in half the time across reload", TimeoutSeconds = 120)]
    public static async Task Transitions(PickleContext ctx)
    {
        Map twin = MapAt(ctx, Twin);
        WeatherSource src = Source(ctx, Twin);
        ClearConditions(twin);

        // 1. 1-hour wet->dry reversal (mirroring).
        int rain = FindHour(src, 1, (m, h) => m.Falling == FallingKind.Rain && TempAt(twin, h) > 2f);
        int dry = FindHour(src, 1, (_, h) =>
            h + 2 < YearHours &&
            src.HourAt(h * 2500L).Falling == FallingKind.None &&
            src.HourAt((h + 1) * 2500L).Falling == FallingKind.None &&
            src.HourAt((h + 2) * 2500L).Falling == FallingKind.None);
        ctx.Require(rain > 0 && dry > 0, "Need rain and dry hours at Twin.");
        JumpToHour(rain);
        twin.weatherManager.lastWeather = WeatherDefOf.Clear;
        twin.weatherManager.curWeather = KnownWeather.ForStage(StormWeather.Rain)!;
        twin.weatherManager.curWeatherAge = 2499;
        float rateBefore = twin.weatherManager.RainRate;
        JumpToHour(dry);
        Ticks(1);
        float rateAfter = twin.weatherManager.RainRate;
        int ageAfter = twin.weatherManager.curWeatherAge;
        Log.Message($"[4C-2] 1 h reversal: RainRate {rateBefore:F4} -> {rateAfter:F4}, age {ageAfter}.");
        // The rain still grows for the one tick before the change, by 1/4000. Nothing may be added to that.
        ctx.Assert(rateAfter <= rateBefore + 1f / 4000f + 1e-4f && ageAfter is >= 1480 and <= 1520,
            $"1 h reversal jumped: {rateBefore:F4} -> {rateAfter:F4}, age {ageAfter}.");

        // 2. Full settled Rain -> Clear fade with mid-fade save & reload.
        WeatherDef rainDef = KnownWeather.ForStage(StormWeather.Rain)!;
        twin.weatherManager.lastWeather = rainDef;
        twin.weatherManager.curWeather = rainDef;
        twin.weatherManager.curWeatherAge = 4000;
        JumpToHour(dry);
        Ticks(1);
        float startRate = twin.weatherManager.RainRate;
        ctx.Assert(startRate > 0.99f, $"Expected settled RainRate ~1.0 at start of fade, got {startRate:F4}.");
        Ticks(400);
        float beforeReloadRate = twin.weatherManager.RainRate;
        GameDataSaveLoader.SaveGame(FadeSave);

        Game? before = Current.Game;
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame(FadeSave), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, before) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            LiveAtmosphere.Active, 60f);

        Map reloaded = MapAt(ctx, Twin);
        float afterReloadRate = reloaded.weatherManager.RainRate;
        ctx.Assert(Mathf.Abs(afterReloadRate - beforeReloadRate) < 0.02f,
            $"Reload changed mid-fade RainRate: {beforeReloadRate:F4} -> {afterReloadRate:F4}.");

        int extraTicks = 0, perceivedClearAt = -1, zeroAt = -1;
        while (extraTicks < 2200 && zeroAt < 0)
        {
            Ticks(1);
            extraTicks++;
            if (perceivedClearAt < 0 && reloaded.weatherManager.CurWeatherPerceived == WeatherDefOf.Clear)
                perceivedClearAt = 401 + extraTicks;
            if (reloaded.weatherManager.RainRate <= 0.001f)
                zeroAt = 401 + extraTicks;
        }
        Log.Message($"[4C-2] Rain->Clear fade (reload at {beforeReloadRate:F3}): perceived Clear at {perceivedClearAt} ticks, RainRate 0 at {zeroAt} ticks.");
        ctx.Assert(perceivedClearAt is > 0 and <= 1700 && zeroAt is > 0 and <= 2050,
            $"Fade too slow: perceivedClear={perceivedClearAt}, zero={zeroAt}.");
    }

    [Then("the authority hooks stay within the tick budget and clearing restores 1.1")]
    public static void CostAndRestore(PickleContext ctx)
    {
        List<double> with = [], without = [], gaps = [];
        for (int turn = 0; turn < 24; turn++)
        {
            double gap = 0;
            foreach (bool hooks in turn % 2 == 0 ? new[] { true, false } : new[] { false, true })
            {
                if (hooks) AtmospherePatches.Install(); else AtmospherePatches.Remove();
                Ticks(60);
                double median = TimeTicks(200);
                (hooks ? with : without).Add(median);
                gap += hooks ? median : -median;
            }
            gaps.Add(gap);
        }
        AtmospherePatches.Install();
        gaps.Sort();
        double each = (gaps[11] + gaps[12]) / 2 * 1000 / 2;
        Log.Message($"[4C-2] Hooks: median tick {with.Average():F4} ms with, {without.Average():F4} without. Adds {each:F2} microseconds for each colony.");
        ctx.Assert(each <= 3, $"The authority hooks add {each:F2} microseconds a tick for each colony.");

        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        ctx.Assert(!AtmosphereColonies.Active && !AtmospherePatches.Installed && StormSwitches.Storms(false),
            "Clearing NewWeather left hooks or paused 1.1 storms.");
        Log.Message("[4C-2] Hook cost within limit and clearing NewWeather restored 1.1.");

        static double TimeTicks(int count)
        {
            var times = new double[count];
            for (int i = 0; i < count; i++)
            {
                long start = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            Array.Sort(times);
            return times[count / 2];
        }
    }
}
