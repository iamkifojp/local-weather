// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Tells the new weather when a game has been started, loaded or closed to the main menu.</summary>
internal static class GameReadyPatch
{
    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(Game), "FinalizeInit", Type.EmptyTypes) ??
                throw new MissingMethodException("Game.FinalizeInit was not found.");
            harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(GameReadyPatch), nameof(Ready))));
        }
        catch (Exception exception)
        {
            Log.Warning($"[Local Weather] The new weather is unavailable. {exception.Message}");
        }

        try
        {
            var target = AccessTools.DeclaredMethod(typeof(GenScene), "GoToMainMenu", Type.EmptyTypes) ??
                throw new MissingMethodException("GenScene.GoToMainMenu was not found.");
            harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(GameReadyPatch), nameof(Leaving))));
        }
        catch (Exception exception)
        {
            Log.Warning($"[Local Weather] Could not hook main menu transition for the new weather. {exception.Message}");
        }
    }

    private static void Ready() => LiveAtmosphere.GameReady();

    private static void Leaving()
    {
        LiveAtmosphere.Stop();
        LandingPlanet.Clear();
    }
}
