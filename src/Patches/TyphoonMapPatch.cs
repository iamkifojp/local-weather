using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Draws the typhoon stripes after the game's own world layers. Does nothing while the trial is off.</summary>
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
        Log.Warning($"[Planetsmith Local Weather] Typhoons are not shown on the world map this session. {exception}");
    }
}
