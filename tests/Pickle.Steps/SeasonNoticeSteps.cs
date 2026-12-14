using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class ReleaseMatrixSteps
{
    private static readonly PlanetTile North = new(53393);
    private static readonly PlanetTile South = new(65731);

    [Given("I start the seasonal notice colonies", TimeoutSeconds = 170)]
    public static async Task StartNoticeColonies(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetAll();
        await GenerateWorldAndStartColony(ctx, Seed, () => ElapsedWeatherMatrix.FirstTile);
        ((Settlement)Find.CurrentMap.Parent).Name = "Hilltown";
        SettleUtility.AddNewHome(South, Faction.OfPlayer);
        var south = GetOrGenerateMapUtility.GetOrGenerateMap(South, new IntVec3(MapSize, 1, MapSize), null);
        ((Settlement)south.Parent).Name = "Bayview";
    }

    [Then("the Windy tile keeps its original weather wording", TimeoutSeconds = 170)]
    public static async Task CheckWindyText(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetAll();
        await GenerateWorldAndStartColony(ctx, Seed, () => ElapsedWeatherMatrix.FirstTile);
        PlanetTile tile = new(233);
        ctx.Require(tile.Tile.Mutators.Any(m => m.additionalGameConditions?.Any(
            c => c.defName == "WindyGameCondition") == true), "Windy fixture changed");
        ctx.Assert(TileRain.ForTile(tile) == null && TileWeatherReadout.TryFormat(tile, tile.Tile,
            out string line, out string tip) && line.StartsWith("Local weather: ") &&
            !tip.Contains("Typical time raining") && !tip.Contains('%'), "Windy Terrain should retain the original wording");
    }

    [Then("local rain numbers and wording respect uncertainty and foreign odds")]
    public static void CheckRainText(PickleContext ctx)
    {
        foreach (var (_, id, _) in ElapsedWeatherMatrix.Sites)
        {
            PlanetTile tile = new(id);
            var variation = LandingTemperature.ForTile(tile)!;
            for (int t = 1; t < GenDate.TicksPerYear; t += 5000)
                ctx.Assert(variation(t) == Find.World.tileTemperatures.OffsetFromDailyRandomVariation(tile, t),
                    $"Pre-landing daily temperature differs at {tile}, {t}");
        }
        PlanetTile mixed = new(10428);
        ctx.Assert(TileWeatherReadout.TryFormat(mixed, mixed.Tile, out _, out string tip) &&
            tip.Contains("Aprimay  4%") && tip.Contains("Jugust  6%") && tip.Contains("Septober  3%") &&
            tip.Contains("Decembary  Rain uncertain") && !tip.Contains("yearly average"), tip);
        var year = TileRain.ForTile(mixed)!;
        ctx.Assert(RainText.Notice(year, true, true, "Hilltown") == "Hilltown enters its wetter half of the year." &&
            RainText.Notice(year, true, false, "Bayview") == "Bayview enters its drier half of the year.", "Worded notice");
        ctx.Assert(RainText.Notice(TileRain.ForTile(new(39151))!, true, true, "Control") == null, "Neutral site");
        ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out _, out string full) &&
            full.Contains("yearly average 18%") && full.Contains("Jugust  24%") && full.Contains("3.6 days") &&
            full.Contains("(wetter)") && full.Contains("(drier)"), full);

        static RainYear Pair(double share) => new([], [new(share, 0, true), new(share, 0, true),
            new(.10, 0, true), new(.10, 0, true)]);
        ctx.Assert(RainText.Notice(Pair(.15), true, true, "A") != null &&
            RainText.Notice(Pair(.14999), true, true, "A") == null, "Five-point threshold");

        var foreign = new Harmony("localweather.tests.other-odds");
        try
        {
            foreign.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(OtherOdds)));
            LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Realistic);
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string line, out string words) &&
                line.Contains("Summer rains") && words == "LocalWeather_TraitStrongSeasonalTip".Translate() &&
                SeasonNotice.ForMap(Current.Game.FindMap(North), true) == null, "Foreign odds must leave only the trait");
        }
        finally
        {
            foreign.Unpatch(oddsMethod, HarmonyPatchType.All, foreign.Id);
            LocalWeatherMod.Settings.ResetAll();
        }
    }

    private static void BeforeBoundary(PlanetTile tile, bool firstHalf, int lead = 1)
    {
        Messages.Clear();
        int offset = (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x);
        int local = GenDate.TicksPerYear + (firstHalf ? 0 : GenDate.TicksPerYear / 2);
        Find.TickManager.DebugSetTicksGame(local - offset - Find.TickManager.gameStartAbsTick - lead);
    }

    private static string[] Notices() =>
        ((List<Message>)AccessTools.Field(typeof(Messages), "liveMessages").GetValue(null)!)
        .Select(m => m.text).Where(t => t.Contains(" enters its ")).ToArray();

    [Then("the season notices follow the clock and switches")]
    public static void CheckNoticeClock(PickleContext ctx)
    {
        var settings = LocalWeatherMod.Settings;
        void Cross(PlanetTile tile, bool first, params string[] expected)
        {
            BeforeBoundary(tile, first);
            Find.TickManager.DoSingleTick();
            Find.TickManager.DoSingleTick();
            var notices = Notices();
            ctx.Assert(notices.SequenceEqual(expected), $"Tile {tile}, first {first}: {string.Join(", ", notices)}");
        }
        // Include hourly checks on both maps, away from the actual season change.
        BeforeBoundary(North, true, GenDate.TicksPerDay);
        SeasonNotice.AfterTick();
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) SeasonNotice.AfterTick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        ctx.Assert(bytes == 0, $"Hourly check allocated {bytes} bytes");

        settings.SeasonNotices = false;
        Cross(North, true);
        settings.ResetDisplay();
        settings.SeasonalRain = false;
        Cross(South, false);
        settings.ApplyPreset(WeatherPreset.ApiOnly);
        Cross(North, true);
        settings.ResetAll();
        Cross(South, true, "Bayview enters its dry season. Rain typically falls 10% of the time, down from 17%.");
        Cross(South, false, "Bayview enters its wet season. Rain typically falls 17% of the time, up from 10%.");
        Cross(North, false, "Hilltown enters its dry season. Rain typically falls 15% of the time, down from 22%.");
        BeforeBoundary(North, true, 60);
    }

    [Then("the north colony receives one wet season notice")]
    public static async Task CheckWetNotice(PickleContext ctx)
    {
        await ctx.WaitTicks(70);
        ctx.Assert(Notices().SequenceEqual(["Hilltown enters its wet season. Rain typically falls 22% of the time, up from 15%."]),
            $"After reload: {string.Join(", ", Notices())}");
        await new UiSteps().TakeScreenshot(ctx, "wet-season");
    }

    [Then("the wet season notice does not repeat")]
    public static async Task CheckNoRepeat(PickleContext ctx)
    {
        await ctx.WaitTicks(100);
        ctx.Assert(Notices().Length == 0, "Repeated wet season notice");
    }
}
