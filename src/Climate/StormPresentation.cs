using System;

namespace PlanetsmithLocalWeather;

/// <summary>Linear RGB colour tuple kept free of Unity types so pure climate tests run without the game.</summary>
internal readonly record struct Rgb(float R, float G, float B);

/// <summary>Target tint blended into the map's weather sky colours before game conditions and lightning flashes.</summary>
internal readonly record struct SkyTint(Rgb Sky, Rgb Shadow, Rgb Overlay, float Saturation, float BlendWeight);

/// <summary>Visual and optional functional dimming output for one storm tick. Neutral leaves the game untouched.</summary>
internal readonly record struct StormVisualSample(
    SkyTint Tint, float GlowMultiplier, float OverlayDensityBoost, float AudioVolumeBoost,
    float MistAlpha = 0f, Rgb MistColor = default,
    int ExtraSnowLayers = 0, int ExtraRainLayers = 0, int MistPasses = 0)
{
    internal static readonly StormVisualSample Neutral = new(
        new SkyTint(new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), 1f, 0f),
        1f, 1f, 1f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0);
}

/// <summary>
/// Pure calculations for Task 11e: storm onset/peak/clearing envelope, optional wind lulls and gusts,
/// per-family sky colour tints, optional functional dimming, and optional heavier thunder rain.
/// Zero game types, zero random draws, zero heap allocations.
/// </summary>
internal static class StormPresentation
{
    private const float RampTicks = 3000f;

    /// <summary>
    /// Smoothstep envelope in [0, 1] across an episode's onset, peak and clearing.
    /// Returns 0 for invalid spans, outside the episode, for Settled weather, or for Thunder's Clear clearing stage.
    /// </summary>
    internal static float Envelope(
        StormType type, StormWeather weather, long now, long episodeStart, long episodeEnd, int stage, int stageCount)
    {
        if (type == StormType.Settled || weather == StormWeather.Clear)
            return 0f;
        if (type == StormType.Thunder && stage >= 1)
            return 0f;
        long span = episodeEnd - episodeStart;
        if (span <= 0 || now < episodeStart || now >= episodeEnd)
            return 0f;

        float ramp = MathF.Min(RampTicks, span * 0.25f);
        if (ramp <= 0f)
            return 1f;

        float elapsed = now - episodeStart;
        float remaining = episodeEnd - now;
        float fadeIn = elapsed < ramp ? Smoothstep(elapsed / ramp) : 1f;
        float fadeOut = remaining < ramp ? Smoothstep(remaining / ramp) : 1f;
        return Math.Clamp(MathF.Min(fadeIn, fadeOut), 0f, 1f);
    }

    /// <summary>
    /// Smoothstep envelope for Settled weather wind lulls (Clear weather only; never used for sky darkening).
    /// </summary>
    internal static float LullEnvelope(long now, long episodeStart, long episodeEnd)
    {
        long span = episodeEnd - episodeStart;
        if (span <= 0 || now < episodeStart || now >= episodeEnd)
            return 0f;
        float ramp = MathF.Min(RampTicks, span * 0.25f);
        if (ramp <= 0f)
            return 1f;
        float elapsed = now - episodeStart;
        float remaining = episodeEnd - now;
        float fadeIn = elapsed < ramp ? Smoothstep(elapsed / ramp) : 1f;
        float fadeOut = remaining < ramp ? Smoothstep(remaining / ramp) : 1f;
        return Math.Clamp(MathF.Min(fadeIn, fadeOut), 0f, 1f);
    }

    /// <summary>
    /// Multiplicative base-wind factor for an active scheduled storm.
    /// Preserves [1 - k, 1 + k] when <paramref name="boundedToTask10"/> is true.
    /// </summary>
    internal static float WindFactor(
        StormType type, float strength, float envelope, float summerPhase, bool hasSeason,
        bool boundedToTask10, float task10Strength)
    {
        if (!float.IsFinite(envelope) || envelope <= 0f)
            return 1f;
        float env = Math.Clamp(envelope, 0f, 1f);
        float str = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : 0.5f;
        float winter = hasSeason && float.IsFinite(summerPhase) ? Math.Clamp(-summerPhase, 0f, 1f) : 0f;

        float peak = type switch
        {
            StormType.Settled => 0.85f,
            StormType.Marine => 1.06f + 0.18f * winter + 0.06f * str * winter,
            StormType.Squall => 1.24f + 0.10f * str,
            StormType.InlandSnow => 1.14f + 0.10f * str,
            StormType.CoastalSnow => 1.08f + 0.07f * str,
            StormType.Dust => 1.18f + 0.08f * str,
            StormType.Thunder => 1.08f + 0.06f * str,
            StormType.Monsoon => 1.06f + 0.06f * str,
            StormType.DryLightning => 1.02f + 0.03f * str,
            _ => 1f,
        };

        float factor = 1f + (peak - 1f) * env;
        if (boundedToTask10)
        {
            float k = float.IsFinite(task10Strength) ? Math.Clamp(task10Strength, 0f, RegionalWind.MaximumStrength) : 0f;
            factor = Math.Clamp(factor, 1f - k, 1f + k);
        }
        return factor;
    }

    /// <summary>
    /// Evaluates per-family sky colour tint, optional functional dimming, and optional heavy thunder rain boost.
    /// Colour-only mode (<paramref name="dimmingEnabled"/> = false) always returns GlowMultiplier = 1.
    /// Settled and Clear always return Neutral.
    /// </summary>
    internal static StormVisualSample EvaluateVisual(
        StormType type, StormWeather weather, float strength, float envelope,
        float visualIntensity, bool visualEnabled, bool dimmingEnabled, bool heavyRainEnabled)
    {
        if (!float.IsFinite(envelope) || envelope <= 0f || type == StormType.Settled || weather == StormWeather.Clear)
            return StormVisualSample.Neutral;

        float env = Math.Clamp(envelope, 0f, 1f);
        float str = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : 0.5f;
        float intensity = float.IsFinite(visualIntensity) ? Math.Clamp(visualIntensity, 0f, 1f) : 0f;

        SkyTint tint = StormVisualSample.Neutral.Tint;
        float mistAlpha = 0f;
        Rgb mistColor = new(1f, 1f, 1f);
        int extraSnow = 0;
        int extraRain = 0;
        int mistPasses = 0;
        if (visualEnabled && intensity > 0f)
        {
            var (sky, shadow, overlay, sat, baseWeight, baseMist, mColor, snowL, rainL, mPasses) = PaletteFor(type);
            float weight = Math.Clamp(baseWeight * (0.85f + 0.15f * str) * env * intensity, 0f, 0.85f);
            float satMult = 1f + (sat - 1f) * weight;
            tint = new SkyTint(sky, shadow, overlay, satMult, weight);
            if (baseMist > 0f)
            {
                mistAlpha = Math.Clamp(baseMist * env * intensity, 0f, 0.92f);
                mistColor = mColor;
                mistPasses = mPasses;
            }
            extraSnow = snowL;
            extraRain = rainL;
        }

        float glowMult = 1f;
        if (dimmingEnabled)
        {
            float minGlow = DimmingFloorFor(type);
            glowMult = Math.Clamp(1f - (1f - minGlow) * (0.85f + 0.15f * str) * env, 0.55f, 1f);
        }

        float overlayBoost = 1f;
        float audioBoost = 1f;
        if (heavyRainEnabled && weather == StormWeather.RainyThunderstorm &&
            type is StormType.Thunder or StormType.Squall)
        {
            float boost = (0.25f + 0.10f * str) * env;
            overlayBoost = 1f + boost;
            audioBoost = 1f + boost;
            if (visualEnabled && intensity > 0f && extraRain < 1)
                extraRain = 1;
        }

        return new StormVisualSample(tint, glowMult, overlayBoost, audioBoost, mistAlpha, mistColor, extraSnow, extraRain, mistPasses);
    }

    private static (Rgb Sky, Rgb Shadow, Rgb Overlay, float Saturation, float BaseWeight,
        float MistAlpha, Rgb MistColor, int ExtraSnow, int ExtraRain, int MistPasses) PaletteFor(StormType type) =>
        type switch
        {
            // Very dark storm blue convective thunderstorm
            StormType.Thunder => (
                new Rgb(0.14f, 0.20f, 0.44f),
                new Rgb(0.08f, 0.12f, 0.28f),
                new Rgb(0.62f, 0.74f, 1.00f),
                0.86f, 0.84f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0),
            // Very dark purple-slate gust front
            StormType.Squall => (
                new Rgb(0.24f, 0.15f, 0.38f),
                new Rgb(0.14f, 0.08f, 0.24f),
                new Rgb(0.74f, 0.64f, 0.94f),
                0.84f, 0.82f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0),
            // Darker, heavier tropical monsoon downpour (2x rain, lighter than thunder/squall)
            StormType.Monsoon => (
                new Rgb(0.18f, 0.30f, 0.44f),
                new Rgb(0.10f, 0.18f, 0.30f),
                new Rgb(0.68f, 0.86f, 0.98f),
                0.94f, 0.76f, 0.26f, new Rgb(0.68f, 0.80f, 0.88f), 0, 1, 1),
            // Muted greenish-grey marine overcast with light sea mist
            StormType.Marine => (
                new Rgb(0.28f, 0.46f, 0.40f),
                new Rgb(0.18f, 0.32f, 0.28f),
                new Rgb(0.76f, 0.88f, 0.84f),
                0.78f, 0.64f, 0.18f, new Rgb(0.76f, 0.84f, 0.82f), 0, 0, 1),
            // Brighter cool-white coastal snow (2x falling snow + moderate white mist)
            StormType.CoastalSnow => (
                new Rgb(0.76f, 0.86f, 0.98f),
                new Rgb(0.58f, 0.68f, 0.82f),
                new Rgb(0.96f, 0.98f, 1.00f),
                0.80f, 0.62f, 0.58f, new Rgb(0.94f, 0.97f, 1.00f), 1, 0, 1),
            // Bright stark whiteout inland snow (3x falling snow + double whiteout mist)
            StormType.InlandSnow => (
                new Rgb(0.92f, 0.94f, 0.98f),
                new Rgb(0.76f, 0.78f, 0.84f),
                new Rgb(1.00f, 1.00f, 1.00f),
                0.30f, 0.78f, 0.90f, new Rgb(0.97f, 0.98f, 1.00f), 2, 0, 2),
            // Brooding dark purplish-charcoal dry lightning electrical storm
            StormType.DryLightning => (
                new Rgb(0.32f, 0.24f, 0.40f),
                new Rgb(0.18f, 0.12f, 0.26f),
                new Rgb(0.72f, 0.62f, 0.80f),
                0.66f, 0.78f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0),
            // Darker reddish-brown / rust-umber dust wall (no yellow) + double reddish haze
            StormType.Dust => (
                new Rgb(0.36f, 0.20f, 0.14f),
                new Rgb(0.20f, 0.10f, 0.07f),
                new Rgb(0.64f, 0.42f, 0.32f),
                0.80f, 0.84f, 0.52f, new Rgb(0.50f, 0.30f, 0.22f), 0, 0, 2),
            _ => (new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), 1f, 0f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0),
        };

    private static float DimmingFloorFor(StormType type) =>
        type switch
        {
            StormType.Squall => 0.65f,
            StormType.Thunder => 0.68f,
            StormType.Dust => 0.76f,
            StormType.Monsoon => 0.78f,
            StormType.InlandSnow => 0.80f,
            StormType.Marine => 0.84f,
            StormType.DryLightning => 0.86f,
            StormType.CoastalSnow => 0.88f,
            _ => 1f,
        };

    private static float Smoothstep(float x)
    {
        float t = Math.Clamp(x, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
