// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>How rain and snow look in a wind. The map is seen from above, and what falls moves down the screen.</summary>
internal static class FallingLean
{
    // Sideways movement for each m/s, against the fall in still air. Starting points, to be judged by eye.
    private const float Rain = .10f, Snow = .28f;

    /// <summary>
    /// The angle from straight down in degrees, positive towards the east, and the speed against still air. Rain leans at most
    /// 35 degrees, or 50 in a typhoon's wind. Snow leans at most 60.
    /// </summary>
    internal static (float Degrees, float Speed) At(bool snow, float ms, float from)
    {
        if (!(ms > 0f) || !float.IsFinite(from))
            return (0f, 1f);
        float angle = from * MathF.PI / 180f, pull = (snow ? Snow : Rain) * ms;
        float east = -MathF.Sin(angle) * pull;
        // A north wind hurries it down the screen and a south wind holds it back. A gale keeps some of its fall, or small turns
        // of a south wind would swing it from side to side.
        float down = Math.Max(Math.Clamp(1f + .5f * MathF.Cos(angle) * pull, .6f, 2f), .35f * pull);
        float gale = Math.Clamp((ms - 12f) / 8f, 0f, 1f), most = snow ? 60f : 35f + 15f * gale * gale * (3f - 2f * gale);
        float degrees = Math.Clamp(MathF.Atan2(east, down) * 180f / MathF.PI, -most, most);
        return (degrees, Math.Clamp(MathF.Sqrt(east * east + down * down), .6f, snow ? 2.5f : 1.8f));
    }
}
