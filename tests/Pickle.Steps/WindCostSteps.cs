using System;
using System.Diagnostics;
using HarmonyLib;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class WindCostSteps
{
    private delegate void Postfix(int tick, Map map, ref float speed);

    [Then("the warmed wind postfix allocates nothing", TimeoutSeconds = 60)]
    public static void Measure(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        int start = Find.TickManager.TicksAbs;
        var adjust = AccessTools.DeclaredMethod(typeof(WindSpeedPatch), "AdjustSpeed").CreateDelegate<Postfix>();
        ctx.Require(UnityData.IsInMainThread && WindSpeedPatch.IsActive && !LocalWeatherMod.Settings.Diagnostics,
            "Timing requires the installed hook on the main thread with diagnostics off.");

        // Alternate order to expose drift. Same map and contiguous ticks, including local day changes.
        // The delegate includes call overhead but excludes Harmony dispatch and vanilla noise.
        float[] strengths = [0f, 0.10f, 0.30f];
        for (int round = 0; round < 8; round++)
        for (int i = 0; i < strengths.Length; i++)
        {
            float k = strengths[round % 2 == 0 ? i : strengths.Length - 1 - i];
            TileWindFactor.Strength = k;
            const int calls = 600000;
            Run(adjust, map, start, 60000);
            long before = GC.GetAllocatedBytesForCurrentThread();
            long began = Stopwatch.GetTimestamp();
            double sum = Run(adjust, map, start, calls);
            long elapsed = Stopwatch.GetTimestamp() - began;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            double ns = elapsed * 1e9 / Stopwatch.Frequency / calls;
            Log.Message(FormattableString.Invariant($"[WindCost] round={round} tile={map.Tile} start={start} k={k} ns={ns:F3} bytes={bytes} sum={sum}"));
            ctx.Assert(WindSpeedPatch.IsActive && double.IsFinite(sum) && (sum == calls) == (k == 0f),
                $"Unexpected wind response at {k}, sum {sum}.");
            ctx.Assert(bytes == 0, $"Wind postfix allocated {bytes} bytes at {k}.");
        }
    }

    private static double Run(Postfix adjust, Map map, int start, int count)
    {
        double sum = 0;
        for (int i = 0; i < count; i++)
        {
            float speed = 1f;
            adjust(start + i, map, ref speed);
            sum += speed;
        }
        return sum;
    }
}
