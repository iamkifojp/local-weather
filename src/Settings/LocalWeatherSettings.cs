using System;
using Verse;

namespace PlanetsmithLocalWeather;

internal enum WeatherPreset
{
    Balanced,
    Gentle,
    ApiOnly,
    Custom,
}

/// <summary>Player preferences, shared by every save. Nothing here rerolls the current weather.</summary>
internal sealed class LocalWeatherSettings : ModSettings
{
    private WeatherPreset preset = WeatherPreset.Balanced;

    internal bool SeasonalRain = true;
    internal bool CoastalFog = true;
    internal bool DailyTemperature = true;
    internal bool ProtectLargeFires = true;
    internal bool ProtectDroughts = true;
    internal bool ShowWeatherPreview = true;
    internal bool Diagnostics = true;

    internal WeatherTuning Tuning { get; private set; } = WeatherTuning.Balanced;
    internal bool RainActive => SeasonalRain && Tuning.RainContrast > 0f &&
        (Tuning.MinimumRainFactor < 1f || Tuning.MaximumRainFactor > 1f);
    internal bool FogActive => CoastalFog && Tuning.MaximumFogBoost > 0f;
    internal bool SwingActive => DailyTemperature && Tuning.SwingIntensity > 0f &&
        (Tuning.MinimumSwingFactor < 1f || Tuning.MaximumSwingFactor > 1f);

    internal WeatherPreset Preset
    {
        get
        {
            bool enabled = preset != WeatherPreset.ApiOnly;
            return preset != WeatherPreset.Custom && Tuning == PresetTuning(preset) &&
                SeasonalRain == enabled && CoastalFog == enabled && DailyTemperature == enabled &&
                ShowWeatherPreview == enabled && Diagnostics == enabled && ProtectLargeFires && ProtectDroughts
                ? preset : WeatherPreset.Custom;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref SeasonalRain, "seasonalRain", true);
        Scribe_Values.Look(ref CoastalFog, "coastalFog", true);
        Scribe_Values.Look(ref DailyTemperature, "dailyTemperature", true);
        Scribe_Values.Look(ref ProtectLargeFires, "protectLargeFires", true);
        Scribe_Values.Look(ref ProtectDroughts, "protectDroughts", true);
        Scribe_Values.Look(ref ShowWeatherPreview, "showWeatherPreview", true);
        Scribe_Values.Look(ref Diagnostics, "diagnostics", true);

        // Older files only contain the original toggles. Their strengths were always Balanced.
        string presetName = Preset.ToString();
        Scribe_Values.Look(ref presetName, "preset", nameof(WeatherPreset.Balanced));
        WeatherTuning defaults = WeatherTuning.Balanced;
        var (contrast, rainMin, rainMax, fog, swing, swingMin, swingMax) = Tuning;
        Scribe_Values.Look(ref contrast, "rainContrast", defaults.RainContrast);
        Scribe_Values.Look(ref rainMin, "minimumRainFactor", defaults.MinimumRainFactor);
        Scribe_Values.Look(ref rainMax, "maximumRainFactor", defaults.MaximumRainFactor);
        Scribe_Values.Look(ref fog, "maximumFogBoost", defaults.MaximumFogBoost);
        Scribe_Values.Look(ref swing, "swingIntensity", defaults.SwingIntensity);
        Scribe_Values.Look(ref swingMin, "minimumSwingFactor", defaults.MinimumSwingFactor);
        Scribe_Values.Look(ref swingMax, "maximumSwingFactor", defaults.MaximumSwingFactor);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Tuning = new WeatherTuning(contrast, rainMin, rainMax, fog, swing, swingMin, swingMax).Normalize();
            preset = Enum.TryParse(presetName, out WeatherPreset parsed) && Enum.IsDefined(parsed) ? parsed : WeatherPreset.Custom;
            preset = Preset;
        }
    }

    internal void ApplyPreset(WeatherPreset selection)
    {
        if (selection == WeatherPreset.Custom)
            return;

        preset = selection;
        Tuning = PresetTuning(selection);
        SeasonalRain = CoastalFog = DailyTemperature = ShowWeatherPreview = Diagnostics = selection != WeatherPreset.ApiOnly;
        ProtectLargeFires = ProtectDroughts = true;
    }

    internal void MarkCustom() => preset = WeatherPreset.Custom;

    internal void SetTuning(WeatherTuning tuning)
    {
        tuning = tuning.Normalize();
        if (Tuning == tuning)
            return;

        Tuning = tuning;
        MarkCustom();
    }

    private static WeatherTuning PresetTuning(WeatherPreset selection) => selection switch
    {
        WeatherPreset.ApiOnly => WeatherTuning.ApiOnly,
        WeatherPreset.Gentle => WeatherTuning.Gentle,
        _ => WeatherTuning.Balanced,
    };
}
