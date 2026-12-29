// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

internal enum WindDamageMode : byte { None, Balanced, Realistic }
internal enum WindTarget : byte { Plant, Equipment, Wall, End, Corner }

/// <summary>One fixed pattern for a storm and colony. Exposure and strength can change at every visit.</summary>
internal static class WindDamage
{
    internal static float Pattern(ulong storm, int tile, int x, int z)
    {
        ulong site = StormSchedule.Draws.Mix(storm ^ (uint)tile);
        return (StormSchedule.Draws.Mix(site ^ ((ulong)(uint)x << 32 | (uint)z)) >> 40) / 16777216f;
    }

    // Two reversible shifts scatter a linear pass across the map without a shuffle or a visited set.
    internal static (int X, int Z) Cell(int index, int width, int height)
    {
        int z = Math.DivRem(index, width, out int x);
        x = (x + 37 * z) % width;
        z = (z + 73 * x) % height;
        return (x, z);
    }

    internal static float Minimum(WindDamageMode mode, WindTarget target) => mode switch
    {
        WindDamageMode.Realistic => target switch
        {
            WindTarget.Plant => 25,
            WindTarget.Equipment => 33,
            _ => 43,
        },
        WindDamageMode.Balanced => target == WindTarget.Plant ? 33 : 43,
        _ => float.PositiveInfinity,
    };

    // Nested sets: stronger winds reach more cells without moving the original pattern.
    internal static float Share(float speed) => .05f + .15f * Math.Clamp((speed - 33) / (70 - 33), 0, 1);

    // The local bearing points towards the wind source. Walk one cell on the dominant axis.
    internal static (float X, float Z) Upwind(float from)
    {
        (float east, float north) = MathF.SinCos(from * (MathF.PI / 180));
        float scale = Math.Max(Math.Abs(east), Math.Abs(north));
        return (east / scale, north / scale);
    }

    internal static WindTarget Wall(bool north, bool east, bool south, bool west)
    {
        // Straight runs and junctions are continuous. An L or a free end concentrates the load.
        if ((north && south) || (east && west))
            return WindTarget.Wall;
        return (north || south) && (east || west) ? WindTarget.Corner : WindTarget.End;
    }

    internal static int Loss(WindDamageMode mode, WindTarget target, float score, float speed, float exposure)
    {
        if (mode == WindDamageMode.None || !float.IsFinite(speed) || speed < Minimum(mode, target) || exposure <= 0)
            return 0;
        bool edge = target is WindTarget.End or WindTarget.Corner;
        if (!edge && score >= Share(speed))
            return 0;
        float factor = target == WindTarget.Corner ? 2 : target == WindTarget.End ? 1.5f : 1;
        float baseLoss = 50 * (speed / 50) * (speed / 50);
        if (mode == WindDamageMode.Balanced)
            baseLoss *= .4f;
        else if (speed > 50)
            // Linear between the Realistic targets. Continue the final slope above 90 m/s.
            baseLoss = speed switch
            {
                <= 60 => 50 + 4 * (speed - 50),
                <= 70 => 90 + 6 * (speed - 60),
                <= 80 => 150 + 9 * (speed - 70),
                _ => 240 + 11 * (speed - 80),
            };
        return (int)MathF.Round(baseLoss * exposure * factor);
    }

    // Roof cells have no HP. A fixed resistance keeps another hour of the same wind from rerolling a roof.
    internal static bool Lift(WindDamageMode mode, bool edge, float score, float speed, float exposure) =>
        mode == WindDamageMode.Realistic && (edge || score < Share(speed)) &&
        speed * MathF.Sqrt(exposure) >= (edge ? 43 : 59) + 20 * score;
}
