// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class TyphoonFloodChecks
{
    private sealed class History(long first, WeatherMoment[] samples) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= first && hour < first + samples.Length;
        protected override WeatherMoment Get(long hour) => samples[hour - first];
    }

    internal static void Check()
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static void Crossing(int expected, params float[] rainfall)
        {
            TyphoonRain rain = new();
            for (int i = 0; i < rainfall.Length; i++)
            {
                Require(rain.Record(i, rainfall[i]) == (i == expected), $"Unexpected flood decision at hour {i}, expected {expected}");
                Require(!rain.Record(i, rainfall[i]), "Repeated sample counted");
            }
        }

        Crossing(5, 6, 6, 6, 6, 6, 6);
        Crossing(2, 12, 12, 12);
        Crossing(1, 24, 24, 0, 0, 0, 0, 0, 0, 50, 50);
        Crossing(4, 6, 12, 12, 0, 6);
        Crossing(-1, 5.99f, 5.99f, 11.99f, 23.99f, 0, 12);
        Crossing(-1, 24, 0, 0, 0, 0, 0, 24);
        Crossing(5, 24, 0, 0, 0, 0, 24, 24);

        // The last two rainy hours of the old year count after loading into the next one.
        const int first = AtmosphereSystems.YearHours - 2;
        var storm = new AtmosphereStorm { Id = 17, Name = "river", Path = new StormFix[2] };
        for (int i = 0; i < 2; i++)
            storm.Path[i] = new((first + 6 * i) * AtmosphereStorm.Hour, 130, 20, 0, 0, 50, 5, 0, 0, .8);
        storm.MarkHours();
        var passage = new TyphoonPassage(storm, 130, 20, AtmosphereStormSite.Pass(storm, 130, 20));
        Require(passage.FloodStrength == 1, "Calm centre reduced closest-approach strength");
        WeatherMoment rain = default(WeatherMoment) with { Passage = passage, RainPassage = passage, Falling = FallingKind.Rain, Mm = 12 };
        var eye = new TyphoonRain();
        eye.Restore(new History(first, [rain, rain]), passage, first + 2);
        Require(!eye.Record(first + 2, 12), "Eye counted as rainfall");

        // Offshore centre, with a snow hour and ordinary rain interrupting the typhoon.
        passage = new TyphoonPassage(storm, 131, 20, AtmosphereStormSite.Pass(storm, 131, 20));
        rain = rain with { Passage = passage, RainPassage = passage };
        History saved = new(first, [rain, rain, rain with { Falling = FallingKind.Snow }, rain with { RainPassage = null }, rain]);
        var loaded = new TyphoonRain();
        loaded.Restore(saved, passage, first + 4);
        Require(loaded.Record(first + 4, 12), "Lost rain across New Year or included snow or ordinary rain");
        var later = new TyphoonRain();
        later.Restore(saved, passage, first + 5);
        Require(!later.Record(first + 5, 24), "Second roll after reload");
        // A dry, windy neighbour must not take credit for rain from the eye-side track.
        var dry = new AtmosphereStorm { Id = 18, Name = "dry", Path = new StormFix[2] };
        for (int i = 0; i < 2; i++)
            dry.Path[i] = storm.Path[i] with { Longitude = 130.2, WindMs = 14, Damp = 0 };
        dry.MarkHours();
        var winds = new TyphoonPassage?[AtmosphereSystems.YearHours];
        var rains = new TyphoonPassage?[winds.Length];
        AtmosphereStormSite.Year([storm, dry], 130, 20, 0, passages: winds, rainPassages: rains);
        Require(winds[first]?.Id == dry.Id && rains[first]?.Id == storm.Id, "Wind stole the rain track");
        var overlap = new TyphoonRain();
        rain = rain with { Passage = winds[first], RainPassage = rains[first] };
        overlap.Restore(new History(first, [rain, rain]), rains[first]!, first + 2);
        Require(overlap.Record(first + 2, 12), "Overlapping rain lost on reload");
        float odds = StormFlood.Chance(StormType.Typhoon, default(StormRegionInputs) with { Moisture = 1 }, 0, true, false, .5f);
        Require(odds == .25f, "Existing typhoon probability changed");

        // Non-hour-aligned birth must stay alive through the final sampled tick of its last hour.
        var shifted = new AtmosphereStorm { Id = 19, Name = "shifted", Path = new StormFix[2] };
        for (int i = 0; i < 2; i++)
            shifted.Path[i] = new((first + 6 * i) * AtmosphereStorm.Hour + 500, 130, 20, 0, 0, 50, 5, 0, 0, .8);
        shifted.MarkHours();
        var shiftedPassage = new TyphoonPassage(shifted, 130, 20, AtmosphereStormSite.Pass(shifted, 130, 20));
        long lastSampleTick = (AtmosphereStorm.HourAfter(shiftedPassage.EndTick) - 1) * WeatherSource.TicksPerHour + WeatherSource.TicksPerHour - 1;
        Require(shiftedPassage.SampleEndTick > lastSampleTick, "Flood window expires before final sampled hour");
    }
}
