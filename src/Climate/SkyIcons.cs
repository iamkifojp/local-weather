// SPDX-License-Identifier: GPL-3.0-or-later

namespace PlanetsmithLocalWeather;

internal enum SkyMark : byte { None, LessGood, LessBad, MoreBad, ExtremeBad }

/// <summary>One of the shared weather icons and the arrow on its corner.</summary>
internal readonly record struct SkyIcon(string Name, SkyMark Mark = SkyMark.None);

/// <summary>What the Sky HUD draws in its boxes. Pure rules and constant names, so nothing is allocated.</summary>
internal static class SkyIcons
{
    internal const float HotC = 30f, FreezingC = 0f;

    private static readonly string[] compass = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    internal static SkyIcon Wind(in SkyReadout sky) => sky.WindOctant is < 0 or > 7 ? new("calm") : new(compass[sky.WindOctant], sky.WindStrengthKey switch
    {
        "LocalWeather_SkyWindLight" => SkyMark.LessGood,
        "LocalWeather_SkyWindStrong" => SkyMark.MoreBad,
        "LocalWeather_SkyWindVeryStrong" => SkyMark.ExtremeBad,
        _ => SkyMark.None,
    });

    /// <summary>The cloud layer, or null for a clear sky.</summary>
    /// <param name="hidden">Rain or snow hides the sun and moon that are drawn beside cumulus.</param>
    internal static string? Cloud(CloudType type, bool night, bool hidden = false) => type switch
    {
        CloudType.Cirrus => "cloud-cirrus",
        CloudType.Cirrocumulus => "cloud-cirrocumulus",
        CloudType.Cirrostratus => night ? "cloud-cirrostratus-night" : "cloud-cirrostratus",
        CloudType.Altocumulus => "cloud-altocumulus",
        CloudType.Altostratus => night ? "cloud-altostratus-night" : "cloud-altostratus",
        CloudType.Nimbostratus => "cloud-nimbostratus",
        CloudType.Cumulus => hidden ? "cloud-cumulus-rain" : night ? "cloud-cumulus-night" : "cloud-cumulus",
        CloudType.Stratocumulus => "cloud-stratocumulus",
        CloudType.Stratus => "cloud-stratus",
        CloudType.Cumulonimbus => "cloud-cumulonimbus",
        _ => null,
    };

    /// <summary>The rain or snow layer, or null when nothing falls.</summary>
    internal static string? Fall(SkyPrecipVisual falls) => falls switch
    {
        SkyPrecipVisual.LightRain or SkyPrecipVisual.TaperingRain => "fall-light_rain",
        SkyPrecipVisual.NormalRain => "fall-rain",
        SkyPrecipVisual.HeavyRain => "fall-heavy_rain",
        SkyPrecipVisual.LightSnow or SkyPrecipVisual.TaperingSnow => "fall-light_snow",
        SkyPrecipVisual.HeavySnow => "fall-heavy_snow",
        _ => null,
    };

    /// <summary>The glow in the shape of an icon's frame.</summary>
    internal static string Glow(string icon) => icon switch
    {
        "sky" or "clear" or "clear_night" or "aurora" => "glow-sky",
        "rain" or "snow" or "fog" or "no_rain" => "glow-moisture",
        "temperature" or "freezing" => "glow-light",
        "calm" => "glow-wind",
        _ => System.Array.IndexOf(compass, icon) >= 0 ? "glow-wind" : "glow-hazards",
    };

    /// <summary>The warning for a storm of ours. Lightning that a new colony is spared is only rain.</summary>
    internal static string? Storm(in StormLook look) => look.Type switch
    {
        StormType.Typhoon => "typhoon",
        StormType.Thunder when look.Weather == StormWeather.RainyThunderstorm => "thunder",
        StormType.Squall when look.Weather == StormWeather.RainyThunderstorm => "squall",
        StormType.Monsoon => "monsoon",
        StormType.InlandSnow => "blizzard",
        StormType.DryLightning => "dry_lightning",
        StormType.Dust => "dust",
        _ => null,
    };

    /// <summary>The warning for one of the game's map conditions, or null when it is not weather or not a danger.</summary>
    internal static string? Condition(string defName) => defName switch
    {
        "Flashstorm" => "flashstorm",
        "SolarFlare" or "EMIField" => "solar_flare",
        "Eclipse" => "eclipse",
        "SunBlocker" or "GiantSmokeCloud" or "DarkenedSkies" or "UnnaturalDarkness" => "dark_sky",
        "ToxicFallout" or "ToxicSpewer" or "NoxiousHaze" => "toxic",
        "VolcanicWinter" or "VolcanicAsh" or "VolcanicDebris" or "LavaFlow" => "volcano",
        "BloodRain" => "blood_rain",
        "DeathPall" or "GrayPall" => "pall",
        "HeatWave" or "UnnaturalHeat" or "HeatVentHeat" => "heat_wave",
        "ColdSnap" or "DeepFreeze" => "cold_snap",
        "DroughtInitial" or "Drought" => "drought",
        _ => null,
    };

    /// <summary>The warning for the weather on the map, for when the game or another mod chooses it.</summary>
    internal static string? Weather(string defName) => defName switch
    {
        "RainyThunderstorm" => "thunder",
        "DryThunderstorm" => "dry_lightning",
        "Blizzard" => "blizzard",
        "Sandstorm" => "dust",
        "ToxRain" => "toxic",
        "BloodRain" => "blood_rain",
        "UnnaturalFog" or "GrayPall" => "pall",
        "UnnaturalDarkness_Stage1" or "UnnaturalDarkness_Stage2" => "dark_sky",
        _ => null,
    };

    /// <summary>Which of several warnings to show. Danger to life now comes first, long spells last.</summary>
    internal static int Rank(string? icon) => icon switch
    {
        null => 0,
        "drought" => 1,
        "cold_snap" or "heat_wave" => 2,
        "eclipse" or "dark_sky" => 3,
        "monsoon" => 4,
        "solar_flare" or "deep_low" => 5,
        "squall" => 6,
        "thunder" or "dry_lightning" or "dust" => 7,
        "blizzard" => 8,
        "flood" => 9,
        "volcano" or "toxic" or "pall" or "blood_rain" or "flashstorm" => 10,
        "typhoon" => 11,
        "tornado" => 12,
        _ => 4,
    };

    /// <summary>The third box without a warning: rain or snow, rain held back, fog, then temperature.</summary>
    internal static SkyIcon Everyday(SkyPrecipVisual falls, bool held, bool fog, float celsius) => falls switch
    {
        SkyPrecipVisual.LightRain or SkyPrecipVisual.TaperingRain => new("rain", SkyMark.LessGood),
        SkyPrecipVisual.NormalRain => new("rain"),
        SkyPrecipVisual.HeavyRain => new("rain", SkyMark.MoreBad),
        SkyPrecipVisual.LightSnow or SkyPrecipVisual.TaperingSnow => new("snow", SkyMark.LessGood),
        SkyPrecipVisual.HeavySnow => new("snow", SkyMark.MoreBad),
        _ when held => new("no_rain"),
        _ when fog => new("fog"),
        _ when celsius <= FreezingC => new("freezing"),
        _ when celsius >= HotC => new("temperature", SkyMark.MoreBad),
        _ => new("temperature"),
    };

    /// <summary>The game fades rain and snow in. Until it names them itself, none has reached the ground yet.</summary>
    internal static bool StillComing(SkyPrecipVisual falls, float perceivedRain, float perceivedSnow) =>
        falls is not (SkyPrecipVisual.None or SkyPrecipVisual.TaperingRain or SkyPrecipVisual.TaperingSnow) &&
        perceivedRain <= SkyReadout.TaperRateThreshold && perceivedSnow <= SkyReadout.TaperRateThreshold;

    /// <summary>The game's weather as a sky, since the hour's own clouds do not apply then.</summary>
    internal static (CloudType Cloud, SkyPrecipVisual Falls, bool Fog) Given(string defName, float rainRate, float snowRate)
    {
        bool fog = defName is "Fog" or "BlindFog" or "FoggyRain";
        if (snowRate > SkyReadout.TaperRateThreshold)
            return (CloudType.Nimbostratus, defName is "SnowGentle" ? SkyPrecipVisual.LightSnow : SkyPrecipVisual.HeavySnow, fog);
        if (rainRate > SkyReadout.TaperRateThreshold)
            return (defName is "RainyThunderstorm" ? CloudType.Cumulonimbus : CloudType.Nimbostratus,
                defName is "TorrentialRain" ? SkyPrecipVisual.HeavyRain : defName is "FoggyRain" ? SkyPrecipVisual.LightRain : SkyPrecipVisual.NormalRain, fog);
        return (defName is "DryThunderstorm" ? CloudType.Cumulonimbus : fog || defName is "Overcast" ? CloudType.Stratus : CloudType.Clear, SkyPrecipVisual.None, fog);
    }
}
