// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal enum SkyCloudStyle : byte { Official, Everyday }

internal enum SkyControl : byte { Controlled, Held, Yielding }

internal enum SkyControlReason : byte
{
    None,
    ExternalWeatherMod,
    MissingWeatherDef,
    Tutorial,
    ForcedWeather,
    AnomalyBrightness,
    LargeFire,
    RainBan,
    Drought,
    ConditionVeto,
}

internal enum SkyBadge : byte { None, Held, Yielding }

internal enum SkyPrecipVisual : byte
{
    None,
    LightRain,
    NormalRain,
    HeavyRain,
    LightSnow,
    HeavySnow,
    TaperingRain,
    TaperingSnow,
}

/// <summary>
/// Pure sky and tooltip state for the 1.2 Sky HUD. Uses shared CloudTypes and StormLooks so the HUD never disagrees with
/// ground shadows or storm looks. Emits only compile-time constant translation keys and allocates nothing.
/// </summary>
internal readonly record struct SkyReadout(
    CloudType LeadingCloud,
    CloudType UpperCloud,
    SkyCloudStyle CloudStyle,
    string CloudNameKey,
    string UpperCloudNameKey,
    string HeadlineKey,
    string WatchKey,
    string ChangeKey,
    string WindStrengthKey,
    int WindOctant,
    bool WindShifted,
    SkyBadge Badge,
    string OverrideReasonKey,
    SkyPrecipVisual Precip,
    bool IsNight,
    bool Sunshower)
{
    internal const float NightSun = 0.02f;
    internal const float CalmMs = 0.5f;
    internal const float TaperRateThreshold = 0.05f;

    internal static SkyReadout Evaluate(
        in WeatherMoment m,
        in StormLook look,
        SkyControl control,
        SkyControlReason reason,
        SkyCloudStyle style,
        float mapRainRate = 0f,
        float mapSnowRate = 0f)
    {
        bool night = m.Sun <= NightSun;
        bool windShifted = m.Sign == "wind_turn";
        string windStrength = WindStrength(m.LocalMs);
        int windOctant = m.LocalMs < CalmMs || !float.IsFinite(m.LocalMs) ? -1 : Octant(m.LocalFrom);

        if (control == SkyControl.Yielding)
        {
            return new(
                CloudType.Clear,
                CloudType.Clear,
                style,
                "",
                "",
                "LocalWeather_SkyHead_Yielding",
                "LocalWeather_SkyWatch_Yielding",
                "LocalWeather_SkyChange_Yielding",
                windStrength,
                windOctant,
                windShifted,
                SkyBadge.Yielding,
                ReasonKey(reason),
                SkyPrecipVisual.None,
                night,
                false);
        }

        CloudType leading = CloudTypes.Leading(m);
        CloudType upper = PickUpper(m, leading, night);
        // The colony's own temperature and age decide what really falls, so read the resolved stage, never m.Falling.
        bool snowing = look.Weather is StormWeather.SnowGentle or StormWeather.SnowHard;
        bool raining = look.Weather is StormWeather.Rain or StormWeather.RainyThunderstorm;
        SkyPrecipVisual fading = mapSnowRate > TaperRateThreshold ? SkyPrecipVisual.TaperingSnow
            : mapRainRate > TaperRateThreshold ? SkyPrecipVisual.TaperingRain : SkyPrecipVisual.None;

        if (control == SkyControl.Held)
        {
            return new(
                leading,
                upper,
                style,
                CloudKey(leading, style),
                CloudKey(upper, style),
                // What was already falling fades out before the sky is truly held.
                fading switch
                {
                    SkyPrecipVisual.TaperingSnow => "LocalWeather_SkyHead_TaperingSnow",
                    SkyPrecipVisual.TaperingRain => "LocalWeather_SkyHead_TaperingRain",
                    _ when snowing => "LocalWeather_SkyHead_HeldSnow",
                    _ when raining => "LocalWeather_SkyHead_Held",
                    _ => "LocalWeather_SkyHead_HeldDry",
                },
                "LocalWeather_SkyWatch_Held",
                "LocalWeather_SkyChange_Held",
                windStrength,
                windOctant,
                windShifted,
                SkyBadge.Held,
                ReasonKey(reason),
                fading,
                night,
                false);
        }

        string headline, watch, change;
        SkyPrecipVisual precip = SkyPrecipVisual.None;
        bool sunshower = false;

        if (m.EyeClear > 0)
        {
            precip = fading;
            headline = "LocalWeather_SkyHead_Eye";
            watch = "LocalWeather_SkyWatch_Eye";
            change = "LocalWeather_SkyChange_Eye";
        }
        else if (snowing)
        {
            precip = look.Weather == StormWeather.SnowHard ? SkyPrecipVisual.HeavySnow : SkyPrecipVisual.LightSnow;
            headline = look.Type == StormType.InlandSnow
                ? "LocalWeather_SkyHead_Whiteout"
                : precip == SkyPrecipVisual.HeavySnow ? "LocalWeather_SkyHead_HeavySnow" : "LocalWeather_SkyHead_LightSnow";
            watch = "LocalWeather_SkyWatch_Rain";
            change = "LocalWeather_SkyChange_Rain";
        }
        else if (raining)
        {
            precip = m.Mm < StormLooks.LightRainMm
                ? SkyPrecipVisual.LightRain
                : m.Mm >= StormLooks.HeavyRainMm ? SkyPrecipVisual.HeavyRain : SkyPrecipVisual.NormalRain;
            sunshower = m.Sun > 0.10f && m.Cover < 0.75f && look.Type == StormType.Settled;
            headline = look.Type switch
            {
                StormType.Typhoon => "LocalWeather_SkyHead_Typhoon",
                StormType.Squall => "LocalWeather_SkyHead_Squall",
                StormType.Thunder => "LocalWeather_SkyHead_Thunder",
                StormType.Monsoon => "LocalWeather_SkyHead_Monsoon",
                StormType.Marine => "LocalWeather_SkyHead_Marine",
                _ when sunshower => "LocalWeather_SkyHead_Sunshower",
                _ when precip == SkyPrecipVisual.LightRain => "LocalWeather_SkyHead_LightRain",
                _ when precip == SkyPrecipVisual.HeavyRain => "LocalWeather_SkyHead_HeavyRain",
                _ => "LocalWeather_SkyHead_SteadyRain",
            };
            watch = "LocalWeather_SkyWatch_Rain";
            change = "LocalWeather_SkyChange_Rain";
        }
        else if (fading == SkyPrecipVisual.TaperingSnow)
        {
            precip = fading;
            headline = "LocalWeather_SkyHead_TaperingSnow";
            watch = "LocalWeather_SkyWatch_Clearing";
            change = "LocalWeather_SkyChange_Clearing";
        }
        else if (fading == SkyPrecipVisual.TaperingRain)
        {
            precip = fading;
            headline = "LocalWeather_SkyHead_TaperingRain";
            watch = "LocalWeather_SkyWatch_Clearing";
            change = "LocalWeather_SkyChange_Clearing";
        }
        else if (look.Type == StormType.Dust)
        {
            headline = "LocalWeather_SkyHead_Dust";
            watch = "LocalWeather_SkyWatch_Dust";
            change = "LocalWeather_SkyChange_Dust";
        }
        else if (look.Type == StormType.DryLightning)
        {
            headline = "LocalWeather_SkyHead_DryLightning";
            watch = "LocalWeather_SkyWatch_DryLightning";
            change = "LocalWeather_SkyChange_DryLightning";
        }
        else
        {
            (headline, watch, change) = DryText(m, leading, night);
        }

        return new(
            leading,
            upper,
            style,
            CloudKey(leading, style),
            CloudKey(upper, style),
            headline,
            watch,
            change,
            windStrength,
            windOctant,
            windShifted,
            SkyBadge.None,
            "",
            precip,
            night,
            sunshower);
    }

    internal static string CloudKey(CloudType type, SkyCloudStyle style) =>
        style == SkyCloudStyle.Everyday ? EverydayCloudKey(type) : OfficialCloudKey(type);

    private static string OfficialCloudKey(CloudType type) => type switch
    {
        CloudType.Cirrus => "LocalWeather_CloudOfficial_Cirrus",
        CloudType.Cirrocumulus => "LocalWeather_CloudOfficial_Cirrocumulus",
        CloudType.Cirrostratus => "LocalWeather_CloudOfficial_Cirrostratus",
        CloudType.Altocumulus => "LocalWeather_CloudOfficial_Altocumulus",
        CloudType.Altostratus => "LocalWeather_CloudOfficial_Altostratus",
        CloudType.Nimbostratus => "LocalWeather_CloudOfficial_Nimbostratus",
        CloudType.Cumulus => "LocalWeather_CloudOfficial_Cumulus",
        CloudType.Stratocumulus => "LocalWeather_CloudOfficial_Stratocumulus",
        CloudType.Stratus => "LocalWeather_CloudOfficial_Stratus",
        CloudType.Cumulonimbus => "LocalWeather_CloudOfficial_Cumulonimbus",
        _ => "",
    };

    private static string EverydayCloudKey(CloudType type) => type switch
    {
        CloudType.Cirrus => "LocalWeather_CloudEveryday_Cirrus",
        CloudType.Cirrocumulus => "LocalWeather_CloudEveryday_Cirrocumulus",
        CloudType.Cirrostratus => "LocalWeather_CloudEveryday_Cirrostratus",
        CloudType.Altocumulus => "LocalWeather_CloudEveryday_Altocumulus",
        CloudType.Altostratus => "LocalWeather_CloudEveryday_Altostratus",
        CloudType.Nimbostratus => "LocalWeather_CloudEveryday_Nimbostratus",
        CloudType.Cumulus => "LocalWeather_CloudEveryday_Cumulus",
        CloudType.Stratocumulus => "LocalWeather_CloudEveryday_Stratocumulus",
        CloudType.Stratus => "LocalWeather_CloudEveryday_Stratus",
        CloudType.Cumulonimbus => "LocalWeather_CloudEveryday_Cumulonimbus",
        _ => "",
    };

    private static CloudType PickUpper(in WeatherMoment m, CloudType leading, bool night)
    {
        if (night)
            return CloudType.Clear;
        CloudType high = CloudTypes.High(m);
        if (high != CloudType.Clear && high != leading)
            return high;
        CloudType mid = CloudTypes.Middle(m);
        return mid != CloudType.Clear && mid != leading ? mid : CloudType.Clear;
    }

    private static (string Headline, string Watch, string Change) DryText(in WeatherMoment m, CloudType leading, bool night) => m.Sign switch
    {
        "dark_bank" when m.Dark < 0.5f => ("LocalWeather_SkyHead_PaleBank", "LocalWeather_SkyWatch_PaleBank", "LocalWeather_SkyChange_DarkBank"),
        "dark_bank" => ("LocalWeather_SkyHead_DarkBank", "LocalWeather_SkyWatch_DarkBank", "LocalWeather_SkyChange_DarkBank"),
        "towers" => ("LocalWeather_SkyHead_Towers", "LocalWeather_SkyWatch_Towers", "LocalWeather_SkyChange_Towers"),
        "veil" => ("LocalWeather_SkyHead_Veil", "LocalWeather_SkyWatch_Veil", "LocalWeather_SkyChange_Veil"),
        "streaks" => ("LocalWeather_SkyHead_Streaks", "LocalWeather_SkyWatch_Streaks", "LocalWeather_SkyChange_Streaks"),
        "clearing" when night => ("LocalWeather_SkyHead_ClearingNight", "LocalWeather_SkyWatch_ClearingNight", "LocalWeather_SkyChange_Clearing"),
        "clearing" => ("LocalWeather_SkyHead_Clearing", "LocalWeather_SkyWatch_Clearing", "LocalWeather_SkyChange_Clearing"),
        "wind_turn" when night => ("LocalWeather_SkyHead_WindTurnNight", "LocalWeather_SkyWatch_WindTurn", "LocalWeather_SkyChange_WindTurn"),
        "wind_turn" => ("LocalWeather_SkyHead_WindTurn", "LocalWeather_SkyWatch_WindTurn", "LocalWeather_SkyChange_WindTurn"),
        "puffs" => ("LocalWeather_SkyHead_Puffs", "LocalWeather_SkyWatch_Puffs", "LocalWeather_SkyChange_Puffs"),
        "mist" => ("LocalWeather_SkyHead_Mist", "LocalWeather_SkyWatch_Mist", "LocalWeather_SkyChange_Mist"),
        // These clouds have gaps, and their icons show them.
        "grey" when leading is CloudType.Cumulus or CloudType.Stratocumulus =>
            (night ? "LocalWeather_SkyHead_MostlyNight" : "LocalWeather_SkyHead_Mostly", "LocalWeather_SkyWatch_Mostly", "LocalWeather_SkyChange_Mostly"),
        "grey" when night => ("LocalWeather_SkyHead_GreyNight", "LocalWeather_SkyWatch_Grey", "LocalWeather_SkyChange_Grey"),
        "grey" => ("LocalWeather_SkyHead_Grey", "LocalWeather_SkyWatch_Grey", "LocalWeather_SkyChange_Grey"),
        "clear" when leading != CloudType.Clear && night => ("LocalWeather_SkyHead_FewNight", "LocalWeather_SkyWatch_Clear", "LocalWeather_SkyChange_Clear"),
        "clear" when leading != CloudType.Clear => ("LocalWeather_SkyHead_Few", "LocalWeather_SkyWatch_Clear", "LocalWeather_SkyChange_Clear"),
        "clear" when night => ("LocalWeather_SkyHead_ClearNight", "LocalWeather_SkyWatch_Clear", "LocalWeather_SkyChange_Clear"),
        _ => ("LocalWeather_SkyHead_Clear", "LocalWeather_SkyWatch_Clear", "LocalWeather_SkyChange_Clear"),
    };

    // The same steps and words as the Weather tab's wind card.
    private static string WindStrength(float ms) =>
        !float.IsFinite(ms) || ms < CalmMs ? "LocalWeather_SkyWindCalm"
        : ms < 3f ? "LocalWeather_SkyWindLight"
        : ms < 6f ? "LocalWeather_SkyWindModerate"
        : ms < 10f ? "LocalWeather_SkyWindStrong"
        : "LocalWeather_SkyWindVeryStrong";

    private static int Octant(float deg) =>
        float.IsFinite(deg) ? (int)MathF.Floor(deg / 45f + 0.5f) & 7 : -1;

    private static string ReasonKey(SkyControlReason reason) => reason switch
    {
        SkyControlReason.ExternalWeatherMod => "LocalWeather_SkyReason_ExternalWeatherMod",
        SkyControlReason.MissingWeatherDef => "LocalWeather_SkyReason_MissingWeatherDef",
        SkyControlReason.Tutorial => "LocalWeather_SkyReason_Tutorial",
        SkyControlReason.ForcedWeather => "LocalWeather_SkyReason_ForcedWeather",
        SkyControlReason.AnomalyBrightness => "LocalWeather_SkyReason_AnomalyBrightness",
        SkyControlReason.LargeFire => "LocalWeather_SkyReason_LargeFire",
        SkyControlReason.RainBan => "LocalWeather_SkyReason_RainBan",
        SkyControlReason.Drought => "LocalWeather_SkyReason_Drought",
        SkyControlReason.ConditionVeto => "LocalWeather_SkyReason_ConditionVeto",
        _ => "",
    };
}
