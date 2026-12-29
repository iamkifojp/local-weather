// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5D-3: the site summary and the outlook say what a colony's own hours hold.</summary>
internal static class SiteClimateChecks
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

    private static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

    private static WeatherMoment Dry(float change = 0) => new(FallingKind.None, "clear", -1, change, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 2, 0);
    private static WeatherMoment Wet(float mm, float change = 0, FallingKind falling = FallingKind.Rain) =>
        Dry(change) with { Falling = falling, Mm = mm, Low = .9f, Cover = 1 };

    private static WeatherMoment[][] Years(Func<int, int, WeatherMoment> at) =>
        [.. Enumerable.Range(0, SiteClimate.Years).Select(y => Enumerable.Range(0, YearHours).Select(h => at(y, h)).ToArray())];

    private static SiteInputs Site(float celsius, long local = 0, float? same = null) =>
        new(new AtmospherePlace(0, 45, 0, 0, 20, 800, 1.2, .5, 0), null, Enumerable.Repeat(celsius, YearHours).ToArray(), same, local, true, 17, -20, -7);

    internal static void Check()
    {
        // Rain from 6:00 to 12:00 every day of the second and third quadrums. The colder nights are dry.
        var summer = new SiteClimate(Years((_, h) => h is >= 360 and < 1080 && h % 24 is >= 6 and < 12 ? Wet(1, 3) : Dry(h % 24 is >= 6 and < 18 ? 3 : -3)), Site(15), 0);
        Require(Near(summer.Quarters[1].Rain, .25) && Near(summer.Quarters[2].Rain, .25) && summer.Quarters[0].Rain == 0 && summer.Quarters[3].Rain == 0, "Wrong rain share");
        Require(summer.WetStart == 3 && Near(summer.Half(3), .25) && summer.Half(9) == 0, "Wrong wet half");
        Require(summer.DryDays == 30 && summer[HourKind.Rain] is { Days: 30, AllYear: false }, "Wrong day counts");
        Require(summer.DayC.All(c => Math.Abs(c - 18) < 1e-3) && summer.NightC.All(c => Math.Abs(c - 12) < 1e-3), "Wrong day or night");
        Require(summer.Temperatures is { IsFixed: false } t && t.Q1.OrdinaryLow == 12 && t.Q1.OrdinaryHigh == 18, "Wrong range");
        // Six hours east, the same rain falls from noon.
        var east = new SiteClimate(Years((_, h) => h % 24 is >= 0 and < 12 ? Dry(5) : Dry(-5)), Site(15, 6 * Hour), 0);
        Require(east.DayC.All(c => Math.Abs(c - 20) < .1), "Local clock ignored");
        Require(east.WetStart == null && east.DryDays == 60, "Dry site has a season");

        // The colony's own temperature decides between rain and snow. Less rain because it snows is not a dry season.
        var cold = new SiteClimate(Years((_, h) => h % 24 < 6 ? Wet(4, h < 720 ? 10 : -10) : Dry(h < 720 ? 10 : -10)), Site(0), 0);
        Require(Near(cold.Quarters[0].Rain, .25) && cold.Quarters[0].Snow == 0 && Near(cold.Quarters[3].Snow, .25) && cold.WetStart == null, "Snow taken for a dry season");
        Require(cold[HourKind.Snow].Days == 30 && cold[HourKind.HeavySnow].Days == 30, "Wrong snow days");
        var cave = new SiteClimate(Years((_, h) => h % 24 < 6 ? Wet(4, -10) : Dry()), Site(0, same: 21), 0);
        Require(Near(cave.Quarters[3].Rain, .25) && cave.DayC[0] == 21 && cave.Temperatures is { IsFixed: true }, "Fixed temperature ignored");
        // One very wet year in ten does not widen "most years".
        var odd = new SiteClimate(Years((y, h) => h % 24 < (y == 4 ? 12 : 3) ? Wet(1) : Dry()), Site(15), 0);
        Require(Near(odd.Range.Low, .125) && Near(odd.Range.High, .125), "One year set the range");

        // Outlook: rain now with an hour's break, then a dry day, then snow that turns heavy.
        var week = Enumerable.Range(0, 100).Select(h => h is < 4 or 5 ? Wet(1) : h is >= 30 and < 40 ? Wet(h < 34 ? 1 : 5, -20) : Dry()).ToArray();
        var source = new Hours(week);
        HourKind Kind(long tick) => SiteClimate.Kind(source.HourAt(tick), StormPlace.Usual, 15 + source.HourAt(tick).AnomalyC, false, true);
        Require(SiteOutlook.Read(source, 100, 48 * Hour, Kind) is { Now: HourKind.Rain, Ends: 6L * Hour, Next: HourKind.HeavySnow, Starts: 30L * Hour, Known: true }, "Wrong outlook");
        Require(SiteOutlook.Read(source, 7 * Hour, 28 * Hour, Kind) is { Now: HourKind.Dry, Next: HourKind.Dry, Known: true }, "Dry outlook wrong");
        Require(SiteOutlook.Read(source, 31 * Hour, 36 * Hour, Kind) is { Now: HourKind.Snow, Ends: null, Next: HourKind.Dry }, "Lasting snow ends");
        Require(!SiteOutlook.Read(source, 90 * Hour, 120 * Hour, Kind).Known, "Unknown hours called dry");
        Console.WriteLine("Site climate checks passed.");
    }
}
