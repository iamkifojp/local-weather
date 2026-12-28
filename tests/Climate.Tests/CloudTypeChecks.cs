// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using PlanetsmithLocalWeather;

namespace PlanetsmithLocalWeather.Tests;

internal static class CloudTypeChecks
{
    private sealed class Hours(WeatherMoment[] all) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= 0 && hour < all.Length;
        protected override WeatherMoment Get(long hour) => all[hour];
    }

    internal static void Check()
    {
        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("CloudType check failed: " + message);
        }
        static WeatherMoment Sky(FallingKind falling = FallingKind.None, float mm = 0, float low = 0, float mid = 0, float high = 0,
            float heaped = 0, float depth = 0, float wind = 3, float aloft = 20, bool typhoon = false, float from = 270) =>
            new(falling, "", -1, 0, mm, wind, from, low, mid, high, low, 0, heaped, depth, .8f, 0, wind, from, typhoon, aloft);

        foreach (var (moment, wanted) in new[]
        {
            (Sky(), CloudType.Clear), (Sky(high: .15f), CloudType.Cirrus), (Sky(high: .25f, aloft: 40), CloudType.Cirrocumulus),
            (Sky(high: .5f), CloudType.Cirrostratus), (Sky(mid: .2f), CloudType.Altocumulus), (Sky(mid: .5f, high: .5f), CloudType.Altostratus),
            (Sky(low: .3f, heaped: .8f, high: .5f), CloudType.Cumulus), (Sky(low: .4f), CloudType.Stratocumulus),
            (Sky(low: .9f), CloudType.Stratus), (Sky(low: .9f, wind: 8), CloudType.Stratocumulus),
            (Sky(FallingKind.Rain, 3, .9f), CloudType.Nimbostratus), (Sky(FallingKind.Snow, 20, .9f, heaped: .9f, depth: 1), CloudType.Cumulus),
            (Sky(FallingKind.Rain, 20, .9f, heaped: .9f, depth: 1), CloudType.Cumulonimbus),
            (Sky(FallingKind.Rain, 5, .9f, heaped: .9f, depth: 1), CloudType.Cumulus),
            (Sky(FallingKind.Rain, 40, .9f, heaped: .9f, depth: 1, typhoon: true), CloudType.Nimbostratus),
            (Sky(low: .08f, mid: .6f), CloudType.Altostratus),
        })
            Assert(CloudTypes.Leading(moment) == wanted, $"{moment} is {CloudTypes.Leading(moment)}, not {wanted}");
        Assert(CloudSky.Of(Sky(FallingKind.Rain, 40, .9f, typhoon: true)).Look == CloudLook.Typhoon, "A typhoon's rain has its own dark sky");

        // Any order of skies: the light never jumps, and heavy rain always has its cloud overhead.
        var random = new Random(4);
        var some = new[]
        {
            Sky(), Sky(high: .5f), Sky(mid: .5f), Sky(low: .3f, heaped: .8f), Sky(low: .9f, heaped: .8f), Sky(low: .2f), Sky(low: .6f, wind: 8), Sky(low: .9f),
            Sky(FallingKind.Rain, 3, .9f), Sky(FallingKind.Rain, 20, .9f, heaped: .9f, depth: 1), Sky(FallingKind.Rain, 40, .9f, typhoon: true),
        };
        var source = new Hours(Enumerable.Range(0, 400).Select(_ => some[random.Next(some.Length)]).ToArray());
        // What reaches the ground at one spot, the edge of a storm included.
        static (float Room, float Ground) Seen(SkyChange s)
        {
            float even = s.Even;
            if (!s.HasEdge)
                return (even, even);
            float storm = (s.Arriving ? s.To : s.From).Shade.Even;
            return (even, even * (1f - s.Under(.1f, -.2f) * MathF.Max(0f, 1f - storm / even)));
        }
        var last = Seen(source.SkyAt(0));
        float room = 0f, ground = 0f;
        for (long tick = 1; tick < 399 * 2500L; tick++)
        {
            SkyChange sky = source.SkyAt(tick);
            var next = Seen(sky);
            room = Math.Max(room, Math.Abs(next.Room - last.Room));
            ground = Math.Max(ground, Math.Abs(next.Ground - last.Ground));
            last = next;
            Assert(sky.Share is >= 0f and <= 1f, $"Share {sky.Share}");
            if (source.HourAt(tick).Falling != FallingKind.None)
                Assert(Math.Min(sky.From.Rank, sky.To.Rank) >= CloudSky.Of(source.HourAt(tick)).Rank, $"Rain without its cloud at {tick}");
        }
        Assert(room < .001f && ground < .003f, $"Light jumps by {room} and {ground} in one tick");

        // The edge starts and ends off the map, and crosses with the wind.
        CloudSky clear = new(CloudLook.Clear), storm = new(CloudLook.Storm);
        foreach (float from in new[] { 0f, 45f, 200f, 270f, float.NaN })
            foreach (float x in new[] { -.5f, 0f, .5f })
                foreach (float y in new[] { -.5f, .5f })
                    Assert(new SkyChange(clear, storm, 0f, from).Under(x, y) == 0f && new SkyChange(clear, storm, 1f, from).Under(x, y) == 1f &&
                        new SkyChange(storm, clear, 0f, from).Under(x, y) == 1f && new SkyChange(storm, clear, 1f, from).Under(x, y) == 0f, $"Edge from {from} at {x}, {y}");
        // Sliding one picture gives the same edge as painting it anew, and never runs off a picture 2.8 maps wide.
        for (int n = 0; n < 500; n++)
        {
            SkyChange s = new(n % 2 == 0 ? clear : storm, n % 2 == 0 ? storm : clear, (float)random.NextDouble(), 360f * (float)random.NextDouble());
            float x = (float)random.NextDouble() - .5f, y = (float)random.NextDouble() - .5f;
            var (east, north, _) = s.Edge;
            var (slideEast, slideNorth) = s.Slide;
            Assert(Math.Abs(SkyChange.Soft(.5f + east * (x + slideEast) + north * (y + slideNorth)) - s.Under(x, y)) < 1e-4f &&
                Math.Max(Math.Abs(slideEast), Math.Abs(slideNorth)) < .88f, $"Slid edge {s}");
        }
        SkyChange arriving = new(clear, storm, .5f, 270f), leaving = new(storm, clear, .5f, 270f);
        Assert(arriving.Under(-.4f, 0f) > .9f && arriving.Under(.4f, 0f) < .1f, "A storm on a west wind arrives from the west");
        Assert(leaving.Under(-.4f, 0f) < .1f && leaving.Under(.4f, 0f) > .9f, "And leaves to the east");

        // Rain and snow lean downwind, snow further, and never past their limits or in a jump.
        foreach (bool snow in new[] { false, true })
        {
            Assert(FallingLean.At(snow, 0f, 90f) == (0f, 1f) && FallingLean.At(snow, 5f, float.NaN) == (0f, 1f), "Still air falls straight");
            Assert(FallingLean.At(snow, 5f, 270f).Degrees > 15f && FallingLean.At(snow, 5f, 90f).Degrees < -15f, "A west wind leans it east");
            Assert(Math.Abs(FallingLean.At(snow, 5f, 0f).Degrees) < .01f && FallingLean.At(snow, 5f, 0f).Speed > 1.2f && FallingLean.At(snow, 5f, 180f).Speed < 1f, "North and south");
            for (float ms = 0f; ms < 40f; ms += .1f)
                for (float from = 0f; from < 360f; from += 5f)
                {
                    var (lean, speed) = FallingLean.At(snow, ms, from);
                    Assert(Math.Abs(lean) <= (snow ? 60f : ms <= 12f ? 35f : 50f) && speed is >= .6f and <= 2.5f, $"{lean} at {ms} from {from}");
                    Assert(Math.Abs(lean - FallingLean.At(snow, ms + .1f, from).Degrees) < 3f && Math.Abs(lean - FallingLean.At(snow, ms, from + 1f).Degrees) < 4f, $"Jump at {ms} from {from}");
                }
        }
        Assert(FallingLean.At(true, 3f, 270f).Degrees > FallingLean.At(false, 3f, 270f).Degrees + 10f && FallingLean.At(false, 25f, 270f).Degrees > 48f, "Snow further, typhoon rain furthest");

        // Directions turn the shorter way.
        Assert(Math.Abs(WeatherSource.Turn(350f, 10f, .75f) - 5f) < .001f && Math.Abs(WeatherSource.Turn(10f, 350f, .75f) - 355f) < .001f, "Across north");
        Assert(WeatherSource.Turn(float.NaN, 90f, .1f) == 90f && WeatherSource.Turn(90f, float.NaN, .9f) == 90f && float.IsNaN(WeatherSource.Turn(float.NaN, float.NaN, .5f)), "Still air");

        // A typhoon to the west brings a southerly in the north and a northerly in the south, leaning in.
        Assert(Math.Abs(AtmosphereStormSite.FromCentre(-1, 0, 25) - 160) < 1e-6 && Math.Abs(AtmosphereStormSite.FromCentre(-1, 0, -25) - 20) < 1e-6, "Around a typhoon");
        Assert(Math.Abs(AtmosphereStormSite.Together(5, 0, 5, 90) - 45) < 1e-6 && AtmosphereStormSite.Together(5, 30, 0, 90) == 30 &&
            AtmosphereStormSite.Together(3, double.NaN, 9, 90) == 90, "Two winds");
    }
}
