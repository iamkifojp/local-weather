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

    private static string Tip(string name) =>
        ((string)AccessTools.DeclaredMethod(typeof(LiveSkyHud), name).Invoke(null, null)!).Replace("\r", "").Replace("\n", " | ");

    private static void Tips(string when)
    {
        foreach (string tip in new[] { "WindTip", "SkyTip", "ThirdTip" })
            Log.Message($"[5A] {when} {tip}: " + Tip(tip));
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
        Map map = Find.Maps.Find(m => m.Tile.tileId == 314338) ?? Find.CurrentMap;
        Current.Game.CurrentMap = map;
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

    private const string Folder5A3 = ".local/atmosphere/5a/verify-5a3";

    private static async Task Shoot5A3(PickleContext ctx, string name)
    {
        Directory.CreateDirectory(Folder5A3);
        string shot = Path.GetFullPath(Path.Combine(Folder5A3, name + ".png"));
        File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
    }

    private static void JumpToHour(int targetAbsHour, int settleTicks)
    {
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + targetAbsHour * 2500 - GenTicks.TicksAbs);
        Pass(settleTicks);
    }

    private static IntVec3 FindOpenCell(Map map)
    {
        if (!map.Center.Roofed(map) && !TyphoonTornado.IsMountain(map, map.Center))
            return map.Center;
        for (int i = 0; i < 200; i++)
        {
            IntVec3 c = CellFinder.RandomNotEdgeCell(15, map);
            if (!c.Roofed(map) && !TyphoonTornado.IsMountain(map, c))
                return c;
        }
        return map.Center;
    }

    [Then("the 5A-3 checks pass on the sky panel", TimeoutSeconds = 180)]
    public static async Task Verify5A3(PickleContext ctx)
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settings.ResetSkyHudPosition();
        settings.SkyHudSize = float.NaN;
        CameraJumper.TryHideWorld();
        Find.PlaySettings.showLearningHelper = true;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;

        Map map = Find.Maps.Find(m => m.Tile.tileId == 314338) ?? Find.CurrentMap;
        Current.Game.CurrentMap = map;
        ctx.Require(AtmosphereColonies.Controls(map, out WeatherSource? source), "No live weather.");
        int startHour = GenTicks.TicksAbs / 2500 + 1;

        // 1. Night (dry hour with low sun).
        int nightHour = Enumerable.Range(startHour + 2, 1440)
            .FirstOrDefault(h => source!.Covers(h * 2500L) &&
                                 source.HourAt(h * 2500L).Sun <= SkyReadout.NightSun &&
                                 source.HourAt(h * 2500L).Falling == FallingKind.None);
        ctx.Require(nightHour > 0, "No dry night hour found.");
        JumpToHour(nightHour, 900);
        await Wait(ctx, 1.0f);
        Tips("5A3 Night");
        await Shoot5A3(ctx, "night");

        // 2. Snow (search the loaded year; fall back to forced SnowHard if absent).
        int snowHour = Enumerable.Range(startHour + 2, 1440)
            .FirstOrDefault(h => source!.Covers(h * 2500L) &&
                                 source.HourAt(h * 2500L).Falling == FallingKind.Snow);
        if (snowHour > 0)
        {
            JumpToHour(snowHour, 900);
            await Wait(ctx, 1.0f);
            Tips("5A3 Snow");
            ctx.Assert(LiveSkyHud.Falls is SkyPrecipVisual.LightSnow or SkyPrecipVisual.HeavySnow,
                $"Expected snow on panel at hour {snowHour}, got {LiveSkyHud.Falls}.");
            await Shoot5A3(ctx, "snow");
        }
        else
        {
            Log.Message("[5A3] No natural snow hour on tile 314338 in year 0; checking via forced SnowHard.");
            WeatherDef snowDef = DefDatabase<WeatherDef>.GetNamed("SnowHard");
            GameConditionDef snowForceDef = new() { defName = "LocalWeather5A3_Snow", label = "forced snow", displayOnUI = false };
            GameCondition_ForceWeather snowForce = new() { def = snowForceDef, weather = snowDef, Permanent = true };
            map.gameConditionManager.RegisterCondition(snowForce);
            try
            {
                Pass(900);
                await Wait(ctx, 1.0f);
                Tips("5A3 Snow (forced)");
                ctx.Assert(LiveSkyHud.Falls is SkyPrecipVisual.LightSnow or SkyPrecipVisual.HeavySnow,
                    $"Expected snow on panel under forced SnowHard, got {LiveSkyHud.Falls}.");
                await Shoot5A3(ctx, "snow");
            }
            finally
            {
                snowForce.End();
                Pass(1);
            }
        }

        // Return to a dry hour for forced weather, ClimateAdjustment, and tornado checks.
        int dryHour = Enumerable.Range(startHour + 2, 1440)
            .FirstOrDefault(h => source!.Covers(h * 2500L) &&
                                 source.HourAt(h * 2500L).Falling == FallingKind.None &&
                                 !source.HourAt(h * 2500L).InTyphoon &&
                                 source.HourAt(h * 2500L).Sign != "mist" &&
                                 source.HourAt(h * 2500L).Sun > SkyReadout.NightSun);
        ctx.Require(dryHour > 0, "No dry day hour found.");
        JumpToHour(dryHour, 900);
        await Wait(ctx, 1.0f);

        // 3a. ClimateAdjustment padlock explanation (Fix #2) — run before forced thunderstorm so map starts dry.
        GameConditionDef? adjusterDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("ClimateAdjustment");
        if (adjusterDef != null)
        {
            GameCondition adjuster = GameConditionMaker.MakeCondition(adjusterDef, 60000);
            map.gameConditionManager.RegisterCondition(adjuster);
            try
            {
                Pass(1);
                await Wait(ctx, 1.0f);
                Tips("5A3 ClimateAdjustment");
                string adjusterLabel = adjuster.LabelCap.ToString();
                string thirdAdjuster = Tip("ThirdTip");
                ctx.Assert(thirdAdjuster.Contains(adjusterLabel),
                    $"ClimateAdjustment tooltip missing label '{adjusterLabel}': {thirdAdjuster}");
                await Shoot5A3(ctx, "climate-adjuster");
            }
            finally
            {
                adjuster.End();
                Pass(1);
            }
        }
        else
        {
            Log.Message("[5A3] ClimateAdjustment def not loaded in this profile; skipped.");
        }

        // 3b. Forced weather with padlock.
        GameConditionDef forceDef = new() { defName = "LocalWeather5A3_Forced", label = "forced thunderstorm", displayOnUI = false };
        GameCondition_ForceWeather forced = new() { def = forceDef, weather = DefDatabase<WeatherDef>.GetNamed("RainyThunderstorm"), Permanent = true };
        map.gameConditionManager.RegisterCondition(forced);
        try
        {
            Pass(900);
            await Wait(ctx, 1.0f);
            Tips("5A3 Forced");
            AuthoritySnapshot auth = AtmosphereAuthority.Read(map);
            ctx.Assert(auth.Mode == AuthorityMode.Yielding && auth.Reason == AuthorityReason.ForcedWeather,
                $"Expected Yielding/ForcedWeather, got {auth.Mode}/{auth.Reason}.");
            string thirdForced = Tip("ThirdTip");
            ctx.Assert(thirdForced.Contains("Forced weather event"),
                $"Forced weather tooltip missing reason: {thirdForced}");
            await Shoot5A3(ctx, "forced-padlock");
        }
        finally
        {
            forced.End();
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            map.weatherManager.curWeatherAge = (int)WeatherManager.TransitionTicks;
            Pass(1);
        }

        // 4a. Tornado + HeatWave multi-warning priority.
        GameCondition wave = GameConditionMaker.MakeCondition(GameConditionDefOf.HeatWave, 60000);
        map.gameConditionManager.RegisterCondition(wave);
        Tornado? tornado = null;
        try
        {
            IntVec3 cell = FindOpenCell(map);
            tornado = TyphoonTornado.TrySpawnAt(map, cell, TornadoKind.Typhoon, 2, 90f, 3000);
            ctx.Require(tornado != null, "Failed to spawn test tornado.");
            Pass(1);
            await Wait(ctx, 1.0f);
            Tips("5A3 Tornado+HeatWave");
            string thirdTornado = Tip("ThirdTip");
            string tornadoLabel = TyphoonTornado.Def!.LabelCap.ToString();
            string waveLabel = wave.LabelCap.ToString();
            ctx.Assert(thirdTornado.Contains(tornadoLabel) && thirdTornado.Contains("Also:") && thirdTornado.Contains(waveLabel),
                $"Expected tornado priority with 'Also: {waveLabel}', got: {thirdTornado}");
            await Shoot5A3(ctx, "tornado-warning");
        }
        finally
        {
            if (tornado != null && !tornado.Destroyed)
                tornado.Destroy();
            wave.End();
            Pass(1);
        }

        // 5. WeatherAccessKind.Locked.
        try
        {
            WeatherInformation.Rule = _ => WeatherAccess.Locked("Needs a weather station");
            await Wait(ctx, 0.5f);
            float lockedTop = HelperTop;
            ctx.Assert(Mathf.Approximately(lockedTop, 86f),
                $"Under Locked access, Learning Helper starts at {lockedTop}, not 86.");
            await Shoot5A3(ctx, "locked");
        }
        finally
        {
            WeatherInformation.Rule = null;
        }
        await ctx.WaitFrames(5);

        // 6a. SkyHudSize persistence round-trip, clamping, and ResetDisplay.
        Directory.CreateDirectory(Folder5A3);
        string rtPath = Path.GetFullPath(Path.Combine(Folder5A3, "settings-roundtrip.xml"));
        var saved = new LocalWeatherSettings { SkyHudSize = 0.85f };
        Scribe.saver.InitSaving(rtPath, "ModSettings");
        saved.ExposeData();
        Scribe.saver.FinalizeSaving();
        var loaded = new LocalWeatherSettings();
        Scribe.loader.InitLoading(rtPath);
        loaded.ExposeData();
        Scribe.loader.FinalizeLoading();
        ctx.Assert(Mathf.Approximately(loaded.SkyHudSize, 0.85f), $"Expected SkyHudSize 0.85, got {loaded.SkyHudSize}.");

        var overMax = new LocalWeatherSettings { SkyHudSize = 3.0f };
        Scribe.saver.InitSaving(rtPath, "ModSettings");
        overMax.ExposeData();
        Scribe.saver.FinalizeSaving();
        var clamped = new LocalWeatherSettings();
        Scribe.loader.InitLoading(rtPath);
        clamped.ExposeData();
        Scribe.loader.FinalizeLoading();
        ctx.Assert(Mathf.Approximately(clamped.SkyHudSize, 1.5f), $"Expected clamped SkyHudSize 1.5, got {clamped.SkyHudSize}.");

        loaded.ResetDisplay();
        ctx.Assert(!float.IsFinite(loaded.SkyHudSize), $"ResetDisplay did not restore automatic NaN size: {loaded.SkyHudSize}.");
        Scribe.saver.InitSaving(rtPath, "ModSettings");
        loaded.ExposeData();
        Scribe.saver.FinalizeSaving();
        var autoLoaded = new LocalWeatherSettings();
        Scribe.loader.InitLoading(rtPath);
        autoLoaded.ExposeData();
        Scribe.loader.FinalizeLoading();
        ctx.Assert(!float.IsFinite(autoLoaded.SkyHudSize), $"Automatic NaN size did not survive round-trip: {autoLoaded.SkyHudSize}.");

        // 6b. UIScale = 1.25f (check live UI height, automatic HUD size, and Learning Helper clearance).
        float oldScale = Prefs.UIScale;
        MethodInfo? applyUiScale = AccessTools.DeclaredMethod(typeof(UI), "ApplyUIScale");
        try
        {
            Prefs.UIScale = 1.25f;
            applyUiScale?.Invoke(null, null);
            await Wait(ctx, 1.0f);
            float scaleSize = LiveSkyHud.Size;
            float scaleTop = HelperTop;
            Log.Message($"[5A3] UIScale={Prefs.UIScale} -> Screen={Screen.width}x{Screen.height}, UI={UI.screenWidth}x{UI.screenHeight}, Size={scaleSize}, HelperTop={scaleTop}");
            ctx.Assert(scaleTop > 50f && scaleTop < 100f, $"Unexpected HelperTop {scaleTop} at UIScale {Prefs.UIScale}.");
            await Shoot5A3(ctx, "uiscale-125");
        }
        finally
        {
            Prefs.UIScale = oldScale;
            applyUiScale?.Invoke(null, null);
        }
        await Wait(ctx, 0.5f);

        // 7. Weather tab two-site comparison.
        PlanetTile colonyTile = map.Tile;
        CameraJumper.TryShowWorld();
        await ctx.WaitFrames(3);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedTile = colonyTile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await ctx.WaitFrames(5);
        WeatherTab? tab = Find.WorldInterface.inspectPane.CurTabs?.OfType<WeatherTab>().FirstOrDefault();
        ctx.Require(tab != null, "Could not find WeatherTab instance.");
        AccessTools.DeclaredMethod(typeof(WeatherTab), "TogglePin").Invoke(tab, null);
        Find.WorldSelector.SelectedTile = new PlanetTile(StormyCoast);
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WeatherTab);
        await Wait(ctx, 3.0f);
        await Shoot5A3(ctx, "weather-tab-compare");
        AccessTools.DeclaredMethod(typeof(WeatherTab), "TogglePin").Invoke(tab, null);
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(3);
    }

    [When("the coast reaches its peak typhoon hour", TimeoutSeconds = 60)]
    public static void CoastPeakTyphoon(PickleContext ctx)
    {
        Map coast = Find.Maps.Find(m => m.Tile.tileId == StormyCoast) ?? Find.CurrentMap;
        ctx.Require(AtmosphereColonies.Controls(coast, out WeatherSource? source), "No live weather on coast.");
        long now = GenTicks.TicksAbs / 2500 + 1;
        long worst = Enumerable.Range(0, 1440).Select(h => (long)h)
            .Where(h => source!.Covers(h * 2500L) && source.HourAt(h * 2500L).InTyphoon)
            .OrderByDescending(h => source!.HourAt(h * 2500L).WindMs)
            .FirstOrDefault();
        ctx.Require(worst > 0, "No typhoon hour found on coast.");
        if (worst <= now)
            worst = Enumerable.Range(0, 1440).Select(h => (long)h)
                .FirstOrDefault(h => source!.Covers(h * 2500L) && source.HourAt(h * 2500L).InTyphoon && source.HourAt(h * 2500L).Falling == FallingKind.Rain);
        Current.Game.CurrentMap = coast;
        CameraJumper.TryJump(coast.Center, coast);
        Find.TickManager.DebugSetTicksGame(GenTicks.TicksGame + (int)(worst * 2500L - GenTicks.TicksAbs));
        Pass(62);
        Log.Message($"[5A3] Coast typhoon at hour {worst}: {coast.weatherManager.curWeather.defName}, {coast.mapTemperature.OutdoorTemp:F1}C, {source!.HourAt(worst * 2500L).WindMs:F1} m/s");
    }

    [Then("the sky panel shows the coast typhoon warning", TimeoutSeconds = 60)]
    public static async Task CoastTyphoon(PickleContext ctx)
    {
        CameraJumper.TryHideWorld();
        Find.PlaySettings.showLearningHelper = true;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Pass(5);
        await Wait(ctx, 1.0f);
        Tips("5A3 Typhoon");
        string thirdTy = Tip("ThirdTip");
        ctx.Assert(thirdTy.Contains("Typhoon"), $"Expected Typhoon tooltip, got: {thirdTy}");
        await Shoot5A3(ctx, "typhoon-warning");
    }
}
