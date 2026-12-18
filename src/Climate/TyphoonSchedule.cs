using System;
using System.Collections.Generic;
using static PlanetsmithLocalWeather.StormSchedule;

namespace PlanetsmithLocalWeather;

internal enum TyphoonStage { None, Warning, Outer, Core, Eye, Rear, Recovery }

internal readonly record struct TyphoonPass(ulong Id, int Source, long Arrival, float Strength, bool Eye)
{
    internal long Warning => Arrival - 12 * Hour;
    internal long Departure => Arrival + 18 * Hour;

    internal TyphoonStage At(long tick)
    {
        if (tick < Warning || tick >= Departure) return TyphoonStage.None;
        if (tick < Arrival) return TyphoonStage.Warning;
        long age = tick - Arrival;
        if (age < 5 * Hour) return TyphoonStage.Outer;
        if (Eye && age >= 7 * Hour && age < 8 * Hour) return TyphoonStage.Eye;
        if (age < 10 * Hour && Strength >= .4f) return TyphoonStage.Core;
        if (age < 15 * Hour) return TyphoonStage.Rear;
        return TyphoonStage.Recovery;
    }
}

/// <summary>Coordinates follow the bent belts. The four legs take a day in total.</summary>
internal readonly record struct TyphoonTrack(ulong Id, int Source, long Start, double Longitude,
    double Belt, double Reach, double Width, double Peak)
{
    internal TyphoonPass? Project(double longitude, double belt, double inland)
    {
        if (!(inland is >= 0 and <= 1) || !(belt * Belt > 0)) return null;
        double x = Math.IEEERemainder(longitude - Longitude, 360);
        double y = Math.Abs(belt);
        // Unwrap relative to genesis before projecting. Scale longitude at each leg's midpoint.
        ReadOnlySpan<(double X, double Y)> points =
            [(0, Math.Abs(Belt)), (-Reach * .75, 21), (-Reach, 29), (-Reach * .65, 36), (8, 44)];
        double best = Width * Width, progress = 0;
        for (int i = 0; i < points.Length - 1; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            double scale = Math.Cos((a.Y + b.Y) * Math.PI / 360);
            double dx = (b.X - a.X) * scale, dy = b.Y - a.Y;
            double u = (x - a.X) * scale, v = y - a.Y;
            double t = Math.Clamp((u * dx + v * dy) / (dx * dx + dy * dy), 0, 1);
            double ex = u - dx * t, ey = v - dy * t;
            double distance = ex * ex + ey * ey;
            if (distance >= best) continue;
            best = distance;
            progress = (i + t) / 4;
        }
        double strength = Peak * (1 - best / (Width * Width)) * (1 - .9 * inland) * (1 - .3 * progress);
        if (!(strength >= .15)) return null;
        return new(Id, Source, Start + (long)Math.Round(progress * Day), (float)strength,
            best < 1 && strength >= .7);
    }
}

internal static class TyphoonSchedule
{
    internal const int Year = 60 * Day;

    // The source must still be warm on the cooling side of the local summer peak.
    internal static TyphoonTrack? Roll(int seed, int region, int source, double longitude, double belt,
        long day, float phase, float previous, float sea)
    {
        if (!(Math.Abs(belt) is >= 8 and < 20 && phase < previous && phase > -.8f &&
            phase < .95f && sea is >= 26 and < 999)) return null;
        // Separate hash domain from ordinary families without adding a family to their scheduler.
        var draw = new Draws(seed, region, day, (StormType)0x80, 0);
        if (draw.Next() >= .035 * Math.Clamp((sea - 25) / 4, 0, 1)) return null;
        return new(draw.Id, source, day * Day + draw.Ticks(0, Day - 1), longitude, belt,
            10 + 12 * draw.Next(), 5 + 3 * draw.Next(), .65 + .35 * draw.Next());
    }

    // A live passage beats a warning. Resolve concurrent passages independently of enumeration order.
    internal static TyphoonPass? Outlook(List<TyphoonPass> passes, long tick)
    {
        TyphoonPass? best = null;
        foreach (var p in passes)
        {
            if (tick < p.Warning || tick >= p.Departure) continue;
            if (best is not { } old || Better(p, old, tick)) best = p;
        }
        return best;
    }

    private static bool Better(TyphoonPass a, TyphoonPass b, long tick)
    {
        if ((a.Arrival <= tick) != (b.Arrival <= tick)) return a.Arrival <= tick;
        if (a.Arrival > tick && a.Arrival != b.Arrival) return a.Arrival < b.Arrival;
        return a.Strength != b.Strength ? a.Strength > b.Strength : a.Id < b.Id;
    }
}
