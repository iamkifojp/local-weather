using System;
using System.Globalization;
using Verse;

namespace PlanetsmithLocalWeather;

internal enum WeatherPreset
{
    Balanced,
    Gentle,
    Realistic,
    Extreme,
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
    internal bool Diagnostics;
    internal bool SeasonNotices = true;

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
                ShowWeatherPreview == enabled && ProtectLargeFires && ProtectDroughts
                ? preset : WeatherPreset.Custom;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        // Write every value, so changing a default later cannot alter a player's Custom settings.
        Scribe_Values.Look(ref SeasonalRain, "seasonalRain", true, forceSave: true);
        Scribe_Values.Look(ref CoastalFog, "coastalFog", true, forceSave: true);
        Scribe_Values.Look(ref DailyTemperature, "dailyTemperature", true, forceSave: true);
        Scribe_Values.Look(ref ProtectLargeFires, "protectLargeFires", true, forceSave: true);
        Scribe_Values.Look(ref ProtectDroughts, "protectDroughts", true, forceSave: true);
        Scribe_Values.Look(ref ShowWeatherPreview, "showWeatherPreview", true, forceSave: true);
        Scribe_Values.Look(ref SeasonNotices, "seasonNotices", true, forceSave: true);
        // The old key recorded the previous default even when the player had never opted in.
        Scribe_Values.Look(ref Diagnostics, "developerDiagnostics", false, forceSave: true);

        string? presetName = Preset.ToString();
        Scribe_Values.Look(ref presetName, "preset", null, forceSave: true);
        WeatherTuning defaults = WeatherTuning.Balanced;
        WeatherTuning tuning = new(
            Strength(Tuning.RainContrast, "rainContrast", defaults.RainContrast),
            Strength(Tuning.MinimumRainFactor, "minimumRainFactor", defaults.MinimumRainFactor),
            Strength(Tuning.MaximumRainFactor, "maximumRainFactor", defaults.MaximumRainFactor),
            Strength(Tuning.MaximumFogBoost, "maximumFogBoost", defaults.MaximumFogBoost),
            Strength(Tuning.SwingIntensity, "swingIntensity", defaults.SwingIntensity),
            Strength(Tuning.MinimumSwingFactor, "minimumSwingFactor", defaults.MinimumSwingFactor),
            Strength(Tuning.MaximumSwingFactor, "maximumSwingFactor", defaults.MaximumSwingFactor));

        if (Scribe.mode != LoadSaveMode.LoadingVars)
            return;

        Tuning = tuning.Normalize();
        if (presetName == null)
        {
            // Older files have no preset name if they hold Balanced or only the original toggles.
            preset = WeatherPreset.Balanced;
            preset = Preset;
        }
        else if (Enum.TryParse(presetName, out WeatherPreset parsed) && Enum.IsDefined(parsed) && parsed != WeatherPreset.Custom)
        {
            // A named preset means its current values, including settings added since the file was written.
            ApplyPreset(parsed);
        }
        else
        {
            preset = WeatherPreset.Custom;
        }
    }

    /// <summary>Reads as text because the game turns an unreadable number into 0, which would switch a feature off.</summary>
    private static float Strength(float value, string label, float fallback)
    {
        string? text = value.ToString("G9", CultureInfo.InvariantCulture);
        Scribe_Values.Look(ref text, label, null, forceSave: true);
        if (Scribe.mode != LoadSaveMode.LoadingVars)
            return value;
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ? parsed : fallback;
    }

    internal void ApplyPreset(WeatherPreset selection)
    {
        if (selection == WeatherPreset.Custom)
            return;

        preset = selection;
        Tuning = PresetTuning(selection);
        SeasonalRain = CoastalFog = DailyTemperature = ShowWeatherPreview = selection != WeatherPreset.ApiOnly;
        ProtectLargeFires = ProtectDroughts = true;
    }

    internal void ResetAll()
    {
        ApplyPreset(WeatherPreset.Balanced);
        SeasonNotices = true;
        Diagnostics = false;
    }

    internal void ResetDisplay()
    {
        if (!ShowWeatherPreview)
        {
            ShowWeatherPreview = true;
            MarkCustom();
        }
        SeasonNotices = true;
        Diagnostics = false;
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
        WeatherPreset.Realistic => WeatherTuning.Realistic,
        WeatherPreset.Extreme => WeatherTuning.Extreme,
        _ => WeatherTuning.Balanced,
    };
}
