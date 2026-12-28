// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Tells the new weather that a game has been started or loaded.</summary>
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
    }

    private static void Ready() => LiveAtmosphere.GameReady();
}
