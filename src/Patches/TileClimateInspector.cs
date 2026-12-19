using System;
using System.Globalization;
using HarmonyLib;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal static class TileClimateInspector
{
    private static bool warnedPreview;
    private static Func<WITab, PlanetTile>? selectedTile;
    private static bool hasWeatherLine;

    internal static void Install(Harmony harmony)
    {
        try
        {
            // Rim Embark hit-tests the biome title at listing-local y=0. Use the
            // next section boundary so the description occupies that space.
            bool embark = ModsConfig.IsActive("kechna.rimembark");
            var target = embark ? AccessTools.DeclaredMethod(typeof(WITab_Terrain), "ListGeometricDetails",
                [typeof(Listing_Standard), typeof(Tile), typeof(PlanetTile)]) :
                AccessTools.DeclaredMethod(typeof(WITab_Terrain), "DrawScrollContents",
                [typeof(Listing_Standard), typeof(Rect)]);
            if (target == null || target.IsStatic != embark || target.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(WITab_Terrain).FullName, embark ? "ListGeometricDetails" : "DrawScrollContents");

            if (!embark) selectedTile = AccessTools.MethodDelegate<Func<WITab, PlanetTile>>(
                AccessTools.DeclaredPropertyGetter(typeof(WITab), "SelPlanetTile"));
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(TileClimateInspector), embark ? nameof(AfterDescription) : nameof(PrependWeatherLine)));
            hasWeatherLine = true;
        }
        catch (Exception exception)
        {
            Log.Warning($"[Planetsmith Local Weather] Terrain weather line could not move to its usual position. {exception.Message}");
        }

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

    private static void PrependWeatherLine(WITab_Terrain __instance, Listing_Standard __0) =>
        DrawWeatherLine(__0, default, __instance);

    private static void AfterDescription(Listing_Standard __0, PlanetTile __2) =>
        DrawWeatherLine(__0, __2, null);

    private static void DrawWeatherLine(Listing_Standard listing, PlanetTile tile, WITab? tab)
    {
        if (!hasWeatherLine || !LocalWeatherMod.Settings.ShowWeatherPreview)
            return;

        try
        {
            if (tab != null) tile = selectedTile!(tab);
            if (!tile.Valid) return;
            WeatherAccess access = WeatherInformation.Ask(tile, WeatherSection.Summary);
            if (access.Kind == WeatherAccessKind.Hidden) return;
            bool withRain = WeatherInformation.Ask(tile, WeatherSection.YearlyRain).Kind == WeatherAccessKind.Shown;
            if (TileWeatherReadout.TryFormat(tile, tile.Tile, out string text, out string tooltip, withRain: withRain))
            {
                if (access.Kind == WeatherAccessKind.Locked)
                {
                    text = "LocalWeather_TerrainLine".Translate(WeatherInformation.Reason(access));
                    tooltip = string.Empty;
                }
                if (tab == null)
                {
                    // Even a modded biome with an empty description must clear the title.
                    var previous = Text.Font;
                    float height;
                    try { Text.Font = GameFont.Medium; height = Text.LineHeight; }
                    finally { Text.Font = previous; }
                    if (listing.CurHeight < height) listing.Gap(height - listing.CurHeight);
                }
                Rect line = listing.Label(text, tipSignal: tooltip.Length > 0 ? new TipSignal(tooltip) : null);
                if (Find.WorldInterface.inspectPane.CurTabs is { } tabs)
                    foreach (var candidate in tabs)
                        if (candidate is WeatherTab weather && weather.IsVisible)
                        {
                            Widgets.DrawHighlightIfMouseover(line);
                            if (Widgets.ButtonInvisible(line)) weather.Open();
                            break;
                        }
                listing.Gap(4f);
            }
        }
        catch (Exception exception)
        {
            hasWeatherLine = false;
            WarnPreview(exception);
        }
    }

    private static void AppendClimate(Listing_Standard __0, PlanetTile __1, Tile __2)
    {
        Listing_Standard listing = __0;
        try
        {
            if (LocalWeatherMod.Settings.ShowWeatherPreview &&
                WeatherInformation.Ask(__1, WeatherSection.Summary).Kind == WeatherAccessKind.Shown)
            {
                if (!hasWeatherLine && TileWeatherReadout.TryFormat(__1, __2, out string weather, out string tip, rainFogOnly: true))
                    listing.LabelDouble("LocalWeather_TileLabel".Translate(), weather, tip);

                if (TileWeatherReadout.TryFormatSwing(__1, __2, out string swingText, out string swingTip))
                    listing.LabelDouble("LocalWeather_SwingLabel".Translate(), swingText, swingTip);
            }
        }
        catch (Exception exception)
        {
            WarnPreview(exception);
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

        if (TileStormClimate.TryGet(__1, out StormClimateSample storms))
        {
            DrawStorms("Spring storms", storms.Spring);
            DrawStorms("Summer storms", storms.Summer);
            DrawStorms("Autumn storms", storms.Autumn);
            DrawStorms("Winter storms", storms.Winter);
            listing.LabelDouble("Temperature variation", storms.HasTemperatureOffsets
                ? $"{TemperatureExtremes.VariationFor(__1).ToString("0.00", CultureInfo.CurrentCulture)}× (here {storms.VariationFactor.ToString("0.00", CultureInfo.CurrentCulture)}×)"
                : "Fixed");
            listing.LabelDouble("Heat wave / cold snap / volcanic winter", storms.HasTemperatureOffsets
                ? $"{storms.HeatWaveCelsius:+0.0} / {storms.ColdSnapCelsius:0.0} / {storms.VolcanicWinterCelsius:0.0} °C ({(TemperatureExtremesPatch.IncidentsActive && TemperatureExtremes.IncidentsEnabled ? "on" : "off")})"
                : "None");
            listing.LabelDouble("Flood season now", RiverFlood.SeasonAt(__1, now).ToString());
        }
        else
            listing.Label("Storm climate unavailable");

        void DrawStorms(string label, in StormSeason season) =>
            listing.LabelDouble(label, $"{season.Climate & season.Supported} (on: {season.Active})");

        void DrawFactor(string label, WeatherFeature feature)
        {
            float factor = WeatherOdds.TileFactor(feature, __1, now, out FactorReason reason);
            listing.LabelDouble(label, $"{factor.ToString("0.000", CultureInfo.CurrentCulture)} ({reason})");
        }

        void Draw(string label, ClimateFields field, float value, string format) =>
            listing.LabelDouble(label, climate.Has(field) ? value.ToString(format, CultureInfo.CurrentCulture) : "Unavailable");
    }

    private static void WarnPreview(Exception exception)
    {
        if (warnedPreview)
            return;

        warnedPreview = true;
        Log.Warning($"[Planetsmith Local Weather] Terrain weather readout failed. {exception.Message}");
    }
}
