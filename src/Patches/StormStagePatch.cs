// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Lets a scheduled storm stage begin just before the game decides a map's weather. The game's own decision always
/// runs afterwards and ends the stage on time. Does nothing while regional storms are off.
/// </summary>
internal static class StormStagePatch
{
    private static MethodInfo[] watched = [];
    private static Func<WeatherDecider, WeatherDef, float>? liveWeight;
    private static string owner = "";
    private static bool warnedOwner, tornadoFailed;

    /// <summary>False if the game's methods could not be bound, or if the patch failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            MethodInfo tick = Find("WeatherDeciderTick", typeof(void));
            watched = [tick, Find("StartNextWeather", typeof(void)), Find("ChooseNextWeather", typeof(WeatherDef))];
            liveWeight = AccessTools.MethodDelegate<Func<WeatherDecider, WeatherDef, float>>(
                Find("CurrentWeatherCommonality", typeof(float), typeof(WeatherDef)));
            RequireField("map", typeof(Map));
            RequireField("curWeatherDuration", typeof(int));
            RequireField("ticksWhenRainAllowedAgain", typeof(int));
            owner = harmony.Id;
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(StormStagePatch), nameof(BeforeDecision)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }

        static MethodInfo Find(string name, Type result, params Type[] arguments)
        {
            MethodInfo? method = AccessTools.DeclaredMethod(typeof(WeatherDecider), name, arguments);
            return method is { IsStatic: false } && method.ReturnType == result ? method
                : throw new MissingMethodException(typeof(WeatherDecider).FullName, name);
        }

        static void RequireField(string name, Type type)
        {
            if (AccessTools.DeclaredField(typeof(WeatherDecider), name) is not { IsStatic: false } field || field.FieldType != type)
                throw new MissingFieldException(typeof(WeatherDecider).FullName, name);
        }
    }

    internal static float LiveWeight(WeatherDecider decider, WeatherDef weather) => liveWeight!(decider, weather);

    /// <summary>
    /// True when another mod also controls which weather comes next. We cannot tell what it would do with a stage,
    /// so the game and that mod keep control. Checked only when a stage is about to begin.
    /// </summary>
    internal static bool HasOtherOwner()
    {
        foreach (MethodInfo method in watched)
        {
            if (Harmony.GetPatchInfo(method) is not { } patches) continue;
            foreach (string id in patches.Owners)
            {
                if (id == owner) continue;
                if (!warnedOwner)
                {
                    warnedOwner = true;
                    Log.Warning($"[Local Weather] Scheduled storms are off because '{id}' also controls the weather.");
                }
                return true;
            }
        }
        return false;
    }

    private static void BeforeDecision(Map ___map, int ___ticksWhenRainAllowedAgain, ref int ___curWeatherDuration)
    {
        // The live weather prefix steers these after resolving weather ownership.
        if (LiveAtmosphere.Active && AtmosphereColonies.Controls(___map, out _)) return;
        // Runs every tick on every map, so the dormant path does almost no work.
        // Still fade out any already-spawned marked tornado if storms or API-only are toggled off mid-tornado.
        if (!ScheduledWeather.TrialEnabled || !ScheduledWeather.IsActive)
        {
            if (!tornadoFailed && TyphoonTornado.HasAny(___map))
                SafeTickTornado(___map, allowSpawn: false);
            return;
        }

        try
        {
            ScheduledWeather.Tick(___map, ___ticksWhenRainAllowedAgain, ref ___curWeatherDuration);
        }
        catch (Exception exception)
        {
            Disable(exception);
            return;
        }
        RiverFloodPatch.AfterStorms(___map);
        if (!tornadoFailed && (ScheduledWeather.TyphoonTrial || ScheduledWeather.ExtendedTrial || TyphoonTornado.HasAny(___map)))
            SafeTickTornado(___map, allowSpawn: ScheduledWeather.TyphoonTrial || ScheduledWeather.ExtendedTrial);
    }

    internal static void SafeTickTornado(Map map, bool allowSpawn, WeatherSource? live = null)
    {
        if (tornadoFailed) return;
        try
        {
            if (live != null) TyphoonTornado.TickLive(map, live, allowSpawn);
            else TyphoonTornado.Tick(map, allowSpawn);
        }
        catch (Exception exception)
        {
            tornadoFailed = true;
            Log.Warning($"[Local Weather] Typhoon tornadoes are off for this session. {exception}");
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Scheduled storms are off for this session. The game's normal weather applies. {exception}");
    }
}
