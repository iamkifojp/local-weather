// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>W3: when a colony sees the signs of a winter storm, is warned of it and loses it, also across New Year.</summary>
internal static class WinterApproachChecks
{
    private const int Hour = WeatherSource.TicksPerHour, YearHours = AtmosphereSystems.YearHours;

    private sealed class Hours(WeatherMoment[] hours) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= 0 && hour < hours.Length;
        protected override WeatherMoment Get(long hour) => hours[hour];
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    // Moves due east along 40 N, 0.6 degrees of longitude an hour, 25 hPa deep from start to end.
    private static MovingSystem Low(int first, double from, int cell = 3, double deep = 25)
    {
        const int life = 120;
        var hours = new SystemHour[life];
        for (int k = 0; k < life; k++)
        {
            Direction centre = Direction.At(from + .6 * k, 40);
            var (east, north) = centre.Basis();
            hours[k] = new(centre, east, -1 * north, .5, 0, 1, 1, 12);
        }
        return new MovingSystem
        {
            Slot = first / 12, Cell = cell, IsLow = true, BirthHour = first, LifeHours = life - 1, RadiusDeg = 12, PeakHpa = -12, FrontStrength = 1,
            FirstHour = first, Hours = hours, Winter = new(Enumerable.Repeat(-deep, life).ToArray(), 22), Middle = hours[life / 2].Centre, ReachDeg = 60,
        };
    }

    private static WeatherMoment[] Live(params MovingSystem[] lows)
    {
        // Two years, each worked out alone as in the game.
        var years = Enumerable.Range(0, 2).SelectMany(y => WinterPassage.Year([.. lows], 0, 40, y * YearHours, YearHours));
        return [.. years.Select(w => new WeatherMoment(FallingKind.None, "clear", -1, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 2, 0, Winter: w))];
    }

    internal static void Check()
    {
        foreach (int first in new[] { 300, YearHours - 60 })
        {
            WeatherMoment[] hours = Live(Low(first, -45));
            var source = new Hours(hours);
            int start = Array.FindIndex(hours, h => h.InWinter), end = Array.FindLastIndex(hours, h => h.InWinter);
            Require(start > first + 36 && end < first + 119 && Enumerable.Range(start, end - start + 1).All(h => hours[h].InWinter), $"Broken visit {start} to {end}");
            Require(first == 300 || start < YearHours && end >= YearHours, "The second storm misses New Year");
            Require(hours.Where(h => h.InWinter).All(h => h.Winter!.FirstHour == start && h.Winter.LastHour == end && h.Winter.Id == hours[start].Winter!.Id), "The two years disagree");
            long arrival = start * (long)Hour;
            Require(WinterApproach.Next(source, arrival - 36 * Hour - 1) == null, "Seen before 36 hours");
            for (int lead = 36; lead > 0; lead--)
                Require(WinterApproach.Next(source, arrival - lead * Hour) is { } a && a.Arrival == arrival, $"Lost at {lead} hours");
            var next = WinterApproach.Next(source, arrival - 20 * Hour)!.Value;
            Require(next.Signs == arrival - 36 * Hour && next.Rings == arrival - 24 * Hour && next.Warning == arrival - 12 * Hour, "Wrong times for the signs or warning");
            for (int h = start; h <= end + 12; h++)
                Require(WinterApproach.Next(source, h * (long)Hour) == null, "Still coming after it came");
            Direction place = Direction.At(0, 40);
            Require(WinterApproach.Visits(source, arrival - 12 * Hour - 1).Count == 0, "On the map before the warning");
            var visit = WinterApproach.Visits(source, arrival - 12 * Hour).Single();
            long lost = visit.LostAt(place);
            Require(visit.Last == end * (long)Hour && lost >= visit.Last + Hour && lost <= visit.Passage.Track.End, "Lost at the wrong time");
            Require(visit.Passage.Track.SizeAt(arrival).RadiusDeg is > 8 and < 22, "Wrong size");
        }

        // A storm born close by is warned of only once it exists.
        var near = Live(Low(300, -14));
        int came = Array.FindIndex(near, h => h.InWinter);
        Require(came - 300 < 12 && (came == 300 || WinterApproach.Next(new Hours(near), 300L * Hour)!.Value.Warning == 300L * Hour), "Warned of a storm that has not formed");
        // Too shallow to matter.
        Require(Live(Low(300, -45, deep: 4)).All(h => !h.InWinter), "A shallow low counts as a storm");
        // Two at once: the deeper one has the hour, and each comes only once.
        var both = Live(Low(300, -45), Low(300, -55, cell: 4, deep: 30));
        Require(both.Where(h => h.InWinter).Select(h => h.Winter!.Id).Distinct().Count() == 2 && both.Count(h => h.Winter?.PeakHpa > 28) > 20, "Overlap lost a storm");

        // The map joins its lines, and the fronts lead and trail.
        WinterChart chart = new WinterTrack(Low(300, -45)).ChartAt(350L * Hour);
        Require(chart.Joined[^1] == chart.Warm[0] && chart.Warm[0] == chart.Cold[0] && chart.Joined[0] == chart.Centre, "The fronts do not meet");
        Require(chart.Warm[^1].Dot(chart.Ahead) > .15 && chart.Cold[^1].Dot(chart.Ahead) < -.05 && chart.Cold[^1].Latitude < 35, "The fronts lie the wrong way");
        // As long as the front's own weather, and cut short beside a deeper storm.
        static double Degrees(Direction a, Direction b) => Math.Acos(Math.Clamp(a.Dot(b), -1, 1)) * 180 / Math.PI;
        Require(Degrees(chart.Centre, chart.Cold[^1]) is > 20.5 and < 21.3 && Degrees(chart.Centre, chart.Warm[^1]) is > 15.5 and < 16.2, "The fronts are too short or too long");
        WinterChart behind = new WinterTrack(Low(300, -66, cell: 4, deep: 20)).ChartAt(350L * Hour), cut = behind.Beside(chart);
        Require(cut.Warm.Length < behind.Warm.Length && new[] { cut.Joined, cut.Warm, cut.Cold }.SelectMany(l => l).All(p =>
            new[] { chart.Joined, chart.Warm, chart.Cold }.SelectMany(l => l).All(q => Degrees(p, q) >= WinterChart.Clear)), $"Lines of two storms touch, or none was cut: {behind.Warm.Length} to {cut.Warm.Length}, nearest before {behind.Warm.Min(p => chart.Cold.Min(q => Degrees(p, q))):F2}");
        // Two storms never come within 2,000 km, also across New Year, and the years may be asked for in any order.
        var winds = new AtmosphereWinds(AtmosphereGrid.Build(PlanetCloudChecks.Tiles()));
        AtmosphereSystems one = new(winds, 77), other = new(winds, 77), free = new(winds, 77, WindRules.Current with { Winter = 0 });
        var living = new Dictionary<long, List<Direction>>();
        int storms = 0, close = 0;
        var reverse = Enumerable.Range(0, 12).Reverse().ToDictionary(y => y, other.BornIn);
        for (int y = 0; y < 12; y++)
            foreach (var (a, b, c) in one.BornIn(y).Zip(reverse[y], free.BornIn(y)))
            {
                Require(a.Id == b.Id && a.Id == c.Id && a.PeakHpa == c.PeakHpa && a.Hours.SequenceEqual(c.Hours), "The rule changed an ordinary low");
                Require((a.Winter == null) == (b.Winter == null) && (a.Winter == null || a.Winter.Hpa.SequenceEqual(b.Winter!.Hpa)), "The order of the years matters");
                if (a.Winter == null)
                    continue;
                storms++;
                for (int k = 0; k < a.Hours.Length; k++)
                    if (-a.Winter.Hpa[k] >= AtmosphereSystems.WinterLeastHpa)
                    {
                        if (!living.TryGetValue(a.FirstHour + k, out var list))
                            living[a.FirstHour + k] = list = [];
                        close += list.Count(p => p.Dot(a.Hours[k].Centre) > Math.Cos(AtmosphereSystems.WinterApartDeg * Math.PI / 180));
                        list.Add(a.Hours[k].Centre);
                    }
            }
        Require(storms > 40 && living.Values.Any(l => l.Count > 1), $"Too few winter storms to compare: {storms}");
        Require(close == 0, $"Two winter storms within 2,000 km in {close} hours");
        Console.WriteLine($"Winter approach checks passed, {storms} storms apart.");
    }
}
