using System;
using HarmonyLib;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales the game's base wind noise by the map's regional factor. Weather scaling, condition minimums and
/// local wind sources are applied afterwards by the game. Dormant while the strength is 0.
/// </summary>
internal static class WindSpeedPatch
{
    /// <summary>False if the game's method could not be patched, or if the patch failed while running.</summary>
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]);
            if (target is not { IsStatic: false } || target.ReturnType != typeof(float))
                throw new MissingMethodException(typeof(WindManager).FullName, "BaseWindSpeedAt");
            var mapField = AccessTools.DeclaredField(typeof(WindManager), "map");
            if (mapField is not { IsStatic: false } || mapField.FieldType != typeof(Map))
                throw new MissingFieldException(typeof(WindManager).FullName, "map");

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(WindSpeedPatch), nameof(AdjustSpeed)));
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void AdjustSpeed(int __0, Map ___map, ref float __result)
    {
        // Called every tick on every map, so the dormant path does no other work.
        float k = TileWindFactor.ActiveStrength;
        bool stormWind = StormPresentationState.WindTrialEnabled;
        if ((k <= 0f && !stormWind) || !IsActive)
            return;

        try
        {
            if (k > 0f)
                __result = RegionalWind.Adjust(__result, TileWindFactor.ForMap(___map, __0, k), k);
            if (stormWind && LocalWeatherMod.Settings is { } settings && settings.Preset != WeatherPreset.ApiOnly)
            {
                float stormFactor = StormPresentationState.CurrentWindFactor(___map, __0);
                if (stormFactor != 1f && float.IsFinite(stormFactor))
                    __result = Math.Clamp(__result * stormFactor, RegionalWind.MinimumSpeed, RegionalWind.MaximumSpeed);
            }
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Planetsmith Local Weather] Regional wind is off for this session. The game's normal wind applies. {exception}");
    }
}
