using System;

namespace PlanetsmithLocalWeather.Tests;

// Stable bit positions for the proposed query. No weather selection or map state.
[Flags]
internal enum Potential
{
    None = 0, Thunder = 1, Monsoon = 2, MarineRain = 4, CoastalSnow = 8,
    InlandSnow = 16, DryLightning = 32, Dust = 64, Cyclone = 128, Settled = 256,
    Squall = 512, Blizzard = 1024, All = 2047
}

internal enum LocalSeason { Spring, Summer, Autumn, Winter }
internal readonly record struct Region(float Belt, float Inland, float Winter, float Summer,
    float Moisture, float WetShare, float Shadow, bool? SeaWind, bool? DesertWind,
    bool? EastOcean, float OceanSummer, Potential Supported);
internal readonly record struct Offsets(float Variation, float Heat, float Cold, float Volcanic);
internal readonly record struct Outlook(Potential Available, Potential Climate, Potential Supported,
    Potential Active, LocalSeason Season, Offsets Temperature);

internal static class StormTrial
{
    internal static bool TryOffsets(float belt, float inland, out Offsets value)
    {
        value = default;
        if (!(Math.Abs(belt) <= 90 && inland >= 0 && inland <= 1)) return false;
        inland = RegionalWind.QuantizeHalf(inland);
        float m = (.60f + .40f * inland) * (.65f + .95f * Math.Clamp((Math.Abs(belt) - 20) / 30, 0, 1));
        value = new(m, 10 * m, -200f / 17 * m, -70f / 17 * m);
        return true;
    }

    // The caller supplies a local season, not a northern-calendar quadrum.
    internal static bool TryGetStormClimate(in Region tile, LocalSeason season, out Outlook result)
    {
        result = default;
        if ((uint)season > 3 || !TryOffsets(tile.Belt, tile.Inland, out var offsets)) return false;
        float lat = Math.Abs(tile.Belt), inland = RegionalWind.QuantizeHalf(tile.Inland);
        float lo = RegionalWind.QuantizeHalf(tile.Winter), hi = RegionalWind.QuantizeHalf(tile.Summer);
        float wet = RegionalWind.QuantizeHalf(tile.Moisture);
        if (!(lo > -999 && hi < 999 && lo <= hi && wet >= 0 && wet <= 3)) return false;
        float shadow = RegionalWind.QuantizeHalf(tile.Shadow);
        float ocean = RegionalWind.QuantizeHalf(tile.OceanSummer);
        bool summer = season == LocalSeason.Summer, winter = season == LocalSeason.Winter;
        float temp = summer ? hi : winter ? lo : (lo + hi) / 2;
        Potential known = Potential.All, flags = Potential.None;
        if (tile.SeaWind == null) known &= ~(Potential.MarineRain | Potential.CoastalSnow | Potential.Cyclone);
        if (tile.EastOcean == null || (tile.EastOcean == true && !(Math.Abs(ocean) < 999)))
            known &= ~Potential.Cyclone;
        if (tile.DesertWind == null) known &= ~Potential.Dust;
        if (!(tile.WetShare is >= 0 and <= 1)) known &= ~Potential.Monsoon;
        if (!(tile.Shadow is >= 0 and <= 1)) known &= ~(Potential.DryLightning | Potential.Settled);
        if (lat < 30 && wet >= 1 && temp >= 25) flags |= Potential.Thunder;
        if (summer && tile.WetShare >= .35f && temp >= 15) flags |= Potential.Monsoon;
        if (lat is >= 30 and <= 60 && tile.SeaWind == true && wet >= 1)
        {
            if (temp >= 0) flags |= Potential.MarineRain;
            if (temp <= -.5f) flags |= Potential.CoastalSnow;
        }
        if (inland >= .7f && wet >= 1)
        {
            if (temp <= -.5f) flags |= Potential.InlandSnow | Potential.Blizzard;
            if (summer && temp >= 10 && hi - lo >= 30) flags |= Potential.Squall;
        }
        if (wet < .5f && temp >= 20 && shadow >= .5f) flags |= Potential.DryLightning;
        if (wet < .5f && temp >= 10 && tile.DesertWind == true) flags |= Potential.Dust;
        if (summer && lat is >= 5 and < 30 && tile.EastOcean == true && tile.SeaWind == true &&
            ocean >= 26 && temp >= 20) flags |= Potential.Cyclone;
        if (lat < 10 && inland >= .7f && wet < 1 && shadow >= .5f) flags |= Potential.Settled;
        result = new(known, flags & known, tile.Supported & Potential.All, Potential.None, season, offsets);
        return true;
    }
}
