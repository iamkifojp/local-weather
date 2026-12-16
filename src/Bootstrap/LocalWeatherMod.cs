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
        Harmony harmony = new("iamkifojp.planetsmithlocalweather");
        TileClimateInspector.Install(harmony);
        WeatherOddsPatch.Install(harmony);
        LandingTemperature.Install();
        SeasonNotice.Install(harmony);
        TemperatureSwingPatch.Install(harmony);
        WindSpeedPatch.Install(harmony);
        LiveWeatherReadoutPatch.Install(harmony);
        IncompatibleMods.Install(harmony);
        Log.Message("[Planetsmith Local Weather] Initialized.");
    }

    public override string SettingsCategory() => Content.Name;

    public override void DoSettingsWindowContents(Rect inRect) => settingsWindow.Draw(inRect, Settings);
}
