// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using static PlanetsmithLocalWeather.Tests.Forecast5D5Steps;

namespace PlanetsmithLocalWeather.Tests;

public static partial class Release6DSteps
{
    /// <summary>The method of 6D-1 on the W3 colony, saved at the peak of a natural winter storm. Pair 0 is the warmup.</summary>
    [Then("I measure paired ticks during a winter storm", TimeoutSeconds = 400)]
    public static async Task WinterTicks(PickleContext ctx)
    {
        (int Tick, int Pawns)? initial = null;
        for (int pair = 0; pair < 5; pair++)
        foreach (int model in pair % 2 == 0 ? new[] { 11, 12 } : new[] { 12, 11 })
        {
            await Load(ctx, "winter", model);
            ctx.Require(ScheduledWeather.IsActive == (model == 11), "Storm switches do not match model");
            var state = (GenTicks.TicksAbs, Find.CurrentMap.mapPawns.AllPawnsSpawned.Count);
            initial ??= state;
            ctx.Require(state == initial && Find.Maps.Count == 1 && !WorldRendererUtility.WorldSelected, "Unequal timing fixture");
            Tick(600);
            int start = GenTicks.TicksAbs;
            var times = new double[2500];
            for (int i = 0; i < times.Length; i++)
            {
                long from = Stopwatch.GetTimestamp();
                Find.TickManager.DoSingleTick();
                times[i] = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            }
            if (model == 12)
                foreach (long at in new long[] { start, start + times.Length })
                {
                    var hour = Source.HourAt(at);
                    Note($"winter sample {at} winter={hour.InWinter} typhoon={hour.InTyphoon} {hour.Falling} {hour.Mm} mm/h wind={hour.LocalMs}");
                    ctx.Require(hour.InWinter && !hour.InTyphoon, "No winter storm in the sample");
                }
            Note($"winter {pair} {model} {Find.CurrentMap.weatherManager.curWeather.defName} max={times.Max()}");
            File.WriteAllLines(Path.Combine(Root, $"winter-{pair}-{model}.txt"), times.Select(t => t.ToString("R", CultureInfo.InvariantCulture)));
        }
    }
}
