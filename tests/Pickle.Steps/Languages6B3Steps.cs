// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>6B-3: one look at the settings, Sky Panel and Weather tab in the profile's language.</summary>
[PickleSteps]
public static class Languages6B3Steps
{
    private static string folder = "";

    [Then("the settings, Sky Panel and Weather tab are photographed in this language", TimeoutSeconds = 280)]
    public static async Task Look(PickleContext ctx)
    {
        string language = LanguageDatabase.activeLanguage.LegacyFolderName;
        folder = Directory.CreateDirectory(".local/atmosphere/6b3/look/" + language).FullName;
        ctx.Require(language != "English" && "LocalWeather_Cloudy".CanTranslate(), "The profile is not in the language to check: " + language);
        LocalWeatherMod.Settings.ResetAll();
        await Settings(ctx);
        await Shot(ctx, "00-menu");
        Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));

        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("LW-5E-storm"), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 120f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        if (!ColonyWeather.Chosen)
            ColonyWeather.Switch(true);
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting && AtmosphereColonies.Controls(Find.CurrentMap, out _), 60f);
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(60);
        await Shot(ctx, "01-colony");
        foreach (string tip in new[] { "WindTip", "SkyTip", "ThirdTip" })
            Log.Message("[6B-3] " + tip + ": " + ((string)AccessTools.Method(typeof(LiveSkyHud), tip).Invoke(null, null)!).Replace("\n", " / "));

        await Settings(ctx);
        foreach (string page in new[] { "Weather", "Storms", "Climate", "Display", "Planet", "Advanced" })
            await Page(ctx, "12", page);
        await ctx.Click("btn:" + "LocalWeather_Version".Translate("1.1").Resolve());
        foreach (string page in new[] { "Weather", "Storms", "Climate", "Planet" })
            await Page(ctx, "11", page);
        await ctx.Click("btn:" + "LocalWeather_UseHere".Translate("1.1").Resolve());
        await Shot(ctx, "confirm");
        Find.WindowStack.TryRemove(typeof(Dialog_MessageBox));
        Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));

        PlanetTile home = Find.CurrentMap.Tile;
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected, 10f);
        foreach (int tile in new[] { home.tileId, 1276, 391 })
        {
            await Forecast5D5Steps.Tab(ctx, new(tile), 200f);
            await Shot(ctx, "tab-" + (tile == home.tileId ? "home" : tile.ToString()));
        }
    }

    private static async Task Settings(PickleContext ctx)
    {
        Find.WindowStack.Add(new Dialog_ModSettings(LoadedModManager.GetMod<LocalWeatherMod>()));
        await ctx.WaitFrames(5);
    }

    private static async Task Page(PickleContext ctx, string name, string page)
    {
        await ctx.Click("btn:" + ("LocalWeather_Group" + page).Translate().Resolve());
        await Shot(ctx, $"{name}-{page.ToLowerInvariant()}");
    }

    private static async Task Shot(PickleContext ctx, string name)
    {
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        await ctx.WaitFrames(5);
    }
}
