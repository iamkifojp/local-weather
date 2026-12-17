using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WeatherOddsSteps
{
    private static Mod WeatherMod => LoadedModManager.ModHandles.Single(m => m is LocalWeatherMod);
    private static string SettingsPath => Path.Combine(GenFilePaths.ConfigFolderPath,
        $"Mod_{WeatherMod.Content.FolderName}_{WeatherMod.GetType().Name}.xml");

    [Then("current presets and legacy settings can be read from disk")]
    public static void CheckPresetSerialization(PickleContext ctx)
    {
        try
        {
            ctx.Assert(new LocalWeatherSettings() is { Preset: WeatherPreset.Balanced, Diagnostics: false, SeasonNotices: true } &&
                ReadSettingsText("") is { Preset: WeatherPreset.Balanced, Diagnostics: false, SeasonNotices: true },
                "A new installation and an empty settings file should default to Balanced with diagnostics off.");
            foreach (WeatherPreset preset in new[]
            {
                WeatherPreset.Balanced, WeatherPreset.Gentle, WeatherPreset.Realistic, WeatherPreset.Extreme, WeatherPreset.ApiOnly
            })
            {
                foreach (bool diagnostics in new[] { false, true })
                {
                    Settings.SeasonNotices = diagnostics;
                    Settings.Diagnostics = diagnostics;
                    Settings.ApplyPreset(preset);
                    ctx.Assert(Settings.Diagnostics == diagnostics, $"Selecting {preset} changed diagnostics from {diagnostics}.");
                    Settings.Diagnostics = !diagnostics;
                    ctx.Assert(Settings.Preset == preset, $"Changing diagnostics to {!diagnostics} changed {preset} to {Settings.Preset}.");
                    WeatherMod.WriteSettings();
                    LocalWeatherSettings read = ReadSettingsFile();
                    ctx.Assert(read.Preset == preset && read.Tuning == Settings.Tuning && read.Diagnostics == !diagnostics && read.SeasonNotices == diagnostics,
                        $"Round-trip {preset}: got {read.Preset}, {read.Tuning}, diagnostics {read.Diagnostics}.");
                }
            }

            LocalWeatherSettings legacy = ReadSettingsText("""
                <seasonalRain>False</seasonalRain>
                <protectDroughts>False</protectDroughts>
                <showWeatherPreview>False</showWeatherPreview>
                <diagnostics>True</diagnostics>
                """);
            ctx.Assert(legacy is { Preset: WeatherPreset.Custom, SeasonalRain: false, CoastalFog: true,
                DailyTemperature: true, ProtectLargeFires: true, ProtectDroughts: false,
                ShowWeatherPreview: false, Diagnostics: false } && legacy.Tuning == WeatherTuning.Balanced,
                $"Legacy opt-outs should survive with the old Balanced strength. Got {legacy.Preset}, {legacy.Tuning}.");
            ctx.Assert(ReadSettingsText("<preset>Balanced</preset><diagnostics>True</diagnostics>") is
                { Preset: WeatherPreset.Balanced, Diagnostics: false, SeasonNotices: true }, "The old key must also be ignored in named presets.");

            LocalWeatherSettings outdated = ReadSettingsText("<preset>Gentle</preset><rainContrast>0.4</rainContrast>");
            ctx.Assert(outdated.Preset == WeatherPreset.Gentle && outdated.Tuning == WeatherTuning.Gentle,
                $"A named preset should use its current strengths. Got {outdated.Preset}, {outdated.Tuning}.");
            LocalWeatherSettings outdatedExtreme = ReadSettingsText("<preset>Extreme</preset><swingIntensity>1.0</swingIntensity>");
            ctx.Assert(outdatedExtreme.Preset == WeatherPreset.Extreme && outdatedExtreme.Tuning == WeatherTuning.Extreme,
                $"Named Extreme should use its current strengths. Got {outdatedExtreme.Preset}, {outdatedExtreme.Tuning}.");

            // Every toggle is missing here, as a toggle added by a later version would be.
            LocalWeatherSettings apiOnly = ReadSettingsText("<preset>ApiOnly</preset>");
            ctx.Assert(apiOnly is { Preset: WeatherPreset.ApiOnly, SeasonalRain: false, CoastalFog: false,
                DailyTemperature: false, ShowWeatherPreview: false, Diagnostics: false } && apiOnly.Tuning == WeatherTuning.ApiOnly,
                $"Settings missing from an API-only file should stay off. Got {apiOnly.Preset}, {apiOnly.Tuning}.");

            LocalWeatherSettings unreadable = ReadSettingsText(
                "<preset>Custom</preset><rainContrast>abc</rainContrast><maximumRainFactor /><maximumFogBoost>0.5</maximumFogBoost>");
            ctx.Assert(unreadable.Preset == WeatherPreset.Custom &&
                unreadable.Tuning == WeatherTuning.Balanced with { MaximumFogBoost = 0.5f },
                $"An unreadable strength should use Balanced and keep the others. Got {unreadable.Preset}, {unreadable.Tuning}.");

            LocalWeatherSettings unknown = ReadSettingsText("<preset>Unknown</preset><coastalFog>False</coastalFog>");
            ctx.Assert(unknown is { Preset: WeatherPreset.Custom, CoastalFog: false, SeasonalRain: true },
                $"An unknown preset should keep its own values as Custom. Got {unknown.Preset}.");

            Settings.ApplyPreset(WeatherPreset.Gentle);
            Settings.SetTuning(WeatherTuning.Gentle with { RainContrast = 0f, MaximumFogBoost = 0f, SwingIntensity = 0f });
            Settings.Diagnostics = false;
            WeatherMod.WriteSettings();
            LocalWeatherSettings custom = ReadSettingsFile();
            ctx.Assert(custom.Preset == WeatherPreset.Custom && !custom.Diagnostics && custom.Tuning == Settings.Tuning,
                $"Custom strengths, including zero, should survive round-trip. Got {custom.Preset}, {custom.Tuning}.");
            string written = File.ReadAllText(SettingsPath);
            ctx.Assert(written.Contains("<coastalFog>True</coastalFog>") && written.Contains("<maximumRainFactor>"),
                "Custom should record values that match the defaults, so a later default change cannot alter them.");
            ctx.Assert(written.Contains("<developerDiagnostics>False</developerDiagnostics>") && !written.Contains("<diagnostics>"),
                "Only the new key should be written.");
        }
        finally
        {
            Settings.ResetAll();
            WeatherMod.WriteSettings();
        }
    }

    /// <summary>Task 10f-1: fresh, legacy, missing-key, Custom, API-only and opt-in round trips for regional wind.</summary>
    [Then("the regional wind choice survives migration and every round trip")]
    public static void CheckWindSettings(PickleContext ctx)
    {
        // Every declared field, so a Custom profile comes back exactly as it was.
        var fields = typeof(LocalWeatherSettings).GetFields(System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
        var before = fields.Select(f => (f, f.GetValue(Settings))).ToArray();
        string scratch = Path.Combine(Path.GetTempPath(), "localweather-10f1-" + Guid.NewGuid().ToString("N"));
        try
        {
            // An object that never read a file is undecided and off until the first-run rule runs.
            ctx.Assert(new LocalWeatherSettings() is { RegionalWind: false, LoadedFromFile: false, Preset: WeatherPreset.Balanced } fresh &&
                fresh.WindStrength == 0.10f && fresh.EffectiveWindStrength == 0f,
                "A settings object that has not been decided should start Balanced at 10% with wind off.");

            // Legacy and missing-key files predate the wind key: an existing installation, so wind stays off.
            foreach (string legacyText in new[]
            {
                "<preset>Balanced</preset>", "<preset>Extreme</preset>", "<preset>ApiOnly</preset>", "",
                "<preset>Custom</preset><rainContrast>0.4</rainContrast>",
                "<seasonalRain>False</seasonalRain>",
            })
            {
                LocalWeatherSettings legacy = ReadSettingsText(legacyText);
                ctx.Assert(legacy is { RegionalWind: false, LoadedFromFile: true } && legacy.EffectiveWindStrength == 0f,
                    $"A file without the wind key must keep wind off: '{legacyText}' gave {legacy.RegionalWind}.");
            }
            ctx.Assert(ReadSettingsText("<preset>Balanced</preset>") is { Preset: WeatherPreset.Balanced } b && b.WindStrength == 0.10f,
                "A legacy Balanced file should stay Balanced, not turn Custom because of the new strength.");
            ctx.Assert(ReadSettingsText("<preset>Extreme</preset>").WindStrength == 0.30f &&
                ReadSettingsText("<preset>Gentle</preset><windStrength>0.3</windStrength>") is { Preset: WeatherPreset.Gentle } g && g.WindStrength == 0.05f,
                "A named preset should use its current wind strength, whatever the file holds.");
            ctx.Assert(ReadSettingsText("<preset>ApiOnly</preset><regionalWind>True</regionalWind>") is
                { Preset: WeatherPreset.ApiOnly, RegionalWind: true } api && api.WindStrength == 0f && api.EffectiveWindStrength == 0f,
                "API-only should keep the opt-in on record but have no wind strength.");
            ctx.Assert(ReadSettingsText("<preset>Custom</preset><regionalWind>True</regionalWind>") is
                { Preset: WeatherPreset.Custom, RegionalWind: true } missingStrength && missingStrength.WindStrength == 0.10f,
                "A Custom file missing its wind strength should use Balanced's 10%.");
            ctx.Assert(ReadSettingsText("<preset>Custom</preset><regionalWind>True</regionalWind><windStrength>abc</windStrength>").WindStrength == 0.10f &&
                ReadSettingsText("<preset>Custom</preset><windStrength>0.9</windStrength>").WindStrength == 0.30f &&
                ReadSettingsText("<preset>Custom</preset><windStrength>-1</windStrength>").WindStrength == 0f,
                "Unreadable wind strengths should use 10%, and others should stay within 0–30%.");
            // An unreadable opt-in is left to the game, which logs an error and reads the default, off.

            // Round trips through the game's own writer, with the opt-in both ways.
            foreach (bool on in new[] { true, false })
            {
                foreach (WeatherPreset named in new[] { WeatherPreset.Gentle, WeatherPreset.Balanced, WeatherPreset.Realistic, WeatherPreset.Extreme, WeatherPreset.ApiOnly })
                {
                    Settings.RegionalWind = on;
                    Settings.ApplyPreset(named);
                    ctx.Assert(Settings.Preset == named && Settings.RegionalWind == on,
                        $"Selecting {named} should keep the opt-in {on} and stay {named}, got {Settings.Preset}.");
                    WeatherMod.WriteSettings();
                    LocalWeatherSettings read = ReadSettingsFile();
                    ctx.Assert(read.Preset == named && read.RegionalWind == on && read.WindStrength == Settings.WindStrength,
                        $"Round trip {named}, wind {on}: got {read.Preset}, {read.RegionalWind}, {read.WindStrength}.");
                }

                Settings.ApplyPreset(WeatherPreset.Balanced);
                Settings.RegionalWind = on;
                Settings.SetWindStrength(0.17f);
                ctx.Assert(Settings.Preset == WeatherPreset.Custom, "Moving the wind slider should select Custom.");
                WeatherMod.WriteSettings();
                LocalWeatherSettings custom = ReadSettingsFile();
                ctx.Assert(custom is { Preset: WeatherPreset.Custom } && custom.RegionalWind == on && custom.WindStrength == 0.17f &&
                    custom.EffectiveWindStrength == (on ? 0.17f : 0f),
                    $"Custom 17% with wind {on} should round trip. Got {custom.Preset}, {custom.RegionalWind}, {custom.WindStrength}.");
                string written = File.ReadAllText(SettingsPath);
                ctx.Assert(written.Contains($"<regionalWind>{on}</regionalWind>") && written.Contains("<windStrength>0.17"),
                    "Both wind keys should always be written.");

                // Resets and presets never change the opt-in in either direction.
                Settings.ResetAll();
                ctx.Assert(Settings.RegionalWind == on && Settings.Preset == WeatherPreset.Balanced && Settings.WindStrength == 0.10f,
                    $"Reset All should restore Balanced's 10% and keep the opt-in {on}.");
            }

            // First-run rule on scratch folders: fresh only without a settings file and without a save that lists the mod.
            Directory.CreateDirectory(scratch);
            string saves = Path.Combine(scratch, "Saves");
            string config = Path.Combine(scratch, "Mod_settings.xml");
            const string id = "iamkifojp.planetsmithlocalweather";
            LocalWeatherSettings.FirstRun Decide(out bool wind)
            {
                LocalWeatherSettings fresh = new();
                LocalWeatherSettings.FirstRun result = fresh.DecideFirstRun(config, saves, id);
                wind = fresh.RegionalWind;
                return result;
            }
            void Save(string name, params string[] mods) => File.WriteAllText(Path.Combine(saves, name),
                "\uFEFF<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<savegame>\n\t<meta>\n\t\t<gameVersion>1.7</gameVersion>\n\t\t<modIds>\n" +
                string.Concat(mods.Select(m => $"\t\t\t<li>{m}</li>\n")) + "\t\t</modIds>\n\t\t<modNames><li>" + id + "</li></modNames>\n\t</meta>\n</savegame>\n");

            ctx.Assert(Decide(out bool w1) == LocalWeatherSettings.FirstRun.Fresh && w1, "No settings file and no saves folder should be fresh.");
            Directory.CreateDirectory(saves);
            Save("Other.rws", "ludeon.rimworld", id + ".consumersmoke");
            File.WriteAllText(Path.Combine(saves, "notes.txt"), id);
            ctx.Assert(Decide(out bool w2) == LocalWeatherSettings.FirstRun.Fresh && w2,
                "Saves that do not list the mod in their mod IDs should still be fresh.");
            Save("Steam.rws", "ludeon.rimworld", id.ToUpperInvariant() + "_steam");
            ctx.Assert(Decide(out bool w3) == LocalWeatherSettings.FirstRun.ExistingSaves && !w3,
                "A save listing the Workshop copy should mark an existing installation.");
            File.Delete(Path.Combine(saves, "Steam.rws"));
            // A long mod list with the mod last, and the mod second (each entry must be read).
            Save("Long.rws", Enumerable.Range(0, 2000).Select(i => $"author{i}.mod{i}").Append(id).ToArray());
            ctx.Assert(Decide(out bool w4) == LocalWeatherSettings.FirstRun.ExistingSaves && !w4,
                "A save with a long mod list that includes the mod should mark an existing installation.");
            File.Delete(Path.Combine(saves, "Long.rws"));
            Save("Second.rws", "ludeon.rimworld", id, "other.mod");
            ctx.Assert(Decide(out bool w6) == LocalWeatherSettings.FirstRun.ExistingSaves && !w6,
                "The mod as the second entry should be found.");
            File.Delete(Path.Combine(saves, "Second.rws"));

            // Codex's 10f-1 review cases: a list that cannot be read in full is never proof of absence.
            void Raw(string name, string text) => File.WriteAllText(Path.Combine(saves, name), text);
            Raw("Spaces.rws", "<savegame><meta><modIds><li>ludeon.rimworld</li>" + new string(' ', 1 << 20) + $"<li>{id}</li></modIds></meta></savegame>");
            ctx.Assert(Decide(out bool w7) == LocalWeatherSettings.FirstRun.ExistingSaves && !w7,
                "A mod entry after a megabyte of whitespace should still be found.");
            File.Delete(Path.Combine(saves, "Spaces.rws"));
            Raw("Spaced.rws", $"<savegame><meta><modIds><li >{id}</li ></modIds></meta></savegame>");
            ctx.Assert(Decide(out bool w8) == LocalWeatherSettings.FirstRun.ExistingSaves && !w8,
                "A legal <li > tag should be read as an entry.");
            File.Delete(Path.Combine(saves, "Spaced.rws"));
            foreach (string broken in new[]
            {
                "<savegame><meta><modIds><li>ludeon.rimworld</li>",
                "<savegame><meta><gameVersion>1.7</gameVersion></meta></savegame>",
                "not a save",
            })
            {
                Raw("Broken.rws", broken);
                ctx.Assert(Decide(out bool w9) == LocalWeatherSettings.FirstRun.Unknown && !w9,
                    $"A mod list that cannot be read in full should keep wind off: '{broken[..Math.Min(40, broken.Length)]}'.");
            }
            Save("Listed.rws", id);
            ctx.Assert(Decide(out bool w10) == LocalWeatherSettings.FirstRun.ExistingSaves && !w10,
                "A save that lists the mod should count even beside an unreadable one.");
            File.Delete(Path.Combine(saves, "Listed.rws"));
            File.Delete(Path.Combine(saves, "Broken.rws"));
            File.WriteAllText(config, "<SettingsBlock><ModSettings");
            ctx.Assert(Decide(out bool w5) == LocalWeatherSettings.FirstRun.Unknown && !w5,
                "An unreadable settings file should keep wind off.");
            ctx.Assert(ReadSettingsText("<preset>Balanced</preset>").DecideFirstRun(config, saves, id) == LocalWeatherSettings.FirstRun.Loaded,
                "A settings object that read a file should never be reclassified.");
        }
        finally
        {
            if (Directory.Exists(scratch))
                Directory.Delete(scratch, recursive: true);
            foreach (var (field, value) in before)
                field.SetValue(Settings, value);
            WeatherMod.WriteSettings();
        }
    }

    [Then("presets and zero custom strengths reach the live calculations")]
    public static void CheckTuning(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread && Planetsmith.Generation.PlanetsmithClimateCache.IsValid && Find.Maps.Count == 3,
            $"CheckTuning precondition failed: mainThread={UnityData.IsInMainThread}, cacheValid={Planetsmith.Generation.PlanetsmithClimateCache.IsValid}, maps={Find.Maps.Count}.");
        Map monsoon = Find.Maps.First(map => !IsCoast(map));
        Map coast = Find.Maps.Single(IsCoast);
        int ticks = Find.TickManager.TicksGame;
        try
        {
            GoToWarmestMonth(monsoon, ticks);
            float balancedRain = Modifiers(ctx, monsoon, "Rain").WeatherFactor;
            float balancedFog = Modifiers(ctx, coast, "Fog").WeatherFactor;
            float balancedCoastSwing = TemperatureSwing.ForTile(coast.Tile).Factor;

            Settings.ApplyPreset(WeatherPreset.Gentle);
            float gentleRain = Modifiers(ctx, monsoon, "Rain").WeatherFactor;
            float gentleFog = Modifiers(ctx, coast, "Fog").WeatherFactor;
            ctx.Assert(gentleRain > 1f && gentleRain < balancedRain && gentleFog > 1f && gentleFog < balancedFog,
                $"Expected smaller changes on Gentle. Rain {gentleRain} vs {balancedRain}, fog {gentleFog} vs {balancedFog}.");
            CheckOdds(ctx, monsoon, "Gentle");
            CheckOdds(ctx, coast, "Gentle");

            Settings.ApplyPreset(WeatherPreset.Realistic);
            float realisticRain = Modifiers(ctx, monsoon, "Rain").WeatherFactor;
            float realisticFog = Modifiers(ctx, coast, "Fog").WeatherFactor;
            float realisticCoastSwing = TemperatureSwing.ForTile(coast.Tile).Factor;
            ctx.Assert(realisticRain > balancedRain && realisticFog > balancedFog &&
                MathF.Abs(realisticCoastSwing - 1f) >= MathF.Abs(balancedCoastSwing - 1f),
                $"Expected stronger changes on Realistic. Rain {realisticRain} vs {balancedRain}, fog {realisticFog} vs {balancedFog}, coast swing {realisticCoastSwing} vs {balancedCoastSwing}.");
            CheckOdds(ctx, monsoon, "Realistic");
            CheckOdds(ctx, coast, "Realistic");

            Settings.ApplyPreset(WeatherPreset.Extreme);
            float extremeRain = Modifiers(ctx, monsoon, "Rain").WeatherFactor;
            float extremeFog = Modifiers(ctx, coast, "Fog").WeatherFactor;
            float extremeCoastSwing = TemperatureSwing.ForTile(coast.Tile).Factor;
            ctx.Assert(extremeRain > realisticRain && extremeFog > realisticFog &&
                MathF.Abs(extremeCoastSwing - 1f) > MathF.Abs(balancedCoastSwing - 1f),
                $"Expected strongest changes on Extreme. Rain {extremeRain} vs {realisticRain}, fog {extremeFog} vs {realisticFog}, coast swing {extremeCoastSwing} vs {balancedCoastSwing}.");
            CheckOdds(ctx, monsoon, "Extreme");
            CheckOdds(ctx, coast, "Extreme");

            Settings.SetTuning(WeatherTuning.Gentle with { RainContrast = 0f, MaximumFogBoost = 0f, SwingIntensity = 0f });
            ctx.Assert(Settings is { Preset: WeatherPreset.Custom, SeasonalRain: true, CoastalFog: true, DailyTemperature: true } &&
                Modifiers(ctx, monsoon, "Rain").WeatherFactor == 1f && Modifiers(ctx, coast, "Fog").WeatherFactor == 1f &&
                TemperatureSwing.ForTile(coast.Tile).Factor == 1f, "Zero strengths should be neutral even with every feature checked.");
            CheckOdds(ctx, monsoon, "zero strengths");
            CheckOdds(ctx, coast, "zero strengths");
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
            SetTicks(ticks);
        }
    }

    [When("I select Gentle and turn seasonal rain off")]
    public static void SelectGentle(PickleContext ctx)
    {
        Settings.ApplyPreset(WeatherPreset.Gentle);
        Settings.SeasonalRain = false;
        ctx.Assert(Settings.Preset == WeatherPreset.Custom, "Editing Gentle should select Custom.");
    }

    [When("I enable Local Weather diagnostics")]
    public static async Task EnableDiagnostics(PickleContext ctx)
    {
        WeatherPreset previous = Settings.Preset;
        await ClickSetting(ctx, "LocalWeather_Diagnostics");
        ctx.Assert(Settings.Diagnostics && Settings.Preset == previous,
            $"Clicking the diagnostics checkbox should opt in and keep {previous}.");
    }

    [When("I disable the weather preview")]
    public static async Task DisablePreview(PickleContext ctx)
    {
        await ClickSetting(ctx, "LocalWeather_ShowWeatherPreview");
        ctx.Assert(!Settings.ShowWeatherPreview, "The preview must be off before testing Reset Display.");
    }

    [When("I scroll to the display reset")]
    public static Task ScrollToDisplayReset(PickleContext ctx) => ScrollSettings(ctx, 1000f);

    [When("I scroll to the top of the Local Weather settings")]
    public static Task ScrollToSettingsTop(PickleContext ctx) => ScrollSettings(ctx, 0f);

    private static async Task ScrollSettings(PickleContext ctx, float position)
    {
        object window = AccessTools.DeclaredField(typeof(LocalWeatherMod), "settingsWindow").GetValue(WeatherMod)!;
        AccessTools.DeclaredField(typeof(WeatherSettingsWindow), "scroll").SetValue(window, new Vector2(0f, position));
        await ctx.WaitFrames(3);
    }

    private static async Task ClickSetting(PickleContext ctx, string key)
    {
        var target = AccessTools.DeclaredMethod(typeof(Widgets), nameof(Widgets.CheckboxLabeled));
        Harmony capture = new("localweather.tests.settings-checkbox");
        capture.Patch(target, prefix: new HarmonyMethod(typeof(WeatherOddsSteps), nameof(ClickWeatherCheckbox)));
        try
        {
            await ctx.Click(key);
        }
        finally
        {
            capture.Unpatch(target, HarmonyPatchType.Prefix, capture.Id);
        }
    }

    private static void ClickWeatherCheckbox(Rect __0, string __1, ref bool __2)
    {
        string key;
        if (__1 == "LocalWeather_Diagnostics".Translate())
            key = "LocalWeather_Diagnostics";
        else if (__1 == "LocalWeather_ShowWeatherPreview".Translate())
            key = "LocalWeather_ShowWeatherPreview";
        else
            return;

        // Pickle sends its synthetic click through ButtonInvisible. Let the settings window
        // observe that change through the same ref bool as the game's draggable checkbox.
        PickleUI.Tag(key, __0);
        if (Widgets.ButtonInvisible(__0, doMouseoverSound: false))
            __2 = !__2;
    }

    [Then("the display reset turns diagnostics off and restores the preview")]
    public static void CheckDisplayReset(PickleContext ctx)
    {
        ctx.Assert(Settings.SeasonNotices && Settings.ShowWeatherPreview && !Settings.Diagnostics && Settings.Preset == WeatherPreset.Custom,
            "Reset Display should restore the preview and turn diagnostics off while keeping the other custom settings.");
    }

    [Then("the section reset restores only seasonal rain")]
    public static void CheckSectionReset(PickleContext ctx)
    {
        WeatherTuning expected = WeatherTuning.Gentle with
        {
            RainContrast = WeatherTuning.Balanced.RainContrast,
            MinimumRainFactor = WeatherTuning.Balanced.MinimumRainFactor,
            MaximumRainFactor = WeatherTuning.Balanced.MaximumRainFactor,
        };
        ctx.Assert(Settings.Preset == WeatherPreset.Custom && Settings.SeasonalRain && Settings.Tuning == expected,
            $"The rain reset should restore that section to Balanced and keep the other Gentle values. Got {Settings.Preset}, {Settings.Tuning}.");
    }

    [When("I select API only from the Local Weather preset menu")]
    public static void SelectApiOnly(PickleContext ctx)
    {
        FloatMenu menu = Find.WindowStack.FloatMenu;
        ctx.Require(menu != null, "The preset button should open a menu.");
        var options = (List<FloatMenuOption>)AccessTools.Field(typeof(FloatMenu), "options").GetValue(menu)!;
        ctx.Assert(options.Select(o => o.Label).SequenceEqual(new[]
        {
            "LocalWeather_PresetApiOnly".Translate().Resolve(),
            "LocalWeather_PresetGentle".Translate().Resolve(),
            "LocalWeather_PresetBalanced".Translate().Resolve(),
            "LocalWeather_PresetRealistic".Translate().Resolve(),
            "LocalWeather_PresetExtreme".Translate().Resolve(),
        }), "The preset menu should show all five choices in order.");
        Map map = Find.CurrentMap;
        var manager = map.weatherManager;
        var prior = (manager.curWeather, manager.curWeatherAge);
        options.Single(o => o.Label == "LocalWeather_PresetApiOnly".Translate().Resolve()).Chosen(false, menu);
        menu!.Close();
        ctx.Assert(prior == (manager.curWeather, manager.curWeatherAge), "Selecting the preset must leave the active weather and its age alone.");
    }

    [Then("API-only mode preserves observations and uses the game's odds")]
    public static void CheckApiOnly(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var capabilities = LocalWeatherAPI.Capabilities;
        const WeatherCapabilities gameplay = WeatherCapabilities.SeasonalRain | WeatherCapabilities.CoastalFog |
            WeatherCapabilities.DailyTemperature;
        ctx.Assert(Settings is { Preset: WeatherPreset.ApiOnly, Diagnostics: true } &&
            ReadSettingsFile() is { Preset: WeatherPreset.ApiOnly, Diagnostics: true } &&
            (capabilities.Active & gameplay) == 0 && (capabilities.Supported & gameplay) == gameplay,
            $"API-only should be recorded with neutral gameplay capabilities. Got {capabilities}.");
        ctx.Assert(LocalWeatherAPI.TryGetTileClimate(map.Tile, out TileClimate climate) && climate.Has(ClimateFields.MonsoonShare) &&
            LocalWeatherAPI.TryGetSeason(map.Tile, GenTicks.TicksAbs, out SeasonSample season) && season.HasSummerPhase && season.HasPotentialRainFactor &&
            LocalWeatherAPI.TryGetConditions(map, out Conditions now) && now.WeatherDefName == map.weatherManager.curWeather.defName &&
            LocalWeatherAPI.TryGetModifiers(map, WeatherDef.Named("Rain"), out Modifiers factors) &&
            factors is { WeatherEnabled: false, WeatherFactor: 1f, WeatherReason: FactorReason.FeatureOff,
                DailySwingEnabled: false, DailySwingFactor: 1f, DailySwingReason: FactorReason.FeatureOff },
            "API-only should retain geographic and live observations and report neutral applied factors.");
        ctx.Assert(!LocalWeatherAPI.TryGetTileClimate(RimWorld.Planet.PlanetTile.Invalid, out _) &&
            !LocalWeatherAPI.TryGetConditions(null, out _) && !LocalWeatherAPI.TryGetModifiers(null, WeatherDef.Named("Rain"), out _),
            "The public queries should reject invalid or missing game objects.");
        foreach (Map live in Find.Maps)
            CheckOdds(ctx, live, "API only");

        bool dev = Prefs.DevMode;
        try
        {
            Prefs.DevMode = true;
            ctx.Assert(!Settings.ShowWeatherPreview && LiveWeatherReadout.BuildTooltip(map)?.Contains("Summer phase:") == true,
                "API only should keep opted-in developer information with the player preview off.");
        }
        finally
        {
            Prefs.DevMode = dev;
        }
    }

    [Then("the reset restores Balanced on disk and in the live calculations")]
    public static void CheckReset(PickleContext ctx)
    {
        ctx.Assert(Settings is { Preset: WeatherPreset.Balanced, Diagnostics: false, SeasonNotices: true } &&
            ReadSettingsFile() is { Preset: WeatherPreset.Balanced, Diagnostics: false, SeasonNotices: true },
            "Reset All should restore Balanced with diagnostics off and closing the dialog should write it.");
        Map coast = Find.Maps.Single(IsCoast);
        ctx.Assert(Modifiers(ctx, coast, "Fog").WeatherFactor > 1f, "Reset should restore the normal coastal fog boost.");
        CheckOdds(ctx, coast, "after reset");
    }

    private static LocalWeatherSettings ReadSettingsText(string values)
    {
        File.WriteAllText(SettingsPath, $"""
            <SettingsBlock><ModSettings Class="PlanetsmithLocalWeather.LocalWeatherSettings">
            {values}
            </ModSettings></SettingsBlock>
            """);
        return ReadSettingsFile();
    }

    private static LocalWeatherSettings ReadSettingsFile() =>
        LoadedModManager.ReadModSettings<LocalWeatherSettings>(WeatherMod.Content.FolderName, WeatherMod.GetType().Name);
}
