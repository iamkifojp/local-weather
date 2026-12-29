// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class WeatherTab : WITab
{
    private System.WeakReference<World>? world;
    private PlanetTile pinned = PlanetTile.Invalid;
    private Vector2 scroll;
    private float height;
    private Site? selected, comparison;
    private TileWindPreview windPreview = new();
    private bool choosing;

    public WeatherTab()
    {
        labelKey = "LocalWeather_Tab";
        tutorTag = "LocalWeather";
    }

    public override bool IsVisible => LocalWeatherMod.Settings.ShowWeatherPreview &&
        TileClimateReader.TryGetRootSurface(SelPlanetTile, out _, out _) && !SelTile.WaterCovered &&
        WeatherInformation.AnyShown(SelPlanetTile);

    internal void Open()
    {
        Find.WorldInterface.inspectPane.OpenTabType = GetType();
        OnOpen();
    }

    public override void OnOpen() => scroll = default;

    public override void Notify_ClearingAllMapsMemory()
    {
        world = null;
        pinned = PlanetTile.Invalid;
        selected = comparison = null;
        windPreview = new();
        scroll = default;
    }

    internal void TogglePin()
    {
        pinned = pinned.Valid ? PlanetTile.Invalid : SelPlanetTile;
        scroll = default;
    }

    protected override void UpdateSize()
    {
        if (world == null || !world.TryGetTarget(out var previous) || previous != Find.World || choosing != WeatherInformation.ChoosingSite)
        {
            Notify_ClearingAllMapsMemory();
            world = new(Find.World);
            choosing = WeatherInformation.ChoosingSite;
        }
        size = new Vector2(Math.Min(UI.screenWidth, Comparing ? 920f : 480f), Math.Min(620f, PaneTopY - 32f));
    }

    private bool Comparing => pinned.Valid && pinned != SelPlanetTile;

    internal static bool HasDistinctSeasons(PlanetTile tile, RainYear? year, out double wet, out double dry)
    {
        wet = dry = 0;
        if (year?.Live is { } site)
        {
            if (site.WetStart is not { } from) return false;
            (wet, dry) = (site.Half(from), site.Half(from + 6));
            return true;
        }
        if (SiteForecast.Applies) return false;
        if (!LocalWeatherMod.Settings.RainActive || year?.SeasonalRainDisabled == true ||
            year == null || !TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview) ||
            preview.Rain == RainPreviewKind.None)
            return false;
        // OffsetFromSeasonCycle crosses zero a quarter year after midwinter.
        int start = ((int)Season.Winter.GetMiddleTwelfth(Find.WorldGrid.LongLatOf(tile).y) + 3) % 12;
        if (RainText.Half(year, start) is not double warm || RainText.Half(year, start + 6) is not double cool)
            return false;
        wet = warm;
        dry = cool;
        return RainText.Distinct(wet, dry);
    }

    internal static string Seasons(PlanetTile tile, RainYear? year)
    {
        if (SiteForecast.Applies)
            return year == null ? "LocalWeather_Unknown".Translate() :
                !HasDistinctSeasons(tile, year, out double rainy, out double drier) ? "LocalWeather_Steady".Translate() :
                "LocalWeather_Distinct".Translate() + "\n" + "LocalWeather_Contrast".Translate(RainText.Percent(rainy), RainText.Percent(drier));
        if (!LocalWeatherMod.Settings.RainActive || year?.SeasonalRainDisabled == true)
            return "LocalWeather_Steady".Translate();
        if (year == null || !TileWeatherReadout.TryEvaluate(tile, tile.Tile, out var preview))
            return "LocalWeather_Unknown".Translate();
        // OffsetFromSeasonCycle crosses zero a quarter year after midwinter.
        int start = ((int)Season.Winter.GetMiddleTwelfth(Find.WorldGrid.LongLatOf(tile).y) + 3) % 12;
        if (RainText.Half(year, start) is not double wet || RainText.Half(year, start + 6) is not double dry)
            return "LocalWeather_Unknown".Translate();
        if (preview.Rain == RainPreviewKind.None || !RainText.Distinct(wet, dry))
            return "LocalWeather_Steady".Translate();
        return "LocalWeather_Distinct".Translate() + "\n" +
            "LocalWeather_Contrast".Translate(RainText.Percent(wet), RainText.Percent(dry));
    }

    internal static string RainSummary(RainYear year)
    {
        string heading = "LocalWeather_TypicalRain".Translate().ToString();
        if (RainText.Annual(year) is double annual)
            heading += " " + "LocalWeather_AnnualRain".Translate(RainText.Percent(annual));
        if (year.Range is not { } range) return heading;
        int low = RainText.Percent(range.Low), high = RainText.Percent(range.High);
        return low == high ? heading : heading + "\n" + "LocalWeather_AnnualRainRange".Translate(low, high);
    }

    private sealed class Site(PlanetTile tile, RainYear? year, RainCompatibility? policy, string? reason)
    {
        private readonly TemperatureDisplayMode units = Prefs.TemperatureMode;
        private readonly bool incidents = TemperatureExtremes.IncidentsEnabled;
        private readonly bool variation = TemperatureExtremes.VariationEnabled;
        private readonly SwingModifier swing = TemperatureSwing.ForTile(tile);
        internal readonly Climograph Chart = new(tile, year);
        private StormPreview? storms;

        internal (string? Climate, string? Outlook) StormRows()
        {
            var access = WeatherInformation.Ask(tile, WeatherSection.Storms);
            if (access.Kind != WeatherAccessKind.Shown) return default;
            if (storms == null || !storms.Matches) storms = new StormPreview(tile);
            return (storms.ClimateText, storms.Read());
        }

        private WeatherPanel? panel;
        private TileWindPreview.Result? wind;
        internal float Cards(float x, float y, float width, float room, string? climate, TileWindPreview preview)
        {
            var next = LiveAtmosphere.Wanted && WeatherInformation.IsShown(tile, WeatherSection.Wind)
                ? preview.Read(tile) : null;
            if (panel == null || !panel.Current || !ReferenceEquals(wind, next))
            {
                wind = next;
                panel = new WeatherPanel(tile, Chart, year, wind, reason == SiteForecast.Waiting);
            }
            return panel.Draw(x, y, width, room, tile, climate ?? "");
        }

        internal readonly string Title = tile.Tile.PrimaryBiome.LabelCap;
        internal readonly string Subtitle = Location(tile);

        private static string Location(PlanetTile tile)
        {
            var layer = tile.Layer;
            var at = layer.LongLatOf(tile);
            bool coast = false;
            for (int i = 0; i < layer.GetTileNeighborCount(tile); i++)
                if (layer.GetTileNeighbor(tile, i).Tile.WaterCovered) { coast = true; break; }
            string setting = coast ? "LocalWeather_PanelCoast".Translate() : tile.Tile.hilliness.GetLabelCap();
            var season = Quadrum.Aprimay.GetSeason(at);
            string region = season is Season.PermanentSummer or Season.PermanentWinter
                ? season.LabelCap() : $"{at.y:F1}°, {at.x:F1}°";
            return $"{setting}   ·   {region}";
        }

        internal string? Locks()
        {
            if (WeatherInformation.Rule == null) return null;
            var seen = new System.Collections.Generic.List<string>();
            for (var part = WeatherSection.Summary; part <= WeatherSection.TemperatureExtremes; part++)
            {
                var access = WeatherInformation.Ask(tile, part);
                if (access.Kind != WeatherAccessKind.Locked) continue;
                string message = WeatherInformation.Reason(access);
                if (!seen.Contains(message)) seen.Add(message);
            }
            return seen.Count == 0 ? null : string.Join("\n", seen);
        }

        private string[]? rows;
        internal string[] Rows => rows ??= Describe(tile, year, policy);

        // Keep the longer rain breakdown off the main panel. Recheck permissions at hover time.
        internal string HeaderTip()
        {
            var lines = new System.Collections.Generic.List<string>();
            for (int i = 0; i <= 8; i++)
                if (Row(i) is { Length: > 0 } line) lines.Add(line);
            if (year != null && ShowsQuarters && ShowsAverage) lines.Add("LocalWeather_RainLimits".Translate());
            return string.Join("\n", lines);
        }

        private static WeatherSection SectionOf(int row) => row switch
        {
            1 => WeatherSection.Summary,
            2 => WeatherSection.WetAndDrySeasons,
            3 or 8 => WeatherSection.YearlyRain,
            _ => WeatherSection.Quarters,
        };

        /// <summary>A row's text, the reason it is locked, or null. The place's name always shows.</summary>
        internal string? Row(int row) => row switch
        {
            0 => Rows[0],
            4 or 5 or 6 or 7 when !ShowsAverage => null,
            1 when !ShowsAverage => WeatherInformation.Show(tile, WeatherSection.Summary, Rows[9]),
            // The range runs from the driest quarter to the wettest.
            1 when !WeatherInformation.IsShown(tile, WeatherSection.Quarters) => WeatherInformation.Show(tile, WeatherSection.Summary, Rows[10]),
            // One reason is enough for the four quarters, and the note below the forecast needs none.
            5 or 6 or 7 or 8 when WeatherInformation.Ask(tile, SectionOf(row)).Kind == WeatherAccessKind.Locked => null,
            _ => WeatherInformation.Show(tile, SectionOf(row), Rows[row]),
        };

        internal bool ShowsQuarters => WeatherInformation.IsShown(tile, WeatherSection.Quarters);
        internal WeatherAccess RangeAccess => WeatherInformation.Ask(tile, WeatherSection.TemperatureExtremes);
        internal WeatherAccess ChartAccess => WeatherInformation.Ask(tile, WeatherSection.Climograph);
        internal bool ShowsAverage => WeatherInformation.IsShown(tile, WeatherSection.YearlyRain);

        internal readonly int? Average = year != null && RainText.Annual(year) is double avg ? RainText.Percent(avg) : null;

        internal bool Matches(PlanetTile other, RainYear? data, RainCompatibility? rules, string? why) =>
            tile == other && units == Prefs.TemperatureMode && swing == TemperatureSwing.ForTile(tile) &&
            incidents == TemperatureExtremes.IncidentsEnabled && variation == TemperatureExtremes.VariationEnabled &&
            ReferenceEquals(year, data) && ReferenceEquals(policy, rules) && reason == why;

        private static string[] Describe(PlanetTile tile, RainYear? year, RainCompatibility? policy)
        {
            TileWeatherReadout.TryFormat(tile, tile.Tile, out string summary, out string tip);
            var location = Find.WorldGrid.LongLatOf(tile);
            string[] rows = new string[11];
            rows[0] = $"{tile.Tile.PrimaryBiome.LabelCap} · {location.y:F1}°, {location.x:F1}°";
            rows[1] = summary;
            TileWeatherReadout.TryFormat(tile, tile.Tile, out rows[9], out _, yearly: false, quarters: false);
            TileWeatherReadout.TryFormat(tile, tile.Tile, out rows[10], out _, quarters: false);
            rows[2] = Seasons(tile, year);
            rows[3] = year == null ? tip : RainSummary(year);
            for (int i = 0; i < 4; i++)
            {
                var q = QuadrumUtility.QuadrumsInChronologicalOrder[i];
                rows[4 + i] = $"{q.Label()} · {q.GetSeason(location).LabelCap()}";
                if (year != null) rows[4 + i] += "\n" + RainText.Quarter(year, i);
            }
            rows[8] = policy?.Events == true && year != null ? "LocalWeather_RainEvents".Translate().ToString() : "";
            return rows;
        }

        internal static Site Read(PlanetTile tile, ref Site? cached)
        {
            var year = TileRain.ForTile(tile, out var policy, out var reason);
            if (cached == null || !cached.Matches(tile, year, policy, reason))
                cached = new(tile, year, policy, reason);
            return cached;
        }
    }

    protected override void FillTab()
    {
        Text.Font = GameFont.Small;
        bool compare = Comparing;
        Site left = Site.Read(SelPlanetTile, ref selected);
        Site? right = compare ? Site.Read(pinned, ref comparison) : null;
        float width = size.x - 40f;
        float column = compare ? (width - 16f) / 2 : width;
        Header(left, 12, compare ? "LocalWeather_Selected" : pinned.Valid ? "LocalWeather_Pinned" : null, !compare);
        if (right != null) Header(right, column + 28, "LocalWeather_Pinned", true);
        if (Widgets.ButtonText(new Rect(width - 96, 10, 100, 30),
            (pinned.Valid ? "LocalWeather_Clear" : "LocalWeather_Pin").Translate()))
            TogglePin();

        Rect outer = new(12, 62, width + 16, size.y - 70);
        Widgets.BeginScrollView(outer, ref scroll, new Rect(0, 0, width, Math.Max(height, outer.height)));
        try
        {
            float y = 0;
            var local = left.StormRows();
            var other = right?.StormRows() ?? default;
            // An urgent change in play should stay above the long-term climate.
            y += Math.Max(Draw(0, y, column, local.Outlook, true),
                Draw(column + 16, y, column, other.Outlook, true));
            var first = new ChartSection(left);
            var second = right == null ? default : new ChartSection(right);
            var scale = first.Visible?.SharedScale(second.Visible, first.HasRanges, second.HasRanges)
                ?? second.Visible?.SharedScale(null, second.HasRanges) ?? default;
            float chartHeight = first.DrawChart(0, y, column, scale);
            if (right != null)
                chartHeight = Math.Max(chartHeight, second.DrawChart(column + 16, y, column, scale));
            y += chartHeight;
            string? locks = left.Locks(), otherLocks = right?.Locks();
            float room = outer.height - y - Math.Max(RowHeight(column, locks), RowHeight(column, otherLocks)) - (right == null ? 0f : 60f);
            float cards = left.Cards(0, y, column, room, local.Climate, windPreview);
            if (right != null)
                cards = Math.Max(cards, right.Cards(column + 16, y, column, room, other.Climate, windPreview));
            y += cards;
            y += Math.Max(Draw(0, y, column, locks, false),
                Draw(column + 16, y, column, otherLocks, false));
            if (right?.Average is int b && left.Average is int a && left.ShowsAverage && right.ShowsAverage)
            {
                string difference = a == b ? "LocalWeather_SameRain".Translate(a) :
                    (a > b ? "LocalWeather_MoreRain" : "LocalWeather_LessRain").Translate(a, b);
                y += Draw(0, y, width, difference, true);
            }
            height = y;
        }
        finally { Widgets.EndScrollView(); }

        void Header(Site site, float x, string? role, bool button)
        {
            float available = column - (button ? 113 : 8);
            Text.Font = GameFont.Medium;
            if (Text.CalcSize(site.Title).x > available) Text.Font = GameFont.Small;
            Widgets.Label(new Rect(x, 4, available, 32), site.Title);
            Text.Font = GameFont.Small;
            string subtitle = role == null ? site.Subtitle : $"{role.Translate()}   ·   {site.Subtitle}";
            Widgets.Label(new Rect(x, 34, available, 25), subtitle);
            Rect header = new(x, 4, available, 54);
            if (Mouse.IsOver(header)) TooltipHandler.TipRegion(header, site.HeaderTip());
        }
    }

    private readonly struct ChartSection(Site site)
    {
        private readonly Climograph? graph = site.Chart;
        private readonly WeatherAccess chart = site.ChartAccess;
        private readonly bool quarters = site.ShowsQuarters;
        private readonly WeatherAccess ranges = site.RangeAccess;
        internal Climograph? Visible => chart.Kind == WeatherAccessKind.Shown ? graph : null;
        internal bool HasRanges => ranges.Kind == WeatherAccessKind.Shown;

        internal float DrawChart(float x, float y, float width, Climograph.Scale scale)
        {
            if (chart.Kind != WeatherAccessKind.Shown) return 0;
            graph!.Draw(x, y, width, scale, HasRanges, quarters);
            return Climograph.Height;
        }
    }

    private static float RowHeight(float width, string? text) => string.IsNullOrEmpty(text) ? 0f : Text.CalcHeight(text, width - 12) + 8;

    private static float Draw(float x, float y, float width, string? text, bool highlight)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        float h = Text.CalcHeight(text, width - 12) + 6;
        Rect row = new(x, y, width, h);
        if (highlight) Widgets.DrawLightHighlight(row);
        Widgets.Label(new Rect(x + 6, y + 3, width - 12, h), text);
        return h + 2;
    }
}
