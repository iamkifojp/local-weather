// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>Distinguishes short, narrow typhoon spin-ups from large mid-latitude supercell tornadoes.</summary>
internal enum TornadoKind : byte
{
    None = 0,
    Typhoon = 1,
    Supercell = 2,
}

/// <summary>Gameplay and visual parameters for one tornado type and strength tier.</summary>
internal readonly record struct TornadoProfile(
    TornadoKind Kind,
    int Tier,
    float CloseRadius,
    float FarRadius,
    float DamageScale,
    float VisualScale,
    int MinTicks,
    int MaxTicks)
{
    /// <summary>
    /// Stateless heading marks encoded in RimWorld's saved Tornado.direction (vanilla stays below ~8,300 degrees).
    /// Typhoon tiers live at 72,000 + tier * 7,200; supercell tiers live at 144,000 + tier * 7,200.
    /// </summary>
    internal const float MarkFloor = 100f * 360f;
    internal const float TyphoonMark = 200f * 360f;
    internal const float SupercellMark = 400f * 360f;
    internal const float TierStep = 20f * 360f;
    private const float KindSplit = 300f * 360f;

    internal static float BaseMark(TornadoKind kind, int tier) =>
        (kind == TornadoKind.Supercell ? SupercellMark : TyphoonMark) + Math.Clamp(tier, 0, 3) * TierStep;

    internal static float EncodeHeading(TornadoKind kind, int tier, float angleDegrees)
    {
        float mod = angleDegrees % 360f;
        if (mod < 0f) mod += 360f;
        return BaseMark(kind, tier) + mod;
    }

    internal static bool TryDecode(float direction, out TornadoKind kind, out int tier)
    {
        kind = TornadoKind.None;
        tier = 0;
        if (!float.IsFinite(direction) || direction < MarkFloor)
            return false;
        if (direction < KindSplit)
        {
            kind = TornadoKind.Typhoon;
            tier = Math.Clamp((int)Math.Round((direction - TyphoonMark) / TierStep), 0, 3);
            return true;
        }
        kind = TornadoKind.Supercell;
        tier = Math.Clamp((int)Math.Round((direction - SupercellMark) / TierStep), 0, 3);
        return true;
    }

    internal static int TyphoonTier(float strength) =>
        strength >= 0.85f ? 3 : strength >= 0.70f ? 2 : strength >= 0.55f ? 1 : 0;

    internal static int SupercellTier(float combinedStrength) =>
        combinedStrength >= 0.85f ? 3 : combinedStrength >= 0.65f ? 2 : combinedStrength >= 0.40f ? 1 : 0;

    /// <summary>
    /// Tornadoes stand in for a typhoon's damage (owner decision), so every core brings at least one and the
    /// strongest ten. They are never aimed. Ten starts at 0.75, because colonies almost never see a stronger core.
    /// Those numbers are for a 250 by 250 map. Others scale by area, so any map has the same number per cell, but a
    /// core still brings at least one. Below 0.4 a typhoon has no core here and brings none.
    /// </summary>
    internal static int TyphoonCount(float strength, int mapArea = NormalArea) => strength >= 0.4f
        ? Math.Max(1, (int)MathF.Round((1f + 9f * Math.Min((strength - 0.4f) / 0.35f, 1f)) * mapArea / NormalArea)) : 0;

    private const int NormalArea = 250 * 250;

    /// <summary>
    /// Hours after arrival when tornado <paramref name="index"/> of <paramref name="count"/> forms. Each has an equal
    /// share of the core to itself and <paramref name="jitter"/> (0 to 1) places it there. None forms in or just
    /// before the eye (7 to 9 h), or at the very end of the core, where it would be cut short.
    /// </summary>
    internal static double TyphoonHour(int index, int count, double jitter, bool eye)
    {
        double along = (index + jitter) / count * (eye ? 3 : 4);
        return 5.25 + along + (eye && along >= 1 ? 3 : 0);
    }

    internal static TornadoProfile For(TornadoKind kind, int tier)
    {
        int t = Math.Clamp(tier, 0, 3);
        return kind switch
        {
            TornadoKind.Typhoon => t switch
            {
                0 => new(TornadoKind.Typhoon, 0, 2.2f, 4.5f, 0.75f, 0.52f, 900, 1400),
                1 => new(TornadoKind.Typhoon, 1, 2.4f, 5.0f, 1.00f, 0.57f, 1200, 1800),
                2 => new(TornadoKind.Typhoon, 2, 2.5f, 5.0f, 1.20f, 0.60f, 1500, 2100),
                _ => new(TornadoKind.Typhoon, 3, 2.6f, 5.5f, 1.35f, 0.62f, 1800, 2400),
            },
            TornadoKind.Supercell => t switch
            {
                0 => new(TornadoKind.Supercell, 0, 4.5f, 10.0f, 1.00f, 1.07f, 3600, 5400),
                1 => new(TornadoKind.Supercell, 1, 5.0f, 11.0f, 1.02f, 1.19f, 4800, 7200),
                2 => new(TornadoKind.Supercell, 2, 5.5f, 12.0f, 1.05f, 1.31f, 6000, 8800),
                _ => new(TornadoKind.Supercell, 3, 6.0f, 13.0f, 1.08f, 1.43f, 7200, 10080),
            },
            _ => new(TornadoKind.None, 0, 4.2f, 10.0f, 1.00f, 1.00f, 2700, 10080),
        };
    }

    /// <summary>
    /// Mid-latitude supercell ("Tornado Alley") potential from Planetsmith climate inputs:
    /// upper-level westerly shear (BeltScore), humid surface fuel (Moisture/Aridity),
    /// continental air-mass clash (Continentality and Summer - Winter), and flat/open terrain.
    /// </summary>
    internal static float SupercellPotential(in StormRegionInputs tile, float terrainFactor)
    {
        if (!float.IsFinite(terrainFactor) || terrainFactor <= 0f)
            return 0f;
        float lat = Math.Abs(tile.Belt);
        float inland = RegionalWind.QuantizeHalf(tile.Inland);
        float lo = RegionalWind.QuantizeHalf(tile.Winter);
        float hi = RegionalWind.QuantizeHalf(tile.Summer);
        float wet = RegionalWind.QuantizeHalf(tile.Moisture);
        if (!(lat <= 90f) || !(inland is >= 0f and <= 1f) || !(wet is >= 0f and <= 3f) ||
            !(lo > -999f && hi < 999f && lo <= hi))
            return 0f;

        float beltFactor = lat is < 25f or > 55f ? 0f
            : lat < 33f ? Ramp(lat, 25f, 33f)
            : lat <= 47f ? 1f
            : Ramp(55f - lat, 0f, 8f);
        float clash = Ramp(inland, 0.45f, 0.85f) * Ramp(hi - lo, 22f, 38f);
        float moisture = Ramp(wet, 0.65f, 1.35f);
        float shear = 0.45f + 0.55f * Math.Clamp(RegionalWind.BeltScore(tile.Belt), 0f, 1f);
        return Math.Clamp(beltFactor * clash * moisture * shear * Math.Clamp(terrainFactor, 0f, 1f), 0f, 1f);
    }

    private static float Ramp(float value, float from, float to) =>
        Math.Clamp((value - from) / (to - from), 0f, 1f);
}
