using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class Climograph
{
    internal const float Height = 204f;
    private static readonly Color Rain = new(.16f, .46f, .79f);
    private static readonly Color Day = new(1f, .65f, .28f);
    private static readonly Color Night = new(.58f, .91f, 1f);
    private readonly float[] day = new float[4], night = new float[4];
    private readonly double?[] rain = new double?[4];
    private Scale? lastScale;
    private readonly string[] temperatures = new string[5], percentages = new string[5];
    private readonly string[] labels = new string[4];
    internal readonly record struct Scale(float Low, float Step, int RainStep);

    internal Climograph(PlanetTile tile, RainYear? year)
    {
        // Sample the middle of each local hour. The game's solar offset
        // already includes the active swing patch. Omit daily noise and events.
        int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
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
        }
    }

    internal (float Day, float Night, double? Rain) Values(int q) => (day[q], night[q], rain[q]);

    internal Scale SharedScale(Climograph? other)
    {
        float low = 0, high = 0;
        int rainStep = 5;
        Include(this);
        if (other != null) Include(other);
        // Four equal intervals, with a tick at freezing and headroom for markers.
        float step = Math.Max(5, MathF.Ceiling((high - low) / 20) * 5);
        if (MathF.Ceiling(high / step) - MathF.Floor(low / step) > 4)
            step = MathF.Ceiling((high - low) / 15) * 5;
        return new(MathF.Floor(low / step) * step, step, rainStep);

        void Include(Climograph chart)
        {
            for (int q = 0; q < 4; q++)
            {
                var (a, b, share) = chart.Values(q);
                low = Math.Min(low, Math.Min(a, b) - 1);
                high = Math.Max(high, Math.Max(a, b) + 1);
                if (share.HasValue) rainStep = Math.Max(rainStep, (int)Math.Ceiling(share.Value * 5) * 5);
            }
        }
    }

    internal void Draw(float x, float y, float width, Scale scale)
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
        float Y(float value) => plot.yMax - plot.height * (value - scale.Low) / (4 * scale.Step);
        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Key(0, Day, "LocalWeather_Day");
            Key(1, Night, "LocalWeather_Night");
            Key(2, Rain, "LocalWeather_RainShare");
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
                    float h = (float)fraction * 100 * plot.height / (4 * scale.RainStep);
                    Widgets.DrawBoxSolid(new Rect(X(q) - slot * .26f, plot.yMax - h, slot * .52f, h), Rain);
                }
                else Widgets.Label(new Rect(X(q) - 10, plot.yMax - 23, 20, 20), "?");
                Widgets.Label(new Rect(X(q) - slot / 2, plot.yMax + 3, slot, 22), labels[q]);
            }
            Curve(day, Day);
            Curve(night, Night);
            TooltipHandler.TipRegion(area, "LocalWeather_ChartTip".Translate());
        }
        finally { Text.Anchor = anchor; Text.Font = font; }

        void Key(int index, Color color, string key)
        {
            float center = x + (index + .5f) * width / 3;
            Widgets.DrawBoxSolid(new Rect(center - 35, y + 12, 12, 4), color);
            Widgets.Label(new Rect(center - 22, y + 3, 64, 22), key.Translate());
        }

        void Curve(float[] values, Color color)
        {
            for (int q = 0; q < 4; q++)
            {
                Vector2 point = new(X(q), Y(values[q]));
                if (q > 0) Widgets.DrawLine(new Vector2(X(q - 1), Y(values[q - 1])), point, color, 2);
                Widgets.DrawBoxSolid(new Rect(point.x - 3, point.y - 3, 6, 6), color);
            }
        }
    }
}
