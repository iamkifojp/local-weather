// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather;

/// <summary>Draws the new weather's clouds and the typhoon forecast after the game's own world layers. Does nothing while typhoons are off.</summary>
internal static class TyphoonMapPatch
{
    internal static bool IsActive { get; private set; }

    internal static void Install(Harmony harmony)
    {
        try
        {
            var draw = AccessTools.DeclaredMethod(typeof(WorldRenderer), nameof(WorldRenderer.DrawWorldLayers), []);
            if (draw is not { IsStatic: false })
                throw new MissingMethodException(typeof(WorldRenderer).FullName, nameof(WorldRenderer.DrawWorldLayers));
            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(TyphoonMapPatch), nameof(DrawStripes)));
            // The layer is ours alone, so the game cannot release it, or the world it belongs to, for us.
            var leave = AccessTools.DeclaredMethod(typeof(MemoryUtility), nameof(MemoryUtility.ClearAllMapsAndWorld), []);
            if (leave is not { IsStatic: true })
                throw new MissingMethodException(typeof(MemoryUtility).FullName, nameof(MemoryUtility.ClearAllMapsAndWorld));
            harmony.Patch(leave, prefix: new HarmonyMethod(typeof(TyphoonWorldLayer), nameof(TyphoonWorldLayer.Clear)));
            harmony.Patch(leave, prefix: new HarmonyMethod(typeof(WorldCloudLayer), nameof(WorldCloudLayer.Clear)));
            GameCloudPatch.Install(harmony);
            IsActive = true;
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void DrawStripes()
    {
        if (!IsActive) return;
        SiteFilters.Watch();
        WorldCloudLayer.Draw();
        try
        {
            TyphoonWorldLayer.Draw();
        }
        catch (Exception exception)
        {
            Disable(exception);
        }
    }

    private static void Disable(Exception exception)
    {
        IsActive = false;
        Log.Warning($"[Local Weather] Typhoons are not shown on the world map this session. {exception}");
    }
}
