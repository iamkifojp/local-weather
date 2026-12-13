using System;
using System.Linq;
using RimWorld;
using Verse;

namespace LocalWeatherReleaseChecks;

internal sealed record TiltOffsetSample(int Tile, int StartAbsTick, int[] OffsetBits)
{
    internal static TiltOffsetSample Read(Map map)
    {
        const int startAbsTick = 3617500;
        return new TiltOffsetSample(map.Tile.tileId, startAbsTick, Enumerable.Range(0, 24)
            .Select(hour => BitConverter.SingleToInt32Bits(
                GenTemperature.OffsetFromSunCycle(startAbsTick + hour * GenDate.TicksPerHour, map.Tile)))
            .ToArray());
    }
}
