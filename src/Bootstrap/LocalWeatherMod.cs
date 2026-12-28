// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class LocalWeatherMod : Mod
{
    private readonly WeatherSettingsWindow settingsWindow = new();

    internal static LocalWeatherSettings Settings { get; private set; } = new();

    public LocalWeatherMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<LocalWeatherSettings>();
        DecideRegionalWind(content);
        Harmony harmony = new("iamkifojp.localweather");
        TileClimateInspector.Install(harmony);
        WeatherOddsPatch.Install(harmony);
        LandingTemperature.Install();
        SeasonNotice.Install(harmony);
        TemperatureSwingPatch.Install(harmony);
        TemperatureExtremesPatch.Install(harmony);
        WildAnimalTemperaturePatch.Install(harmony);
        WindSpeedPatch.Install(harmony);
        StormStagePatch.Install(harmony);
        TorrentialLetterPatch.Install(harmony);
        StormSkyPatch.Install(harmony);
        RiverFloodPatch.Install(harmony);
        TyphoonMapPatch.Install(harmony);
        TornadoPatch.Install(harmony);
        LiveWeatherReadoutPatch.Install(harmony);
        GameReadyPatch.Install(harmony);
        IncompatibleMods.Install(harmony);
        Log.Message("[Local Weather] Initialized.");
    }

    /// <summary>
    /// Decides regional wind once, on the first run without a readable settings file, then writes the file so the
    /// choice is on record and later versions never have to guess.
    /// </summary>
    private void DecideRegionalWind(ModContentPack content)
    {
        if (Settings.LoadedFromFile)
            return;

        // The game's own settings file name (LoadedModManager.GetSettingsFilename).
        string settingsPath = Path.Combine(GenFilePaths.ConfigFolderPath,
            GenText.SanitizeFilename($"Mod_{content.FolderName}_{GetType().Name}.xml"));
        LocalWeatherSettings.FirstRun result = Settings.DecideFirstRun(
            settingsPath, GenFilePaths.SavedGamesFolderPath, content.PackageId);
        Log.Message($"[Local Weather] First run: {result}. Regional wind is {(Settings.RegionalWind ? "on" : "off")}.");
        if (result == LocalWeatherSettings.FirstRun.Unknown)
            return; // Leave an unreadable file for the player to inspect. Wind stays off and nothing is written.

        try
        {
            WriteSettings();
        }
        catch (Exception exception)
        {
            Log.Warning($"[Local Weather] Could not record the regional wind choice. {exception.Message}");
        }
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        SiteFilters.SettingsChanged();
        LiveAtmosphere.SettingsChanged();
    }

    public override string SettingsCategory() => Content.Name;

    public override void DoSettingsWindowContents(Rect inRect) => settingsWindow.Draw(inRect, Settings);
}
