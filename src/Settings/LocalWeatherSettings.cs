using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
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

    /// <summary>
    /// The player's choice to have regional wind, saved under its own key. Presets, resets and reloads never change
    /// it, so an existing installation is never opted in. Off unless <see cref="DecideFirstRun"/> finds a fresh one.
    /// </summary>
    internal bool RegionalWind;

    /// <summary>Strength k of the regional wind factor, in [0, 0.30]. Named presets set it; the slider makes Custom.</summary>
    internal float WindStrength { get; private set; } = PresetWindStrength(WeatherPreset.Balanced);

    /// <summary>The strength the wind hook should use, before API-only and session overrides.</summary>
    internal float EffectiveWindStrength => RegionalWind ? WindStrength : 0f;

    /// <summary>True once a settings file has been read, even one with missing keys.</summary>
    internal bool LoadedFromFile { get; private set; }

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
                WindStrength == PresetWindStrength(preset) &&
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
        // A file without this key predates regional wind, so it belongs to an existing installation: keep wind off.
        Scribe_Values.Look(ref RegionalWind, "regionalWind", false, forceSave: true);
        float windStrength = Strength(WindStrength, "windStrength", PresetWindStrength(WeatherPreset.Balanced));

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

        LoadedFromFile = true;
        Tuning = tuning.Normalize();
        WindStrength = NormalizeWind(windStrength);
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
        WindStrength = PresetWindStrength(selection);
        SeasonalRain = CoastalFog = DailyTemperature = ShowWeatherPreview = selection != WeatherPreset.ApiOnly;
        ProtectLargeFires = ProtectDroughts = true;
        // RegionalWind is the player's separate opt-in and stays as it was.
    }

    /// <summary>Back to Balanced. Leaves the regional wind opt-in alone, so a reset cannot opt anyone in.</summary>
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

    internal void SetWindStrength(float strength)
    {
        strength = NormalizeWind(strength);
        if (WindStrength == strength)
            return;

        WindStrength = strength;
        MarkCustom();
    }

    internal static float NormalizeWind(float strength) =>
        float.IsFinite(strength) ? Math.Clamp(strength, 0f, PlanetsmithLocalWeather.RegionalWind.MaximumStrength)
            : PresetWindStrength(WeatherPreset.Balanced);

    /// <summary>Gate A ladder: Gentle 5%, Balanced 10%, Realistic 20%, Extreme 30%. API-only has none.</summary>
    internal static float PresetWindStrength(WeatherPreset selection) => selection switch
    {
        WeatherPreset.ApiOnly => 0f,
        WeatherPreset.Gentle => 0.05f,
        WeatherPreset.Realistic => 0.20f,
        WeatherPreset.Extreme => 0.30f,
        _ => 0.10f,
    };

    /// <summary>How this installation was classified the first time it ran without a readable settings file.</summary>
    internal enum FirstRun
    {
        /// <summary>A settings file was read. Nothing to decide.</summary>
        Loaded,
        /// <summary>No settings file and no save lists Local Weather: regional wind on.</summary>
        Fresh,
        /// <summary>No settings file, but a save lists Local Weather: an existing installation, wind off.</summary>
        ExistingSaves,
        /// <summary>A settings file exists but could not be read, or the check failed: wind off.</summary>
        Unknown,
    }

    /// <summary>
    /// Owner's rule, 17 December 2026: an installation is fresh only when it has no settings file and no save in the
    /// saves folder lists Local Weather. RimWorld writes the settings file only when the player closes the mod's
    /// settings, so a missing file alone cannot tell a new player from one who never opened them. Anything
    /// unclear keeps wind off. The caller writes the file afterwards, so the choice is decided only once.
    /// </summary>
    internal FirstRun DecideFirstRun(string settingsPath, string savesFolder, string packageId)
    {
        if (LoadedFromFile)
            return FirstRun.Loaded;

        FirstRun result;
        try
        {
            result = File.Exists(settingsPath) ? FirstRun.Unknown
                : AnySaveLists(savesFolder, packageId) ? FirstRun.ExistingSaves : FirstRun.Fresh;
        }
        catch (Exception)
        {
            result = FirstRun.Unknown;
        }
        RegionalWind = result == FirstRun.Fresh;
        return result;
    }

    /// <summary>Reads each save's header up to the end of its mod list. Exact package ID, with or without _steam.</summary>
    internal static bool AnySaveLists(string savesFolder, string packageId)
    {
        if (!Directory.Exists(savesFolder))
            return false;

        // The game adds _steam to a Workshop copy's ID when a local copy is also installed. Match either form.
        if (packageId.EndsWith("_steam", StringComparison.OrdinalIgnoreCase))
            packageId = packageId[..^"_steam".Length];
        Regex listed = new("<li>\\s*" + Regex.Escape(packageId) + "(_steam)?\\s*</li>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        char[] buffer = new char[8192];
        foreach (string path in Directory.EnumerateFiles(savesFolder, "*.rws", SearchOption.TopDirectoryOnly))
        {
            using StreamReader reader = new(path);
            System.Text.StringBuilder header = new();
            // The mod list comes first in the header. Stop at its end, or after 1 MB for a list of thousands of mods.
            while (header.Length < 1 << 20)
            {
                int read = reader.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                    break;
                header.Append(buffer, 0, read);
                // Look at the new text plus a little before it, in case the closing tag spans two reads.
                int from = Math.Max(0, header.Length - read - 16);
                if (header.ToString(from, header.Length - from).Contains("</modIds>", StringComparison.Ordinal))
                    break;
            }
            string text = header.ToString();
            int listEnd = text.IndexOf("</modIds>", StringComparison.Ordinal);
            if (listed.IsMatch(listEnd >= 0 ? text[..listEnd] : text))
                return true;
        }
        return false;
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
