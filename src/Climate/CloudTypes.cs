// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather;

/// <summary>The ten official cloud types, from high to low, and a clear sky.</summary>
internal enum CloudType : byte
{
    Clear, Cirrus, Cirrocumulus, Cirrostratus, Altocumulus, Altostratus, Nimbostratus, Cumulus, Stratocumulus, Stratus, Cumulonimbus,
}

/// <summary>
/// Names the clouds of one hour from its moisture, rising air and wind. The shadows and the HUD both ask here, so they
/// never disagree. It only names and never changes rain, temperature, wind or light level.
/// </summary>
internal static class CloudTypes
{
    // Seen from the ground, less than this is not worth a name.
    /// <summary>A shower this heavy from a tall cloud is a thunderstorm.</summary>
    internal const float StormMm = 8f;
    // A tower this tall is about to rain, or its rain dries up on the way down.
    private const float DryTower = .38f;
    private const float Trace = .06f;
    /// <summary>From here thin high cloud has a name. Up to .2 it is always streaks, however strong the wind.</summary>
    internal const float Streaks = .12f;
    /// <summary>From here a cloud layer is a veil or sheet.</summary>
    internal const float Sheet = .35f;

    /// <summary>The low cloud, or thick rain cloud, or Clear. Rain and snow always have one.</summary>
    internal static CloudType Low(in WeatherMoment m)
    {
        bool heaps = m.Heaped >= .5f;
        if (m.Falling != FallingKind.None)
            return m.InTyphoon || !heaps ? CloudType.Nimbostratus :
                m.Falling == FallingKind.Rain && m.Depth >= .9f && m.Mm >= StormMm ? CloudType.Cumulonimbus : CloudType.Cumulus;
        if (m.Low < Trace)
            return CloudType.Clear;
        if (heaps && m.Depth >= DryTower)
            return CloudType.Cumulonimbus;
        return heaps ? CloudType.Cumulus : m.Low >= .7f && m.WindMs < 5f ? CloudType.Stratus : CloudType.Stratocumulus;
    }

    internal static CloudType Middle(in WeatherMoment m) =>
        m.Mid >= Sheet ? CloudType.Altostratus : m.Mid >= Trace ? CloudType.Altocumulus : CloudType.Clear;

    /// <summary>Strong wind breaks thin high cloud into ripples.</summary>
    internal static CloudType High(in WeatherMoment m) =>
        m.High >= Sheet ? CloudType.Cirrostratus : m.High < Streaks ? CloudType.Clear :
        m.High >= .2f && m.HighMs >= 35f ? CloudType.Cirrocumulus : CloudType.Cirrus;

    /// <summary>The cloud that decides how the ground looks: the lowest one, unless it is a scrap under a thick sheet.</summary>
    internal static CloudType Leading(in WeatherMoment m)
    {
        CloudType low = Low(m), middle = Middle(m);
        if (low != CloudType.Clear && (m.Falling != FallingKind.None || m.Low >= .15f || middle != CloudType.Altostratus))
            return low;
        return middle != CloudType.Clear ? middle : High(m);
    }
}

/// <summary>One of the approved looks, in one of three amounts of cloud. A higher <see cref="Rank"/> is a darker sky.</summary>
internal readonly record struct CloudSky(CloudLook Look, byte Amount = 1)
{
    internal int Rank => (int)Look * 3 + Amount;

    internal bool IsDryStorm => Look == CloudLook.Storm && Amount == 0;

    internal static CloudSky Of(in WeatherMoment m)
    {
        if (m.InTyphoon && m.Falling != FallingKind.None)
            return new(CloudLook.Typhoon);
        static byte Step(float low, float some, float much) => (byte)(low < some ? 0 : low < much ? 1 : 2);
        return CloudTypes.Leading(m) switch
        {
            CloudType.Altocumulus or CloudType.Altostratus => new(CloudLook.Hazy),
            CloudType.Cumulus => new(CloudLook.Patches, Step(m.Low, .35f, .75f)),
            CloudType.Stratocumulus => new(CloudLook.Patterned, Step(m.Low, .25f, .5f)),
            CloudType.Stratus => new(CloudLook.Dull),
            CloudType.Nimbostratus => new(CloudLook.Rain),
            // A dry tower stands alone, so its shadow has gaps that a rainy one's lacks.
            CloudType.Cumulonimbus => new(CloudLook.Storm, (byte)(m.Falling == FallingKind.None ? 0 : 1)),
            _ => new(CloudLook.Clear),
        };
    }

    internal CloudShade Shade
    {
        get
        {
            CloudShade usual = CloudShade.Of(Look);
            return (Look, Amount) switch
            {
                (CloudLook.Patches, 0) => usual with { Cover = .09f },
                (CloudLook.Patches, 2) => usual with { Cover = .20f },
                (CloudLook.Storm, 0) => usual with { Cover = .50f, Edge = .45f, Dark = .48f, Even = .95f, Span = 256, Blur = 7f },
                (CloudLook.Patterned, 0) => usual with { Cover = .30f },
                (CloudLook.Patterned, 2) => usual with { Cover = .50f },
                _ => usual,
            };
        }
    }
}

/// <summary>The sky at one moment, on its way from one look to another. <paramref name="Share"/> runs from 0 to 1.</summary>
/// <param name="WindFrom">The wind at the start of the change, so that a storm's edge keeps its direction.</param>
internal readonly record struct SkyChange(CloudSky From, CloudSky To, float Share, float WindFrom)
{
    /// <summary>A darker sky arrives in the hour before its own. A lighter one follows in the hour after, so rain keeps its cloud.</summary>
    internal static SkyChange Between(CloudSky before, CloudSky now, CloudSky after, float t, float windFrom)
    {
        bool leaving = before.Rank > now.Rank, coming = after.Rank > now.Rank;
        if (leaving && coming)
            return t < .5f ? new(before, now, 2f * t, windFrom) : new(now, after, 2f * t - 1f, windFrom);
        return leaving ? new(before, now, t, windFrom) : coming ? new(now, after, t, windFrom) : new(now, now, 0f, windFrom);
    }

    /// <summary>Whether a storm's edge crosses the map in this change.</summary>
    internal bool HasEdge => From != To && (IsStorm(From) || IsStorm(To)) && !(IsStorm(From) && IsStorm(To));

    /// <summary>Whether the storm is arriving, so that its shadow follows the edge.</summary>
    internal bool Arriving => To.Rank > From.Rank;

    private static bool IsStorm(CloudSky sky) => sky.Look is CloudLook.Storm;

    /// <summary>How far the edge has crossed the map, from 0 to 1.</summary>
    internal float Crossed => Math.Clamp((Share - .15f) / .7f, 0f, 1f);

    /// <summary>
    /// How far the light over the whole map has changed. With a storm's edge it waits until the edge is half across, or is
    /// done by then when the storm leaves.
    /// </summary>
    internal float Lit
    {
        get
        {
            float t = !HasEdge ? Share : Arriving ? Math.Clamp(2f * Share - 1f, 0f, 1f) : Math.Clamp(2f * Share, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }

    internal float Even => From.Shade.Even + (To.Shade.Even - From.Shade.Even) * Lit;
    internal float Flat => From.Shade.Flat + (To.Shade.Flat - From.Shade.Flat) * Lit;

    /// <summary>
    /// 1 where the storm's cloud is overhead and 0 where it is not. The edge crosses downwind, from one corner of the map to the
    /// other. <paramref name="x"/> and <paramref name="y"/> run from -.5 to .5, east and north.
    /// </summary>
    internal float Under(float x, float y)
    {
        var (east, north, start) = Edge;
        return Soft(start + east * x + north * y);
    }

    /// <summary>The edge as a slope across the map, to hand to <see cref="Soft"/>. Work it out once for many points.</summary>
    internal (float East, float North, float Start) Edge
    {
        get
        {
            const float soft = .12f;
            float angle = (float.IsFinite(WindFrom) ? WindFrom : 270f) * MathF.PI / 180f, sin = MathF.Sin(angle), cos = MathF.Cos(angle);
            float reach = .5f * (MathF.Abs(sin) + MathF.Abs(cos)) + soft + .005f, turn = Arriving ? 1f : -1f;
            float start = (-reach + 2f * reach * Crossed) / (2f * soft);
            return (turn * sin / (2f * soft), turn * cos / (2f * soft), turn * start + .5f);
        }
    }

    /// <summary>How far to slide a picture of the edge painted through the middle, in map widths, so that it need not be painted again.</summary>
    internal (float East, float North) Slide
    {
        get
        {
            var (east, north, start) = Edge;
            float far = (start - .5f) / (east * east + north * north);
            return (far * east, far * north);
        }
    }

    internal static float Soft(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
