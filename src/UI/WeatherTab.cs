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
        scroll = default;
    }

    internal void TogglePin()
    {
        pinned = pinned.Valid ? PlanetTile.Invalid : SelPlanetTile;
        scroll = default;
    }

    protected override void UpdateSize()
    {
        if (world == null || !world.TryGetTarget(out var previous) || previous != Find.World)
        {
            Notify_ClearingAllMapsMemory();
            world = new(Find.World);
        }
        size = new Vector2(Math.Min(UI.screenWidth, Comparing ? 780f : 460f), Math.Min(650f, PaneTopY - 32f));
    }

    private bool Comparing => pinned.Valid && pinned != SelPlanetTile;

    internal static string Seasons(PlanetTile tile, RainYear? year)
    {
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
            if (access.Kind == WeatherAccessKind.Hidden) return default;
            if (access.Kind == WeatherAccessKind.Locked) return (WeatherInformation.Reason(access), null);
            if (storms == null || !storms.Matches) storms = new StormPreview(tile);
            return (storms.ClimateText, storms.Read());
        }

        private WindTab? wind;
        private string windText = "";

        internal string Wind()
        {
            var current = WindTab.Read(tile);
            if (wind != current)
            {
                wind = current;
                windText = current.Describe();
            }
            return windText;
        }

        private string[]? rows;
        internal string[] Rows => rows ??= Describe(tile, year, policy, Chart);
        internal const int RowCount = 9;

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
            1 when !ShowsAverage => WeatherInformation.Show(tile, WeatherSection.Summary, Rows[9]),
            // The range runs from the driest quarter to the wettest.
            1 when !WeatherInformation.IsShown(tile, WeatherSection.Quarters) => WeatherInformation.Show(tile, WeatherSection.Summary, Rows[10]),
            // One reason is enough for the four quarters, and the note below the forecast needs none.
            5 or 6 or 7 or 8 when WeatherInformation.Ask(tile, SectionOf(row)).Kind == WeatherAccessKind.Locked => null,
            _ => WeatherInformation.Show(tile, SectionOf(row), Rows[row]),
        };

        internal string? WindRow() => WeatherInformation.Show(tile, WeatherSection.Wind, Wind());
        internal WeatherAccess RangeAccess => WeatherInformation.Ask(tile, WeatherSection.TemperatureExtremes);
        internal WeatherAccess ChartAccess => WeatherInformation.Ask(tile, WeatherSection.Climograph);
        internal bool ShowsAverage => WeatherInformation.IsShown(tile, WeatherSection.YearlyRain);

        internal readonly int? Average = year != null && RainText.Annual(year) is double avg ? RainText.Percent(avg) : null;

        internal bool Matches(PlanetTile other, RainYear? data, RainCompatibility? rules, string? why) =>
            tile == other && units == Prefs.TemperatureMode && swing == TemperatureSwing.ForTile(tile) &&
            incidents == TemperatureExtremes.IncidentsEnabled && variation == TemperatureExtremes.VariationEnabled &&
            ReferenceEquals(year, data) && ReferenceEquals(policy, rules) && reason == why;

        private static string[] Describe(PlanetTile tile, RainYear? year, RainCompatibility? policy, Climograph chart)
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
                var (day, night, _) = chart.Values(i);
                string temperatures = "LocalWeather_DayNight".Translate(day.ToStringTemperature(), night.ToStringTemperature());
                rows[4 + i] = $"{q.Label()} · {q.GetSeason(location).LabelCap()}\n{temperatures}";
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
        Widgets.Label(new Rect(12, 10, column - 112, 28), (pinned == SelPlanetTile ?
            "LocalWeather_Pinned" : "LocalWeather_Selected").Translate());
        if (compare) Widgets.Label(new Rect(column + 28, 10, column - 112, 28), "LocalWeather_Pinned".Translate());
        if (Widgets.ButtonText(new Rect(width - 96, 6, 106, 28),
            (pinned.Valid ? "LocalWeather_Clear" : "LocalWeather_Pin").Translate()))
            TogglePin();

        Rect outer = new(12, 40, width + 16, size.y - 50);
        Widgets.BeginScrollView(outer, ref scroll, new Rect(0, 0, width, Math.Max(height, outer.height)));
        try
        {
            float y = 0;
            if (right?.Average is int b && left.Average is int a && left.ShowsAverage && right.ShowsAverage)
            {
                string difference = a == b ? "LocalWeather_SameRain".Translate(a) :
                    (a > b ? "LocalWeather_MoreRain" : "LocalWeather_LessRain").Translate(a, b);
                y += Draw(0, y, width, difference, true);
            }
            for (int i = 0; i < Site.RowCount; i++)
            {
                if (i == 3)
                {
                    float windHeight = Draw(0, y, column, left.WindRow(), true);
                    if (right != null)
                        windHeight = Math.Max(windHeight, Draw(column + 16, y, column, right.WindRow(), true));
                    y += windHeight;
                    if (windHeight > 0f && WindSpeedPatch.IsActive && TileWindFactor.ActiveStrength > 0f)
                        y += Draw(0, y, width, "LocalWeather_WindTurbines".Translate(), false);

                    // A longer climate description on one side must not move its forecast below the other.
                    var local = left.StormRows();
                    var pinnedRows = right?.StormRows() ?? default;
                    y += Math.Max(Draw(0, y, column, local.Climate, true),
                        Draw(column + 16, y, column, pinnedRows.Climate, true));
                    y += Math.Max(Draw(0, y, column, local.Outlook, true),
                        Draw(column + 16, y, column, pinnedRows.Outlook, true));

                    var first = new ChartSection(left);
                    var second = right == null ? default : new ChartSection(right);
                    var scale = first.Visible?.SharedScale(second.Visible, first.HasRanges, second.HasRanges)
                        ?? second.Visible?.SharedScale(null, second.HasRanges) ?? default;
                    float chartHeight = first.DrawChart(0, y, column, scale);
                    if (right != null)
                        chartHeight = Math.Max(chartHeight, second.DrawChart(column + 16, y, column, scale));
                    y += chartHeight;
                    float rangeHeight = first.DrawRanges(0, y, column);
                    if (right != null)
                        rangeHeight = Math.Max(rangeHeight, second.DrawRanges(column + 16, y, column));
                    y += rangeHeight;
                }
                float h = Draw(0, y, column, left.Row(i), i is 0 or 2 or 3, i == 2);
                if (right != null)
                    h = Math.Max(h, Draw(column + 16, y, column, right.Row(i), i is 0 or 2 or 3, i == 2));
                y += h;
            }
            height = y;
            // The note explains the rain numbers, so it goes with them.
            if (left.ShowsAverage || right is { ShowsAverage: true })
                height += Draw(0, y, width, "LocalWeather_RainLimits".Translate(), false);
        }
        finally { Widgets.EndScrollView(); }
    }

    private readonly struct ChartSection(Site site)
    {
        private readonly Climograph? graph = site.Chart;
        private readonly WeatherAccess chart = site.ChartAccess;
        private readonly WeatherAccess ranges = site.RangeAccess;
        internal Climograph? Visible => chart.Kind == WeatherAccessKind.Shown ? graph : null;
        internal bool HasRanges => ranges.Kind == WeatherAccessKind.Shown;

        internal float DrawChart(float x, float y, float width, Climograph.Scale scale)
        {
            if (chart.Kind == WeatherAccessKind.Hidden) return 0;
            if (chart.Kind == WeatherAccessKind.Locked) return Draw(x, y, width, WeatherInformation.Reason(chart), false);
            graph!.Draw(x, y, width, scale, HasRanges);
            return Climograph.Height;
        }

        internal float DrawRanges(float x, float y, float width)
        {
            if (ranges.Kind == WeatherAccessKind.Hidden) return 0;
            if (!HasRanges) return Draw(x, y, width, WeatherInformation.Reason(ranges), false);
            var preview = graph!.Preview;
            float h = Draw(x, y, width, preview.Summary, true);
            if (preview.Tip is string tip)
                TooltipHandler.TipRegion(new Rect(x, y, width, h), tip);
            return h;
        }
    }

    private static float Draw(float x, float y, float width, string? text, bool highlight, bool threshold = false)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        float h = Text.CalcHeight(text, width - 12) + 6;
        Rect row = new(x, y, width, h);
        if (highlight) Widgets.DrawLightHighlight(row);
        Widgets.Label(new Rect(x + 6, y + 3, width - 12, h), text);
        if (threshold) TooltipHandler.TipRegion(row, "LocalWeather_Threshold".Translate());
        return h + 2;
    }
}
