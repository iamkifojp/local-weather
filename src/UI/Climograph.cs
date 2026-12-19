using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class Climograph
{
    internal const float Height = 204f;
    private static readonly Color Rain = new(.16f, .46f, .79f, .55f);
    private static readonly Color ExtraRain = new(.22f, .56f, .94f, .26f);
    private readonly bool hasExtraRain;
    private static readonly Color Day = new(1f, .65f, .28f);
    private static readonly Color Night = new(.58f, .91f, 1f);
    private readonly float[] day = new float[4], night = new float[4];
    private readonly double?[] rain = new double?[4], solid = new double?[4];
    private readonly RainRange?[] ranges = new RainRange?[4];
    private readonly string tip;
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
        string comparison = "", variability = "";
        int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
        preview = new(() => new TemperaturePreview(tile, start));
        var fixedTemp = tile.Tile.PrimaryBiome.constantOutdoorTemperature;
        for (int q = 0; q < 4; q++)
        {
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
            rain[q] = year?.Local[q].TypicalRain;
            labels[q] = QuadrumUtility.QuadrumsInChronologicalOrder[q].LabelShort();
            solid[q] = rain[q];
            if (rain[q] is double total && year?.WithoutEpisodes?[q].TypicalRain is double ordinary)
            {
                // A dry stage can displace rain. Never stack a negative contribution.
                solid[q] = Math.Min(total, ordinary);
                hasExtraRain |= total > ordinary;
                comparison += $"\n{labels[q]}  {ordinary * 100:F1}% → {total * 100:F1}%";
            }
            if (rain[q].HasValue && year?.QuadrumRanges?[q] is { } band &&
                RainText.Percent(band.Low) < RainText.Percent(band.High))
            {
                ranges[q] = band;
                variability += $"\n{labels[q]}  {RainText.Percent(band.Low)}–{RainText.Percent(band.High)}%";
            }
        }
        if (comparison.Length > 0)
            tip += "\n\n" + "LocalWeather_ChartStorms".Translate().ToString() + comparison;
        if (variability.Length > 0)
            tip += "\n\n" + "LocalWeather_ChartRange".Translate().ToString() + variability;
    }

    internal double? SolidRain(int q) => solid[q];

    internal (float Day, float Night, double? Rain) Values(int q) => (day[q], night[q], rain[q]);

    internal RainRange? Range(int q) => ranges[q];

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
                var (a, b, share) = chart.Values(q);
                low = Math.Min(low, Math.Min(a, b) - 1);
                high = Math.Max(high, Math.Max(a, b) + 1);
                if (includeRanges && chart.Preview.Ranges is { } year)
                {
                    var r = year[q];
                    low = Math.Min(low, (r.ColdLow ?? r.OrdinaryLow) - 1);
                    high = Math.Max(high, (r.HeatHigh ?? r.OrdinaryHigh) + 1);
                }
                double peak = share ?? 0;
                rainStep = Math.Max(rainStep, (int)Math.Ceiling(peak * 5) * 5);
            }
        }
    }

    internal void Draw(float x, float y, float width, Scale scale, bool showRanges)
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
        Rect plot = new(x + 48, y + 37, width - 87, 132);
        float slot = plot.width / 4;
        float X(int q) => plot.x + (q + .5f) * slot;
        float RainY(double fraction) => plot.yMax - (float)fraction * 100 * plot.height / (4 * scale.RainStep);
        float Y(float value) => plot.yMax - plot.height * (value - scale.Low) / (4 * scale.Step);
        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Key(0, Day, "LocalWeather_Day");
            Key(1, Night, "LocalWeather_Night");
            Key(2, Rain, "LocalWeather_RainShare", bar: true);
            for (int i = 0; i <= 4; i++)
            {
                float temp = scale.Low + i * scale.Step;
                float line = Y(temp);
                Widgets.DrawBoxSolid(new Rect(plot.x, line, plot.width, 1),
                    temp == 0 ? new Color(.72f, .85f, .93f) : new Color(.23f, .27f, .31f));
                Widgets.Label(new Rect(x, line - 10, 47, 20), temperatures[i]);
                Widgets.Label(new Rect(plot.xMax, line - 10, 39, 20), percentages[i]);
            }
            for (int q = 0; q < 4; q++)
            {
                if (rain[q] is double fraction)
                {
                    float left = X(q) - slot * .34f, barWidth = slot * .48f;
                    float baseY = RainY(solid[q] ?? fraction);
                    if (baseY < plot.yMax)
                        Widgets.DrawBoxSolid(new Rect(left, baseY, barWidth, plot.yMax - baseY), Rain);
                    float top = RainY(fraction);
                    if (top < baseY)
                        Widgets.DrawBoxSolid(new Rect(left, top, barWidth, baseY - top), ExtraRain);
                }
                else Widgets.Label(new Rect(X(q) - 10, plot.yMax - 23, 20, 20), "?");
                if (showRanges && Preview.Ranges is { IsFixed: false } year)
                    Whisker(X(q) + slot * .31f, year[q]);
                Widgets.Label(new Rect(X(q) - slot / 2, plot.yMax + 3, slot, 22), labels[q]);
            }
            Curve(day, Day);
            Curve(night, Night);
            TooltipHandler.TipRegion(area, tip);
        }
        finally { Text.Anchor = anchor; Text.Font = font; }

        void Whisker(float center, QuadrumTemperatureRange r)
        {
            Color gold = new(.96f, .78f, .34f), pale = new(1f, .94f, .75f);
            float top = Y(r.OrdinaryHigh), bottom = Y(r.OrdinaryLow);
            if (r.HeatHigh is float hot) Segment(Y(hot), top, pale);
            if (r.ColdLow is float cold) Segment(bottom, Y(cold), pale);
            Segment(top, bottom, gold);

            void Segment(float a, float b, Color color)
            {
                Widgets.DrawBoxSolid(new Rect(center - 1, a, 2, b - a), color);
                Widgets.DrawBoxSolid(new Rect(center - 4, a - 1, 8, 2), color);
                Widgets.DrawBoxSolid(new Rect(center - 4, b - 1, 8, 2), color);
            }
        }

        void Key(int index, Color color, string key, bool bar = false)
        {
            float center = x + (index + .5f) * width / 3;
            Vector2 symbol = new(center - 23, y + 14);
            if (bar)
            {
                float cap = hasExtraRain ? 4 : 0;
                if (hasExtraRain)
                    Widgets.DrawBoxSolid(new Rect(symbol.x - 7, symbol.y - 7, 14, cap), ExtraRain);
                Widgets.DrawBoxSolid(new Rect(symbol.x - 7, symbol.y - 7 + cap, 14, 14 - cap), color);
            }
            else
            {
                Widgets.DrawBoxSolid(new Rect(symbol.x - 16, symbol.y - 1, 32, 2), color);
                Marker(symbol, 6, color);
            }
            Widgets.Label(new Rect(center - 10, y + 3, 58, 22), key.Translate());
        }

        void Curve(float[] values, Color color)
        {
            for (int q = 0; q < 4; q++)
            {
                Vector2 point = new(X(q), Y(values[q]));
                if (q > 0) Widgets.DrawLine(new Vector2(X(q - 1), Y(values[q - 1])), point, color, 2);
                Marker(point, 3.5f, color);
            }
        }
    }
}
