// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace PlanetsmithLocalWeather;

/// <summary>A winter storm as a simple weather map shows it. Lines run outward, as directions from the middle of the planet.</summary>
/// <param name="Joined">From the centre to where the two fronts meet, once the cold front has caught up with the warm one there.</param>
/// <param name="Warm">The leading, warm front.</param>
/// <param name="Cold">The cold front behind it.</param>
internal sealed record WinterChart(Direction Centre, double Hpa, Direction[] Joined, Direction[] Warm, Direction[] Cold, Direction Ahead)
{
    /// <summary>The least distance in degrees between the lines of two storms, with room for the marks on them.</summary>
    internal const double Clear = 2.5;

    /// <summary>The same map with its fronts ending before they reach those of a deeper storm.</summary>
    internal WinterChart Beside(WinterChart deeper)
    {
        double near = Math.Cos(Clear * Math.PI / 180);
        Direction[] theirs = [deeper.Centre, .. deeper.Joined, .. deeper.Warm, .. deeper.Cold];
        Direction[] Cut(Direction[] line)
        {
            int end = Array.FindIndex(line, p => Array.Exists(theirs, q => p.Dot(q) > near));
            return end < 0 ? line : end < 2 ? [] : line[..end];
        }
        return this with { Joined = Cut(Joined), Warm = Cut(Warm), Cold = Cut(Cold) };
    }
}

/// <summary>One winter storm across the planet: a travelling low, while it is deep enough to matter.</summary>
internal sealed class WinterTrack(MovingSystem system)
{
    /// <summary>Extra pressure drop that counts as part of the storm.</summary>
    internal const double LeastHpa = AtmosphereSystems.WinterLeastHpa;

    internal MovingSystem System => system;
    // Typhoon numbers are hashes, so a clash with one is all but impossible.
    internal ulong Id { get; } = 0xC01DUL << 48 | (ulong)(uint)system.Slot << 8 | (byte)system.Cell;
    internal long Formed { get; } = (long)Math.Ceiling(system.BirthHour * WeatherSource.TicksPerHour);
    /// <summary>The end of the last hour in which it is deep enough.</summary>
    internal long End { get; } = (system.FirstHour + Array.FindLastIndex(system.Winter!.Hpa, p => -p >= LeastHpa) + 1) * WeatherSource.TicksPerHour;

    internal Direction CentreAt(long tick)
    {
        var (k, t) = Between(tick);
        Direction centre = (1 - t) * system.Hours[k].Centre + t * system.Hours[k + 1].Centre;
        return centre.Unit;
    }

    /// <summary>Its depth in hPa, and how many degrees from the centre it lowers the pressure by enough to matter.</summary>
    internal (double Hpa, double RadiusDeg) SizeAt(long tick)
    {
        WinterDepth winter = system.Winter!;
        var (k, t) = Between(tick);
        double hpa = -(winter.Hpa[k] + t * (winter.Hpa[k + 1] - winter.Hpa[k]));
        if (hpa <= LeastHpa)
            return (Math.Max(0, hpa), 0);
        double near = 0, far = winter.RadiusDeg;
        for (int i = 0; i < 20; i++)
        {
            double middle = (near + far) / 2;
            if (hpa * MovingSystem.Bowl(middle, winter.RadiusDeg).Share >= LeastHpa)
                near = middle;
            else
                far = middle;
        }
        return (hpa, near);
    }

    /// <summary>The weather map of one moment, with the same fronts that bring the colony its weather.</summary>
    internal WinterChart ChartAt(long tick)
    {
        var (k, t) = Between(tick);
        SystemHour hour = system.Hours[t < .5 ? k : k + 1];
        Direction centre = CentreAt(tick);
        double wide = system.Winter!.RadiusDeg;
        // Degrees ahead and equatorward of the centre. The outer ends lie on the lines that WinterAt measures from, where the
        // front's own weather ends.
        static (double X, double Y) At(double degrees, double far) =>
            (far * Math.Cos(degrees * Math.PI / 180), far * Math.Sin(degrees * Math.PI / 180));
        var meet = At(72, .2 * wide);
        Direction[] Curve((double X, double Y) from, (double X, double Y) to, double bowX, double bowY)
        {
            var line = new Direction[33];
            var (cx, cy) = ((from.X + to.X) / 2 + bowX * wide, (from.Y + to.Y) / 2 + bowY * wide);
            for (int i = 0; i < line.Length; i++)
            {
                double s = i / (line.Length - 1.0), a = (1 - s) * (1 - s), b = 2 * s * (1 - s), c = s * s;
                double x = a * from.X + b * cx + c * to.X, y = a * from.Y + b * cy + c * to.Y, far = Math.Sqrt(x * x + y * y);
                double turn = far * Math.PI / 180;
                line[i] = far < 1e-9 ? centre : (Math.Cos(turn) * centre + Math.Sin(turn) / far * (x * hour.Ahead + y * hour.Equatorward)).Unit;
            }
            return line;
        }
        double hpa = SizeAt(tick).Hpa;
        return !hour.HasFronts ? new(centre, hpa, [], [], [], hour.Ahead)
            : new(centre, hpa, Curve((0, 0), meet, -.015, .01), Curve(meet, At(30, .72 * wide), 0, .07), Curve(meet, At(125, .95 * wide), .08, .05), hour.Ahead);
    }

    private (int Hour, double Share) Between(long tick)
    {
        double at = Math.Clamp(tick / (double)WeatherSource.TicksPerHour - system.FirstHour, 0, system.Hours.Length - 1);
        int k = Math.Min((int)at, system.Hours.Length - 2);
        return (k, at - k);
    }
}

/// <summary>
/// One winter storm at one place, from the first hour of its weather there to the last. Read from the storm's whole life, so
/// the years on both sides of New Year describe the same storm alike.
/// </summary>
internal sealed class WinterPassage
{
    /// <summary>A front or squall line this strong belongs to the storm even beyond its deep middle.</summary>
    private const double Strong = .35;

    internal WinterTrack Track { get; }
    internal ulong Id => Track.Id;
    internal long Formed => Track.Formed;
    /// <summary>The first and last hour here, counted from the start of year 0.</summary>
    internal long FirstHour { get; }
    internal long LastHour { get; }
    /// <summary>The most it lowers the pressure here.</summary>
    internal double PeakHpa { get; }

    private WinterPassage(MovingSystem system, long first, long last, double peak) =>
        (Track, FirstHour, LastHour, PeakHpa) = (new(system), first, last, peak);

    /// <summary>Its visit to a place, or null when it never matters there.</summary>
    internal static WinterPassage? Of(MovingSystem system, double lon, double lat)
    {
        if (system.Winter is not { } winter)
            return null;
        Direction place = Direction.At(lon, lat);
        if (system.Middle.Dot(place) < Math.Cos(Math.Min(179.9, system.ReachDeg) * Math.PI / 180))
            return null;
        int first = -1, last = -1;
        double peak = 0;
        for (int k = 0; k < system.Hours.Length; k++)
        {
            ref readonly SystemHour hour = ref system.Hours[k];
            MovingSystem.Position at = MovingSystem.Locate(hour, place);
            double drop = -winter.Hpa[k] * MovingSystem.Bowl(at.Distance, winter.RadiusDeg).Share;
            peak = Math.Max(peak, drop);
            var local = MovingSystem.WinterAt(hour, at, winter.RadiusDeg, winter.Hpa[k], lat);
            if (drop < WinterTrack.LeastHpa &&
                Math.Max(Math.Max(local.Squall, local.ColdLift), Math.Max(local.WarmLift, local.WrapLift)) < Strong)
                continue;
            if (first < 0)
                first = k;
            last = k;
        }
        return peak < WinterTrack.LeastHpa ? null : new(system, system.FirstHour + first, system.FirstHour + last, peak);
    }

    /// <summary>The storm in charge of each hour. Where two overlap, the one that is deeper here has the hour.</summary>
    internal static WinterPassage?[] Year(List<MovingSystem> systems, double lon, double lat, long from, int count)
    {
        var hours = new WinterPassage?[count];
        foreach (MovingSystem system in systems)
            if (Of(system, lon, lat) is { } visit)
                for (long h = Math.Max(from, visit.FirstHour); h <= visit.LastHour && h < from + count; h++)
                    if (hours[h - from] is not { } other || visit.PeakHpa > other.PeakHpa)
                        hours[h - from] = visit;
        return hours;
    }
}
