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
    private sealed record Card(WeatherSection Section, Texture2D Icon, string Title, string Caption);
    private readonly List<Card> candidates = [];
    private readonly Card[] visible = new Card[6];
    private static readonly Dictionary<string, Texture2D> textures = new();
    private readonly float windStrength = TileWindFactor.ActiveStrength;
    private readonly bool storms = ScheduledWeather.IsActive, typhoons = ScheduledWeather.TyphoonTrial;
    private readonly bool seasonal = LocalWeatherMod.Settings.RainActive;

    internal bool Current => windStrength == TileWindFactor.ActiveStrength && storms == ScheduledWeather.IsActive &&
        typhoons == ScheduledWeather.TyphoonTrial && seasonal == LocalWeatherMod.Settings.RainActive;

    private static string L(string key) => ("LocalWeather_Panel" + key).Translate();

    private void Add(WeatherSection section, string icon, string title, string caption)
    {
        if (!textures.TryGetValue(icon, out var texture))
            textures[icon] = texture = ContentFinder<Texture2D>.Get("PlanetsmithLocalWeather/Panel/" + icon);
        candidates.Add(new(section, texture, $"<b>{title}</b>", $"<color=#D4DFE6>{caption}</color>"));
    }

    internal WeatherPanel(PlanetTile tile, Climograph chart, RainYear? year)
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
        Add(Summary, high < 16 ? "cold" : "hot", range, L("Days"));

        TileStormClimate.TryGet(tile, out var climate);
        var all = climate.Spring.Active | climate.Summer.Active | climate.Autumn.Active | climate.Winter.Active;
        var always = climate.Spring.Active & climate.Summer.Active & climate.Autumn.Active & climate.Winter.Active;
        void Hazard(StormFamilies family, string icon, string name, string when)
        {
            if ((all & family) != 0) Add(Storms, icon, L(name), L(when));
        }

        // Lead with everyday conditions. When a frozen quarter makes the yearly average
        // uncertain, use the supported storm family instead of inventing a rain percentage.
        if (year != null && RainText.Annual(year) is double average)
        {
            int pct = RainText.Percent(average);
            string amount = pct switch
            {
                <= 1 => L("Rare"),
                >= 19 and <= 21 => L("Fifth"),
                >= 24 and <= 27 => L("Quarter"),
                >= 32 and <= 35 => L("Third"),
                _ => "LocalWeather_PanelPercent".Translate(pct)
            };
            Add(YearlyRain, pct <= 1 ? "dry" : "rain", L("Rain"), amount);
        }
        var wind = WindTab.Read(tile);
        bool seaWind = wind.Scores is { Exposure: > 0 };
        bool marine = (all & MarineRain) != 0;
        bool earlySnow = !marine && (all & InlandSnow) != 0;
        if (marine) Hazard(MarineRain, "rain", "LongRain", seaWind ? "SeaRain" : "PassingFronts");
        if (earlySnow) Hazard(InlandSnow, "snow", "HeavySnow", "ColdMonths");
        Hazard(Thunder, "storm", "Thunder", (always & Thunder) != 0 ? "AllYear" : "Humid");
        if (year == null) Add(YearlyRain, "rain", L("Rain"), L("Unavailable"));

        if (wind.From is int octant and >= 0 and < 8)
        {
            string[] directions = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
            Add(Wind, directions[octant], L("Wind" + octant), wind.Scores is { } scores
                ? L(scores.Exposure > 0 ? "OffSea" : "Land") : L("Prevailing"));
        }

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
        Hazard(DryLightning, "storm", "Lightning", "Fires");
        if (!earlySnow) Hazard(InlandSnow, "snow", "HeavySnow", "ColdMonths");
        Hazard(CoastalSnow, "snow", "Snow", "ColdWeather");
        if ((all & Thunder) == 0) Hazard(Squall, "storm", "Thunder", "Evenings");
        Hazard(Settled, "sun", "Clear", "ClearSpells");

        if (wind.Scores is { } factors && wind.Seasonal && wind.Strength > 0)
        {
            float change = RegionalWind.Factor(factors, 1, true, wind.Strength) -
                RegionalWind.Factor(factors, -1, true, wind.Strength);
            if (Math.Abs(change) >= WindTab.SeasonSplitMinimum)
                Add(Wind, change > 0 ? "breeze" : "frost", L(change > 0 ? "SummerWind" : "WinterWind"), L("Stronger"));
        }
        if (seasonal && year is { SeasonalRainDisabled: false } &&
            WeatherTab.HasDistinctSeasons(tile, year, out _, out _) &&
            TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) && preview.Rain is RainPreviewKind.ModerateSeasonal or RainPreviewKind.StrongSeasonal)
            Add(WetAndDrySeasons, "sun", L("WetSummer"), L("DryWinter"));
        if (low < 0) Add(Summary, "frost", L("Freezes"), L("EvenDay"));
        if (high >= 30) Add(Summary, "sun", L("Heat"), L("HotDays"));
        if (swing >= 1) Add(Summary, "moon", L("CoolNights"),
            "LocalWeather_PanelCooler".Translate(swing.ToStringTemperatureOffset("F0")));
        if (high < 16) Add(Summary, "sun", L("CoolDays"), L("ShortSummer"));
        if (year != null && RainText.Annual(year) == null)
            Add(YearlyRain, "rain", L("Rain"), L("Uncertain"));
    }

    internal float Draw(float x, float y, float width, PlanetTile tile, string climateTip)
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
        const float iconSize = 40f, gap = 1f;
        Span<float> titles = stackalloc float[3];
        Span<float> captions = stackalloc float[3];
        var anchor = Text.Anchor;
        float top = y;
        try
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            for (int row = 0; row < count; row += 3)
            {
                int end = Math.Min(row + 3, count);
                float h = 110f;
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
                    GUI.DrawTexture(new Rect(left + (cell - iconSize) / 2, iconY, iconSize, iconSize), card.Icon);
                    Widgets.Label(new Rect(left + 3, titleY, cell - 6, title), card.Title);
                    Widgets.Label(new Rect(left + 3, titleY + title, cell - 6, caption), card.Caption);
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
