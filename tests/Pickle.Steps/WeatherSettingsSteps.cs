using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorks.Pickle;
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
            foreach (WeatherPreset preset in new[]
            {
                WeatherPreset.Balanced, WeatherPreset.Gentle, WeatherPreset.Realistic, WeatherPreset.Extreme, WeatherPreset.ApiOnly
            })
            {
                Settings.ApplyPreset(preset);
                WeatherMod.WriteSettings();
                LocalWeatherSettings read = ReadSettingsFile();
                ctx.Assert(read.Preset == preset && read.Tuning == Settings.Tuning, $"Round-trip {preset}: got {read.Preset}, {read.Tuning}.");
            }

            LocalWeatherSettings legacy = ReadSettingsText("""
                <seasonalRain>False</seasonalRain>
                <protectDroughts>False</protectDroughts>
                <showWeatherPreview>False</showWeatherPreview>
                """);
            ctx.Assert(legacy is { Preset: WeatherPreset.Custom, SeasonalRain: false, CoastalFog: true,
                DailyTemperature: true, ProtectLargeFires: true, ProtectDroughts: false,
                ShowWeatherPreview: false, Diagnostics: true } && legacy.Tuning == WeatherTuning.Balanced,
                $"Legacy opt-outs should survive with the old Balanced strength. Got {legacy.Preset}, {legacy.Tuning}.");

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
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
            WeatherMod.WriteSettings();
        }
    }

    [Then("presets and zero custom strengths reach the live calculations")]
    public static void CheckTuning(PickleContext ctx)
    {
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
        ctx.Assert(Settings.Preset == WeatherPreset.ApiOnly && ReadSettingsFile().Preset == WeatherPreset.ApiOnly &&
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
            ctx.Assert(LiveWeatherReadout.BuildTooltip(map) == null && !Settings.ShowWeatherPreview && !Settings.Diagnostics,
                "API only should suppress player and developer weather readouts.");
        }
        finally
        {
            Prefs.DevMode = dev;
        }
    }

    [Then("the reset restores Balanced on disk and in the live calculations")]
    public static void CheckReset(PickleContext ctx)
    {
        ctx.Assert(Settings.Preset == WeatherPreset.Balanced && ReadSettingsFile().Preset == WeatherPreset.Balanced,
            "The reset button should restore Balanced and closing the dialog should write it.");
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
