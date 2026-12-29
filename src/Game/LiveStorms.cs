// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Gives 1.1's storm colours, mist, extra rain and snow, and dust to the new weather. Each look fades into the next over the
/// hour around the change, and goes when the game takes the weather over. Saves nothing.
/// </summary>
internal static class LiveStorms
{
    // Ticks for a look to go when rain is banned or the game takes over, and to come back.
    private const float FadeTicks = 1250f;

    private sealed class Memory
    {
        internal int Tick = -1;
        internal float Share;
        internal bool Colours, Dimming, HeavyRain;
        internal StormVisualSample Sample = StormVisualSample.Neutral;
    }

    private static readonly ConditionalWeakTable<Map, Memory> memories = new();

    /// <summary>The weather and look for the hour at a tick, from the colony's own temperature.</summary>
    internal static StormLook At(Map map, WeatherSource source, long tick) =>
        Resolve(map, source, source.HourAt(tick));

    internal static StormLook Resolve(Map map, WeatherSource source, in WeatherMoment moment)
    {
        float celsius = map.mapTemperature.OutdoorTemp;
        FallingKind falling = source is TrialReplay ? moment.Falling : WeatherTransitions.ResolveFalling(moment.Falling, celsius);
        return StormLooks.Of(moment, falling, source.Place, celsius, GenDate.DaysPassedSinceSettle < 8, KnownWeather.ForStage(StormWeather.Sandstorm) != null);
    }

    /// <summary>What to draw now. Worked out once a tick for each map.</summary>
    internal static StormVisualSample Sample(Map map, WeatherSource source)
    {
        Memory memory = memories.GetOrCreateValue(map);
        int now = GenTicks.TicksGame;
        bool colours = StormPresentationState.VisualTrialEnabled, dimming = StormPresentationState.DimmingTrialEnabled, heavy = StormPresentationState.HeavyRainTrialEnabled;
        if (memory.Tick == now && (memory.Colours, memory.Dimming, memory.HeavyRain) == (colours, dimming, heavy))
            return memory.Sample;
        float wanted = AtmosphereAuthority.Read(map).Mode == AuthorityMode.Controlled ? 1f : 0f;
        memory.Share = memory.Tick < 0 || now < memory.Tick ? wanted : Mathf.MoveTowards(memory.Share, wanted, (now - memory.Tick) / FadeTicks);
        (memory.Tick, memory.Colours, memory.Dimming, memory.HeavyRain) = (now, colours, dimming, heavy);

        long tick = GenTicks.TicksAbs, half = WeatherSource.TicksPerHour / 2, before = tick - half, after = tick + half;
        StormVisualSample a = Look(source.Covers(before) ? before : tick), b = Look(source.Covers(after) ? after : tick);
        float t = Mathf.Repeat(before, WeatherSource.TicksPerHour) / WeatherSource.TicksPerHour;
        float eye = source.HourAt(tick).EyeClear;
        return memory.Sample = StormVisualSample.Mix(StormVisualSample.Neutral, StormVisualSample.Mix(a, b, Mathf.SmoothStep(0f, 1f, t)), memory.Share * (1 - eye));

        StormVisualSample Look(long at)
        {
            WeatherMoment hour = source.BaseHour(at);
            StormLook look = Resolve(map, source, hour);
            StormVisualSample sample = StormPresentation.EvaluateVisual(look.Type, look.Weather, look.Strength, look.Level, StormPresentationState.VisualIntensity,
                colours, dimming, heavy, StormPresentationState.SandstormVariantOverride ?? map.Biome?.defName == "ExtremeDesert");
            if (!colours)
                return sample;
            sample = StormLooks.Fit(sample, look, hour.Mm);
            // Heavy snow should not pass for light snow.
            return look is { Type: StormType.CoastalSnow, Weather: StormWeather.SnowHard } && sample.ExtraSnowLayers > 0f ? sample with { ExtraSnowLayers = 2f } : sample;
        }
    }
}
