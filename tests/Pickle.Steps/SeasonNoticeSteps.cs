using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using RimWorks.Pickle.Vanilla;
using Verse;
using EventsPatch = VEE.VEE_WeatherDecider_CurrentWeatherCommonality_Patch;
using GrowthPatch = ReGrowthCore.WeatherDecider_CurrentWeatherCommonality_Patch;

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
            ClearNotices();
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
                    RainText.Notice(year, northern ? 1 : 7, true, "Test")?.Contains("as often") != true)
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
            tip.Contains("Windy") && !tip.Contains("Typical time raining") && !tip.Contains('%'), "Windy Terrain should retain the original wording");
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
        // Balanced fixtures from the accepted 12b matrix. Odyssey changes
        // the candidate weathers and therefore the rounded shares.
        bool odyssey = ModsConfig.OdysseyActive;
        string expectedRange = odyssey ? "13–24%" : "12–24%";
        int average = odyssey ? 19 : 18;
        PlanetTile mixed = new(10428);
        ctx.Assert(TileWeatherReadout.TryFormat(mixed, mixed.Tile, out string mixedLine, out string tip) && !mixedLine.Contains("%") &&
            tip.Contains(odyssey ? "Aprimay  3%" : "Aprimay  4%") &&
            tip.Contains(odyssey ? "Jugust  5%" : "Jugust  6%") &&
            tip.Contains(odyssey ? "Septober  2%" : "Septober  3%") &&
            tip.Contains("Decembary  Rain uncertain") && !tip.Contains("yearly average"), tip);
        var year = TileRain.ForTile(mixed)!;
        foreach (var tile in new[] { North, South })
            ctx.Assert(WeatherTab.Seasons(tile, TileRain.ForTile(tile)).StartsWith("Distinct wet and dry seasons"),
                $"Expected season letters at {tile}");
        ctx.Assert(WeatherTab.Seasons(mixed, year).Contains("uncertain"), "Uncertain half-year");
        ctx.Assert(WeatherTab.Seasons(new(39151), TileRain.ForTile(new(39151))).StartsWith("No distinct"),
            "Neutral season label");
        ctx.Assert(RainText.Notice(year, 1, true, "Hilltown") == "Hilltown enters its wetter half of the year." &&
            RainText.Notice(year, 7, false, "Bayview") == "Bayview enters its drier half of the year.", "Worded notice");
        ctx.Assert(RainText.Notice(TileRain.ForTile(new(39151))!, 1, true, "Control") == null, "Neutral site");
        ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string range, out string full) &&
            range.EndsWith($" · rain {expectedRange} of the time") &&
            full.Contains($"yearly average {average}%") && full.Contains("Jugust  24%") && full.Contains("3.6 days") &&
            full.Contains("(wetter)") && full.Contains("(drier)"), full);

        ctx.Assert(RainText.WithRange("Control", TileRain.ForTile(new(39151))!) ==
            $"Control · rain {average}% of the time", "Equal rounded endpoints");
        static RainYear Pair(double share) => new([], [], [], Enumerable.Range(0, 12)
            .Select(i => new Precipitation(i is >= 1 and <= 6 ? share : .10, 0, true)).ToArray());
        ctx.Assert(RainText.Notice(Pair(.15), 1, true, "A") != null &&
            RainText.Notice(Pair(.14999), 1, true, "A") == null &&
            RainText.Notice(Pair(.15), 1, false, "A") == null, "Five-point threshold and direction");

        if (ModsConfig.AnomalyActive && odyssey)
        {
            var colony = Current.Game.FindMap(North);
            var level = AccessTools.Field(typeof(GameComponent_Anomaly), "highestLevelReached");
            int original = Find.Anomaly.HighestLevelReached;
            string? before = SeasonNotice.ForMap(colony, 1, true);
            try
            {
                level.SetValue(Find.Anomaly, 1);
                ctx.Assert(SeasonNotice.ForMap(colony, 1, true) is { } after && after != before &&
                    TileWeatherReadout.TryFormat(North, North.Tile, out _, out string raised) && raised.Contains("Jugust  23%"),
                    "Expected updated notice and Terrain table after unlocking Gray Pall");
            }
            finally
            {
                level.SetValue(Find.Anomaly, original);
            }
        }
        CheckRainFailures(ctx);
        // Rebuild the Balanced cache after restoring the deliberately malformed
        // Realistic inputs, before installing the temporary VEE postfix.
        ctx.Require(TileRain.ForTile(North) != null, "Expected restored Balanced estimate");

        var events = new Harmony("Kikohi.VanillaEventExpanded");
        var growth = new Harmony("Helixien.ReGrowthCore");
        var foreign = new Harmony("localweather.tests.other-odds");
        ctx.Require(!Harmony.GetPatchInfo(oddsMethod).Owners.Any(id =>
            id == events.Id || id == growth.Id || id == foreign.Id), "Fake patch owners require an isolated profile");
        var settings = LocalWeatherMod.Settings;
        var map = Current.Game.FindMap(North);
        var states = GrowthPatch.Handle.weatherDefStates!;
        try
        {
            events.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(EventsPatch), nameof(EventsPatch.Postfix)));
            settings.ApplyPreset(WeatherPreset.Realistic);
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string line, out string words) &&
                line.Contains('%') && words.Contains("Events can temporarily override") &&
                SeasonNotice.ForMap(map, 1, true) != null, "VEE should preserve typical rain and notices");

            growth.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(GrowthPatch), nameof(GrowthPatch.Postfix)));
            settings.ResetAll();
            states["Rain"] = true;
            var normal = TileRain.ForTile(North)!;
            ctx.Require(normal != null && RainText.WithRange("", normal).Contains(expectedRange) &&
                SeasonNotice.ForMap(map, 1, true) != null, "Combined patches with rain enabled");
            states["Rain"] = false;
            var reduced = TileRain.ForTile(North)!;
            ctx.Assert(reduced.Local.Sum(q => q.Rain) < normal!.Local.Sum(q => q.Rain) &&
                reduced.Absent.Sum(q => q.Rain) < normal.Absent.Sum(q => q.Rain), "Disabling Rain must reduce both estimates");
            foreach (var def in DefDatabase<WeatherDef>.AllDefsListForReading)
                if (def.rainRate > 0 && def.snowRate <= 0) states[def.defName] = false;
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out line, out words) &&
                line.EndsWith("rain 0% of the time") && !line.Contains("Summer rains") &&
                TileRain.ForTile(North)!.Absent.All(q => q.TypicalRain == 0) &&
                SeasonNotice.ForMap(map, 1, true) == null, $"All rain disabled: {line}");

            states.Clear();
            ctx.Assert(TileRain.ForTile(North)!.Local.SequenceEqual(normal!.Local), "Missing keys must restore rain");
            foreign.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(OtherOdds)));
            settings.ApplyPreset(WeatherPreset.Realistic);
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out line, out words) &&
                line.Contains("Summer rains") && !line.Contains('%') &&
                words.Contains("Rain numbers are off because another mod changes weather odds: " + foreign.Id) &&
                SeasonNotice.ForMap(map, 1, true) == null, $"Unknown odds owner: {words}");
            foreign.Unpatch(oddsMethod, HarmonyPatchType.All, foreign.Id);
            GrowthPatch.Handle.weatherDefStates = null;
            settings.ResetAll();
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out line, out words) &&
                !line.Contains('%') && words.Contains(growth.Id) && TileRain.ForTile(North) == null,
                $"Unreadable ReGrowth settings: {words}");
            GrowthPatch.Handle.weatherDefStates = states;
            events.Patch(oddsMethod, postfix: new HarmonyMethod(typeof(ReleaseMatrixSteps), nameof(OtherOdds)));
            settings.ApplyPreset(WeatherPreset.Realistic);
            ctx.Assert(TileRain.ForTile(North) == null, "A known owner with another patch must fail closed");
        }
        finally
        {
            GrowthPatch.Handle.weatherDefStates = states;
            states.Clear();
            foreach (var owner in new[] { foreign, growth, events })
                owner.Unpatch(oddsMethod, HarmonyPatchType.All, owner.Id);
            settings.ResetAll();
        }
    }

    private static void CheckRainFailures(PickleContext ctx)
    {
        var clear = WeatherDefOf.Clear;
        var duration = clear.durationRange;
        var temperatures = clear.temperatureRange;
        var strengths = PlanetsmithClimateCache.MonsoonStrength!;
        float strength = strengths[North.tileId];
        var settings = LocalWeatherMod.Settings;
        try
        {
            strengths[North.tileId] = float.NaN;
            Check("climate or biome data is missing");
            strengths[North.tileId] = strength;
            settings.ApplyPreset(WeatherPreset.Gentle);
            clear.durationRange = new IntRange(0, 0);
            Check("duration is invalid");
            clear.durationRange = duration;
            settings.ApplyPreset(WeatherPreset.Realistic);
            clear.temperatureRange = new FloatRange(float.NaN, 100);
            Check("seasonal sampling failed");
        }
        finally
        {
            strengths[North.tileId] = strength;
            clear.durationRange = duration;
            clear.temperatureRange = temperatures;
            settings.ResetAll();
        }

        void Check(string reason)
        {
            ctx.Assert(TileWeatherReadout.TryFormat(North, North.Tile, out string line, out string tip) &&
                !line.Contains('%') && tip.Contains(reason), $"Expected {reason}, got {line} / {tip}");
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

    private static IEnumerable<ChoiceLetter> NoticeLetters() =>
        Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
            .Where(l => l.Text.RawText.Contains(" enters its "));

    // The first paragraph is the sentence; the second explains what it means.
    private static string[] Notices() =>
        NoticeLetters().Select(l => l.Text.RawText.Split("\n\n")[0]).ToArray();

    private static void ClearNotices()
    {
        foreach (var letter in NoticeLetters().ToList()) Find.LetterStack.RemoveLetter(letter);
    }

    private static int lettersAtSave;

    private static void CheckHalf(PickleContext ctx, int start, bool northWet, Map north, Map south, bool moderate)
    {
        var notices = Notices();
        ctx.Require(notices.Length == 2, $"Expected both colonies at {start}: {string.Join(", ", notices)}");
        int end = Crossing(start, north.Tile);
        CheckMap(north, northWet, "Hilltown", 22, ModsConfig.OdysseyActive ? 15 : 14);
        if (ModsConfig.OdysseyActive) CheckMap(south, !northWet, "Bayview", 11, 6);
        else CheckMap(south, !northWet, "Bayview", 17, 10);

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
            ClearNotices();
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

        ClearNotices();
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
        // Keep the letters in the save, so reload and removal tests carry them.
        lettersAtSave = Notices().Length;
    }

    // Unlike the checks above, this lets the game itself play through the
    // change at top speed instead of stepping the clock one tick by hand.
    [Then("a colony playing through its season change gets one notice", TimeoutSeconds = 600)]
    public static async Task PlayThroughChange(PickleContext ctx)
    {
        LocalWeatherMod.Settings.ResetAll();
        await GenerateWorldAndStartColony(ctx, Seed, () => North);
        int crossing = Crossing(GenDate.TicksPerYear, North);
        At(crossing - 3 * GenDate.TicksPerHour);
        ClearNotices();
        int before = GenTicks.TicksAbs;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
        var seen = new List<string>();
        while (GenTicks.TicksAbs < crossing + 3 * GenDate.TicksPerHour)
        {
            await ctx.WaitTicks(250);
            foreach (string text in Notices())
                if (!seen.Contains(text)) seen.Add(text);
            if (seen.Count > 0 && GenTicks.TicksAbs > crossing + 60) break;
        }
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Log.Message($"[LocalWeather test] Played {GenTicks.TicksAbs - before} ticks through tick {crossing}: {string.Join(" | ", seen)}");
        ctx.Require(GenTicks.TicksAbs - before > 3 * GenDate.TicksPerHour, "The game did not play through the change");
        // The notice names the colony with the label the game shows, which may
        // be the generated name rather than the one assigned above.
        string colony = Find.Maps.First(m => m.IsPlayerHome && m.Tile == North).Parent.LabelCap;
        ctx.Assert(seen.Count == 1 && seen[0] == $"{colony} enters its wet season. Rain typically falls 22% of the time, up from {(ModsConfig.OdysseyActive ? 15 : 14)}%.",
            $"Expected one {colony} wet season notice: {string.Join(" | ", seen)}");
        var letter = NoticeLetters().Single();
        ctx.Assert(letter.def == LetterDefOf.NeutralEvent && letter.Label == "LocalWeather_WetLetter".Translate() &&
            letter.Text.RawText.EndsWith("LocalWeather_WetLetterMore".Translate()) &&
            letter.lookTargets.PrimaryTarget.WorldObject == Find.Maps.First(m => m.Tile == North).Parent,
            $"Unexpected letter: {letter.def.defName} {letter.Label} {letter.Text}");
        await new UiSteps().TakeScreenshot(ctx, "played-through");
        // The letter stays until the player dismisses it, and is not sent again.
        Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
        int until = GenTicks.TicksAbs + 2 * GenDate.TicksPerHour;
        while (GenTicks.TicksAbs < until) await ctx.WaitTicks(500);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        ctx.Assert(NoticeLetters().SequenceEqual(new[] { letter }), "Letter repeated or went away without being dismissed");
    }

    [Then("the wet season notice does not repeat")]
    public static async Task CheckNoRepeat(PickleContext ctx)
    {
        await ctx.WaitTicks(100);
        ctx.Assert(Notices().Length == lettersAtSave && lettersAtSave == 2,
            $"Expected the two saved letters and no repeat: {string.Join(" | ", Notices())}");
    }
}
