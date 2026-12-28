// SPDX-License-Identifier: GPL-3.0-or-later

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
    float ExtraSnowLayers = 0f, float ExtraRainLayers = 0f, int MistPasses = 0,
    float MistSpeedScale = 1f, float LampShineIntensity = 1f, float LampShineSize = 1f,
    float ScreenVeilAlpha = 0f, Rgb ScreenVeilColor = default, bool SuppressVanillaOverlay = false,
    float DarkCloudAlpha = 0f, Rgb DarkCloudColor = default, float RainAlpha = 0f, float RainShare = 1f)
{
    internal static readonly StormVisualSample Neutral = new(
        new SkyTint(new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), 1f, 0f),
        1f, 1f, 1f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0, 1f, 1f, 1f, 0f, new Rgb(1f, 1f, 1f), false,
        0f, new Rgb(1f, 1f, 1f));

    /// <summary>
    /// One look on its way to another, for t from 0 to 1. Colours are weighted by how strong each look is, so a look fades from
    /// and to nothing in its own colour. Unlike mists cannot be mixed, so one goes before the other comes.
    /// </summary>
    internal static StormVisualSample Mix(in StormVisualSample a, in StormVisualSample b, float t)
    {
        if (t <= 0f || a == b)
            return a;
        if (t >= 1f)
            return b;
        float To(float x, float y) => x + (y - x) * t;
        // Share of b in a colour, where each side counts by its strength.
        float By(float x, float y) => x * (1f - t) + y * t is > 0f and var all ? y * t / all : t;
        static Rgb Blend(Rgb x, Rgb y, float s) => new(x.R + (y.R - x.R) * s, x.G + (y.G - x.G) * s, x.B + (y.B - x.B) * s);

        float tint = By(a.Tint.BlendWeight, b.Tint.BlendWeight), veil = By(a.ScreenVeilAlpha, b.ScreenVeilAlpha), dark = By(a.DarkCloudAlpha, b.DarkCloudAlpha);
        bool same = a.MistAlpha <= 0f || b.MistAlpha <= 0f ||
            (a.MistPasses, a.MistSpeedScale, a.SuppressVanillaOverlay) == (b.MistPasses, b.MistSpeedScale, b.SuppressVanillaOverlay);
        bool second = a.MistAlpha <= 0f || (b.MistAlpha > 0f && t >= .5f);
        StormVisualSample mist = second ? b : a;
        return new(
            new(Blend(a.Tint.Sky, b.Tint.Sky, tint), Blend(a.Tint.Shadow, b.Tint.Shadow, tint), Blend(a.Tint.Overlay, b.Tint.Overlay, tint),
                To(a.Tint.Saturation, b.Tint.Saturation), To(a.Tint.BlendWeight, b.Tint.BlendWeight)),
            To(a.GlowMultiplier, b.GlowMultiplier), To(a.OverlayDensityBoost, b.OverlayDensityBoost), To(a.AudioVolumeBoost, b.AudioVolumeBoost),
            same ? To(a.MistAlpha, b.MistAlpha) : second ? b.MistAlpha * (2f * t - 1f) : a.MistAlpha * (1f - 2f * t),
            same ? Blend(a.MistColor, b.MistColor, By(a.MistAlpha, b.MistAlpha)) : mist.MistColor,
            To(a.ExtraSnowLayers, b.ExtraSnowLayers), To(a.ExtraRainLayers, b.ExtraRainLayers), mist.MistPasses, mist.MistSpeedScale,
            To(a.LampShineIntensity, b.LampShineIntensity), To(a.LampShineSize, b.LampShineSize),
            To(a.ScreenVeilAlpha, b.ScreenVeilAlpha), Blend(a.ScreenVeilColor, b.ScreenVeilColor, veil), mist.SuppressVanillaOverlay,
            To(a.DarkCloudAlpha, b.DarkCloudAlpha), Blend(a.DarkCloudColor, b.DarkCloudColor, dark), To(a.RainAlpha, b.RainAlpha), To(a.RainShare, b.RainShare));
    }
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
        StormType type, StormWeather weather, long now, long episodeStart, long episodeEnd, int stage, int stageCount, long? stageEnd = null)
    {
        if (type == StormType.Settled || weather == StormWeather.Clear)
            return 0f;
        if (type == StormType.Thunder && stage >= 1)
            return 0f;
        // Thunder's second stage is already clear. Finish the fade during the rain.
        if (type == StormType.Thunder && stageEnd.HasValue)
            episodeEnd = Math.Min(episodeEnd, stageEnd.Value);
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
    /// How far a typhoon's wind and darkness have built, 0 to 1, and how calm its eye is. Both are continuous, and the
    /// darkness is gone before the eye's clear sky arrives. The stage count tells the three kinds of passage apart.
    /// </summary>
    internal static (float Level, float Calm) Typhoon(long sinceArrival, int stageCount)
    {
        float hour = sinceArrival / (float)StormSchedule.Hour;
        return stageCount switch
        {
            6 => (Along(hour, [0f, 2f, 5f, 6f, 6.5f, 7f, 9f, 10f, 12f, 13f, 15f, 18f], [0f, .45f, .5f, 1f, 1f, 0f, 0f, 1f, 1f, .5f, .35f, 0f]),
                Along(hour, [6.5f, 7.5f, 9f, 10f], [0f, 1f, 1f, 0f])),
            4 => (Along(hour, [0f, 2f, 5f, 6f, 9.5f, 11f, 15f, 18f], [0f, .45f, .5f, 1f, 1f, .5f, .35f, 0f]), 0f),
            _ => (Along(hour, [0f, 3f, 12f, 15f, 18f], [0f, .5f, .5f, .35f, 0f]), 0f),
        };
    }

    private static float Along(float at, ReadOnlySpan<float> x, ReadOnlySpan<float> y)
    {
        if (!(at > x[0])) return y[0];
        for (int i = 1; i < x.Length; i++)
            if (at < x[i]) return y[i - 1] + (y[i] - y[i - 1]) * Smoothstep((at - x[i - 1]) / (x[i] - x[i - 1]));
        return y[^1];
    }

    /// <summary>
    /// A typhoon sets a least wind instead of scaling it, so a chance lull in the game's wind cannot leave the core
    /// calm. The game then applies the weather's own wind on top. The eye drops to a breeze.
    /// </summary>
    internal static float Gale(float speed, float strength, float level, float calm)
    {
        float str = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : .5f;
        float wind = Math.Max(speed, level * (.7f + .8f * str));
        return Math.Clamp(wind + (Math.Min(wind, .12f) - wind) * calm, RegionalWind.MinimumSpeed, RegionalWind.MaximumSpeed);
    }

    // Bound the product once, before the game applies weather, wind sources and minima.
    internal static float AdjustWind(float speed, float regional, float storm, float k, bool bounded)
    {
        if (bounded)
            return RegionalWind.Adjust(speed, Math.Clamp(regional * storm, 1f - k, 1f + k), k);

        float adjusted = RegionalWind.Adjust(speed, regional, k);
        return Math.Clamp(adjusted * storm, RegionalWind.MinimumSpeed, RegionalWind.MaximumSpeed);
    }

    /// <summary>
    /// Multiplicative base-wind factor for an active scheduled storm.
    /// AdjustWind applies the optional bound after combining this with the regional factor.
    /// </summary>
    internal static float WindFactor(
        StormType type, float strength, float envelope, float summerPhase, bool hasSeason)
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

        return 1f + (peak - 1f) * env;
    }

    /// <summary>
    /// Evaluates per-family sky colour tint, optional functional dimming, and optional heavy thunder rain boost.
    /// Colour-only mode (<paramref name="dimmingEnabled"/> = false) always returns GlowMultiplier = 1.
    /// Settled and Clear always return Neutral.
    /// </summary>
    internal static StormVisualSample EvaluateVisual(
        StormType type, StormWeather weather, float strength, float envelope,
        float visualIntensity, bool visualEnabled, bool dimmingEnabled, bool heavyRainEnabled,
        bool isSandstormVariant = false)
    {
        if (!float.IsFinite(envelope) || envelope <= 0f || type == StormType.Settled || weather == StormWeather.Clear)
            return StormVisualSample.Neutral;

        float env = Math.Clamp(envelope, 0f, 1f);
        float str = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : 0.5f;
        float intensity = float.IsFinite(visualIntensity) ? Math.Clamp(visualIntensity, 0f, 1f) : 0f;

        // Coastal fronts can cross freezing. Only the presentation follows local precipitation.
        if (type is StormType.Marine or StormType.CoastalSnow)
            type = weather is StormWeather.SnowGentle or StormWeather.SnowHard ? StormType.CoastalSnow : StormType.Marine;

        SkyTint tint = StormVisualSample.Neutral.Tint;
        float mistAlpha = 0f;
        Rgb mistColor = new(1f, 1f, 1f);
        int extraSnow = 0;
        int extraRain = 0;
        int mistPasses = 0;
        float mistSpeed = 1f;
        float lampIntensity = 1f;
        float lampSize = 1f;
        float veilAlpha = 0f;
        Rgb veilColor = new(1f, 1f, 1f);
        bool suppressVanilla = false;
        float darkCloudAlpha = 0f;
        Rgb darkCloudColor = new(1f, 1f, 1f);
        if (visualEnabled && intensity > 0f)
        {
            var (sky, shadow, overlay, sat, baseWeight, baseMist, mColor, snowL, rainL, mPasses, mSpeed, lInt, lSize,
                baseVeil, vColor, supVan, baseDark, dColor) = PaletteFor(type, isSandstormVariant);
            float weight = Math.Clamp(baseWeight * (0.85f + 0.15f * str) * env * intensity, 0f, 0.85f);
            float satMult = 1f + (sat - 1f) * weight;
            tint = new SkyTint(sky, shadow, overlay, satMult, weight);
            if (baseMist > 0f)
            {
                mistAlpha = Math.Clamp(baseMist * env * intensity, 0f, 0.92f);
                mistColor = mColor;
                mistPasses = mPasses;
                mistSpeed = mSpeed;
            }
            extraSnow = snowL;
            extraRain = rainL;
            lampIntensity = 1f + (lInt - 1f) * env * intensity;
            lampSize = 1f + (lSize - 1f) * env * intensity;
            if (baseVeil > 0f)
            {
                veilAlpha = Math.Clamp(baseVeil * env * intensity, 0f, 0.65f);
                veilColor = vColor;
            }
            suppressVanilla = supVan;
            if (baseDark > 0f)
            {
                darkCloudAlpha = Math.Clamp(baseDark * env * intensity, 0f, 0.95f);
                darkCloudColor = dColor;
            }
        }

        float glowMult = 1f;
        if (dimmingEnabled)
        {
            float minGlow = DimmingFloorFor(type);
            glowMult = Math.Clamp(1f - (1f - minGlow) * (0.85f + 0.15f * str) * env, 0.45f, 1f);
        }

        float overlayBoost = 1f;
        float audioBoost = 1f;
        if (heavyRainEnabled && weather == StormWeather.RainyThunderstorm &&
            type is StormType.Thunder or StormType.Squall)
        {
            float boost = (0.25f + 0.10f * str) * env;
            overlayBoost = 1f + boost;
            audioBoost = 1f + boost;
            if (visualEnabled && intensity > 0f && extraRain < 2)
                extraRain = 2;
        }

        return new StormVisualSample(tint, glowMult, overlayBoost, audioBoost, mistAlpha, mistColor,
            extraSnow, extraRain, mistPasses, mistSpeed, lampIntensity, lampSize, veilAlpha, veilColor, suppressVanilla,
            darkCloudAlpha, darkCloudColor, extraRain > 0 ? 0.85f * env * intensity : 0f);
    }

    private static (Rgb Sky, Rgb Shadow, Rgb Overlay, float Saturation, float BaseWeight,
        float MistAlpha, Rgb MistColor, int ExtraSnow, int ExtraRain, int MistPasses,
        float MistSpeed, float LampIntensity, float LampSize,
        float VeilAlpha, Rgb VeilColor, bool SuppressVanilla,
        float DarkCloudAlpha, Rgb DarkCloudColor) PaletteFor(StormType type, bool isSandstormVariant) =>
        type switch
        {
            // Very dark storm blue convective thunderstorm (3x rain, fast dark cloud shadows, lamp pop)
            StormType.Thunder => (
                new Rgb(0.12f, 0.18f, 0.42f),
                new Rgb(0.06f, 0.10f, 0.26f),
                new Rgb(0.66f, 0.78f, 1.00f),
                0.86f, 0.85f, 0.50f, new Rgb(0.04f, 0.06f, 0.14f), 0, 2, 1, 3.5f, 1.75f, 1.30f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Very dark purple-slate gust front (3x rain, fast dark cloud shadows, lamp pop)
            StormType.Squall => (
                new Rgb(0.22f, 0.13f, 0.36f),
                new Rgb(0.12f, 0.06f, 0.22f),
                new Rgb(0.76f, 0.66f, 0.96f),
                0.84f, 0.84f, 0.44f, new Rgb(0.08f, 0.04f, 0.14f), 0, 2, 1, 4.0f, 1.60f, 1.25f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Darker, heavier tropical monsoon downpour (2x rain, lighter than thunder/squall)
            StormType.Monsoon => (
                new Rgb(0.18f, 0.30f, 0.44f),
                new Rgb(0.10f, 0.18f, 0.30f),
                new Rgb(0.68f, 0.86f, 0.98f),
                0.94f, 0.76f, 0.26f, new Rgb(0.68f, 0.80f, 0.88f), 0, 1, 1, 1.5f, 1.15f, 1.05f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Near-black slate with a green cast, the heaviest rain and the fastest cloud. Trial values for Gate E.
            StormType.Typhoon => (
                new Rgb(0.12f, 0.22f, 0.26f),
                new Rgb(0.05f, 0.11f, 0.15f),
                new Rgb(0.62f, 0.80f, 0.84f),
                0.74f, 0.85f, 0.50f, new Rgb(0.05f, 0.09f, 0.11f), 0, 2, 2, 4.5f, 1.75f, 1.30f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Muted greenish-grey marine overcast with light sea mist
            StormType.Marine => (
                new Rgb(0.28f, 0.46f, 0.40f),
                new Rgb(0.18f, 0.32f, 0.28f),
                new Rgb(0.76f, 0.88f, 0.84f),
                0.78f, 0.64f, 0.18f, new Rgb(0.76f, 0.84f, 0.82f), 0, 0, 1, 1.2f, 1f, 1f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Brighter cool-white coastal snow (2x falling snow + double mist + light whiteout veil)
            StormType.CoastalSnow => (
                new Rgb(0.76f, 0.86f, 0.98f),
                new Rgb(0.58f, 0.68f, 0.82f),
                new Rgb(0.96f, 0.98f, 1.00f),
                0.80f, 0.62f, 0.62f, new Rgb(0.95f, 0.98f, 1.00f), 1, 0, 2, 1.4f, 1f, 1f, 0.08f, new Rgb(0.94f, 0.97f, 1.00f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Bright stark whiteout inland snow (4x falling snow + triple mist + whiteout veil)
            StormType.InlandSnow => (
                new Rgb(0.92f, 0.94f, 0.98f),
                new Rgb(0.76f, 0.78f, 0.84f),
                new Rgb(1.00f, 1.00f, 1.00f),
                0.30f, 0.78f, 0.92f, new Rgb(0.98f, 0.99f, 1.00f), 3, 0, 3, 2.2f, 1f, 1f, 0.22f, new Rgb(0.95f, 0.97f, 1.00f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Brooding dark purplish-charcoal dry lightning electrical storm + fast dark clouds
            StormType.DryLightning => (
                new Rgb(0.30f, 0.22f, 0.38f),
                new Rgb(0.16f, 0.10f, 0.24f),
                new Rgb(0.72f, 0.62f, 0.80f),
                0.66f, 0.80f, 0.36f, new Rgb(0.08f, 0.05f, 0.12f), 0, 0, 1, 3.0f, 1.40f, 1.15f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
            // Calibrated to owner's sandstorm.mp4 (ExtremeDesert): high-contrast fiery burnt-orange + deep dark cloud banks
            StormType.Dust when isSandstormVariant => (
                new Rgb(0.56f, 0.24f, 0.06f),
                new Rgb(0.16f, 0.06f, 0.01f),
                new Rgb(0.82f, 0.40f, 0.12f),
                1.24f, 0.85f, 0.52f, new Rgb(0.82f, 0.40f, 0.12f), 0, 0, 2, 2.8f, 1.65f, 1.25f, 0.06f, new Rgb(0.24f, 0.09f, 0.01f), true, 0.92f, new Rgb(0.03f, 0.01f, 0.00f)),
            // Calibrated to owner's duststorm.mp4 (Desert): high-contrast moody mauve-taupe + deep dark cloud banks
            StormType.Dust => (
                new Rgb(0.36f, 0.26f, 0.42f),
                new Rgb(0.10f, 0.07f, 0.14f),
                new Rgb(0.72f, 0.58f, 0.68f),
                0.54f, 0.85f, 0.52f, new Rgb(0.72f, 0.58f, 0.68f), 0, 0, 2, 2.6f, 1.60f, 1.25f, 0.06f, new Rgb(0.14f, 0.10f, 0.16f), true, 0.92f, new Rgb(0.01f, 0.005f, 0.015f)),
            _ => (new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), new Rgb(1f, 1f, 1f), 1f, 0f, 0f, new Rgb(1f, 1f, 1f), 0, 0, 0, 1f, 1f, 1f, 0f, new Rgb(1f, 1f, 1f), false, 0f, new Rgb(1f, 1f, 1f)),
        };

    private static float DimmingFloorFor(StormType type) =>
        type switch
        {
            StormType.Dust => 0.55f,
            StormType.Typhoon => 0.55f,
            StormType.Squall => 0.65f,
            StormType.Thunder => 0.68f,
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
