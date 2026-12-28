// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Zero-allocation map bridge for storm wind lulls/gusts, sky colour tints, optional functional dimming, and
/// optional heavier thunder rain. The player's settings decide. Setting a switch works only while tests decide.
/// </summary>
internal static class StormPresentationState
{
    private static bool windTrial, visualTrial, dimmingTrial, heavyRainTrial;

    internal static bool WindTrialEnabled { get => StormSwitches.Wind(windTrial); set => windTrial = value; }
    /// <summary>Tests only. The owner chose storm wind without Task 10's limit.</summary>
    internal static bool WindBoundedToTask10 { get; set; }
    internal static bool VisualTrialEnabled { get => StormSwitches.Colours(visualTrial); set => visualTrial = value; }
    internal static float VisualIntensity { get; set; } = 1f;
    internal static bool DimmingTrialEnabled { get => StormSwitches.Dimming(dimmingTrial); set => dimmingTrial = value; }
    internal static bool HeavyRainTrialEnabled { get => StormSwitches.HeavyRain(heavyRainTrial); set => heavyRainTrial = value; }

    /// <summary>
    /// Optional test-only override for pinning an exact storm family, strength and envelope
    /// when comparing identical camera, weather and hour across modes.
    /// </summary>
    internal static Func<Map, ScheduledWeather.ActiveStormEffect?>? EffectOverride { get; set; }
    internal static bool? SandstormVariantOverride { get; set; }

    internal static bool AnySkyTrialActive => VisualTrialEnabled || DimmingTrialEnabled || HeavyRainTrialEnabled;

    internal static void Reset()
    {
        WindTrialEnabled = false;
        WindBoundedToTask10 = false;
        VisualTrialEnabled = false;
        VisualIntensity = 1f;
        DimmingTrialEnabled = false;
        HeavyRainTrialEnabled = false;
        EffectOverride = null;
        SandstormVariantOverride = null;
    }

    internal static bool TryGetEffect(Map? map, out ScheduledWeather.ActiveStormEffect effect)
    {
        if (map is not { Disposed: false } || map.IsPocketMap ||
            TutorSystem.TutorialMode || map.weatherDecider.ForcedWeather != null ||
            LocalWeatherMod.Settings is not { IsApiOnly: false })
        {
            effect = default;
            return false;
        }

        if (EffectOverride is { } fn)
        {
            if (fn(map) is { } forced)
            {
                effect = forced;
                return true;
            }
            effect = default;
            return false;
        }

        return ScheduledWeather.TryGetActiveEffect(map, out effect);
    }

    internal static float CurrentWindFactor(Map? map, int ticksAbs)
    {
        if (!WindTrialEnabled || !UnityData.IsInMainThread || !TryGetEffect(map, out var effect))
            return 1f;

        // ApplyTyphoon sets a typhoon's wind.
        if (effect.Type == StormType.Typhoon)
            return 1f;

        float env = effect.Type == StormType.Settled
            ? StormPresentation.LullEnvelope(ticksAbs, effect.EpisodeStart, effect.EpisodeEnd)
            : StormPresentation.Envelope(
                effect.Type, effect.Weather, ticksAbs, effect.EpisodeStart, effect.EpisodeEnd, effect.Stage, effect.StageCount, effect.StageEnd);
        if (env <= 0f)
            return 1f;

        float phase = TileWindFactor.SummerPhaseAt(map!.Tile, ticksAbs, out bool hasSeason);
        return StormPresentation.WindFactor(
            effect.Type, effect.Strength, env, phase, hasSeason);
    }

    /// <summary>Raises the wind to a typhoon's gale or calms it in the eye. Any other weather is returned unchanged.</summary>
    internal static float ApplyTyphoon(Map? map, int ticksAbs, float speed)
    {
        if (!UnityData.IsInMainThread || !TryGetEffect(map, out var effect) || effect.Type != StormType.Typhoon)
            return speed;
        var (level, calm) = StormPresentation.Typhoon(ticksAbs - effect.EpisodeStart, effect.StageCount);
        return StormPresentation.Gale(speed, effect.Strength, level, calm);
    }

    internal static StormVisualSample CurrentVisual(Map? map)
    {
        if (!AnySkyTrialActive || !UnityData.IsInMainThread)
            return StormVisualSample.Neutral;
        // A pinned effect still wins, so tests can compare looks.
        if (EffectOverride == null && AtmosphereColonies.Active)
            return AtmosphereColonies.Controls(map, out WeatherSource? source) ? LiveStorms.Sample(map!, source) : StormVisualSample.Neutral;
        if (!TryGetEffect(map, out var effect))
            return StormVisualSample.Neutral;

        int now = GenTicks.TicksAbs;
        float env = effect.Type == StormType.Typhoon
            ? StormPresentation.Typhoon(now - effect.EpisodeStart, effect.StageCount).Level
            : StormPresentation.Envelope(
                effect.Type, effect.Weather, now, effect.EpisodeStart, effect.EpisodeEnd, effect.Stage, effect.StageCount, effect.StageEnd);
        if (env <= 0f)
            return StormVisualSample.Neutral;

        bool isSandstorm = SandstormVariantOverride ?? (map!.Biome?.defName == "ExtremeDesert");
        return StormPresentation.EvaluateVisual(
            effect.Type, effect.Weather, effect.Strength, env,
            VisualIntensity, VisualTrialEnabled, DimmingTrialEnabled, HeavyRainTrialEnabled, isSandstorm);
    }
}
