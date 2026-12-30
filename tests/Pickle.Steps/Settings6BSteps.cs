// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>6B-1: one look at the settings, starting from the untouched 1.1 save used in 6A.</summary>
[PickleSteps]
public static class Settings6BSteps
{
    private const string Folder = ".local/atmosphere/6b/look";

    [Then("the settings are photographed for both versions and the clouds follow their slider", TimeoutSeconds = 280)]
    public static async Task Look(PickleContext ctx)
    {
        Directory.CreateDirectory(Folder);
        var settings = LocalWeatherMod.Settings;
        settings.ResetAll();
        (settings.NewWeather, settings.ToldOfNewWeather) = (false, false);
        await Open(ctx);
        await Shot(ctx, "00-menu");
        await ctx.Click("btn:" + "LocalWeather_Version".Translate("1.2").Resolve());
        ctx.Assert(settings.NewWeather, "The menu button did not choose 1.2 for new games");
        await ctx.Click("btn:" + "LocalWeather_Version".Translate("1.1").Resolve());
        ctx.Assert(!settings.NewWeather, "The menu button did not return to 1.1");
        Close();

        await Load(ctx);
        ctx.Assert(Letters() == 1 && settings.ToldOfNewWeather && !LiveAtmosphere.Active, $"{Letters()} letters about 1.2");
        await Shot(ctx, "01-letter");
        await Load(ctx);
        ctx.Assert(Letters() == 0, "The letter came twice");

        await Open(ctx);
        await Pages(ctx, "11");
        await ctx.Click("btn:" + "LocalWeather_Version".Translate("1.2").Resolve());
        ctx.Assert(!ColonyWeather.Chosen && !settings.NewWeather, "Looking at 1.2 changed something");
        await Pages(ctx, "12-looking");
        await ctx.Click("btn:" + "LocalWeather_UseHere".Translate("1.2").Resolve());
        await Shot(ctx, "confirm");
        await ctx.Click("btn:" + "Confirm".Translate().Resolve());
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 60f);
        ctx.Assert(ColonyWeather.Chosen && !settings.NewWeather, "The colony did not switch, or new games did too");
        await Pages(ctx, "12");
        settings.ApplyPreset(WeatherPreset.ApiOnly);
        await Shot(ctx, "12-api-only");
        settings.ApplyPreset(WeatherPreset.Balanced);
        Close();
        await ctx.WaitUntil(() => LiveAtmosphere.Active && !LongEventHandler.AnyEventNowOrWaiting, 60f);

        LocalWeatherAPI.CloudSightKm = 2000;
        bool sun = Find.PlaySettings.usePlanetDayNightSystem;
        try
        {
            Find.PlaySettings.usePlanetDayNightSystem = false;
            PlanetTile home = Find.CurrentMap.Tile;
            CameraJumper.TryShowWorld();
            await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 40f);
            foreach (float opacity in new[] { 1f, .5f, 0f })
            {
                settings.CloudOpacity = opacity;
                Find.WorldCameraDriver.JumpTo(home);
                float from = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup < from + 2f)
                {
                    Find.WorldCameraDriver.altitude = 500f;
                    AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, 500f);
                    await ctx.WaitFrames(1);
                }
                await Shot(ctx, $"clouds-{opacity * 100:F0}");
            }
            LoadedModManager.GetMod<LocalWeatherMod>().WriteSettings();
            var read = LoadedModManager.ReadModSettings<LocalWeatherSettings>(LoadedModManager.GetMod<LocalWeatherMod>().Content.FolderName, nameof(LocalWeatherMod));
            ctx.Assert(read.CloudOpacity == 0f && read.ToldOfNewWeather, "The cloud setting or the notice was not saved");
        }
        finally
        {
            Find.PlaySettings.usePlanetDayNightSystem = sun;
            LocalWeatherAPI.CloudSightKm = WorldCloudLayer.UsualSightKm;
            settings.ResetAll();
        }
    }

    private static int Letters() => Find.LetterStack.LettersListForReading.Count(l => l.Label == "LocalWeather_NewLetter".Translate());

    private static async Task Load(PickleContext ctx)
    {
        Game? previous = Current.Game;
        LongEventHandler.QueueLongEvent(() => GameDataSaveLoader.LoadGame("legacy"), "LoadingGame", false, null);
        await ctx.WaitUntil(() => Current.Game != null && previous != Current.Game && Current.ProgramState == ProgramState.Playing &&
            !LongEventHandler.AnyEventNowOrWaiting && Find.CurrentMap != null, 90f);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        await ctx.WaitFrames(5);
    }

    private static async Task Open(PickleContext ctx)
    {
        Find.WindowStack.Add(new Dialog_ModSettings(LoadedModManager.GetMod<LocalWeatherMod>()));
        await ctx.WaitFrames(5);
    }

    private static void Close() => Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));

    private static async Task Pages(PickleContext ctx, string name)
    {
        foreach (string page in new[] { "Weather", "Storms", "Climate", "Display", "Planet", "Advanced" })
        {
            await ctx.Click("btn:" + ("LocalWeather_Group" + page).Translate().Resolve());
            await Shot(ctx, $"{name}-{page.ToLowerInvariant()}");
        }
    }

    private static async Task Shot(PickleContext ctx, string name)
    {
        await ctx.WaitFrames(5);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Folder, name + ".png")));
        await ctx.WaitFrames(5);
    }
}
