// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;
using System.Xml;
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
    // Keep the player's preference across presets. API-only temporarily bypasses the filter.
    internal bool WildlifeTemperature = true;
    internal bool ProtectLargeFires = true;
    internal bool ProtectDroughts = true;
    internal bool ShowWeatherPreview = true;
    internal bool Diagnostics;
    internal bool SeasonNotices = true;

    // Storms and temperature extremes. Owner decision, 19 December 2026: on for everyone, updated installations and
    // Custom included, so a missing key reads as on. Presets leave them alone and API only bypasses them all.
    internal bool RegionalStorms = true;
    internal bool Typhoons = true;
    internal WindDamageMode TyphoonDamage = WindDamageMode.Balanced;
    internal bool Tornadoes = true;
    internal bool StormWind = true;
    internal bool StormColours = true;
    internal bool StormDimming = true;
    internal bool HeavyThunderRain = true;
    internal bool StormFloods = true;
    internal bool FloodSeasons = true;
    internal bool TemperatureVariation = true;
    internal bool IncidentStrength = true;

    /// <summary>
    /// Whether new games start with 1.2 weather. Presets and resets leave it alone. On by default, also for a file
    /// without the key. Saves carry their own choice, and one without it stays on 1.1.
    /// </summary>
    internal bool NewWeather = true;
    /// <summary>How many typhoons new games have and how strong they are. Each save then keeps its own.</summary>
    internal TyphoonDial NewTyphoons = TyphoonDial.Normal;
    /// <summary>True once an existing player has been told about 1.2. New players are never told.</summary>
    internal bool ToldOfNewWeather;
    internal TurbineMode TurbineDirection = TurbineMode.Balanced;
    internal TurbineMode TurbineSpeed = TurbineMode.Balanced;
    // Unset (NaN) keeps the 1.2 Sky HUD docked at the default top-right corner.
    internal float SkyHudX = float.NaN;
    internal float SkyHudY = float.NaN;
    internal bool HasCustomSkyHudPosition => float.IsFinite(SkyHudX) && float.IsFinite(SkyHudY);
    internal const float SkyHudSmallest = .6f, SkyHudLargest = 1.5f;
    // Unset (NaN) lets the HUD choose: smaller on small screens such as the Steam Deck.
    internal float SkyHudSize = float.NaN;
    // The new weather's moving shadows on the ground. Overcast days are dull either way.
    internal bool ShowCloudShadows = true;
    /// <summary>How solid the new weather's clouds are on the world map. 0 hides them.</summary>
    internal float CloudOpacity = 1f;
    internal void ResetSkyHudPosition() => (SkyHudX, SkyHudY) = (float.NaN, float.NaN);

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

    /// <summary>Cheap enough for every tick: the full comparison runs only while API only is selected.</summary>
    internal bool IsApiOnly => preset == WeatherPreset.ApiOnly && Preset == WeatherPreset.ApiOnly;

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
        Scribe_Values.Look(ref WildlifeTemperature, "wildlifeTemperature", true, forceSave: true);
        Scribe_Values.Look(ref ProtectLargeFires, "protectLargeFires", true, forceSave: true);
        Scribe_Values.Look(ref ProtectDroughts, "protectDroughts", true, forceSave: true);
        Scribe_Values.Look(ref ShowWeatherPreview, "showWeatherPreview", true, forceSave: true);
        Scribe_Values.Look(ref SeasonNotices, "seasonNotices", true, forceSave: true);
        Scribe_Values.Look(ref RegionalStorms, "regionalStorms", true, forceSave: true);
        Scribe_Values.Look(ref Typhoons, "typhoons", true, forceSave: true);
        string? damage = TyphoonDamage.ToString();
        Scribe_Values.Look(ref damage, "typhoonWindDamage", "Balanced", forceSave: true);
        TyphoonDamage = Enum.TryParse(damage, out WindDamageMode parsedDamage) && Enum.IsDefined(parsedDamage)
            ? parsedDamage : WindDamageMode.Balanced;
        Scribe_Values.Look(ref Tornadoes, "tornadoes", true, forceSave: true);
        Scribe_Values.Look(ref StormWind, "stormWind", true, forceSave: true);
        Scribe_Values.Look(ref StormColours, "stormColours", true, forceSave: true);
        Scribe_Values.Look(ref StormDimming, "stormDimming", true, forceSave: true);
        Scribe_Values.Look(ref HeavyThunderRain, "heavyThunderRain", true, forceSave: true);
        Scribe_Values.Look(ref StormFloods, "stormFloods", true, forceSave: true);
        Scribe_Values.Look(ref FloodSeasons, "floodSeasons", true, forceSave: true);
        Scribe_Values.Look(ref TemperatureVariation, "temperatureVariation", true, forceSave: true);
        Scribe_Values.Look(ref IncidentStrength, "incidentStrength", true, forceSave: true);
        // The old key recorded the previous default even when the player had never opted in.
        Scribe_Values.Look(ref Diagnostics, "developerDiagnostics", false, forceSave: true);
        // A file without this key predates regional wind, so it belongs to an existing installation: keep wind off.
        Scribe_Values.Look(ref RegionalWind, "regionalWind", false, forceSave: true);
        Scribe_Values.Look(ref NewWeather, "newWeather", true, forceSave: true);
        string? newTyphoons = NewTyphoons.ToString();
        Scribe_Values.Look(ref newTyphoons, "newTyphoons", null, forceSave: true);
        NewTyphoons = TyphoonDial.Read(newTyphoons) ?? TyphoonDial.Normal;
        // Existing turbinePower selections controlled direction only.
        TurbineDirection = TurbineSetting("turbinePower", TurbineDirection, TurbineMode.Balanced);
        TurbineSpeed = TurbineSetting("turbineSpeed", TurbineSpeed, TurbineMode.Balanced);
        Scribe_Values.Look(ref ToldOfNewWeather, "toldOfNewWeather", false, forceSave: true);
        Scribe_Values.Look(ref ShowCloudShadows, "showCloudShadows", true, forceSave: true);
        CloudOpacity = Strength(CloudOpacity, "cloudOpacity", 1f);
        CloudOpacity = float.IsFinite(CloudOpacity) ? Math.Clamp(CloudOpacity, 0f, 1f) : 1f;
        SkyHudX = OptionalCoordinate(SkyHudX, "skyHudX");
        SkyHudY = OptionalCoordinate(SkyHudY, "skyHudY");
        SkyHudSize = OptionalCoordinate(SkyHudSize, "skyHudSize");
        if (float.IsFinite(SkyHudSize))
            SkyHudSize = Math.Clamp(SkyHudSize, SkyHudSmallest, SkyHudLargest);

        static TurbineMode TurbineSetting(string key, TurbineMode value, TurbineMode fallback)
        {
            string? name = value.ToString();
            Scribe_Values.Look(ref name, key, fallback.ToString(), forceSave: true);
            return Enum.TryParse(name, out TurbineMode mode) && Enum.IsDefined(mode) ? mode : fallback;
        }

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

    private static float OptionalCoordinate(float value, string label)
    {
        string? text = float.IsFinite(value) ? value.ToString("G9", CultureInfo.InvariantCulture) : "";
        Scribe_Values.Look(ref text, label, "", forceSave: true);
        if (Scribe.mode != LoadSaveMode.LoadingVars)
            return value;
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && float.IsFinite(parsed)
            ? Math.Clamp(parsed, -10000f, 10000f)
            : float.NaN;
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
        WildlifeTemperature = true;
        ResetStorms();
        TemperatureVariation = IncidentStrength = true;
        Diagnostics = false;
        ResetDisplay();
    }

    /// <summary>Storms and floods back on. The preset stays as it is.</summary>
    internal void ResetStorms()
    {
        TyphoonDamage = WindDamageMode.Balanced;
        RegionalStorms = Typhoons = Tornadoes = StormWind = StormColours = StormDimming = HeavyThunderRain =
            StormFloods = FloodSeasons = true;
    }

    internal void ResetDisplay()
    {
        if (IsApiOnly)
            return;
        if (!ShowWeatherPreview)
        {
            ShowWeatherPreview = true;
            MarkCustom();
        }
        SeasonNotices = true;
        ResetSkyHudPosition();
        SkyHudSize = float.NaN;
        ShowCloudShadows = true;
        CloudOpacity = 1f;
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
        /// <summary>A settings file exists but could not be read, a save's mod list could not be read in full, or the check failed: wind off.</summary>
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
            result = File.Exists(settingsPath) ? FirstRun.Unknown : ScanSaves(savesFolder, packageId) switch
            {
                SaveScan.Listed => FirstRun.ExistingSaves,
                SaveScan.NotListed => FirstRun.Fresh,
                _ => FirstRun.Unknown,
            };
        }
        catch (Exception)
        {
            result = FirstRun.Unknown;
        }
        RegionalWind = result == FirstRun.Fresh;
        // An unreadable file is left alone, and telling the player would write over it.
        ToldOfNewWeather = result is FirstRun.Fresh or FirstRun.Unknown;
        return result;
    }

    internal enum SaveScan
    {
        /// <summary>Every save's mod list was read in full and none lists the mod.</summary>
        NotListed,
        /// <summary>At least one save lists the mod.</summary>
        Listed,
        /// <summary>No save lists the mod, but at least one mod list could not be read in full.</summary>
        Incomplete,
    }

    /// <summary>
    /// Reads each save's &lt;meta&gt;&lt;modIds&gt; list as XML, stopping at its end, and compares each entry's
    /// text with the package ID, with or without the game's _steam suffix. Absence counts only when every list was
    /// read to its closing tag: a truncated, malformed or missing list makes the result Incomplete.
    /// </summary>
    internal static SaveScan ScanSaves(string savesFolder, string packageId)
    {
        if (!Directory.Exists(savesFolder))
            return SaveScan.NotListed;

        packageId = WithoutSteamSuffix(packageId.Trim());
        bool incomplete = false;
        foreach (string path in Directory.EnumerateFiles(savesFolder, "*.rws", SearchOption.TopDirectoryOnly))
        {
            switch (ReadModList(path, packageId))
            {
                case SaveScan.Listed:
                    return SaveScan.Listed;
                case SaveScan.Incomplete:
                    incomplete = true;
                    break;
            }
        }
        return incomplete ? SaveScan.Incomplete : SaveScan.NotListed;
    }

    private static SaveScan ReadModList(string path, string packageId)
    {
        XmlReaderSettings options = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true,
        };
        try
        {
            using XmlReader reader = XmlReader.Create(path, options);
            // savegame > meta > modIds, the first element of each in the game's header.
            if (!reader.ReadToFollowing("savegame") || !reader.ReadToDescendant("meta") ||
                !reader.ReadToDescendant("modIds"))
                return SaveScan.Incomplete;
            if (reader.IsEmptyElement)
                return SaveScan.NotListed;

            int depth = reader.Depth;
            reader.Read();
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                    return SaveScan.NotListed; // The whole list was read.
                if (reader.NodeType == XmlNodeType.Element && reader.Depth == depth + 1 && reader.Name == "li")
                {
                    // Leaves the reader on the following node, so the loop must not read past it.
                    string id = reader.ReadElementContentAsString();
                    if (string.Equals(WithoutSteamSuffix(id.Trim()), packageId, StringComparison.OrdinalIgnoreCase))
                        return SaveScan.Listed;
                    continue;
                }
                reader.Read();
            }
            return SaveScan.Incomplete; // The file ended inside the list.
        }
        catch (Exception)
        {
            return SaveScan.Incomplete;
        }
    }

    private static string WithoutSteamSuffix(string id) =>
        id.EndsWith("_steam", StringComparison.OrdinalIgnoreCase) ? id[..^"_steam".Length] : id;

    private static WeatherTuning PresetTuning(WeatherPreset selection) => selection switch
    {
        WeatherPreset.ApiOnly => WeatherTuning.ApiOnly,
        WeatherPreset.Gentle => WeatherTuning.Gentle,
        WeatherPreset.Realistic => WeatherTuning.Realistic,
        WeatherPreset.Extreme => WeatherTuning.Extreme,
        _ => WeatherTuning.Balanced,
    };
}
