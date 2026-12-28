// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Scales the game's base wind noise by the map's regional factor. Weather scaling, condition minimums and
/// local wind sources are applied afterwards by the game. Also applies storm wind. Does nothing while both are off.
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
        if ((k <= 0f && !stormWind) || !IsActive || AtmosphereColonies.Controls(___map, out _))
            return;

        try
        {
            float regional = TileWindFactor.ForMap(___map, __0, k);
            float storm = stormWind ? StormPresentationState.CurrentWindFactor(___map, __0) : 1f;
            __result = storm == 1f || !float.IsFinite(storm)
                ? RegionalWind.Adjust(__result, regional, k)
                : StormPresentation.AdjustWind(__result, regional, storm, k, StormPresentationState.WindBoundedToTask10);
            // The owner chose storm wind without the 10% limit. A bounded trial leaves typhoon wind to the weather.
            if (stormWind && !StormPresentationState.WindBoundedToTask10)
                __result = StormPresentationState.ApplyTyphoon(___map, __0, __result);
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Regional and storm wind are off for this session. The game's normal wind applies. {exception}");
    }
}
