// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using PlanetsmithLocalWeather;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Each of 1.1's storms has its situation in the new weather, and looks fade without a jump.</summary>
internal static class StormLooksChecks
{
    internal static void Check()
    {
        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("StormLooks check failed: " + message);
        }
        static WeatherMoment Hour(FallingKind falling, float mm = 0, float wind = 3, float heaped = 0, float depth = 0, bool typhoon = false) =>
            new(falling, "", -1, 0, mm, wind, 270, .9f, 0, 0, .9f, 0, heaped, depth, .8f, 0, wind, 270, typhoon, 20);

        StormPlace coast = new(3f, .05f, 0f, -43f), inland = new(.8f, .5f, 0f, 40f), desert = new(.1f, 1f, 0f, -17f), monsoon = new(2.6f, .05f, .84f, 15f);
        const FallingKind dry = FallingKind.None, rain = FallingKind.Rain, snow = FallingKind.Snow;
        foreach (var (m, place, celsius, type, weather) in new[]
        {
            (Hour(rain, 12, heaped: .9f, depth: 1), inland, 25f, StormType.Thunder, StormWeather.RainyThunderstorm),
            (Hour(rain, 12, 7, .9f, 1), inland, 25f, StormType.Squall, StormWeather.RainyThunderstorm),
            (Hour(rain, 10), monsoon, 28f, StormType.Monsoon, StormWeather.Rain),
            (Hour(rain, 2), coast, 12f, StormType.Marine, StormWeather.Rain),
            (Hour(rain, 2), inland, 12f, StormType.Settled, StormWeather.Rain),
            (Hour(rain, 30, 22, typhoon: true), coast, 24f, StormType.Typhoon, StormWeather.RainyThunderstorm),
            (Hour(rain, 5, 9, typhoon: true), coast, 24f, StormType.Typhoon, StormWeather.Rain),
            (Hour(snow, 1), inland, -3f, StormType.CoastalSnow, StormWeather.SnowGentle),
            (Hour(snow, 3), inland, -3f, StormType.CoastalSnow, StormWeather.SnowHard),
            (Hour(snow, 3, 8), inland, -3f, StormType.InlandSnow, StormWeather.SnowHard),
            (Hour(dry, wind: 8), desert, 28f, StormType.Dust, StormWeather.Sandstorm),
            (Hour(dry, wind: 8), desert, 4f, StormType.Settled, StormWeather.Clear),
            (Hour(dry, wind: 12), inland, 28f, StormType.Settled, StormWeather.Clear),
            (Hour(dry, heaped: .9f, depth: .5f), desert, 28f, StormType.DryLightning, StormWeather.DryThunderstorm),
            (Hour(dry, heaped: .9f, depth: .5f), inland, 28f, StormType.Settled, StormWeather.Clear),
            (Hour(dry), desert, 28f, StormType.Settled, StormWeather.Clear),
        })
        {
            StormLook look = StormLooks.Of(m, m.Falling, place, celsius, false, true);
            Assert((look.Type, look.Weather) == (type, weather), $"{m} is {look}, not {type} and {weather}");
            StormLook early = StormLooks.Of(m, m.Falling, place, celsius, true, true);
            Assert(early.Weather is not (StormWeather.RainyThunderstorm or StormWeather.DryThunderstorm or StormWeather.SnowHard), $"A new colony gets {early.Weather}");
        }
        Assert(StormLooks.Of(Hour(dry, wind: 8), dry, desert, 28f, false, false).Weather == StormWeather.Clear, "No sandstorm without Odyssey");

        // The new weather's rain keeps its order from light to dark, and coastal rain is a little green, but less than in 1.1.
        static StormVisualSample Fit(StormType type, float mm = 5f, bool fit = true)
        {
            var s = StormPresentation.EvaluateVisual(type, StormWeather.Rain, .6f, .9f, 1f, true, false, true);
            return fit ? StormLooks.Fit(s, new(type, StormWeather.Rain, .6f, .9f), mm) : s;
        }
        static float Light(StormType type)
        {
            SkyTint tint = Fit(type).Tint;
            return (1f - tint.BlendWeight) * .8f + tint.BlendWeight * (.3f * tint.Sky.R + .59f * tint.Sky.G + .11f * tint.Sky.B);
        }
        static float Green(in SkyTint t) => t.BlendWeight * (t.Sky.G - (t.Sky.R + t.Sky.B) / 2f);
        Assert(Light(StormType.Marine) > Light(StormType.Monsoon) && Light(StormType.Monsoon) > Light(StormType.Thunder) && Light(StormType.Thunder) > Light(StormType.Typhoon),
            $"Rain from light to dark: {Light(StormType.Marine)}, {Light(StormType.Monsoon)}, {Light(StormType.Thunder)}, {Light(StormType.Typhoon)}");
        Assert(Green(Fit(StormType.Marine).Tint) is > .01f and var green && green < .5f * Green(Fit(StormType.Marine, fit: false).Tint), "Coastal rain's green");
        Assert(Fit(StormType.Settled, 1f) is { RainShare: .5f, ExtraRainLayers: 0f } && Fit(StormType.Settled, 5f) is { RainShare: 1f, ExtraRainLayers: 0f } &&
            Fit(StormType.Settled, 12f) is { RainShare: 1f, ExtraRainLayers: 2f } && Fit(StormType.Marine, 1f).RainShare == .5f, "Light, normal and heavy rain");

        // Any look to any other: nothing drawn jumps along the way, and both ends are exact.
        var looks = Enum.GetValues<StormType>().Select(t => StormPresentation.EvaluateVisual(t,
            t is StormType.CoastalSnow or StormType.InlandSnow ? StormWeather.SnowHard : t is StormType.Thunder or StormType.Squall ? StormWeather.RainyThunderstorm : StormWeather.Rain,
            .6f, .9f, 1f, true, true, true)).ToArray();
        foreach (var a in looks)
            foreach (var b in looks)
            {
                Assert(StormVisualSample.Mix(a, b, 0f) == a && StormVisualSample.Mix(a, b, 1f) == b, "Ends of a fade");
                StormVisualSample last = a;
                for (int i = 1; i <= 200; i++)
                {
                    StormVisualSample s = StormVisualSample.Mix(a, b, i / 200f);
                    float Red(in StormVisualSample v) => v.Tint.Sky.R * v.Tint.BlendWeight;
                    Assert(Math.Abs(Red(s) - Red(last)) < .02f && Math.Abs(s.Tint.BlendWeight - last.Tint.BlendWeight) < .02f && Math.Abs(s.MistAlpha - last.MistAlpha) < .02f &&
                        Math.Abs(s.GlowMultiplier - last.GlowMultiplier) < .02f && Math.Abs(s.ExtraSnowLayers - last.ExtraSnowLayers) < .02f &&
                        Math.Abs(s.RainAlpha - last.RainAlpha) < .02f && Math.Abs(s.ScreenVeilAlpha - last.ScreenVeilAlpha) < .02f, $"Jump at {i} from {last} to {s}");
                    if (s.MistPasses != last.MistPasses || s.SuppressVanillaOverlay != last.SuppressVanillaOverlay)
                        Assert(s.MistAlpha < .02f && last.MistAlpha < .02f, "One mist swaps for another in plain sight");
                    last = s;
                }
            }
    }
}
