// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class LiveTornadoChecks
{
    private sealed class History(long first, params WeatherMoment[] hours) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= first && hour < first + hours.Length;
        protected override WeatherMoment Get(long hour) => hours[hour - first];
    }

    internal static void Check()
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        foreach (var (speed, first, second) in new[] {
            (32.99f, 0d, 0d), (33, .02, 0), (38, .035, .025), (43, .05, .05),
            (50, .10, .10), (59, .20, .20), (70, .30, .30), (90, .30, .30) })
            Require(Math.Abs(TornadoThresholds.Chance(speed, false) - first) < 1e-8 &&
                Math.Abs(TornadoThresholds.Chance(speed, true) - second) < 1e-8, $"Odds at {speed}");

        WeatherMoment wind = default(WeatherMoment) with { InTyphoon = true, LocalMs = 70 };
        var blocked = new TornadoThresholds(.01, .01);
        Require(blocked.Advance(0, wind) == 1 && blocked.Advance(25, wind) == 0 &&
            blocked.Advance(50, wind) == 0, "Failed placement retried");
        var pair = new TornadoThresholds(.04, .25);
        Require(pair.Advance(0, wind with { LocalMs = 33 }) == 0 &&
            pair.Advance(25, wind with { LocalMs = 43 }) == 1, "First crossing");
        pair.FirstFormed = true;
        Require(pair.Advance(25, wind) == 0 && pair.Advance(50, wind with { EyeClear = .1f }) == 0 &&
            pair.Advance(75, wind) == 2 && pair.Advance(100, wind) == 0, "Eye or duplicate");

        const int hour = WeatherSource.TicksPerHour, start = AtmosphereSystems.YearHours - 1;
        long year = (start + 1L) * hour;
        var storm = new AtmosphereStorm { Id = 5, Name = "New Year", Path = new StormFix[2] };
        for (int i = 0; i < 2; i++)
            storm.Path[i] = new((start + 6 * i) * hour, 130, 20, 0, 0, 50, 5, 0, 0, .8);
        storm.MarkHours();
        TyphoonPassage Track() => new(storm, 131, 20, AtmosphereStormSite.Pass(storm, 131, 20));
        var track = Track();
        // Separate year objects with one ID. Isolate interpolation from the track's inner circulation.
        var history = new History(start, wind with { Passage = Track(), LocalMs = 33 },
            wind with { Passage = track, LocalMs = 50 }, wind with { Passage = track });
        var loaded = new TornadoThresholds(.04, .25);
        loaded.Restore(history, track, year);
        Require(loaded.FirstTick > year - hour && loaded.FirstTick < year, "First crossing between hours lost");
        loaded.FirstFormed = true;
        Require(loaded.Advance(year + hour, wind) == 2, "Lost conditional opportunity");
        var later = new TornadoThresholds(.04, .25);
        later.Restore(history, track, year + hour + 25);
        later.FirstFormed = true;
        Require(later.Advance(year + hour + 25, wind) == 0, "Third tornado after reload");

        WeatherMoment squall = default(WeatherMoment) with
            { Falling = FallingKind.Rain, Heaped = 1, Depth = 1, Mm = 24, WindMs = 8 };
        var run = new History(start, squall, squall, squall, squall);
        Require(!TornadoThresholds.SupercellTime(run, year - hour) && TornadoThresholds.SupercellTime(run, year) &&
            !TornadoThresholds.SupercellTime(run, year + 25) && !TornadoThresholds.SupercellTime(run, year + hour),
            "Expected one opportunity an hour into a squall");

        // Most live thunderstorms have little regional wind. A squall easing to thunder and back is still one storm.
        WeatherMoment thunder = squall with { WindMs = 1 };
        foreach (var hours in new[] { new[] { thunder, thunder, thunder, thunder }, new[] { squall, thunder, squall, thunder } })
        {
            var storm2 = new History(start, hours);
            int opportunities = 0;
            for (int i = 1; i < hours.Length; i++)
                if (TornadoThresholds.SupercellTime(storm2, (start + (long)i) * hour)) opportunities++;
            Require(opportunities == 1 && TornadoThresholds.SupercellTime(storm2, year), "Expected one opportunity in a thunderstorm");
        }
        foreach (var other in new[] { squall with { Mm = 4 }, squall with { Falling = FallingKind.None }, wind with { Falling = FallingKind.Rain, Mm = 24 } })
            Require(!TornadoThresholds.Thunderstorm(other), "Shower, dry storm or typhoon counted as a supercell storm");
    }
}
