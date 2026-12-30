// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using static PlanetsmithLocalWeather.WeatherSection;
using static PlanetsmithLocalWeather.StormFamilies;

namespace PlanetsmithLocalWeather;

/// <summary>Cache the site's climate, but choose visible cards again whenever access changes.</summary>
internal sealed class WeatherPanel
{
    private sealed record Card(WeatherSection Section, SkyIcon Icon, string Title, string Caption, string? Tip);
    private readonly List<Card> candidates = [];
    private readonly Card[] visible = new Card[6];
    private readonly float windStrength = TileWindFactor.ActiveStrength;
    private readonly bool storms = ScheduledWeather.IsActive, typhoons = ScheduledWeather.TyphoonTrial;
    private readonly bool seasonal = LocalWeatherMod.Settings.RainActive;

    private readonly bool live = SiteForecast.Applies;

    internal bool Current => live == SiteForecast.Applies && windStrength == TileWindFactor.ActiveStrength && storms == ScheduledWeather.IsActive &&
        typhoons == ScheduledWeather.TyphoonTrial && seasonal == LocalWeatherMod.Settings.RainActive;

    private static string L(string key) => ("LocalWeather_Panel" + key).Translate();

    private void Add(WeatherSection section, string icon, string title, string caption, string? tip = null, SkyMark mark = SkyMark.None) =>
        candidates.Add(new(section, new(icon, mark), $"<b>{title}</b>", $"<color=#D4DFE6>{caption}</color>", tip));

    internal WeatherPanel(PlanetTile tile, Climograph chart, RainYear? year, TileWindPreview.Result? previewWind, bool waiting = false)
    {
        float low = float.MaxValue, high = float.MinValue, swing = 0f;
        for (int q = 0; q < 4; q++)
        {
            var (day, night, _) = chart.Values(q);
            low = Math.Min(low, day);
            high = Math.Max(high, day);
            swing += (day - night) / 4f;
        }
        int firstVal = (int)Math.Round(GenTemperature.CelsiusTo(low, Prefs.TemperatureMode), MidpointRounding.AwayFromZero);
        int lastVal = (int)Math.Round(GenTemperature.CelsiusTo(high, Prefs.TemperatureMode), MidpointRounding.AwayFromZero);
        string first = firstVal.ToString();
        string last = lastVal.ToString();
        string end = high.ToStringTemperature("F0");
        if (lastVal == 0 && end.StartsWith("-")) end = end.Substring(1);
        string range = first == last ? end :
            (firstVal < 0 ? "LocalWeather_PanelAcross" : "LocalWeather_PanelBetween").Translate(first, end);
        Add(Summary, "temperature", range, L("Days"));

        var wind = WindTab.Read(tile);
        AddWind(wind, previewWind);

        void AddTemperatures()
        {
            if (low < 0) Add(Summary, "freezing", L("Freezes"), L("EvenDay"));
            if (high >= 30) Add(Summary, "temperature", L("Heat"), L("HotDays"), mark: SkyMark.MoreBad);
            if (swing >= 1) Add(Summary, "cool_nights", L("CoolNights"),
                "LocalWeather_PanelCooler".Translate(swing.ToStringTemperatureOffset("F0")));
            if (high < 16) Add(Summary, "temperature", L("CoolDays"), L("ShortSummer"), mark: SkyMark.LessBad);
        }

        if (live)
        {
            AddLive(tile, year, waiting);
            AddTemperatures();
            return;
        }

        TileStormClimate.TryGet(tile, out var climate);
        var all = climate.Spring.Active | climate.Summer.Active | climate.Autumn.Active | climate.Winter.Active;
        var always = climate.Spring.Active & climate.Summer.Active & climate.Autumn.Active & climate.Winter.Active;
        void Hazard(StormFamilies family, string icon, string name, string when, SkyMark mark = SkyMark.None)
        {
            if ((all & family) != 0) Add(Storms, icon, L(name), L(when), mark: mark);
        }

        // Lead with everyday conditions. When a frozen quarter makes the yearly average
        // uncertain, use the supported storm family instead of inventing a rain percentage.
        AddRain(year);
        bool seaWind = wind.Scores is { Exposure: > 0 };
        bool marine = (all & MarineRain) != 0;
        bool earlySnow = !marine && (all & InlandSnow) != 0;
        if (marine) Hazard(MarineRain, "rain", "LongRain", seaWind ? "SeaRain" : "PassingFronts");
        if (earlySnow) Hazard(InlandSnow, "snow", "HeavySnow", "ColdMonths", SkyMark.MoreBad);
        Hazard(Thunder, "thunder", "Thunder", (always & Thunder) != 0 ? "AllYear" : "Humid");
        if (year == null) Add(YearlyRain, "rain", L("Rain"), L("Unavailable"));

        // Reserve room for exceptional local hazards before filling in milder seasonal details.
        var risk = typhoons && storms ? TileTyphoons.RiskAt(tile) : TyphoonRisk.None;
        if (risk != TyphoonRisk.None)
            Add(Storms, "typhoon", L("Typhoons"), L(risk switch
            {
                TyphoonRisk.Rare => "TyphoonRare",
                TyphoonRisk.SummerAndAutumn => "TyphoonSeason",
                _ => "WarmSeas"
            }));
        Hazard(Blizzard, "blizzard", "Blizzards", "WinterRisk");
        Hazard(Monsoon, "monsoon", "Monsoon", "DaysOfRain");
        Hazard(Dust, "dust", "Dust", "BlowIn");
        Hazard(DryLightning, "dry_lightning", "Lightning", "Fires");
        if (!earlySnow) Hazard(InlandSnow, "snow", "HeavySnow", "ColdMonths", SkyMark.MoreBad);
        Hazard(CoastalSnow, "snow", "Snow", "ColdWeather");
        if ((all & Thunder) == 0) Hazard(Squall, "squall", "Thunder", "Evenings");
        Hazard(Settled, "clear", "Clear", "ClearSpells");

        if (previewWind == null && wind.Scores is { } factors && wind.Seasonal && wind.Strength > 0)
        {
            float change = RegionalWind.Factor(factors, 1, true, wind.Strength) -
                RegionalWind.Factor(factors, -1, true, wind.Strength);
            if (Math.Abs(change) >= WindTab.SeasonSplitMinimum)
                Add(Wind, change > 0 ? "summer_wind" : "winter_wind", L(change > 0 ? "SummerWind" : "WinterWind"), L("Stronger"));
        }
        if (seasonal && year is { SeasonalRainDisabled: false } &&
            WeatherTab.HasDistinctSeasons(tile, year, out _, out _) &&
            TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) && preview.Rain is RainPreviewKind.ModerateSeasonal or RainPreviewKind.StrongSeasonal)
            Add(WetAndDrySeasons, "wet_summer", L("WetSummer"), L("DryWinter"));
        AddTemperatures();
        if (year != null && RainText.Annual(year) == null)
            Add(YearlyRain, "rain", L("Rain"), L("Uncertain"));
    }

    private void AddRain(RainYear? year)
    {
        if (year == null || RainText.Annual(year) is not double average)
            return;
        int pct = RainText.Percent(average);
        string amount = pct switch
        {
            <= 1 => L("Rare"),
            >= 19 and <= 21 => L("Fifth"),
            >= 24 and <= 27 => L("Quarter"),
            >= 32 and <= 35 => L("Third"),
            _ => "LocalWeather_PanelPercent".Translate(pct)
        };
        Add(YearlyRain, pct <= 1 ? "no_rain" : "rain", L("Rain"), amount);
    }

    // The new weather's own days at this site. What matters most when choosing where to land comes first.
    private void AddLive(PlanetTile tile, RainYear? year, bool waiting)
    {
        if (year?.Live is not { } site)
        {
            Add(YearlyRain, "rain", L("Rain"), L(waiting ? "WindWait" : "Unavailable"));
            return;
        }
        void Hazard(HourKind kind, double least, string icon, string name, string? risk = null, SkyMark mark = SkyMark.None)
        {
            if (site[kind].Days < least) return;
            string tip = SiteWords.When(tile, site[kind]);
            Add(Storms, icon, L(name), SiteWords.Days(site[kind].Days), risk == null ? tip : L(risk) + "\n" + tip, mark);
        }

        AddRain(year);
        if (SiteWords.Seasons(tile, site) is var (wet, dry))
            Add(WetAndDrySeasons, "wet_summer", wet, dry, WeatherTab.Seasons(tile, year));
        if (site.Typhoons.Days >= .1 || site.GalesAYear > 0)
            Add(Storms, "typhoon", L("Typhoons"), SiteWords.Typhoons(site.Typhoons.Days),
                SiteWords.Gales(site.GalesAYear) + (site.Typhoons.Days > 0 ? "\n" + SiteWords.When(tile, site.Typhoons) : ""));
        if (site.WinterStorms.Days >= .1)
            Add(Storms, "deep_low", L("WinterStorms"), SiteWords.Typhoons(site.WinterStorms.Days),
                L("WinterStormsBring") + "\n" + SiteWords.When(tile, site.WinterStorms));
        Hazard(HourKind.Blizzard, .5, "blizzard", "Blizzards");
        Hazard(HourKind.Thunder, .5, "thunder", "Thunder");
        Hazard(HourKind.Dust, .5, "dust", "Dust");
        Hazard(HourKind.DryLightning, .5, "dry_lightning", "Lightning", "Fires");
        Hazard(HourKind.Snow, .5, "snow", "SnowDays");
        if (site.DryDays >= 8)
            Add(YearlyRain, "clear", L("DrySpells"), "LocalWeather_PanelDryDays".Translate(site.DryDays));
        Hazard(HourKind.Monsoon, 3, "monsoon", "Monsoon");
    }

    private void AddWind(WindTab legacy, TileWindPreview.Result? result)
    {
        string[] compass = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
        if (result == null)
        {
            int from = legacy.From ?? -1;
            string caption = legacy.Strength <= 0f ? L("WindStock") : L("Unavailable");
            if (legacy.Strength > 0f && legacy.Scores is { } scores)
                caption = WindTab.Change(RegionalWind.Factor(scores, 0f, legacy.Seasonal, legacy.Strength));
            Add(Wind, from is >= 0 and < 8 ? compass[from] : "breeze",
                from is >= 0 and < 8 ? L("Wind" + from) : L("WindTitle"), caption, legacy.Describe());
            return;
        }
        if (result.Estimate is not { } wind)
        {
            Add(Wind, "breeze", L("WindTitle"), L(ReferenceEquals(result, TileWindPreview.Pending) ? "WindWait" : "Unavailable"));
            return;
        }

        bool vanilla = wind.Speed == TurbineMode.Vanilla;
        string unit = vanilla ? "%" : " W";
        string Value(float amount) => amount.ToString("F0") + unit;
        string direction = wind.From < 0 ? "breeze" : compass[wind.From];
        float mean = MathF.Round(wind.MeanMs, 1);
        string title = (wind.From < 0 ? "" : direction + " · ") + mean.ToString("F1") + " m/s";
        string label = L(mean switch
        {
            < 0.5f => "WindCalm",
            < 3f => "WindLight",
            < 6f => "WindModerate",
            < 10f => "WindStrong",
            _ => "WindVeryStrong"
        });
        string tip = wind.From < 0 ? "" :
            "LocalWeather_WindFrom".Translate(("LocalWeather_WindDirection" + wind.From).Translate()) + "\n";
        tip += L("WindQuarters") + " " + string.Join(" / ", Array.ConvertAll(wind.SeasonalMs, m => m.ToString("F1"))) + " m/s";
        tip += "\n\n" + L("WindTurbine");
        tip += "\n" + "LocalWeather_PanelWindModes".Translate(
            ("LocalWeather_Turbine" + wind.Speed).Translate(), ("LocalWeather_Turbine" + wind.Direction).Translate());
        tip += "\n" + L(vanilla ? "WindEfficiency" : "WindOutput") + " · " + Value(wind.Best);
        if (wind.Direction != TurbineMode.Vanilla)
            tip += "\n" + "LocalWeather_PanelWindAxes".Translate(Value(wind.NorthSouth), Value(wind.EastWest));
        tip += "\n" + (vanilla ? L("WindRetention") :
            "LocalWeather_PanelWindLulls".Translate((wind.WeakShare * 100).ToString("F0")).ToString());
        tip += "\n" + L("WindBasis");
        Add(Wind, direction, title, label, tip);
    }

    /// <summary>Icons and rows grow into the room the tab has left, up to 64 pixels, and never shrink below 40.</summary>
    internal float Draw(float x, float y, float width, float room, PlanetTile tile, string climateTip)
    {
        int count = 0;
        foreach (var card in candidates)
        {
            if (!WeatherInformation.IsShown(tile, card.Section)) continue;
            visible[count++] = card;
            if (count == visible.Length) break;
        }
        if (count == 0) return 0;
        float cell = width / 3;
        const float gap = 1f;
        Span<float> titles = stackalloc float[3];
        Span<float> captions = stackalloc float[3];
        var anchor = Text.Anchor;
        float top = y;
        try
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            // At least a two-line caption, so sites side by side get the same size.
            float words = 3f * Text.LineHeight;
            for (int i = 0; i < count; i++)
                words = Math.Max(words, Text.CalcHeight(visible[i].Title, cell - 6) + Text.CalcHeight(visible[i].Caption, cell - 6));
            float share = room / 2f - 1f, iconSize = Mathf.Floor(Mathf.Clamp(share - words - gap - 10f, 40f, 64f));
            float least = Mathf.Floor(Mathf.Clamp(share, 110f, iconSize + gap + words + 14f));
            for (int row = 0; row < count; row += 3)
            {
                int end = Math.Min(row + 3, count);
                float h = least;
                for (int i = row; i < end; i++)
                {
                    int col = i - row;
                    titles[col] = Text.CalcHeight(visible[i].Title, cell - 6);
                    captions[col] = Text.CalcHeight(visible[i].Caption, cell - 6);
                    h = Math.Max(h, iconSize + gap + titles[col] + captions[col] + 10f);
                }
                Widgets.DrawBoxSolid(new Rect(x, y, width, h), new Color(.12f, .16f, .19f));
                for (int i = row; i < end; i++)
                {
                    float left = x + (i - row) * cell;
                    var card = visible[i];
                    if (i > row) Widgets.DrawBoxSolid(new Rect(left, y + 10, 1, h - 20), new Color(.23f, .29f, .33f));
                    // Center each group independently when only one caption wraps.
                    float title = titles[i - row], caption = captions[i - row];
                    float iconY = y + (h - iconSize - gap - title - caption) / 2;
                    float titleY = iconY + iconSize + gap;
                    WeatherIcons.Draw(new Rect(left + (cell - iconSize) / 2, iconY, iconSize, iconSize), card.Icon);
                    Widgets.Label(new Rect(left + 3, titleY, cell - 6, title), card.Title);
                    Widgets.Label(new Rect(left + 3, titleY + title, cell - 6, caption), card.Caption);
                    if (card.Tip != null)
                        TooltipHandler.TipRegion(new Rect(left, y, cell, h), card.Tip);
                    if (card.Section == Storms && climateTip.Length > 0)
                        TooltipHandler.TipRegion(new Rect(left, y, cell, h), climateTip);
                }
                y += h + 1;
            }
        }
        finally { Text.Anchor = anchor; }
        return y - top;
    }
}
