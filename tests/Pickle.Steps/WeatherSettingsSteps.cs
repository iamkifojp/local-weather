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
            foreach (WeatherPreset preset in new[] { WeatherPreset.Balanced, WeatherPreset.Gentle, WeatherPreset.ApiOnly })
            {
                Settings.ApplyPreset(preset);
                WeatherMod.WriteSettings();
                LocalWeatherSettings read = ReadSettingsFile();
                ctx.Assert(read.Preset == preset && read.Tuning == Settings.Tuning, $"Round-trip {preset}: got {read.Preset}, {read.Tuning}.");
            }

            File.WriteAllText(SettingsPath, """
                <SettingsBlock><ModSettings Class="PlanetsmithLocalWeather.LocalWeatherSettings">
                  <seasonalRain>False</seasonalRain>
                  <protectDroughts>False</protectDroughts>
                  <showWeatherPreview>False</showWeatherPreview>
                </ModSettings></SettingsBlock>
                """);
            LocalWeatherSettings legacy = ReadSettingsFile();
            ctx.Assert(legacy is { Preset: WeatherPreset.Custom, SeasonalRain: false, CoastalFog: true,
                DailyTemperature: true, ProtectLargeFires: true, ProtectDroughts: false,
                ShowWeatherPreview: false, Diagnostics: true } && legacy.Tuning == WeatherTuning.Balanced,
                $"Legacy opt-outs should survive with the old Balanced strength. Got {legacy.Preset}, {legacy.Tuning}.");

            Settings.ApplyPreset(WeatherPreset.Gentle);
            Settings.SetTuning(WeatherTuning.Gentle with { RainContrast = 0f, MaximumFogBoost = 0f, SwingIntensity = 0f });
            Settings.Diagnostics = false;
            WeatherMod.WriteSettings();
            LocalWeatherSettings custom = ReadSettingsFile();
            ctx.Assert(custom.Preset == WeatherPreset.Custom && !custom.Diagnostics && custom.Tuning == Settings.Tuning,
                $"Custom strengths, including zero, should survive round-trip. Got {custom.Preset}, {custom.Tuning}.");
        }
        finally
        {
            Settings.ApplyPreset(WeatherPreset.Balanced);
            WeatherMod.WriteSettings();
        }
    }

    [Then("Gentle and zero custom strengths reach the live calculations")]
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
            Settings.ApplyPreset(WeatherPreset.Gentle);
            float gentleRain = Modifiers(ctx, monsoon, "Rain").WeatherFactor;
            float gentleFog = Modifiers(ctx, coast, "Fog").WeatherFactor;
            ctx.Assert(gentleRain > 1f && gentleRain < balancedRain && gentleFog > 1f && gentleFog < balancedFog,
                $"Expected smaller changes on Gentle. Rain {gentleRain} vs {balancedRain}, fog {gentleFog} vs {balancedFog}.");
            CheckOdds(ctx, monsoon, "Gentle");
            CheckOdds(ctx, coast, "Gentle");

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
        ctx.Assert(options.Select(o => o.Label).ToHashSet().SetEquals(new[]
        {
            "LocalWeather_PresetApiOnly".Translate().Resolve(),
            "LocalWeather_PresetGentle".Translate().Resolve(),
            "LocalWeather_PresetBalanced".Translate().Resolve(),
        }), "The preset menu should show the three available choices.");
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

    private static LocalWeatherSettings ReadSettingsFile() =>
        LoadedModManager.ReadModSettings<LocalWeatherSettings>(WeatherMod.Content.FolderName, WeatherMod.GetType().Name);
}
