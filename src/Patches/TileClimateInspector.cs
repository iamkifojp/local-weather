using System;
using System.Globalization;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class TileClimateInspector
{
    private static bool warnedPreview;

    internal static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(WITab_Terrain), "ListTemperatureDetails",
                [typeof(Listing_Standard), typeof(PlanetTile), typeof(Tile)]);
            if (target is not { IsStatic: true } || target.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(WITab_Terrain).FullName, "ListTemperatureDetails");

            var postfix = new HarmonyMethod(typeof(TileClimateInspector), nameof(AppendClimate))
            {
                after = ["aspctt.planetsmith"],
            };
            harmony.Patch(target, postfix: postfix);
        }
        catch (Exception exception)
        {
            Log.Warning($"[Planetsmith Local Weather] Terrain diagnostics are unavailable. {exception.Message}");
        }
    }

    private static void AppendClimate(Listing_Standard __0, PlanetTile __1, Tile __2)
    {
        Listing_Standard listing = __0;
        try
        {
            TileWeatherReadout.DrawTerrainRow(listing, __1, __2);
        }
        catch (Exception exception)
        {
            if (!warnedPreview)
            {
                warnedPreview = true;
                Log.Warning($"[Planetsmith Local Weather] Terrain weather readout failed. {exception.Message}");
            }
        }

        if (!Prefs.DevMode || !LocalWeatherMod.Settings.Diagnostics)
            return;

        listing.GapLine();
        listing.Label("Local Weather (dev)");
        if (!TileClimateReader.TryGetTileClimate(__1, out TileClimate climate))
        {
            listing.Label("Tile climate unavailable");
            return;
        }

        Draw("Annual rainfall", ClimateFields.AnnualRainfall, climate.AnnualRainfallMm, "0.0 'mm/year'");
        Draw("Annual mean temperature", ClimateFields.AnnualTemperature, climate.AnnualMeanCelsius, "0.0 '°C'");
        Draw("Continentality", ClimateFields.Continentality, climate.Continentality, "0.000");
        Draw("Aridity ratio", ClimateFields.Aridity, climate.AridityRatio, "0.000");
        Draw("Rain shadow", ClimateFields.RainShadow, climate.RainShadow, "P1");
        Draw("Coastal anomaly", ClimateFields.CoastalAnomaly, climate.CoastalAnomaly, "+0.000;-0.000;0.000");
        Draw("Drainage index", ClimateFields.Drainage, climate.DrainageIndex, "0.000");
        Draw("Raw monsoon strength", ClimateFields.MonsoonStrength, climate.MonsoonStrength, "0.000");
        Draw("Tuned monsoon share", ClimateFields.MonsoonShare, climate.MonsoonShare, "P1");
        Draw("Winter minimum", ClimateFields.SeasonalTemperatures, climate.WinterMinimumCelsius, "0.0 '°C'");
        Draw("Summer maximum", ClimateFields.SeasonalTemperatures, climate.SummerMaximumCelsius, "0.0 '°C'");
        Draw("Coastal influence", ClimateFields.CoastalInfluence, climate.CoastalInfluence, "0.00");

        int now = GenTicks.TicksAbs;
        listing.LabelDouble("Summer phase now", WeatherOdds.TryGetSummerPhase(__1, now, out float phase)
            ? phase.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture)
            : "Unavailable");
        DrawFactor("Rain factor now", WeatherFeature.SeasonalRain);
        DrawFactor("Fog factor", WeatherFeature.CoastalFog);
        SwingModifier swing = TemperatureSwing.ForTile(__1);
        listing.LabelDouble("Day–night factor", $"{swing.Factor.ToString("0.000", CultureInfo.CurrentCulture)} ({swing.Reason})");

        void DrawFactor(string label, WeatherFeature feature)
        {
            float factor = WeatherOdds.TileFactor(feature, __1, now, out FactorReason reason);
            listing.LabelDouble(label, $"{factor.ToString("0.000", CultureInfo.CurrentCulture)} ({reason})");
        }

        void Draw(string label, ClimateFields field, float value, string format) =>
            listing.LabelDouble(label, climate.Has(field) ? value.ToString(format, CultureInfo.CurrentCulture) : "Unavailable");
    }
}
