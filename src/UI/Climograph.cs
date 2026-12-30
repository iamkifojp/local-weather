// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class Climograph
{
    private readonly bool live = SiteForecast.Applies;

    /// <summary>The new weather has no storm extras to explain, so the cards below get that row.</summary>
    internal float Height => live && !hasExtraRain && !hasExtraSnow ? 220f : 260f;
    private static readonly Color Rain = new Color32(51, 158, 255, 255);
    private static readonly Color Snow = new Color32(214, 220, 227, 255);
    private static readonly Color ExtraRain = new(Rain.r, Rain.g, Rain.b, .45f);
    private static readonly Color ExtraSnow = new(Snow.r, Snow.g, Snow.b, .45f);
    private static readonly Color Gold = new(1f, .85f, .5f);
    private static readonly Color Outline = new(.06f, .1f, .15f);
    private bool hasSnow;
    private bool hasExtraRain, hasExtraSnow;

    // Keep the matched ordinary trajectory. Storms can displace either component.
    private readonly record struct Bar(Precipitation Local, Precipitation Ordinary)
    {
        internal double SolidRain => Math.Min(Local.Rain, Ordinary.Rain);
        internal double SolidSnow => Math.Min(Local.Snow, Ordinary.Snow);
        internal double Total => Math.Min(1, Local.Rain + Local.Snow);
    }

    private static readonly Color Day = new(1f, .65f, .28f);
    private static readonly Color Night = new(.58f, .91f, 1f);
    private readonly float[] day = new float[4], night = new float[4];
    private readonly Bar?[] bars = new Bar?[4];
    private readonly RainRange?[] ranges = new RainRange?[4];
    private readonly string tip;
    private readonly string[] details = new string[4];
    private readonly Lazy<TemperaturePreview> preview;
    internal TemperaturePreview Preview => preview.Value;
    private Scale? lastScale;
    private readonly string[] temperatures = new string[5], percentages = new string[5];
    private readonly string[] labels = new string[4];
    internal readonly record struct Scale(float Low, float Step, int RainStep);

    // RimWorld 1.7 ignores the border radius on GUI.DrawTexture.
    private static readonly Texture2D Dot = CreateDot();

    private static Texture2D CreateDot()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - size / 2, dy = y + .5f - size / 2;
                float opacity = Mathf.Clamp01(size / 2 - MathF.Sqrt(dx * dx + dy * dy));
                texture.SetPixel(x, y, new Color(1, 1, 1, opacity));
            }
        texture.Apply();
        return texture;
    }

    private static void Marker(Vector2 point, float radius, Color color) =>
        GUI.DrawTexture(new Rect(point.x - radius, point.y - radius, radius * 2, radius * 2),
            Dot, ScaleMode.StretchToFill, true, 1f, color, 0f, 0f);

    internal Climograph(PlanetTile tile, RainYear? year)
    {
        // Sample the middle of each local hour. The game's solar offset
        // already includes the active swing patch. Omit daily noise and events.
        tip = "LocalWeather_ChartTip".Translate().ToString();
        if (year == null)
            tip += "\n" + "LocalWeather_ChartMissing".Translate();
        else if (year.WithoutEpisodes != null)
            tip += "\n" + "LocalWeather_ChartStorms".Translate();
        int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
        preview = new(() => year?.Live is { } known ? new TemperaturePreview(known) : new TemperaturePreview(tile, start));
        var fixedTemp = tile.Tile.PrimaryBiome.constantOutdoorTemperature;
        for (int q = 0; q < 4; q++)
        {
            if (year?.Live is { } site)
            {
                (day[q], night[q]) = (site.DayC[q], site.NightC[q]);
                Describe(q);
                continue;
            }
            double warm = 0, cool = 0;
            const int hours = GenDate.TicksPerQuadrum / GenDate.TicksPerHour;
            for (int h = 0; h < hours; h++)
            {
                int tick = start + q * GenDate.TicksPerQuadrum + h * GenDate.TicksPerHour + GenDate.TicksPerHour / 2;
                float temp = fixedTemp ?? (GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile) +
                    GenTemperature.OffsetFromSunCycle(tick, tile));
                if (h % 24 is >= 6 and < 18) warm += temp;
                else cool += temp;
            }
            day[q] = (float)(warm * 2 / hours);
            night[q] = (float)(cool * 2 / hours);
            Describe(q);
        }

        void Describe(int q)
        {
            var quadrum = QuadrumUtility.QuadrumsInChronologicalOrder[q];
            labels[q] = quadrum.Label();
            details[q] = labels[q];
            if (year == null)
            {
                details[q] += "\n\n" + tip;
                return;
            }

            // The calibrated chart uses raw shares even in a mostly frozen quadrum.
            var local = year.Local[q];
            var ordinary = year.WithoutEpisodes?[q];
            var bar = new Bar(local, ordinary ?? local);
            bars[q] = bar;
            hasSnow |= local.Snow > 1e-12;
            hasExtraRain |= local.Rain - bar.SolidRain > 1e-12;
            hasExtraSnow |= local.Snow - bar.SolidSnow > 1e-12;
            details[q] += "\n" + "LocalWeather_ChartShares".Translate(
                Share(local.Rain), Share(local.Snow), Share(bar.Total));
            if (ordinary is { } baseline)
                details[q] += "\n" + "LocalWeather_ChartOrdinary".Translate(Share(baseline.Rain), Share(baseline.Snow));
            if (year.QuadrumRanges?[q] is { } band && RainText.Percent(band.Low) < RainText.Percent(band.High))
            {
                ranges[q] = band;
                details[q] += "\n" + "LocalWeather_ChartRange".Translate(RainText.Percent(band.Low), RainText.Percent(band.High));
            }
            details[q] += "\n\n" + tip;
        }
    }

    // Probability propagation can leave a tiny residue in a completely dry quarter.
    private static string Share(double fraction) =>
        fraction < 1e-12 ? "0%" : fraction < .01 ? "<1%" : $"{fraction * 100:F1}%";

    internal double? SolidRain(int q) => bars[q]?.SolidRain;

    internal (float Day, float Night, double? Rain) Values(int q) => (day[q], night[q], bars[q]?.Local.Rain);

    internal RainRange? Range(int q) => ranges[q];

    internal static float? ConditionalLow(QuadrumTemperatureRange r) =>
        r.ColdLow is float cold && r.VolcanicLow is float volcanic ? Math.Min(cold, volcanic) : r.ColdLow ?? r.VolcanicLow;

    internal Scale SharedScale(Climograph? other, bool showRanges = true, bool otherRanges = true)
    {
        float low = 0, high = 0;
        int rainStep = 5;
        Include(this, showRanges);
        if (other != null) Include(other, otherRanges);
        // Four equal intervals, with a tick at freezing and headroom for markers.
        float step = Math.Max(5, MathF.Ceiling((high - low) / 20) * 5);
        if (MathF.Ceiling(high / step) - MathF.Floor(low / step) > 4)
            step = MathF.Ceiling((high - low) / 15) * 5;
        return new(MathF.Floor(low / step) * step, step, rainStep);

        void Include(Climograph chart, bool includeRanges)
        {
            for (int q = 0; q < 4; q++)
            {
                var (a, b, _) = chart.Values(q);
                low = Math.Min(low, Math.Min(a, b) - 1);
                high = Math.Max(high, Math.Max(a, b) + 1);
                if (includeRanges && chart.Preview.Ranges is { } year)
                {
                    var r = year[q];
                    low = Math.Min(low, (ConditionalLow(r) ?? r.OrdinaryLow) - 1);
                    high = Math.Max(high, (r.HeatHigh ?? r.OrdinaryHigh) + 1);
                }
                double peak = chart.bars[q]?.Total ?? 0;
                rainStep = Math.Max(rainStep, (int)Math.Ceiling(peak * 5) * 5);
            }
        }
    }

    internal void Draw(float x, float y, float width, Scale scale, bool showRanges, bool showQuarters = true)
    {
        if (scale != lastScale)
        {
            lastScale = scale;
            for (int i = 0; i <= 4; i++)
            {
                temperatures[i] = (scale.Low + i * scale.Step).ToStringTemperature("F0");
                percentages[i] = $"{i * scale.RainStep}%";
            }
        }
        Rect area = new(x, y, width, Height - 5);
        Widgets.DrawBoxSolid(area, new Color(.065f, .085f, .105f));
        Rect plot = new(x + 48, y + 37, width - 87, 150);
        float slot = plot.width / 4;
        float X(int q) => plot.x + (q + .5f) * slot;
        float ShareY(double fraction) => plot.yMax - (float)fraction * 100 * plot.height / (4 * scale.RainStep);
        float Y(float value) => plot.yMax - plot.height * (value - scale.Low) / (4 * scale.Step);
        bool whiskers = showRanges && Preview.Ranges is { IsFixed: false };
        int keys = 3 + (hasSnow ? 1 : 0) + (whiskers ? 1 : 0);
        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = width / keys < 78 ? GameFont.Tiny : GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Key(0, Day, "LocalWeather_Day");
            Key(1, Night, "LocalWeather_Night");
            Key(2, Rain, "LocalWeather_RainShare", hasExtraRain ? ExtraRain : null);
            if (hasSnow) Key(3, Snow, "LocalWeather_SnowShare", hasExtraSnow ? ExtraSnow : null);
            if (whiskers) Key(keys - 1, Gold, "LocalWeather_PanelRange");
            Text.Font = GameFont.Small;
            for (int i = 0; i <= 4; i++)
            {
                float temp = scale.Low + i * scale.Step;
                float line = Y(temp);
                if (temp != 0) Widgets.DrawBoxSolid(new Rect(plot.x, line, plot.width, 1), new Color(.23f, .27f, .31f));
                Widgets.Label(new Rect(x, line - 10, 47, 20), temperatures[i]);
                Widgets.Label(new Rect(plot.xMax, line - 10, 39, 20), percentages[i]);
            }
            for (int q = 0; q < 4; q++)
            {
                if (bars[q] is { } bar)
                {
                    float left = X(q) - slot * .28f;
                    float rainTop = ShareY(bar.Local.Rain);
                    float rainBase = ShareY(bar.SolidRain);
                    float snowBase = ShareY(bar.Local.Rain + bar.SolidSnow);
                    Fill(left, plot.yMax, rainBase, Rain);
                    Fill(left, rainBase, rainTop, ExtraRain);
                    Fill(left, rainTop, snowBase, Snow);
                    Fill(left, snowBase, ShareY(bar.Total), ExtraSnow);
                }
                else Widgets.Label(new Rect(X(q) - 10, plot.yMax - 23, 20, 20), "?");
                string label = Text.CalcSize(labels[q]).x <= slot - 3 ? labels[q] :
                    QuadrumUtility.QuadrumsInChronologicalOrder[q].LabelShort();
                Widgets.Label(new Rect(X(q) - slot / 2, plot.yMax + 3, slot, 22), label);
            }
            // Keep freezing visible across opaque bars.
            Widgets.DrawBoxSolid(new Rect(plot.x, Y(0), plot.width, 1), new Color(.72f, .85f, .93f));
            if (showRanges && Preview.Ranges is { IsFixed: false } year)
                for (int q = 0; q < 4; q++) Whisker(X(q), year[q]);
            Curve(day, Day);
            Curve(night, Night);
            if (hasExtraRain || hasExtraSnow)
            {
                if (width < 350) Text.Font = GameFont.Tiny;
                Swatch(0, Rain, Snow, "LocalWeather_PanelUsual");
                Swatch(1, ExtraRain, ExtraSnow, "LocalWeather_PanelExtra");
            }
            TooltipHandler.TipRegion(new Rect(x, y, width * (whiskers ? keys - 1 : keys) / keys, plot.y - y), tip);
            for (int q = 0; q < 4; q++)
                TooltipHandler.TipRegion(new Rect(X(q) - slot / 2, plot.y, slot, area.yMax - plot.y),
                    showQuarters ? details[q] : tip);
        }
        finally { Text.Anchor = anchor; Text.Font = font; }

        void Fill(float left, float bottom, float top, Color color)
        {
            if (bottom > top)
                Widgets.DrawBoxSolid(new Rect(left, top, slot * .56f, bottom - top), color);
        }

        void Whisker(float center, QuadrumTemperatureRange r)
        {
            Color pale = new(1f, .94f, .75f);
            float top = Y(r.OrdinaryHigh), bottom = Y(r.OrdinaryLow);
            if (r.HeatHigh is float hot) Segment(Y(hot), top, pale);
            if (ConditionalLow(r) is float cold) Segment(bottom, Y(cold), pale);
            Segment(top, bottom, Gold);

            void Segment(float a, float b, Color color)
            {
                Widgets.DrawBoxSolid(new Rect(center - 2, a, 4, b - a), Outline);
                Widgets.DrawBoxSolid(new Rect(center - 7, a - 2, 14, 4), Outline);
                Widgets.DrawBoxSolid(new Rect(center - 7, b - 2, 14, 4), Outline);
                Widgets.DrawBoxSolid(new Rect(center - 1, a, 2, b - a), color);
                Widgets.DrawBoxSolid(new Rect(center - 6, a - 1, 12, 2), color);
                Widgets.DrawBoxSolid(new Rect(center - 6, b - 1, 12, 2), color);
            }
        }

        void Key(int index, Color color, string key, Color? extra = null)
        {
            float cell = width / keys;
            float left = x + index * cell;
            float mid = y + 16;
            if (index < 2)
            {
                Widgets.DrawBoxSolid(new Rect(left + 4, mid - 1, 20, 2), color);
                Marker(new Vector2(left + 14, mid), 4, color);
            }
            else if (color == Gold)
            {
                Widgets.DrawBoxSolid(new Rect(left + 13, mid - 7, 2, 14), color);
                Widgets.DrawBoxSolid(new Rect(left + 9, mid - 8, 10, 2), color);
                Widgets.DrawBoxSolid(new Rect(left + 9, mid + 6, 10, 2), color);
                TooltipHandler.TipRegion(new Rect(left, y, cell, 30), "LocalWeather_RangeExplanation".Translate());
            }
            else
            {
                float cap = extra.HasValue ? 6 : 0;
                if (extra is Color tint)
                    Widgets.DrawBoxSolid(new Rect(left + 7, mid - 7, 14, cap), tint);
                Widgets.DrawBoxSolid(new Rect(left + 7, mid - 7 + cap, 14, 14 - cap), color);
            }
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(left + 26, y, cell - 26, 32), key.Translate());
            Text.Anchor = TextAnchor.MiddleCenter;
        }

        void Swatch(int index, Color rain, Color snow, string key)
        {
            string label = key.Translate();
            float cell = width / 2;
            float left = x + index * cell + Math.Max(0, (cell - Text.CalcSize(label).x - 28) / 2);
            Widgets.DrawBoxSolid(new Rect(left, y + 229, 10, 12), rain);
            if (hasSnow) Widgets.DrawBoxSolid(new Rect(left + 11, y + 229, 10, 12), snow);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(left + 27, y + 215, x + (index + 1) * cell - left - 27, 40), label);
            Text.Anchor = TextAnchor.MiddleCenter;
        }

        void Curve(float[] values, Color color)
        {
            for (int q = 1; q < 4; q++)
            {
                Vector2 a = new(X(q - 1), Y(values[q - 1])), b = new(X(q), Y(values[q]));
                Widgets.DrawLine(a, b, Outline, 4);
                Widgets.DrawLine(a, b, color, 2);
            }
            for (int q = 0; q < 4; q++)
            {
                Vector2 point = new(X(q), Y(values[q]));
                Marker(point, 4.2f, Outline);
                Marker(point, 3.2f, color);
            }
        }
    }
}
