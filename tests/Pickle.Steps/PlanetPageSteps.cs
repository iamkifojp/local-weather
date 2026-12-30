// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>6C-5: the planet check in a real game, and the settings page that shows it.</summary>
[PickleSteps]
public static class PlanetPageSteps
{
    private const string Folder = ".local/atmosphere/6c5/page";

    [Then("the planet page shows the menu, 1.1, this planet and two changed ones", TimeoutSeconds = 280)]
    public static async Task Look(PickleContext ctx)
    {
        Directory.CreateDirectory(Folder);
        var settings = LocalWeatherMod.Settings;
        settings.ResetAll();
        (settings.NewWeather, settings.ToldOfNewWeather) = (false, true);
        await Page(ctx, "0-menu");
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("legacy"), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 90f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        await Page(ctx, "1-old");

        ColonyWeather.Switch(true);
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        AtmosphereWorld own = LiveAtmosphere.Planet!;
        ctx.Assert(own.Report != null, "The planet was not checked");
        await Page(ctx, "2-own");
        await ctx.Click("btn:" + "LocalWeather_PlanetCopy".Translate().Resolve());
        await ctx.WaitFrames(3);
        ctx.Assert(GUIUtility.systemCopyBuffer.StartsWith("Local Weather planet report"), "The report was not copied");
        Log.Message("[6C-5] " + own.Report + "\n" + GUIUtility.systemCopyBuffer);
        File.WriteAllText(Path.Combine(Folder, "report.txt"), GUIUtility.systemCopyBuffer);

        ctx.Assert(PlanetsmithWorldTiles.TryCopy(out var tiles, out _), "The world could not be read");
        var field = AccessTools.Field(typeof(LiveAtmosphere), "atmosphere");
        try
        {
            foreach (var (name, warmer) in new[] { ("3-hot", 14.0), ("4-cold", -20.0) })
            {
                AtmosphereWorld changed = await Task.Run(() => AtmosphereWorld.Checked(PlanetCheck.Fall(PlanetCheck.Warmer(tiles!, warmer), warmer > 0 ? 1 : 6), own.Seed));
                Log.Message($"[6C-5] {name} {changed.Report}");
                field.SetValue(null, changed);
                await Page(ctx, name);
            }
        }
        finally
        {
            field.SetValue(null, own);
            Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
            settings.ResetAll();
        }
    }

    private static async Task Page(PickleContext ctx, string name)
    {
        Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
        await ctx.WaitFrames(2);
        Find.WindowStack.Add(new Dialog_ModSettings(LoadedModManager.GetMod<LocalWeatherMod>()));
        await ctx.WaitFrames(5);
        await ctx.Click("btn:" + "LocalWeather_GroupPlanet".Translate().Resolve());
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Folder, name + ".png")));
        await ctx.WaitFrames(5);
    }
}
