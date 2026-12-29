// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5A-2: the sky panel on a live map, and the Learning Helper below it.</summary>
[PickleSteps]
public static class SkyHudSteps
{
    private const int StormyCoast = 72375;
    private const string Folder = ".local/atmosphere/5a/verify";
    private static readonly FieldInfo HelperRect = AccessTools.DeclaredField(typeof(LearningReadout), "windowRect");

    private static async Task Shoot(PickleContext ctx, string name)
    {
        Directory.CreateDirectory(Folder);
        string shot = Path.GetFullPath(Path.Combine(Folder, name + ".png"));
        File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
    }

    private static async Task Wait(PickleContext ctx, float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        await ctx.WaitUntil(() => Time.realtimeSinceStartup >= until, seconds + 10f);
    }

    private static float HelperTop => ((Rect)HelperRect.GetValue(Find.Tutor.learningReadout)!).y;

    private static void Tips(string when)
    {
        foreach (string tip in new[] { "WindTip", "SkyTip", "ThirdTip" })
            Log.Message($"[5A] {when} {tip}: " + ((string)AccessTools.DeclaredMethod(typeof(LiveSkyHud), tip).Invoke(null, null)!).Replace("\r", "").Replace("\n", " | "));
    }

    private static void Pass(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            Find.TickManager.DoSingleTick();
    }

    /// <summary>Films the panel's corner at 30 frames a second of its own clock, for the owner to judge the fades and glows.</summary>
    private sealed class Camera : MonoBehaviour
    {
        internal readonly List<byte[]> Frames = [];
        internal int Wide, High;
        internal bool Rolling;

        internal IEnumerator Roll()
        {
            float scale = Prefs.UIScale * Screen.width / (UI.screenWidth * Prefs.UIScale);
            (Wide, High) = ((int)(260 * scale) / 2 * 2, (int)(130 * scale) / 2 * 2);
            Texture2D frame = new(Wide, High, TextureFormat.RGB24, false);
            Rolling = true;
            LiveSkyHud.FilmClock = Time.realtimeSinceStartup;
            while (Rolling)
            {
                yield return new WaitForEndOfFrame();
                frame.ReadPixels(new Rect(Screen.width - Wide, Screen.height - High, Wide, High), 0, 0, false);
                Frames.Add(frame.GetRawTextureData());
                LiveSkyHud.FilmClock += 1f / 30f;
            }
            LiveSkyHud.FilmClock = null;
            Destroy(frame);
        }
    }

    /// <summary>Rain reaches the ground, then a heat wave comes and goes.</summary>
    private static async Task Film(PickleContext ctx, Map map)
    {
        GameObject host = new("LocalWeatherSkyFilm");
        Camera camera = host.AddComponent<Camera>();
        camera.StartCoroutine(camera.Roll());
        await Reel(30);
        map.weatherManager.curWeatherAge = 800;
        Pass(1);
        await Reel(135);
        GameCondition wave = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 60000);
        map.gameConditionManager.RegisterCondition(wave);
        Pass(1);
        await Reel(300);
        wave.End();
        Pass(1);
        await Reel(435);
        camera.Rolling = false;
        await ctx.WaitFrames(3);
        string raw = Path.GetFullPath(Path.Combine(Folder, "film.rgb"));
        using (FileStream file = File.Create(raw))
            foreach (byte[] pixels in camera.Frames)
                file.Write(pixels, 0, pixels.Length);
        File.WriteAllText(raw + ".txt", $"{camera.Wide} {camera.High}");
        Log.Message($"[5A] Filmed {camera.Frames.Count} frames.");
        UnityEngine.Object.Destroy(host);

        async Task Reel(int frames) => await ctx.WaitUntil(() => camera.Frames.Count >= frames, 60f);
    }

    [Then("the sky panel sits above the Learning Helper", TimeoutSeconds = 60)]
    public static async Task Docked(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetSkyHudPosition();
        CameraJumper.TryHideWorld();
        Find.PlaySettings.showLearningHelper = true;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Pass(5);
        await ctx.WaitFrames(5);
        await Shoot(ctx, "docked");
        Tips("Docked");
        ctx.Assert(Mathf.Approximately(HelperTop, 86f), $"The Learning Helper starts at {HelperTop}, not 86.");
    }

    [Then("a heat wave takes the third box and gives it back", TimeoutSeconds = 60)]
    public static async Task HeatWave(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        GameCondition wave = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 60000);
        map.gameConditionManager.RegisterCondition(wave);
        Pass(1);
        await ctx.WaitFrames(8);
        await Shoot(ctx, "warning-fading-in");
        await Wait(ctx, 2.5f);
        await Shoot(ctx, "warning");
        Tips("Heat wave");
        wave.End();
        Pass(1);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "warning-over");
    }

    [Then("rain shows in the sky and the third box", TimeoutSeconds = 180)]
    public static async Task Rain(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "No live weather.");
        int from = GenTicks.TicksAbs / 2500 + 1;
        bool Wet(int h) => source!.HourAt(h * 2500L).Falling != FallingKind.None;
        int hour = Enumerable.Range(from + 5, 1000).FirstOrDefault(h => Enumerable.Range(h - 5, 5).All(d => !Wet(d)) && Enumerable.Range(h, 3).All(Wet));
        ctx.Require(hour > 0, "No rain after a dry spell.");
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + (hour - 4) * 2500 - GenTicks.TicksAbs);
        Pass(9000);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "dry");
        Tips("Dry");
        Pass(hour * 2500 + 200 - GenTicks.TicksAbs);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "rain-coming");
        Tips("Rain coming");
        ctx.Assert(LiveSkyHud.Falls == SkyPrecipVisual.None, $"The panel shows {LiveSkyHud.Falls} before the map does.");
        await Film(ctx, map);
        Pass(900);
        await Wait(ctx, 1.2f);
        await Shoot(ctx, "rain");
        ctx.Assert(LiveSkyHud.Falls != SkyPrecipVisual.None, "It rains on the map and the panel does not show it.");
        Tips("Rain");
    }

    [Then("a moved panel lets the Learning Helper go home", TimeoutSeconds = 60)]
    public static async Task Moved(PickleContext ctx)
    {
        (LocalWeatherMod.Settings.SkyHudX, LocalWeatherMod.Settings.SkyHudY) = (500f, 300f);
        await ctx.WaitFrames(5);
        await Shoot(ctx, "moved");
        ctx.Assert(Mathf.Approximately(HelperTop, 8f), $"The Learning Helper starts at {HelperTop}, not 8.");
        LocalWeatherMod.Settings.ResetSkyHudPosition();
    }

    [Then("the Weather tab shows the new icons", TimeoutSeconds = 60)]
    public static async Task Tab(PickleContext ctx)
    {
        PlanetTile tile = Find.CurrentMap.Tile;
        CameraJumper.TryShowWorld();
        await ctx.WaitFrames(3);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await Wait(ctx, 4f);
        await Shoot(ctx, "weather-tab");
        ctx.Assert(Mathf.Approximately(HelperTop, 8f), $"On the world map the Learning Helper starts at {HelperTop}, not 8.");
        // A stormy coast has more to say, so both rows fill up.
        Find.WorldSelector.SelectedTile = new PlanetTile(StormyCoast);
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await Wait(ctx, 4f);
        await Shoot(ctx, "weather-tab-coast");
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(3);
    }

    [Then("clearing the box removes the sky panel", TimeoutSeconds = 60)]
    public static async Task Off(PickleContext ctx)
    {
        LocalWeatherMod.Settings.NewWeather = false;
        LiveAtmosphere.SettingsChanged();
        await ctx.WaitFrames(5);
        await Shoot(ctx, "off");
        ctx.Assert(!AtmospherePatches.Installed && Mathf.Approximately(HelperTop, 8f), $"Something is left. The Learning Helper starts at {HelperTop}.");
    }

    [Then("the sky panel is smaller on a Steam Deck screen", TimeoutSeconds = 90)]
    public static async Task Deck(PickleContext ctx)
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ResetSkyHudPosition();
        settings.SkyHudSize = float.NaN;
        CameraJumper.TryHideWorld();
        Find.PlaySettings.showLearningHelper = true;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Pass(5);
        ctx.Assert(LiveSkyHud.Size == 1f, $"The panel starts at {LiveSkyHud.Size} on a {UI.screenHeight} screen.");
        int wide = Screen.width, high = Screen.height;
        float dense = (float)wide / UI.screenWidth;
        try
        {
            Screen.SetResolution(Mathf.RoundToInt(1280 * dense), Mathf.RoundToInt(800 * dense), false);
            await ctx.WaitUntil(() => UI.screenWidth == 1280 && UI.screenHeight == 800, 15f);
            await Wait(ctx, 1f);
            ctx.Assert(LiveSkyHud.Size == .7f, $"The panel is at {LiveSkyHud.Size} on a Steam Deck screen.");
            await Shoot(ctx, "deck-automatic");
            ctx.Assert(HelperTop < 70f, $"The Learning Helper starts at {HelperTop}.");
            foreach (float size in new[] { .6f, 1f })
            {
                settings.SkyHudSize = size;
                await ctx.WaitFrames(5);
                await Shoot(ctx, "deck-" + Mathf.RoundToInt(size * 100f));
            }
            settings.SkyHudSize = float.NaN;
            Find.WindowStack.Add(new Dialog_ModSettings(LoadedModManager.GetMod<LocalWeatherMod>()));
            await Wait(ctx, 1f);
            await Shoot(ctx, "deck-settings");
            Find.WindowStack.TryRemove(typeof(Dialog_ModSettings));
            ctx.Assert(!float.IsFinite(settings.SkyHudSize), "Opening the settings fixed the automatic size.");
        }
        finally
        {
            settings.SkyHudSize = float.NaN;
            Screen.SetResolution(wide, high, false);
        }
        await ctx.WaitFrames(10);
    }
}
