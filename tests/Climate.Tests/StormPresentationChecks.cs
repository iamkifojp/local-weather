using System;
using PlanetsmithLocalWeather;

namespace PlanetsmithLocalWeather.Tests;

internal static class StormPresentationChecks
{
    internal static void Check()
    {
        CheckEnvelope();
        CheckSettledAndClearNeverDarken();
        CheckColourOnlyPreservesGlow();
        CheckDimmingIndependentOfVisual();
        CheckVisualIntensityScaling();
        CheckWindFactors();
        CheckHeavyRainBoost();
        CheckZeroAllocation();
        CheckTyphoon();
    }

    // The gale builds and fades without a jump, the core holds against a lull and only an eye is calm.
    private static void CheckTyphoon()
    {
        const int hour = StormSchedule.Hour;
        foreach (int count in new[] { 3, 4, 6 })
        {
            var last = StormPresentation.Typhoon(0, count);
            Assert(last == (0f, 0f) && StormPresentation.Typhoon(18 * hour, count).Level == 0f, $"typhoon edges {count}");
            for (int t = 10; t <= 18 * hour; t += 10)
            {
                var now = StormPresentation.Typhoon(t, count);
                Assert(now.Level is >= 0f and <= 1f && now.Calm is >= 0f and <= 1f && MathF.Abs(now.Level - last.Level) < .02f &&
                    MathF.Abs(now.Calm - last.Calm) < .02f && (count == 6 || now.Calm == 0f), $"typhoon jump {count} at {t}");
                last = now;
            }
        }
        var eye = StormPresentation.Typhoon(8 * hour, 6);
        Assert(StormPresentation.Typhoon(7 * hour, 6).Level == 0f, "the dark is gone when the eye's clear sky arrives");
        Assert(eye == (0f, 1f) && StormPresentation.Gale(2f, 1f, eye.Level, eye.Calm) < .13f, "calm eye");
        Assert(StormPresentation.Gale(.04f, 1f, 1f, 0f) == 1.5f && StormPresentation.Gale(1.8f, 1f, 1f, 0f) == 1.8f &&
            StormPresentation.Gale(.04f, .2f, .5f, 0f) < StormPresentation.Gale(.04f, .9f, .5f, 0f), "core holds against a lull");

        // One dated answer on both sides of every edge, and an ordinary storm is cut only where the typhoon is.
        TyphoonPass strong = new(5, 1, 100 * hour, .9f, true), late = new(6, 1, 110 * hour, .5f, false);
        System.Collections.Generic.List<TyphoonPass> passes = [strong, late];
        for (long t = 99 * hour; t < 130 * hour; t += 250)
        {
            var at = TyphoonSchedule.At(passes, t, out long change);
            var current = TyphoonSchedule.Outlook(passes, t).Current;
            Assert(at?.Episode == current?.Id && change > t, $"outlook and map differ at {t}");
            if (at is { } s) Assert(s.Start <= t && s.End == change && TyphoonSchedule.At(passes, s.End - 1, out _) == s &&
                TyphoonSchedule.At(passes, s.Start, out _) == s && TyphoonSchedule.At(passes, s.End, out _) != s, $"stage edges at {t}");
        }
        var rain = new StormSegment(9, 0, StormWeather.Rain, 0, 1000 * hour);
        Assert(TyphoonSchedule.Over(passes, rain, 50 * hour, out _) is { Episode: 9, Start: 0, End: 100 * hour } &&
            TyphoonSchedule.Over(passes, rain, 105 * hour + 1, out _) is { Type: StormType.Typhoon, Stage: 1, Peak: 106 * hour } &&
            TyphoonSchedule.Over(passes, rain, 200 * hour, out _) is { Episode: 9, Start: 128 * hour, End: 1000 * hour }, "typhoon over an ordinary storm");
    }

    private static void CheckEnvelope()
    {
        Assert(StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 0, 100, 100, 0, 1) == 0f, "zero span");
        Assert(StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 50, 100, 20000, 0, 1) == 0f, "before start");
        Assert(StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 20000, 100, 20000, 0, 1) == 0f, "at end");
        Assert(StormPresentation.Envelope(StormType.Thunder, StormWeather.Clear, 5000, 0, 15000, 1, 2) == 0f, "thunder clearing stage");

        float eStart = StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 0, 0, 20000, 0, 3);
        float eOnset = StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 1500, 0, 20000, 0, 3);
        float ePeak = StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 10000, 0, 20000, 1, 3);
        float eClear = StormPresentation.Envelope(StormType.Marine, StormWeather.Rain, 18500, 0, 20000, 2, 3);
        Assert(eStart == 0f, "onset starts at 0");
        Assert(eOnset > 0.4f && eOnset < 0.6f, $"onset midpoint {eOnset}");
        Assert(ePeak == 1f, $"peak {ePeak}");
        Assert(MathF.Abs(eOnset - eClear) < 1e-5f, "symmetric onset/clearing");

        float beforeClear = StormPresentation.Envelope(StormType.Thunder, StormWeather.RainyThunderstorm, 7500, 0, 15000, 0, 2, 8000);
        Assert(beforeClear > 0 && beforeClear < 0.2f, "thunder fades before its clear stage");
        float lullPeak = StormPresentation.LullEnvelope(60000, 0, 120000);
        Assert(lullPeak == 1f, "lull peak");
    }

    private static void CheckSettledAndClearNeverDarken()
    {
        var settled = StormPresentation.EvaluateVisual(StormType.Settled, StormWeather.Clear, 1f, 1f, 1f, true, true, true);
        Assert(settled == StormVisualSample.Neutral, "Settled must always be neutral");

        var clear = StormPresentation.EvaluateVisual(StormType.Marine, StormWeather.Clear, 1f, 1f, 1f, true, true, true);
        Assert(clear == StormVisualSample.Neutral, "Clear weather must never darken");
    }

    private static void CheckColourOnlyPreservesGlow()
    {
        foreach (StormType type in Enum.GetValues<StormType>())
        {
            if (type == StormType.Settled) continue;
            var s = StormPresentation.EvaluateVisual(type, StormWeather.Rain, 0.8f, 1f, 1f,
                visualEnabled: true, dimmingEnabled: false, heavyRainEnabled: false);
            Assert(s.GlowMultiplier == 1f, $"colour-only must keep GlowMultiplier=1 for {type}");
            Assert(s.Tint.BlendWeight > 0f && s.Tint.BlendWeight <= 0.85f, $"positive tint weight for {type}");
            Assert(s.OverlayDensityBoost == 1f && s.AudioVolumeBoost == 1f, $"no heavy rain boost for {type}");
        }
    }

    private static void CheckDimmingIndependentOfVisual()
    {
        var dimOnly = StormPresentation.EvaluateVisual(StormType.Thunder, StormWeather.RainyThunderstorm, 0.7f, 1f, 1f,
            visualEnabled: false, dimmingEnabled: true, heavyRainEnabled: false);
        Assert(dimOnly.Tint.BlendWeight == 0f, "visual off must have BlendWeight=0");
        Assert(dimOnly.MistAlpha == 0f, "visual off must have MistAlpha=0");
        Assert(dimOnly.GlowMultiplier < 1f && dimOnly.GlowMultiplier >= 0.55f, "dimming active when visual off");

        var coastal = StormPresentation.EvaluateVisual(StormType.CoastalSnow, StormWeather.SnowHard, 0.8f, 1f, 1f, true, false, false);
        var inland = StormPresentation.EvaluateVisual(StormType.InlandSnow, StormWeather.SnowHard, 0.8f, 1f, 1f, true, false, false);
        var monsoon = StormPresentation.EvaluateVisual(StormType.Monsoon, StormWeather.Rain, 0.8f, 1f, 1f, true, false, false);
        var thunder = StormPresentation.EvaluateVisual(StormType.Thunder, StormWeather.RainyThunderstorm, 0.8f, 1f, 1f, true, false, false);
        var squall = StormPresentation.EvaluateVisual(StormType.Squall, StormWeather.RainyThunderstorm, 0.8f, 1f, 1f, true, false, false);
        var dust = StormPresentation.EvaluateVisual(StormType.Dust, StormWeather.Sandstorm, 0.8f, 1f, 1f, true, false, false, isSandstormVariant: false);
        var sand = StormPresentation.EvaluateVisual(StormType.Dust, StormWeather.Sandstorm, 0.8f, 1f, 1f, true, false, false, isSandstormVariant: true);
        var warm = StormPresentation.EvaluateVisual(StormType.CoastalSnow, StormWeather.FoggyRain, 0.8f, 1f, 1f, true, false, false);
        var cold = StormPresentation.EvaluateVisual(StormType.Marine, StormWeather.SnowHard, 0.8f, 1f, 1f, true, false, false);
        Assert(warm.ExtraSnowLayers == 0 && cold == coastal, "coastal presentation follows local weather");
        var onset = StormPresentation.EvaluateVisual(StormType.Dust, StormWeather.Sandstorm, 0.8f, 0.01f, 1f, true, false, false);
        Assert(onset.SuppressVanillaOverlay && onset.DarkCloudAlpha < 0.01f, "dust onset suppresses particles while fading");
        var fading = StormPresentation.EvaluateVisual(StormType.Thunder, StormWeather.RainyThunderstorm, 0.8f, 0.5f, 0.5f, true, false, false);
        Assert(thunder.RainAlpha == 0.85f && fading.RainAlpha == 0.85f * 0.25f, "rain fades with envelope and intensity");
        Assert(inland.MistAlpha > coastal.MistAlpha && coastal.MistAlpha > 0f, "inland snow mist > coastal snow mist > 0");
        Assert(coastal.ExtraSnowLayers == 1 && inland.ExtraSnowLayers == 3 && inland.MistPasses == 3, "stacked snow layers");
        Assert(inland.ScreenVeilAlpha > coastal.ScreenVeilAlpha && coastal.ScreenVeilAlpha > 0f, "whiteout screen veil");
        Assert(dust.SuppressVanillaOverlay && sand.SuppressVanillaOverlay && !dimOnly.SuppressVanillaOverlay, "dust/sandstorm suppress vanilla white-dot overlay only when visual on");
        Assert(dust.DarkCloudAlpha > 0f && sand.DarkCloudAlpha > 0f && sand.Tint.Sky.R > sand.Tint.Sky.B && dust.Tint.Sky.B > dust.Tint.Sky.G, "dust vs sandstorm palettes");
        Assert(monsoon.ExtraRainLayers == 1 && thunder.ExtraRainLayers == 2 && squall.ExtraRainLayers == 2, "stacked rain layers");
        Assert(dimOnly.ExtraSnowLayers == 0 && dimOnly.ExtraRainLayers == 0 && dimOnly.LampShineIntensity == 1f, "visual off keeps layers/lamp neutral");
        Assert(thunder.MistAlpha > 0f && thunder.MistSpeedScale >= 3f && thunder.LampShineIntensity > 1f, "thunder dark cloud shadows & lamp pop");
    }

    private static void CheckVisualIntensityScaling()
    {
        var w0 = StormPresentation.EvaluateVisual(StormType.Monsoon, StormWeather.Rain, 0.5f, 1f, 0f, true, false, false).Tint.BlendWeight;
        var w5 = StormPresentation.EvaluateVisual(StormType.Monsoon, StormWeather.Rain, 0.5f, 1f, 0.5f, true, false, false).Tint.BlendWeight;
        var w1 = StormPresentation.EvaluateVisual(StormType.Monsoon, StormWeather.Rain, 0.5f, 1f, 1f, true, false, false).Tint.BlendWeight;
        Assert(w0 == 0f, "intensity 0 gives BlendWeight 0");
        Assert(w5 > 0f && w5 < w1, "monotonic intensity scaling");

        var nan = StormPresentation.EvaluateVisual(StormType.Monsoon, StormWeather.Rain, float.NaN, float.NaN, float.NaN, true, true, true);
        Assert(nan == StormVisualSample.Neutral, "NaN inputs safe");
    }

    private static void CheckWindFactors()
    {
        float lull = StormPresentation.WindFactor(StormType.Settled, 0.5f, 1f, 0f, true);
        Assert(lull < 1f && lull >= 0.80f, $"settled lull {lull}");

        float lullBounded = StormPresentation.AdjustWind(1f, 0.90f, lull, 0.10f, true);
        Assert(lullBounded >= 0.90f && lullBounded <= 1.10f, $"bounded lull {lullBounded}");

        float marineWinter = StormPresentation.WindFactor(StormType.Marine, 0.7f, 1f, -1f, true);
        float marineSummer = StormPresentation.WindFactor(StormType.Marine, 0.7f, 1f, 1f, true);
        Assert(marineWinter > marineSummer, $"marine winter {marineWinter} > summer {marineSummer}");

        float marineBounded = StormPresentation.AdjustWind(1f, 1.10f, marineWinter, 0.10f, true);
        Assert(marineBounded == 1.10f && lullBounded == 0.90f, "bound combined regional and storm wind");
        Assert(StormPresentation.AdjustWind(1f, 1.10f, marineWinter, 0.10f, false) > 1.10f, "expanded gusts");
        Assert(StormPresentation.AdjustWind(1f, 1f, marineWinter, 0f, true) == 1f, "zero bound");
        Assert(marineBounded <= 1.10001f, $"bounded marine {marineBounded}");

        float nan = StormPresentation.WindFactor(StormType.Squall, float.NaN, float.NaN, float.NaN, true);
        Assert(nan == 1f, "NaN wind factor safe");
    }

    private static void CheckHeavyRainBoost()
    {
        var thunderOn = StormPresentation.EvaluateVisual(StormType.Thunder, StormWeather.RainyThunderstorm, 0.8f, 1f, 1f, false, false, true);
        Assert(thunderOn.OverlayDensityBoost > 1f && thunderOn.AudioVolumeBoost > 1f, "heavy rain boosts thunder");

        var marineOn = StormPresentation.EvaluateVisual(StormType.Marine, StormWeather.Rain, 0.8f, 1f, 1f, false, false, true);
        Assert(marineOn.OverlayDensityBoost == 1f && marineOn.AudioVolumeBoost == 1f, "heavy rain ignores marine");
    }

    private static void CheckZeroAllocation()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        float acc = 0f;
        for (int i = 0; i < 1000; i++)
        {
            float env = StormPresentation.Envelope(StormType.Thunder, StormWeather.RainyThunderstorm, 5000 + i, 0, 15000, 0, 2);
            acc += StormPresentation.WindFactor(StormType.Marine, 0.6f, env, -0.8f, true);
            acc += StormPresentation.EvaluateVisual(StormType.Thunder, StormWeather.RainyThunderstorm, 0.6f, env, 1f, true, true, true).GlowMultiplier;
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert(acc > 0f && after == before, $"zero allocation violated: {after - before} bytes");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"StormPresentationChecks failed: {message}");
    }
}
