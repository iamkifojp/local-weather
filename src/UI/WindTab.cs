// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

// The direction follows Terrain. The speed modifier uses the hook's saved-precision
// exposure, which can choose a different neighbour near a rounding boundary.
internal readonly record struct WindTab(int? From, RegionalWindScores? Scores, float Strength,
    bool Seasonal, float? Today, float? Live)
{
    internal static WindTab Read(PlanetTile tile)
    {
        bool playing = Current.ProgramState == ProgramState.Playing;
        float? live = null;
        if (playing)
        {
            foreach (Map map in Find.Maps)
            {
                if (map.Tile != tile || map.Disposed || map.IsPocketMap || map.windManager == null) continue;
                float speed = map.windManager.WindSpeed;
                if (float.IsFinite(speed)) live = MathF.Round(speed, 2);
                break;
            }
        }

        float k = WindSpeedPatch.IsActive ? TileWindFactor.ActiveStrength : 0f;
        var wind = TileWindReader.Read(tile);
        if (!TileWindFactor.TryGetScores(tile, out var scores))
            return new(wind?.FromOctant, null, k, false, null, live);

        // Before landing, the start date depends on the eventual starting tile.
        float phase = TileWindFactor.SummerPhaseAt(tile, playing ? GenTicks.TicksAbs : 0, out bool seasonal);
        return new(wind?.FromOctant, scores, k, seasonal,
            playing ? RegionalWind.Factor(scores, phase, seasonal, k) : null, live);
    }

    // Below this belt score the belt barely moves the factor, so call it neither windy nor calm.
    internal const float BeltNeutralBand = 0.10f;
    // Show one figure for the year unless the two seasons differ by at least one percentage point.
    internal const float SeasonSplitMinimum = 0.01f;

    /// <summary>Plain-words change against the game's normal wind, rounded to one decimal place.</summary>
    internal static string Change(float factor)
    {
        float percent = MathF.Round((factor - 1f) * 100f, 1);
        string amount = MathF.Abs(percent).ToString("0.#");
        return percent > 0f ? "LocalWeather_WindStronger".Translate(amount)
            : percent < 0f ? "LocalWeather_WindWeaker".Translate(amount)
            : "LocalWeather_WindNormal".Translate();
    }

    internal string Describe()
    {
        string text = From is int octant and >= 0 and < 8
            ? "LocalWeather_WindFrom".Translate(("LocalWeather_WindDirection" + octant).Translate())
            : "LocalWeather_WindUnknown".Translate();
        text += "\n" + RegionalDescription();
        if (Live is float live)
            text += "\n" + "LocalWeather_WindLive".Translate(live.ToString("F2"));
        return text;
    }

    private string RegionalDescription()
    {
        if (Strength == 0f)
            return "LocalWeather_WindOff".Translate();
        if (Scores is not { } scores)
            return "LocalWeather_WindMissing".Translate();

        float low = RegionalWind.Factor(scores, -1f, Seasonal, Strength);
        float high = RegionalWind.Factor(scores, 1f, Seasonal, Strength);
        string belt = (scores.Belt >= BeltNeutralBand ? "LocalWeather_WindStrong" :
            scores.Belt <= -BeltNeutralBand ? "LocalWeather_WindWeak" : "LocalWeather_WindNeutral").Translate();
        string exposure = (scores.Exposure > 0 ? "LocalWeather_WindSea" : "LocalWeather_WindInland").Translate();
        string text = $"{belt} · {exposure}\n";
        bool split = MathF.Abs(high - low) >= SeasonSplitMinimum;
        // The seasonal term is linear in the phase, so the midpoint is the year's average factor.
        text += split
            ? "LocalWeather_WindSeason".Translate(Change(low), Change(high))
            : "LocalWeather_WindBase".Translate(Change((low + high) / 2f));
        if (Today is float today && split)
            text += "\n" + "LocalWeather_WindToday".Translate(Change(today));
        return text;
    }
}
