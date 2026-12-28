// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Pure rules for live precipitation phase, early-colony snow softening, reversal mirroring and wet-to-dry fade-out.
/// Uses no game objects.
/// </summary>
internal static class WeatherTransitions
{
    internal const float FreezeCelsius = 1f, HeavySnowMm = 2f;
    internal const int TransitionTicks = 4000;

    /// <summary>
    /// When reversing back to the previous weather mid-fade, picks the age where the fade level matches where it left
    /// off, so rain or snow rate never jumps upward.
    /// </summary>
    internal static int MirrorAge(float previousLerp, int transitionTicks = TransitionTicks)
    {
        float clamped = Math.Clamp(previousLerp, 0f, 1f);
        return (int)Math.Round((1f - clamped) * transitionTicks, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Extra ticks to advance Clear after Rain or Snow so wet-to-dry fades finish in half the usual time (0.80 h).
    /// </summary>
    internal static int ExtraFadeTicks(bool currentIsClear, bool previousWasWet, int currentAge, int transitionTicks = TransitionTicks) =>
        currentIsClear && previousWasWet && currentAge >= 0 && currentAge < transitionTicks ? 1 : 0;

    /// <summary>Resolves live rain vs snow from the map's outdoor temperature, including any active game conditions.</summary>
    internal static FallingKind ResolveFalling(FallingKind planned, float outdoorCelsius) =>
        planned == FallingKind.None || !float.IsFinite(outdoorCelsius)
            ? planned
            : outdoorCelsius <= FreezeCelsius ? FallingKind.Snow : FallingKind.Rain;

    /// <summary>
    /// In a large fire the game decides every dry hour, so rain it brings is left alone. Planned rain or snow still falls.
    /// </summary>
    internal static bool YieldsToFire(bool protect, bool largeFire, bool plannedWet) => protect && largeFire && !plannedWet;

    /// <summary>
    /// Picks the RimWorld weather stage for an hour. Rain and gentle snow run from day 1; heavy snow softens to
    /// gentle snow during a new colony's first 8 days unless a typhoon is active.
    /// </summary>
    internal static StormWeather ResolveStage(FallingKind falling, float mm, bool inTyphoon, bool earlyColony) => falling switch
    {
        FallingKind.Rain => StormWeather.Rain,
        FallingKind.Snow => mm < HeavySnowMm || (earlyColony && !inTyphoon) ? StormWeather.SnowGentle : StormWeather.SnowHard,
        _ => StormWeather.Clear,
    };
}
