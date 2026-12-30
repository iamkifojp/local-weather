// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal enum AuthorityMode : byte
{
    Controlled,
    Held,
    Yielding,
}

internal enum AuthorityReason : byte
{
    None,
    ExternalWeatherMod,
    MissingWeatherDef,
    Tutorial,
    ForcedWeather,
    AnomalyBrightness,
    LargeFire,
    RainBan,
    Drought,
    ConditionVeto,
}

internal readonly record struct AuthoritySnapshot(
    AuthorityMode Mode, AuthorityReason Reason, WeatherDef? Planned, WeatherDef? Applied);

/// <summary>
/// Per-map authority for the new live weather (and the developer trial). Resolves precedence against external weather
/// mods, tutorials, forced conditions, Anomaly brightness transitions, large fires, rain bans, droughts, condition
/// vetoes and live outdoor temperature, then applies smooth transition mirroring and faster wet-to-dry fades.
/// </summary>
internal static class AtmosphereAuthority
{
    private const int OwnerCheckIntervalTicks = 60;

    private sealed class Box
    {
        internal AuthoritySnapshot Snapshot;
    }

    private static readonly ConditionalWeakTable<Map, Box> States = new();
    private static readonly List<GameCondition> conditionsScratch = [];

    private static int lastOwnerCheckTick = int.MinValue;
    private static bool cachedOtherOwner;

    internal static AuthoritySnapshot Read(Map? map)
    {
        if (map == null)
            return default;
        if (States.TryGetValue(map, out Box? box))
            return box.Snapshot;
        if (TutorSystem.TutorialMode)
            return new(AuthorityMode.Yielding, AuthorityReason.Tutorial, null, null);
        if (map.weatherDecider?.ForcedWeather != null)
            return new(AuthorityMode.Yielding, AuthorityReason.ForcedWeather, null, null);
        if (ModsConfig.AnomalyActive && map.gameConditionManager?.BrightnessChanging == true)
            return new(AuthorityMode.Yielding, AuthorityReason.AnomalyBrightness, null, null);
        return default;
    }

    internal static bool IsYielding(Map? map) => Read(map).Mode == AuthorityMode.Yielding;

    internal static bool IsHeld(Map? map) => Read(map).Mode == AuthorityMode.Held;

    internal static void InvalidateExternalOwnerCache() => lastOwnerCheckTick = int.MinValue;

    internal static void Clear()
    {
        States.Clear();
        lastOwnerCheckTick = int.MinValue;
        cachedOtherOwner = false;
    }

    private static bool HasOtherOwnerCached()
    {
        int now = GenTicks.TicksGame;
        if (lastOwnerCheckTick == int.MinValue || now < lastOwnerCheckTick || now - lastOwnerCheckTick >= OwnerCheckIntervalTicks)
        {
            cachedOtherOwner = StormStagePatch.HasOtherOwner();
            lastOwnerCheckTick = now;
        }
        return cachedOtherOwner;
    }

    private static void Set(Map map, AuthorityMode mode, AuthorityReason reason, WeatherDef? planned, WeatherDef? applied) =>
        States.GetOrCreateValue(map).Snapshot = new(mode, reason, planned, applied);

    /// <summary>
    /// Sets this hour's weather on a controlled map. Returns true when RimWorld (or another mod) should decide instead.
    /// </summary>
    internal static bool Tick(Map map, WeatherSource source, int rainAllowedAgain, ref int duration)
    {
        if (HasOtherOwnerCached())
        {
            Set(map, AuthorityMode.Yielding, AuthorityReason.ExternalWeatherMod, null, null);
            return true;
        }

        WeatherMoment moment = source.HourAt(GenTicks.TicksAbs);
        WeatherDef? planned = KnownWeather.ForStage(LiveStorms.Resolve(map, source, moment).Weather);
        if (planned == null)
        {
            Set(map, AuthorityMode.Yielding, AuthorityReason.MissingWeatherDef, null, null);
            return true;
        }

        if (TutorSystem.TutorialMode)
        {
            Set(map, AuthorityMode.Yielding, AuthorityReason.Tutorial, planned, null);
            return true;
        }
        if (map.weatherDecider.ForcedWeather != null)
        {
            Set(map, AuthorityMode.Yielding, AuthorityReason.ForcedWeather, planned, null);
            return true;
        }
        if (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging)
        {
            Set(map, AuthorityMode.Yielding, AuthorityReason.AnomalyBrightness, planned, null);
            return true;
        }

        WeatherManager manager = map.weatherManager;
        bool protectFires = LocalWeatherMod.Settings?.ProtectLargeFires ?? true;
        if (WeatherTransitions.YieldsToFire(protectFires, map.fireWatcher.LargeFireDangerPresent, planned.rainRate > 0.1f))
        {
            // The game may be raining on the fire already. Taking over in a dry hour would stop it.
            // Never touch curWeatherDuration while yielding to a fire: vanilla quarters it to summon rain sooner.
            Set(map, AuthorityMode.Yielding, AuthorityReason.LargeFire, planned, null);
            return true;
        }

        WeatherDef applied = planned;
        AuthorityMode mode = AuthorityMode.Controlled;
        AuthorityReason reason = AuthorityReason.None;

        // Snow falls up to 1 C here. The defs' own temperature ranges only guide the game's random choice, so they are not checked.
        if (applied != WeatherDefOf.Clear)
        {
            conditionsScratch.Clear();
            try
            {
                map.gameConditionManager.GetAllGameConditionsAffectingMap(map, conditionsScratch);
                bool protectDroughts = LocalWeatherMod.Settings?.ProtectDroughts ?? true;
                AuthorityReason CheckVeto(WeatherDef candidate)
                {
                    bool rainLike = candidate.rainRate > 0.1f;
                    for (int i = 0; i < conditionsScratch.Count; i++)
                    {
                        GameCondition cond = conditionsScratch[i];
                        if (rainLike && protectDroughts && cond is GameCondition_Drought)
                            return AuthorityReason.Drought;
                        if (rainLike && cond.def.preventRain)
                            return cond is GameCondition_Drought ? AuthorityReason.Drought : AuthorityReason.RainBan;
                    }
                    if (rainLike && GenTicks.TicksGame < rainAllowedAgain)
                        return AuthorityReason.RainBan;
                    for (int i = 0; i < conditionsScratch.Count; i++)
                    {
                        GameCondition cond = conditionsScratch[i];
                        if (cond.WeatherCommonalityFactor(candidate, map) <= 0f)
                            return cond is GameCondition_Drought ? AuthorityReason.Drought : AuthorityReason.ConditionVeto;
                    }
                    return AuthorityReason.None;
                }

                AuthorityReason veto = CheckVeto(applied);
                if (veto != AuthorityReason.None)
                {
                    if (applied == KnownWeather.ForStage(StormWeather.SnowHard) &&
                        KnownWeather.ForStage(StormWeather.SnowGentle) is { } gentle &&
                        CheckVeto(gentle) == AuthorityReason.None)
                    {
                        applied = gentle;
                    }
                    else
                    {
                        applied = WeatherDefOf.Clear;
                        mode = AuthorityMode.Held;
                        reason = veto;
                    }
                }
            }
            finally
            {
                conditionsScratch.Clear();
            }
        }

        int transitionTicks = (int)WeatherManager.TransitionTicks;
        if (manager.curWeather != applied)
        {
            bool mirror = applied == manager.lastWeather && manager.TransitionLerpFactor < 1f;
            float prevLerp = manager.TransitionLerpFactor;
            manager.TransitionTo(applied);
            if (mirror)
                manager.curWeatherAge = WeatherTransitions.MirrorAge(prevLerp, transitionTicks);
            duration = manager.curWeatherAge + GenDate.TicksPerHour;
        }
        else
        {
            int extra = WeatherTransitions.ExtraFadeTicks(
                manager.curWeather == WeatherDefOf.Clear,
                manager.lastWeather.rainRate > 0f || manager.lastWeather.snowRate > 0f,
                manager.curWeatherAge,
                transitionTicks);
            if (extra > 0)
                manager.curWeatherAge = Math.Min(transitionTicks, manager.curWeatherAge + extra);
            // Keep duration short so a load or switching off hands back to the game promptly.
            duration = manager.curWeatherAge + GenDate.TicksPerHour;
        }

        // A compact eye can cross before the usual wet-to-clear fade finishes.
        if (mode == AuthorityMode.Controlled && moment.EyeClear > 0 && applied == WeatherDefOf.Clear)
        {
            manager.curWeatherAge = Math.Max(manager.curWeatherAge, (int)(transitionTicks * moment.EyeClear));
            duration = manager.curWeatherAge + GenDate.TicksPerHour;
        }

        Set(map, mode, reason, planned, applied);
        if (mode == AuthorityMode.Controlled && (moment.Passage != null || moment.InWinter) && moment.EyeClear == 0)
            TyphoonWindDamage.Tick(map, source);
        return false;
    }
}
