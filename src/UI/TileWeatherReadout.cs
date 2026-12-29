// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Formats the player-facing weather trait row for the Terrain tab. Uses the exact same
/// rules and settings as live weather odds so the landing preview never promises disabled
/// or ineligible effects. Caches the last formatted strings to avoid per-frame allocations.
/// </summary>
internal static class TileWeatherReadout
{
    private static System.WeakReference<World>? cachedWorld;
    private static PlanetTile cachedTile;
    private static System.WeakReference<Tile>? cachedTileData;
    private static TileWeatherPreview cachedPreview;
    private static SwingModifier cachedSwing;
    private static RainCompatibility? cachedPolicy;
    private static RainYear? cachedYear;
    private static string? cachedReason;
    private static string cachedLine = string.Empty;
    private static bool cachedRainSetting;
    private static bool cachedFogSetting;
    private static bool cachedHookActive;
    private static string cachedValue = string.Empty;
    private static string cachedTooltip = string.Empty;
    private static bool cachedYearly, cachedQuarters;

    internal static bool TryEvaluate(PlanetTile tile, Tile? tileData, out TileWeatherPreview preview)
    {
        preview = default;
        if (tileData == null || tileData.WaterCovered || !TileClimateReader.TryGetTileClimate(tile, out TileClimate climate))
            return false;

        if (LocalWeatherMod.Settings is not { } settings)
            return false;

        bool hookActive = WeatherOddsPatch.IsActive;
        WeatherTuning tuning = settings.Tuning;
        float amplitude = GenTemperature.SeasonalShiftAmplitudeAt(tile);
        float rainfall = climate.Has(ClimateFields.AnnualRainfall) ? climate.AnnualRainfallMm : tileData.rainfall;
        float annualMean = climate.Has(ClimateFields.AnnualTemperature) ? climate.AnnualMeanCelsius : tileData.temperature;
        bool biomeAllowsRain = KnownWeather.BiomeAllowsRain(tileData.PrimaryBiome, rainfall);
        bool biomeAllowsFog = KnownWeather.BiomeAllowsFog(tileData.PrimaryBiome, rainfall);
        bool hasMonsoonShare = climate.Has(ClimateFields.MonsoonShare);
        bool hasCoastalData = climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence);

        preview = WeatherPreview.EvaluateTile(
            rainEnabled: settings.SeasonalRain && hookActive,
            biomeAllowsRain: biomeAllowsRain,
            hasMonsoonShare: hasMonsoonShare,
            monsoonShare: climate.MonsoonShare,
            seasonalAmplitude: amplitude,
            annualMeanCelsius: annualMean,
            rainContrast: tuning.RainContrast,
            minRainFactor: tuning.MinimumRainFactor,
            maxRainFactor: tuning.MaximumRainFactor,
            fogEnabled: settings.CoastalFog && hookActive,
            biomeAllowsFog: biomeAllowsFog,
            hasCoastalData: hasCoastalData,
            coastalAnomaly: climate.CoastalAnomaly,
            coastalInfluence: climate.CoastalInfluence,
            maxFogBoost: tuning.MaximumFogBoost);
        // The Terrain summary needs enough data to assess every active, eligible effect.
        bool rainUnknown = settings.RainActive && (!float.IsFinite(rainfall) ||
            (biomeAllowsRain && (!hasMonsoonShare || !float.IsFinite(amplitude) || !float.IsFinite(annualMean))));
        bool fogUnknown = settings.FogActive && (!float.IsFinite(rainfall) || (biomeAllowsFog && !hasCoastalData));
        return !(rainUnknown || fogUnknown);
    }

    internal static bool TryFormat(PlanetTile tile, Tile? tileData, out string valueText, out string tooltipText,
        bool rainFogOnly = false, bool yearly = true, bool quarters = true)
    {
        valueText = string.Empty;
        tooltipText = string.Empty;
        if (tileData is not { WaterCovered: false } || !TileClimateReader.TryGetRootSurface(tile, out _, out _))
            return false;
        if (SiteForecast.Applies)
            return FormatLive(tile, out valueText, out tooltipText, rainFogOnly, yearly, quarters);
        SwingModifier swing = TerrainSwing(tile, tileData);
        if (!TryEvaluate(tile, tileData, out TileWeatherPreview preview) || swing.Reason == FactorReason.ClimateUnavailable)
        {
            if (rainFogOnly) return false;
            valueText = "LocalWeather_TerrainLine".Translate("LocalWeather_ClimateUnavailable".Translate());
            tooltipText = "LocalWeather_RainClimate".Translate();
            return true;
        }
        if (rainFogOnly && !preview.HasAny) return false;

        RainYear? year = TileRain.ForTile(tile, out var policy, out var reason);
        if (year?.SeasonalRainDisabled == true)
            preview = preview with { Rain = RainPreviewKind.None };
        World? world = Find.World;
        bool rainOn = LocalWeatherMod.Settings?.SeasonalRain ?? false;
        bool fogOn = LocalWeatherMod.Settings?.CoastalFog ?? false;
        bool hookActive = WeatherOddsPatch.IsActive;

        if (world != null && tileData != null &&
            cachedWorld != null && cachedWorld.TryGetTarget(out World? prevWorld) && ReferenceEquals(prevWorld, world) &&
            cachedTile == tile &&
            cachedTileData != null && cachedTileData.TryGetTarget(out Tile? prevTileData) && ReferenceEquals(prevTileData, tileData) &&
            cachedRainSetting == rainOn && cachedFogSetting == fogOn && cachedHookActive == hookActive &&
            cachedYearly == yearly && cachedQuarters == quarters && cachedReason == reason && ReferenceEquals(cachedPolicy, policy) && ReferenceEquals(cachedYear, year) &&
            cachedPreview == preview && cachedSwing == swing)
        {
            valueText = rainFogOnly ? cachedValue : cachedLine;
            tooltipText = cachedTooltip;
            return true;
        }

        string? rainValue = null;
        string? rainTip = null;
        switch (preview.Rain)
        {
            case RainPreviewKind.StrongSeasonal:
                rainValue = "LocalWeather_TraitStrongSeasonal".Translate();
                rainTip = "LocalWeather_TraitStrongSeasonalTip".Translate();
                break;
            case RainPreviewKind.ModerateSeasonal:
                rainValue = "LocalWeather_TraitModerateSeasonal".Translate();
                rainTip = "LocalWeather_TraitModerateSeasonalTip".Translate();
                break;
            case RainPreviewKind.StrongWetSummer:
                rainValue = "LocalWeather_TraitStrongWetSummer".Translate();
                rainTip = "LocalWeather_TraitStrongWetSummerTip".Translate();
                break;
            case RainPreviewKind.ModerateWetSummer:
                rainValue = "LocalWeather_TraitModerateWetSummer".Translate();
                rainTip = "LocalWeather_TraitModerateWetSummerTip".Translate();
                break;
        }

        string? fogValue = null;
        string? fogTip = null;
        if (preview.Fog == FogPreviewKind.MoreFrequent)
        {
            fogValue = "LocalWeather_TraitCoastalFog".Translate();
            fogTip = "LocalWeather_TraitCoastalFogTip".Translate();
        }

        if (rainValue != null && fogValue != null)
        {
            valueText = "LocalWeather_TraitCombine".Translate(rainValue, fogValue);
            tooltipText = $"{rainTip}\n\n{fogTip}";
        }
        else if (rainValue != null)
        {
            valueText = rainValue;
            tooltipText = rainTip!;
        }
        else if (fogValue != null)
        {
            valueText = fogValue;
            tooltipText = fogTip!;
        }
        else if (TemperatureTendency.IsNoticeable(swing.Factor))
        {
            valueText = (swing.Factor > 1f ? "LocalWeather_TraitLargerSwing" : "LocalWeather_TraitSmallerSwing").Translate();
            tooltipText = SwingTooltip(swing.Factor);
        }
        else
        {
            valueText = "LocalWeather_TraitNeutral".Translate();
        }

        if (!yearly && !quarters)
        {
            // Another mod keeps every rain number from the player, so the trait and its explanation stand alone.
        }
        else if (year != null)
        {
            string numbers = RainText.Tooltip(year, yearly, quarters);
            tooltipText = tooltipText.Length == 0 ? numbers : $"{tooltipText}\n\n{numbers}";
            if (policy?.Events == true) tooltipText += "\n" + "LocalWeather_RainEvents".Translate();
        }
        else if (policy?.Blockers is { Length: > 0 } names)
        {
            if (tooltipText.Length > 0) tooltipText += "\n\n";
            // RimWorld capitalizes format arguments after a colon, including owner IDs.
            tooltipText += "LocalWeather_RainBlocked".Translate() + " " + names;
        }
        else if (reason != null)
        {
            if (tooltipText.Length > 0) tooltipText += "\n\n";
            tooltipText += reason.Translate();
        }

        string line = "LocalWeather_TerrainLine".Translate(valueText);
        if (year != null && yearly) line = RainText.WithRange(line, year, quarters);
        if (world != null && tileData != null)
        {
            cachedWorld = new System.WeakReference<World>(world);
            cachedTile = tile;
            cachedTileData = new System.WeakReference<Tile>(tileData);
            cachedYear = year;
            cachedReason = reason;
            cachedPolicy = policy;
            cachedPreview = preview;
            cachedSwing = swing;
            cachedLine = line;
            cachedRainSetting = rainOn;
            cachedFogSetting = fogOn;
            cachedHookActive = hookActive;
            cachedValue = valueText;
            cachedTooltip = tooltipText;
            cachedYearly = yearly;
            cachedQuarters = quarters;
        }

        if (!rainFogOnly)
            valueText = line;
        return true;
    }

    private static (RainYear? Year, string? Reason, PlanetTile Tile, bool Alone, bool Yearly, bool Quarters, string Value, string Tip)? live;

    // The new weather's rain, in the same places as 1.1's. It has no local fog or day-night setting of its own.
    private static bool FormatLive(PlanetTile tile, out string value, out string tip, bool alone, bool yearly, bool quarters)
    {
        RainYear? year = TileRain.ForTile(tile, out _, out string? reason);
        if (live is not { } known || !ReferenceEquals(known.Year, year) || known.Reason != reason || known.Tile != tile ||
            known.Alone != alone || known.Yearly != yearly || known.Quarters != quarters)
        {
            string words = reason == null || year != null ? "" : reason.Translate(), more = "";
            if (year?.Live is { } site)
            {
                words = SiteWords.Seasons(tile, site) is var (wet, dry) ? "LocalWeather_SiteSeasons".Translate(wet, dry) :
                    RainText.Annual(year) < .03 ? "LocalWeather_SiteArid".Translate() : "LocalWeather_SiteEven".Translate();
                if (yearly || quarters) more = RainText.Tooltip(year, yearly, quarters);
            }
            if (!alone)
            {
                words = "LocalWeather_TerrainLine".Translate(words);
                if (year != null && yearly) words = RainText.WithRange(words, year, quarters);
            }
            live = known = (year, reason, tile, alone, yearly, quarters, words, more);
        }
        (value, tip) = (known.Value, known.Tip);
        return !alone || year?.Live?.WetStart != null;
    }

    /// <summary>The Terrain tab's text, without the rain numbers another mod keeps from the player.</summary>
    internal static bool TryFormatAllowed(PlanetTile tile, Tile? tileData, out string valueText, out string tooltipText,
        bool rainFogOnly = false) =>
        TryFormat(tile, tileData, out valueText, out tooltipText, rainFogOnly,
            WeatherInformation.IsShown(tile, WeatherSection.YearlyRain), WeatherInformation.IsShown(tile, WeatherSection.Quarters));

    private static SwingModifier TerrainSwing(PlanetTile tile, Tile? data) =>
        data is { WaterCovered: false } && data.PrimaryBiome?.constantOutdoorTemperature == null
            ? TemperatureSwing.ForTile(tile)
            : new SwingModifier(1f, FactorReason.NoLocalEffect);

    private static string SwingTooltip(float factor) =>
        (factor > 1f ? "LocalWeather_SwingLargerTip" : "LocalWeather_SwingSmallerTip").Translate();

    internal static bool TryFormatSwing(PlanetTile tile, Tile? tileData, out string valueText, out string tooltipText)
    {
        valueText = tooltipText = string.Empty;
        // The new weather brings its own days and nights.
        if (SiteForecast.Applies)
            return false;
        float factor = TerrainSwing(tile, tileData).Factor;
        if (!TemperatureTendency.IsNoticeable(factor))
            return false;

        const float usual = TemperatureSwing.UsualSwingCelsius;
        valueText = "LocalWeather_SwingValue".Translate((usual * factor).ToStringTemperatureOffset("F0"),
            usual.ToStringTemperatureOffset("F0"));
        tooltipText = SwingTooltip(factor);
        return true;
    }
}
