using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static partial class WeatherOddsSteps
{
    private const string Seed = "local-weather-parity-beta";
    private const int MapSize = 75;

    private static readonly string[] RainNames = ["Rain", "FoggyRain", "RainyThunderstorm"];
    private static readonly MethodInfo oddsMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality");
    private static readonly MethodInfo chooseMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "ChooseNextWeather");
    private static readonly FieldInfo fireDanger = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly FieldInfo rainAllowedAgain = AccessTools.DeclaredField(typeof(WeatherDecider), "ticksWhenRainAllowedAgain");
    private static bool unpatchedReady;

    private static LocalWeatherSettings Settings => LocalWeatherMod.Settings;

    /// <summary>A copy of the game's own method with no patches from any mod. This is the control.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Unpatched(WeatherDecider decider, WeatherDef weather) =>
        throw new NotSupportedException("Replaced by Harmony.");

    private static void PrepareControl()
    {
        if (unpatchedReady)
            return;
        new Harmony("iamkifojp.planetsmithlocalweather.tests").CreateReversePatcher(oddsMethod,
            new HarmonyMethod(typeof(WeatherOddsSteps), nameof(Unpatched))).Patch(HarmonyReversePatchType.Original);
        unpatchedReady = true;
    }

    [Given("a colony on a northern monsoon tile with maps on a southern monsoon tile and a foggy coast", TimeoutSeconds = 170)]
    public static Task StartColony(PickleContext ctx) => StartWeatherWorld(ctx, true);

    [Given("a single Balanced monsoon colony", TimeoutSeconds = 170)]
    public static Task SingleColony(PickleContext ctx)
    {
        Settings.ApplyPreset(WeatherPreset.Balanced);
        return StartWeatherWorld(ctx, false);
    }

    private static async Task StartWeatherWorld(PickleContext ctx, bool extraMaps)
    {
        PrepareControl();
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var previousSettings = PlanetsmithWorldParameters.Pending;
        PlanetTile south = default;
        PlanetTile coast = default;

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(5122);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings();
                Current.Game.World = WorldGenerator.GenerateWorld(0.3f, Seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                const ClimateFields monsoonFields = ClimateFields.CoastalAnomaly | ClimateFields.MonsoonShare;
                Find.GameInitData.startingTile = BestTile(north: true, RainNames, monsoonFields, MonsoonScore);
                south = BestTile(north: false, RainNames, monsoonFields, MonsoonScore);
                coast = BestTile(north: null, ["Fog"], ClimateFields.CoastalAnomaly, climate => -climate.CoastalAnomaly);
                Find.GameInitData.mapSize = MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PlanetsmithWorldParameters.Pending = previousSettings;
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, previous) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 120f);
        await ctx.WaitTicks(2);

        if (!extraMaps)
            return;

        foreach (PlanetTile tile in new[] { south, coast })
        {
            ctx.Require(tile.Valid, "The fixture world has no suitable southern monsoon or foggy coast tile.");
            SettleUtility.AddNewHome(tile, Faction.OfPlayer);
            GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
        }

        ctx.Require(Find.Maps.Count == 3, $"Expected three maps, found {Find.Maps.Count}.");
        foreach (Map map in Find.Maps)
        {
            var location = Find.WorldGrid.LongLatOf(map.Tile);
            TileClimateReader.TryGetTileClimate(map.Tile, out TileClimate climate);
            Log.Message($"[Local Weather test] {Seed} tile {map.Tile} ({location.x:F3}°, {location.y:F3}°) {map.Biome.defName}. {climate}");
        }
    }

    private static float MonsoonScore(TileClimate climate) =>
        climate.CoastalAnomaly < 0f ? 0f : climate.MonsoonShare;

    private static PlanetTile BestTile(bool? north, string[] weathers, ClimateFields scoreFields,
        Func<TileClimate, float> score)
    {
        PlanetTile best = PlanetTile.Invalid;
        float bestScore = 0f;
        PlanetLayer surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            Tile data = surface.Tiles[i];
            if (data.elevation <= 0f || north is { } wanted && (Find.WorldGrid.LongLatOf(tile).y > 0f) != wanted ||
                !TileClimateReader.TryGetTileClimate(tile, out TileClimate climate) ||
                !climate.Has(scoreFields | ClimateFields.SeasonalTemperatures) || climate.WinterMinimumCelsius < 8f)
                continue;

            float candidateScore = score(climate);
            if (!(candidateScore > bestScore) || !weathers.All(name =>
                    data.PrimaryBiome.baseWeatherCommonalities.Any(r => r.weather.defName == name && r.commonality > 0f)) ||
                !TileFinder.IsValidTileForNewSettlement(tile))
                continue;

            best = tile;
            bestScore = candidateScore;
        }

        return best;
    }

    [Then("the odds follow each map's own summer through a year and match the modifier query", TimeoutSeconds = 60)]
    public static void CheckYear(PickleContext ctx)
    {
        PrepareControl();
        int start = Find.TickManager.TicksGame;
        var seenPositive = new HashSet<string>();
        try
        {
            foreach (Map map in Find.Maps)
            {
                bool monsoon = !IsCoast(map);
                float warmest = Enumerable.Range(0, 12).Max(m => MonthMean(map, m));
                float coldest = Enumerable.Range(0, 12).Min(m => MonthMean(map, m));
                for (int month = 0; month < 12; month++)
                {
                    GoToMonth(start, month);
                    CheckOdds(ctx, map, $"month {month}", seenPositive);
                    ctx.Assert(Odds(map, WeatherDef.Named("FoggyRain")) > 0f,
                        $"Rain was ruled out in month {month} on {map.Tile}, so its odds were not tested.");

                    WeatherModifiers rain = Modifiers(ctx, map, "Rain");
                    ctx.Assert(WeatherOdds.TryGetSummerPhase(map.Tile, GenTicks.TicksAbs, out float phase),
                        $"Expected a season on tile {map.Tile}.");
                    float mean = MonthMean(map, month);
                    if (monsoon && mean == warmest)
                        ctx.Assert(phase > 0.9f && rain is { Reason: FactorReason.Applied, WeatherFactor: > 1.2f },
                            $"Warmest month {month} on {map.Tile} should favour rain. Phase {phase}, {rain}.");
                    if (monsoon && mean == coldest)
                        ctx.Assert(phase < -0.9f && rain is { Reason: FactorReason.Applied, WeatherFactor: < 0.8f },
                            $"Coldest month {month} on {map.Tile} should disfavour rain. Phase {phase}, {rain}.");
                    Log.Message($"[Local Weather test] tile {map.Tile} month {month} mean {mean:F1} °C phase {phase:F3} " +
                                $"rain {rain.WeatherFactor:F3} fog {Modifiers(ctx, map, "Fog").WeatherFactor:F3}");
                }
            }

            Map coast = Find.Maps.Single(IsCoast);
            WeatherModifiers fog = Modifiers(ctx, coast, "Fog");
            ctx.Assert(fog is { Reason: FactorReason.Applied, WeatherFactor: > 1f and <= 1.25f }, $"Expected a fog boost on the coast. {fog}");
            foreach (Map inland in Find.Maps.Where(m => !IsCoast(m)))
                ctx.Assert(Modifiers(ctx, inland, "Fog") is { WeatherFactor: 1f, Reason: FactorReason.NoLocalEffect },
                    $"Expected normal fog away from cold currents on {inland.Tile}.");

            // A weather whose odds were zero all year would make the comparisons above meaningless.
            foreach (string name in RainNames.Append("Fog"))
                ctx.Assert(seenPositive.Contains(name), $"{name} was never allowed during the year, so it was not tested.");

            for (int month = 0; month < 12; month++)
            {
                GoToMonth(start, month);
                float[] phases = Find.Maps.Where(m => !IsCoast(m)).Select(m =>
                    WeatherOdds.TryGetSummerPhase(m.Tile, GenTicks.TicksAbs, out float phase) ? phase : 0f).ToArray();
                ctx.Assert(phases.Length == 2 && Math.Abs(phases[0] + phases[1]) < 0.01f,
                    $"Northern and southern seasons should be opposite in month {month}. {string.Join(", ", phases)}");
            }
        }
        finally
        {
            SetTicks(start);
        }
    }

    [Then("turning features off restores the game's odds")]
    public static void CheckToggles(PickleContext ctx)
    {
        Map map = Find.Maps.First(m => !IsCoast(m));
        Map coast = Find.Maps.Single(IsCoast);
        int start = Find.TickManager.TicksGame;
        try
        {
            GoToWarmestMonth(map, start);
            WeatherDef current = map.weatherManager.curWeather;
            int age = map.weatherManager.curWeatherAge;

            Settings.SeasonalRain = false;
            CheckOdds(ctx, map, "seasonal rain off");
            CheckOdds(ctx, coast, "seasonal rain off");
            ctx.Assert(Modifiers(ctx, map, "Rain") is { WeatherFactor: 1f, Reason: FactorReason.FeatureOff }, "Rain should report that it is off.");
            ctx.Assert(Modifiers(ctx, coast, "Fog").Reason == FactorReason.Applied, "Fog should work without seasonal rain.");

            Settings.SeasonalRain = true;
            Settings.CoastalFog = false;
            CheckOdds(ctx, coast, "coastal fog off");
            ctx.Assert(Modifiers(ctx, coast, "Fog") is { WeatherFactor: 1f, Reason: FactorReason.FeatureOff }, "Fog should report that it is off.");
            ctx.Assert(Modifiers(ctx, map, "Rain").Reason == FactorReason.Applied, "Seasonal rain should work without fog.");

            ctx.Assert(map.weatherManager.curWeather == current && map.weatherManager.curWeatherAge == age,
                "Changing a setting must not change the current weather.");
        }
        finally
        {
            ResetSettings();
            SetTicks(start);
        }
    }

    [Then("large fires and droughts keep the game's odds")]
    public static void CheckProtections(PickleContext ctx)
    {
        Map map = Find.Maps.First(m => !IsCoast(m));
        Map coast = Find.Maps.Single(IsCoast);
        WeatherDef rain = WeatherDef.Named("Rain");
        int start = Find.TickManager.TicksGame;
        object originalFire = fireDanger.GetValue(map.fireWatcher)!;
        GameCondition? drought = null;
        try
        {
            GoToColdestMonth(map, start);
            fireDanger.SetValue(map.fireWatcher, 0f);
            float calm = Unpatched(map.weatherDecider, rain);
            fireDanger.SetValue(map.fireWatcher, 91f);
            float burning = Unpatched(map.weatherDecider, rain);
            ctx.Require(calm > 0f && Math.Abs(burning / calm - 15f) < 0.001f, $"Expected the game's 15× fire relief. {calm} → {burning}");
            ctx.Assert(Odds(map, rain) == burning && Modifiers(ctx, map, "Rain") is { WeatherFactor: 1f, Reason: FactorReason.LargeFire },
                $"A dry season must not weaken fire relief. {Odds(map, rain)} instead of {burning}.");
            CheckOdds(ctx, map, "large fire");
            Settings.ProtectLargeFires = false;
            CheckOdds(ctx, map, "large fire, protection off");
            ctx.Assert(Odds(map, rain) < burning, "Turning fire protection off should apply the seasonal factor again.");
            ResetSettings();
            fireDanger.SetValue(map.fireWatcher, originalFire);

            // Odyssey's own drought when the DLC is active, otherwise the same class with a stand-in definition.
            GameConditionDef def = DefDatabase<GameConditionDef>.GetNamedSilentFail("Drought") ?? TestCondition(preventRain: true);
            drought = Register(coast, new GameCondition_Drought { def = def });
            ctx.Assert(Odds(coast, rain) == 0f, "The game stops rain during a drought and Local Weather must not bring it back.");
            foreach (string name in RainNames.Append("Fog"))
                ctx.Assert(Modifiers(ctx, coast, name) is { WeatherFactor: 1f, Reason: FactorReason.Drought }, $"{name} should report the drought.");
            CheckOdds(ctx, coast, $"drought ({def.defName})");
            Settings.ProtectDroughts = false;
            CheckOdds(ctx, coast, "drought, protection off");
            ctx.Assert(Modifiers(ctx, coast, "Fog").Reason == FactorReason.Applied && Odds(coast, rain) == 0f,
                "Turning drought protection off should only affect fog.");
            Log.Message($"[Local Weather test] fire {calm:F3} → {burning:F3}, drought definition {def.defName} from {def.modContentPack?.Name ?? "the test"}");
        }
        finally
        {
            ResetSettings();
            fireDanger.SetValue(map.fireWatcher, originalFire);
            Remove(coast, drought);
            SetTicks(start);
        }
    }

    [Then("forced, unknown and ruled-out weather is left alone")]
    public static void CheckExclusions(PickleContext ctx)
    {
        Map map = Find.Maps.First(m => !IsCoast(m));
        int start = Find.TickManager.TicksGame;
        WeatherDef rain = WeatherDef.Named("Rain");
        WeatherDef hardSnow = WeatherDef.Named("SnowHard");
        WeatherDef unknown = new() { defName = "LocalWeatherTest_UnknownRain", rainRate = 1f, favorability = Favorability.Good };
        WeatherCommonalityRecord record = new() { weather = unknown, commonality = 2f };
        GameCondition? forced = null;

        // Saved with the map. DisableRainFor would leave a later tick behind once the clock goes back.
        object originalRainTick = rainAllowedAgain.GetValue(map.weatherDecider)!;
        try
        {
            GoToWarmestMonth(map, start);
            map.Biome.baseWeatherCommonalities.Add(record);
            ctx.Assert(Odds(map, unknown) == 2f && Modifiers(ctx, map, unknown) is { WeatherFactor: 1f, Reason: FactorReason.WeatherNotAdjusted },
                $"Another mod's rain must keep its own odds. Got {Odds(map, unknown)}.");
            map.Biome.baseWeatherCommonalities.Remove(record);

            ctx.Assert(Odds(map, hardSnow) == 0f && Modifiers(ctx, map, hardSnow).Reason == FactorReason.WeatherNotAdjusted,
                "Snow in summer must stay ruled out.");
            map.weatherDecider.DisableRainFor(60000);
            ctx.Assert(Odds(map, rain) == 0f && Modifiers(ctx, map, "Rain").WeatherFactor > 1f, "Rain the game has switched off must stay off.");
            rainAllowedAgain.SetValue(map.weatherDecider, originalRainTick);
            ctx.Assert(Odds(map, rain) > 0f, "Rain should return once the game allows it.");

            forced = Register(map, new GameCondition_ForceWeather { def = TestCondition(preventRain: false), weather = hardSnow });
            for (int i = 0; i < 50; i++)
                ctx.Assert(Choose(map) == hardSnow, "Forced weather must always win.");
            Remove(map, forced);

            map.info.isPocketMap = true;
            WeatherModifiers pocket = Modifiers(ctx, map, "Rain");
            ctx.Assert(!MapConditions.TryGet(map, out _), "Pocket maps must not expose outdoor weather conditions.");
            map.info.isPocketMap = false;
            ctx.Assert(pocket is { WeatherFactor: 1f, Reason: FactorReason.PocketMap }, $"Pocket maps must be left alone. {pocket}");
            ctx.Assert(!WeatherOdds.TryGetModifiers(null, rain, out _) && !WeatherOdds.TryGetModifiers(map, null, out _),
                "Missing arguments must return unavailable.");
            ctx.Assert(!WeatherOdds.TryGetModifiers(new Map(), rain, out _),
                "A map without initialized weather dependencies must return unavailable.");

            PlanetTile outOfBounds = new(Find.WorldGrid.Surface.TilesCount, Find.WorldGrid.Surface);
            PlanetTile missingLayer = new(0, int.MaxValue);
            int now = GenTicks.TicksAbs;
            ctx.Assert(!WeatherOdds.TryGetSummerPhase(outOfBounds, now, out _) &&
                !WeatherOdds.TryGetSummerPhase(missingLayer, now, out _), "Invalid surface tiles must return no season.");
        }
        finally
        {
            map.info.isPocketMap = false;
            map.Biome.baseWeatherCommonalities.Remove(record);
            rainAllowedAgain.SetValue(map.weatherDecider, originalRainTick);
            Remove(map, forced);
            SetTicks(start);
        }
    }

    [Then("choosing weather draws the same random numbers as the unpatched game")]
    public static void CheckRandomDraws(PickleContext ctx)
    {
        Map map = Find.Maps.First(m => !IsCoast(m));
        int start = Find.TickManager.TicksGame;
        int changed = 0;
        try
        {
            GoToWarmestMonth(map, start);
            ulong before = SettlementTimingProbe.getRandState();
            WeatherOddsInspector.Read(map);
            MapConditions.TryGet(map, out _);
            ctx.Assert(SettlementTimingProbe.getRandState() == before, "Reading odds, modifiers and conditions must not draw random numbers.");

            for (int seed = 0; seed < 500; seed++)
            {
                (WeatherDef control, ulong controlState) = Pick(seed, () => DefDatabase<WeatherDef>.AllDefs
                    .TryRandomElementByWeight(w => Unpatched(map.weatherDecider, w), out WeatherDef result) ? result : WeatherDefOf.Clear);
                (WeatherDef active, ulong activeState) = Pick(seed, () => Choose(map));
                Settings.SeasonalRain = Settings.CoastalFog = false;
                (WeatherDef off, ulong offState) = Pick(seed, () => Choose(map));
                ResetSettings();
                ctx.Assert(off == control && offState == controlState, $"With both features off, seed {seed} chose {off} instead of {control}.");
                ctx.Assert(activeState == controlState, $"Seed {seed} drew a different number of random values.");
                if (active != control)
                    changed++;
            }

            ctx.Assert(changed > 0, "Expected the changed odds to change some choices.");
            Log.Message($"[Local Weather test] {changed} of 500 choices changed at midsummer on tile {map.Tile}.");
        }
        finally
        {
            ResetSettings();
            SetTicks(start);
        }

        static (WeatherDef, ulong) Pick(int seed, Func<WeatherDef> choose)
        {
            Rand.PushState(seed);
            try
            {
                return (choose(), SettlementTimingProbe.getRandState());
            }
            finally
            {
                Rand.PopState();
            }
        }
    }

    [Then("a failure inside the weather hook falls back to the game's odds")]
    public static void CheckFailure(PickleContext ctx)
    {
        Map map = Find.Maps.First(m => !IsCoast(m));
        int start = Find.TickManager.TicksGame;
        WeatherDef rain = WeatherDef.Named("Rain");
        LocalWeatherSettings settings = Settings;
        MethodInfo setSettings = AccessTools.PropertySetter(typeof(LocalWeatherMod), nameof(LocalWeatherMod.Settings));
        MethodInfo setActive = AccessTools.PropertySetter(typeof(WeatherOddsPatch), nameof(WeatherOddsPatch.IsActive));
        try
        {
            GoToWarmestMonth(map, start);
            ctx.Require(Odds(map, rain) > Unpatched(map.weatherDecider, rain), "Expected the hook to be working first.");
            setSettings.Invoke(null, [null]);
            for (int i = 0; i < 20; i++)
                ctx.Assert(Choose(map) != null && Odds(map, rain) == Unpatched(map.weatherDecider, rain), "The game's own odds should apply.");
            ctx.Assert(!WeatherOddsPatch.IsActive, "The hook should switch itself off.");
            setSettings.Invoke(null, [settings]);
            ctx.Assert(Modifiers(ctx, map, "Rain") is { WeatherFactor: 1f, Reason: FactorReason.HookInactive }, "Rain should report that the hook is off.");
        }
        finally
        {
            setSettings.Invoke(null, [settings]);
            setActive.Invoke(null, [true]);
            SetTicks(start);
        }
    }

    [Then("the conditions query matches the game")]
    public static void CheckConditions(PickleContext ctx)
    {
        Map map = Find.Maps[0];
        WeatherManager manager = map.weatherManager;
        var (current, last, age) = (manager.curWeather, manager.lastWeather, manager.curWeatherAge);
        try
        {
            // Halfway from clear to hard snow, where rain and snow rates are both positive.
            manager.lastWeather = WeatherDefOf.Clear;
            manager.curWeather = WeatherDef.Named("SnowHard");
            manager.curWeatherAge = 2000;
            ctx.Assert(MapConditions.TryGet(map, out MapConditions now), "Expected conditions on a live map.");
            ctx.Assert(now == new MapConditions(map.mapTemperature.OutdoorTemp, manager.curWeather, 0.5f, 0.6f,
                map.windManager.WindSpeed, Find.TickManager.TicksAbs), $"Unexpected conditions. {now}");

            Map incomplete = new();
            incomplete.weatherManager = new WeatherManager(incomplete)
            {
                curWeather = WeatherDefOf.Clear,
                lastWeather = WeatherDefOf.Clear,
            };
            ctx.Assert(!MapConditions.TryGet(incomplete, out _),
                "Weather alone must not make a partially initialized map queryable.");

            manager.curWeather = null;
            ctx.Assert(!MapConditions.TryGet(map, out _) && !MapConditions.TryGet(null, out _),
                "Conditions must be unavailable before the first weather or without a map.");
        }
        finally
        {
            (manager.curWeather, manager.lastWeather, manager.curWeatherAge) = (current, last, age);
        }
    }

    [When("I open the Local Weather settings")]
    public static async Task OpenSettings(PickleContext ctx)
    {
        Dialog_ModSettings dialog = new(LoadedModManager.ModHandles.Single(m => m is LocalWeatherMod));
        Find.WindowStack.Add(dialog);
        await ctx.WaitFrames(5);
        ctx.Assert(Find.WindowStack.IsOpen(dialog), "The settings window should stay open.");
    }

    [Then("the settings survive being saved and read back")]
    public static void CheckSettings(PickleContext ctx)
    {
        Mod mod = LoadedModManager.ModHandles.Single(m => m is LocalWeatherMod);
        try
        {
            Settings.SeasonalRain = Settings.ProtectDroughts = false;
            mod.WriteSettings();
            LocalWeatherSettings read = Read();
            ctx.Assert(read is { SeasonalRain: false, CoastalFog: true, ProtectLargeFires: true, ProtectDroughts: false },
                "Each switch should be saved on its own.");
        }
        finally
        {
            ResetSettings();
            mod.WriteSettings();
        }

        ctx.Assert(Read() is { SeasonalRain: true, CoastalFog: true, ProtectLargeFires: true, ProtectDroughts: true },
            "The defaults should be restored.");

        LocalWeatherSettings Read() =>
            LoadedModManager.ReadModSettings<LocalWeatherSettings>(mod.Content.FolderName, mod.GetType().Name);
    }

    /// <summary>Every weather's live odds must equal the untouched game's odds times the factor we report.</summary>
    private static void CheckOdds(PickleContext ctx, Map map, string stage, HashSet<string>? seenPositive = null)
    {
        List<WeatherOddsInspector.Row> rows = WeatherOddsInspector.Read(map);
        ctx.Assert(rows.Count == DefDatabase<WeatherDef>.DefCount, $"Expected a row per weather, got {rows.Count}.");
        foreach (WeatherOddsInspector.Row row in rows)
        {
            float control = Unpatched(map.weatherDecider, row.Weather);
            WeatherModifiers m = row.Modifiers;
            string name = row.Weather.defName;
            ctx.Assert(control > 0f ? row.Odds == control * m.WeatherFactor && row.Odds > 0f : row.Odds == control,
                $"{name} on {map.Tile}, {stage}: game {control}, live {row.Odds}, {m}");
            bool known = RainNames.Contains(name) || name == "Fog";
            ctx.Assert(known == (m.Reason != FactorReason.WeatherNotAdjusted) && (m.Reason == FactorReason.Applied) == (m.WeatherFactor != 1f),
                $"{name} on {map.Tile}, {stage} has an inconsistent reason. {m}");
            if (control > 0f)
                seenPositive?.Add(name);
        }
    }

    private static bool IsCoast(Map map) => TileClimateReader.TryGetTileClimate(map.Tile, out TileClimate climate) && climate.CoastalAnomaly < 0f;

    private static float Odds(Map map, WeatherDef weather) => (float)oddsMethod.Invoke(map.weatherDecider, [weather])!;

    private static WeatherDef Choose(Map map) => (WeatherDef)chooseMethod.Invoke(map.weatherDecider, null)!;

    private static WeatherModifiers Modifiers(PickleContext ctx, Map map, string weather) => Modifiers(ctx, map, WeatherDef.Named(weather));

    private static WeatherModifiers Modifiers(PickleContext ctx, Map map, WeatherDef weather)
    {
        ctx.Assert(WeatherOdds.TryGetModifiers(map, weather, out WeatherModifiers modifiers), $"Expected modifiers for {weather.defName}.");
        return modifiers;
    }

    private static float MonthMean(Map map, int month) => GenTemperature.AverageTemperatureAtTileForTwelfth(map.Tile, (Twelfth)month);

    private static void GoToWarmestMonth(Map map, int start) => GoToMonth(start, Enumerable.Range(0, 12).MaxBy(m => MonthMean(map, m)));

    private static void GoToColdestMonth(Map map, int start) => GoToMonth(start, Enumerable.Range(0, 12).MinBy(m => MonthMean(map, m)));

    // The middle of a month at least ten days on, because the game rules out storms in a colony's first eight days.
    private static void GoToMonth(int start, int month)
    {
        int offset = Find.TickManager.TicksAbs - Find.TickManager.TicksGame;
        int earliest = start + 10 * GenDate.TicksPerDay + offset;
        int target = month * GenDate.TicksPerTwelfth + GenDate.TicksPerTwelfth / 2;
        int wait = ((target - earliest) % GenDate.TicksPerYear + GenDate.TicksPerYear) % GenDate.TicksPerYear;
        SetTicks(earliest + wait - offset);
    }

    private static void SetTicks(int ticks)
    {
        Find.TickManager.DebugSetTicksGame(ticks);
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void ResetSettings() =>
        Settings.SeasonalRain = Settings.CoastalFog = Settings.ProtectLargeFires = Settings.ProtectDroughts = true;

    private static GameConditionDef TestCondition(bool preventRain) => new()
    {
        defName = "LocalWeatherTest_Condition",
        label = "test condition",
        preventRain = preventRain,
        displayOnUI = false,
    };

    private static GameCondition Register(Map map, GameCondition condition)
    {
        condition.Permanent = true;
        map.gameConditionManager.RegisterCondition(condition);
        return condition;
    }

    private static void Remove(Map map, GameCondition? condition)
    {
        if (condition != null && map.gameConditionManager.ActiveConditions.Contains(condition))
            map.gameConditionManager.OnConditionEnd(condition);
    }
}
