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

    private static string Change(float factor) => (factor - 1f).ToString("+0.0%;-0.0%;0%");

    internal string Describe()
    {
        string text = From is int octant
            ? "LocalWeather_WindFrom".Translate(((Direction8Way)octant).LabelShort())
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
        string belt = (scores.Belt > 0 ? "LocalWeather_WindStrong" :
            scores.Belt < 0 ? "LocalWeather_WindWeak" : "LocalWeather_WindNeutral").Translate();
        string exposure = (scores.Exposure > 0 ? "LocalWeather_WindSea" : "LocalWeather_WindInland").Translate();
        string text = $"{belt} · {exposure}\n";
        string winter = Change(low), summer = Change(high);
        text += winter == summer
            ? "LocalWeather_WindBase".Translate(winter)
            : "LocalWeather_WindSeason".Translate(winter, summer);
        if (Today is float today && winter != summer)
            text += "\n" + "LocalWeather_WindToday".Translate(Change(today));
        return text;
    }
}
