// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Stage H4. Pictures of what a player sees on Real Earth before landing.</summary>
public static partial class RealEarthSteps
{
    [Then("pictures of the Real Earth landing screen are saved", TimeoutSeconds = 150)]
    public static async Task Pictures(PickleContext ctx)
    {
        string folder = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "look"));
        Directory.CreateDirectory(folder);
        await ctx.WaitUntil(() => WorldCloudLayer.ShowsAll, 60f);
        foreach (var (name, lon, lat, altitude) in new[]
        {
            ("planet-asia", 135f, 20f, 520f), ("planet-atlantic", -55f, 22f, 520f), ("japan", 138f, 33f, 220f),
        })
        {
            Find.WorldInterface.inspectPane.CloseOpenTab();
            Find.WorldSelector.ClearSelection();
            Look(Near(lon, lat), altitude);
            await Shot(ctx, folder, name);
        }
        Find.WorldSelector.SelectedTile = numazuTile;
        Look(numazuTile, 220f);
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await ctx.WaitUntil(() => SiteForecast.Read(numazuTile, out _)?.Live != null, 30f);
        await Shot(ctx, folder, "weather-tab");
    }

    private static void Look(PlanetTile tile, float altitude)
    {
        Find.WorldCameraDriver.JumpTo(tile);
        Find.WorldCameraDriver.altitude = altitude;
        HarmonyLib.AccessTools.Field(typeof(WorldCameraDriver), "desiredAltitude").SetValue(Find.WorldCameraDriver, altitude);
    }

    private static async Task Shot(PickleContext ctx, string folder, string name)
    {
        await ctx.WaitFrames(60);
        string path = Path.Combine(folder, name + ".png");
        if (File.Exists(path)) File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        await ctx.WaitUntil(() => File.Exists(path) && new FileInfo(path).Length > 0, 10f);
        Note($"picture {path}");
    }
}
