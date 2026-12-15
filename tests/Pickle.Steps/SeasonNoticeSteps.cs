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

    [Then("both moderate monsoon colonies agree with the HUD throughout the year", TimeoutSeconds = 170)]
    public static async Task CheckModerateColonies(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetAll();
        await GenerateWorldAndStartColony(ctx, Seed, () => ModerateTile(true));
        var north = Find.CurrentMap;
        ((Settlement)north.Parent).Name = "Hilltown";
        var tile = ModerateTile(false);
        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
        var south = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
        ((Settlement)south.Parent).Name = "Bayview";
        int tick = GenDate.TicksPerYear;
        foreach (bool wet in new[] { true, false })
        {
            tick = Crossing(tick, north.Tile);
            Messages.Clear();
            At(tick - 1);
            Find.TickManager.DoSingleTick();
            CheckHalf(ctx, tick, wet, north, south, moderate: true);
        }

        static PlanetTile ModerateTile(bool northern)
        {
            foreach (Tile data in Find.WorldGrid.Surface.Tiles)
            {
                var candidate = data.tile;
                if (data.PrimaryBiome != BiomeDefOf.TropicalRainforest ||
                    (Find.WorldGrid.LongLatOf(candidate).y > 0) != northern ||
                    !TileWeatherReadout.TryEvaluate(candidate, data, out var preview) ||
                    preview.Rain != RainPreviewKind.ModerateSeasonal ||
                    !TileFinder.IsValidTileForNewSettlement(candidate) ||
                    TileRain.ForTile(candidate) is not { } year ||
                    RainText.Notice(year, northern ? 1 : 7, true, "Test")?.Contains('%') != true)
                    continue;
                Log.Message($"[Local Weather test] Moderate monsoon {candidate.tileId} at {Find.WorldGrid.LongLatOf(candidate)}");
                return candidate;
            }
            throw new InvalidOperationException($"Missing moderate monsoon (north={northern})");
        }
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
        ctx.Assert(TileWeatherReadout.TryFormat(mixed, mixed.Tile, out string mixedLine, out string tip) && !mixedLine.Contains("%") &&
            tip.Contains("Aprimay  4%") && tip.Contains("Jugust  6%") && tip.Contains("Septober  3%") &&
            tip.Contains("Decembary  Rain uncertain") && !tip.Contains("yearly average"), tip);
        var year = TileRain.ForTile(mixed)!;
        ctx.Assert(RainText.Notice(year, 1, true, "Hilltown") == "Hilltown enters its wetter half of the year." &&
            RainText.Notice(year, 7, false, "Bayview") == "Bayview enters its drier half of the year.", "Worded notice");
        ctx.Assert(RainText.Notice(TileRain.ForTile(new(39151))!, 1, true, "Control") == null, "Neutral site");
        ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string range, out string full) &&
            range.EndsWith(" · rain 12–24% of the time") &&
            full.Contains("yearly average 18%") && full.Contains("Jugust  24%") && full.Contains("3.6 days") &&
            full.Contains("(wetter)") && full.Contains("(drier)"), full);

        ctx.Assert(RainText.WithRange("Control", TileRain.ForTile(new(39151))!) ==
            "Control · rain 18% of the time", "Equal rounded endpoints");
        static RainYear Pair(double share) => new([], [], [], Enumerable.Range(0, 12)
            .Select(i => new Precipitation(i is >= 1 and <= 6 ? share : .10, 0, true)).ToArray());
        ctx.Assert(RainText.Notice(Pair(.15), 1, true, "A") != null &&
            RainText.Notice(Pair(.14999), 1, true, "A") == null &&
            RainText.Notice(Pair(.15), 1, false, "A") == null, "Five-point threshold and direction");

        var foreign = new Harmony("localweather.tests.other-odds");
        try
        {
            foreign.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(OtherOdds)));
            LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Realistic);
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string line, out string words) &&
                line.Contains("Summer rains") && words == "LocalWeather_TraitStrongSeasonalTip".Translate() &&
                SeasonNotice.ForMap(Current.Game.FindMap(North), 1, true) == null, "Foreign odds must leave only the trait");
        }
        finally
        {
            foreign.Unpatch(oddsMethod, HarmonyPatchType.All, foreign.Id);
            LocalWeatherMod.Settings.ResetAll();
        }
    }

    private static int Crossing(int after, PlanetTile tile)
    {
        bool Positive(int tick) => GenTemperature.OffsetFromSeasonCycle(tick, tile) >= 0;
        int end = after + GenDate.TicksPerYear / 4;
        while (Positive(end) == Positive(after)) end += GenDate.TicksPerDay;
        while (end - after > 1)
        {
            int middle = (end + after) / 2;
            if (Positive(middle) == Positive(after)) after = middle;
            else end = middle;
        }
        return end;
    }

    private static void At(int tick) =>
        Find.TickManager.DebugSetTicksGame(tick - Find.TickManager.gameStartAbsTick);

    private static string[] Notices() =>
        ((List<Message>)AccessTools.Field(typeof(Messages), "liveMessages").GetValue(null)!)
        .Select(m => m.text).Where(t => t.Contains(" enters its ")).ToArray();

    private static void CheckHalf(PickleContext ctx, int start, bool northWet, Map north, Map south, bool moderate)
    {
        var notices = Notices();
        ctx.Require(notices.Length == 2, $"Expected both colonies at {start}: {string.Join(", ", notices)}");
        int end = Crossing(start, north.Tile);
        CheckMap(north, northWet, "Hilltown", 22, 14);
        CheckMap(south, !northWet, "Bayview", 17, 10);

        void CheckMap(Map map, bool wet, string name, int high, int low)
        {
            string season = wet ? "wet" : "dry";
            string prefix = $"{name} enters its {season} season.";
            string expected = prefix + (wet
                ? $" Rain typically falls {high}% of the time, up from {low}%."
                : $" Rain typically falls {low}% of the time, down from {high}%.");
            ctx.Assert(notices.Any(n => moderate ? n.StartsWith(prefix) : n == expected),
                $"Expected {prefix} Got {string.Join(", ", notices)}");
            string opposite = (wet ? "LocalWeather_LiveRainDrier" : "LocalWeather_LiveRainWetter").Translate();
            string matching = (wet ? "LocalWeather_LiveRainWetter" : "LocalWeather_LiveRainDrier").Translate();
            bool seen = false;
            // Test the HUD decision on every tick under rain-eligible conditions.
            // Read the formatted tooltip hourly too, including real map bypasses.
            ctx.Require(TileWeatherReadout.TryEvaluate(map.Tile, map.TileInfo, out var preview), "Missing preview");
            var forbidden = wet ? LiveRainState.DrierNow : LiveRainState.WetterNow;
            for (int tick = start; tick < end; tick++)
            {
                float factor = WeatherOdds.TileFactor(WeatherFeature.SeasonalRain, map.Tile, tick, out var reason);
                if (WeatherPreview.EvaluateLiveRain(preview.Rain, factor, reason == FactorReason.Applied, 20f) == forbidden)
                    throw new InvalidOperationException($"{name} {season} at {tick}: factor {factor}");
                if ((tick - start) % GenDate.TicksPerHour == 0) CheckHud(tick);
            }
            CheckHud(end - 1);
            ctx.Assert(seen, $"HUD never named the {season} season for {name}");

            void CheckHud(int tick)
            {
                At(tick);
                string hud = LiveWeatherReadout.BuildTooltip(map) ?? "";
                if (hud.Contains(opposite))
                    throw new InvalidOperationException($"{name} {season} at {tick}: {hud}");
                seen |= hud.Contains(matching);
            }
        }
    }

    [Then("the season notices follow the clock and switches", TimeoutSeconds = 30)]
    public static void CheckNoticeClock(PickleContext ctx)
    {
        var settings = LocalWeatherMod.Settings;
        int first = Crossing(GenDate.TicksPerYear, North);
        int second = Crossing(first, North);
        void Cross(int tick, bool enabled = false)
        {
            Messages.Clear();
            At(tick - 1);
            Find.TickManager.DoSingleTick();
            if (!enabled) ctx.Assert(Notices().Length == 0, $"Unexpected notice at {tick}");
            Find.TickManager.DoSingleTick();
            ctx.Assert(Notices().Length == (enabled ? 2 : 0), $"Duplicate or missing notices at {tick}");
        }

        At(first - GenDate.TicksPerDay);
        SeasonNotice.AfterTick();
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) SeasonNotice.AfterTick();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        ctx.Assert(bytes == 0, $"Clock check allocated {bytes} bytes");

        foreach (var tile in new[] { North, South })
            Cross(GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x));
        settings.SeasonNotices = false;
        Cross(first);
        settings.ResetDisplay();
        settings.SeasonalRain = false;
        Cross(second);
        settings.ApplyPreset(WeatherPreset.ApiOnly);
        Cross(first);
        settings.ResetAll();
        ctx.Require(TileWeatherReadout.TryEvaluate(North, North.Tile, out var strong) &&
            strong.Rain == RainPreviewKind.StrongSeasonal, "Expected strong monsoon");
        Cross(second, true);
        CheckHalf(ctx, second, false, Current.Game.FindMap(North), Current.Game.FindMap(South), moderate: false);

        Messages.Clear();
        At(first - 60);
    }

    [Then("the north colony receives one wet season notice", TimeoutSeconds = 30)]
    public static async Task CheckWetNotice(PickleContext ctx)
    {
        await ctx.WaitTicks(70);
        int original = GenTicks.TicksAbs;
        CheckHalf(ctx, Crossing(GenDate.TicksPerYear, North), true,
            Current.Game.FindMap(North), Current.Game.FindMap(South), moderate: false);
        At(original);
        await new UiSteps().TakeScreenshot(ctx, "wet-season");
    }

    [Then("the wet season notice does not repeat")]
    public static async Task CheckNoRepeat(PickleContext ctx)
    {
        await ctx.WaitTicks(100);
        ctx.Assert(Notices().Length == 0, "Repeated wet season notice");
    }
}
