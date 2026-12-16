using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Profile;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class DailyTemperatureSteps
{
    private const string Seed = "local-weather-parity-beta";
    private const int MapSize = 75;
    private const int Hour = GenDate.TicksPerHour;
    private const int FirstStudyYear = GenDate.DefaultStartingYear + 1;
    private const int StudyYears = 2;
    private const int HoursPerYear = GenDate.TicksPerYear / Hour;
    private const int ForestSample = 150;
    private const float LargestShift = 1.05f + 1e-4f;

    private static readonly MethodInfo offsetMethod = AccessTools.DeclaredMethod(typeof(GenTemperature), "OffsetFromSunCycle");
    private static readonly MethodInfo oddsMethod = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality");
    private static readonly MethodInfo setActive = AccessTools.PropertySetter(typeof(TemperatureSwingPatch), nameof(TemperatureSwingPatch.IsActive));
    private static readonly Dictionary<string, PlanetTile> sites = [];
    private static readonly List<PlanetTile> forests = [];
    private static bool unpatchedReady;

    private static LocalWeatherSettings Settings => LocalWeatherMod.Settings;

    /// <summary>A copy of the game's own method with no patches from any mod. This is the control.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Unpatched(int absTick, PlanetTile tile) => throw new NotSupportedException("Replaced by Harmony.");

    [Given("a colony on a damp temperate coast and a map in a dry interior", TimeoutSeconds = 170)]
    public static async Task StartColony(PickleContext ctx)
    {
        if (!unpatchedReady)
        {
            new Harmony("iamkifojp.planetsmithlocalweather.tests").CreateReversePatcher(offsetMethod,
                new HarmonyMethod(typeof(DailyTemperatureSteps), nameof(Unpatched))).Patch(HarmonyReversePatchType.Original);
            unpatchedReady = true;
        }

        Settings.DailyTemperature = true;
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        Game? previous = Current.Game;
        var previousSettings = PlanetsmithWorldParameters.Pending;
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
                SelectSites();
                Find.GameInitData.startingTile = sites["temperate coast"];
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

        PlanetTile interior = sites["dry interior"];
        SettleUtility.AddNewHome(interior, Faction.OfPlayer);
        GetOrGenerateMapUtility.GetOrGenerateMap(interior, new IntVec3(MapSize, 1, MapSize), null);
        ctx.Require(Find.Maps.Count == 2, $"Expected two maps, found {Find.Maps.Count}.");
    }

    private static void SelectSites()
    {
        sites.Clear();
        forests.Clear();
        List<(PlanetTile Tile, Tile Data, TileClimate Climate, float Factor)> land = [];
        PlanetLayer surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            PlanetTile tile = new(i);
            if (!surface.Tiles[i].WaterCovered && TileFinder.IsValidTileForNewSettlement(tile) &&
                TileClimateReader.TryGetTileClimate(tile, out TileClimate climate))
                land.Add((tile, surface.Tiles[i], climate, TemperatureSwing.TileFactor(tile, out _)));
        }

        foreach (var group in land.GroupBy(t => t.Data.PrimaryBiome.defName).Prepend(land.GroupBy(_ => "All land").Single()))
        {
            float[] sorted = [.. group.Select(t => t.Factor).OrderBy(f => f)];
            Log.Message($"[Local Weather test] factor {group.Key}: n={sorted.Length} p10={At(0.1f):F3} p50={At(0.5f):F3} p90={At(0.9f):F3} " +
                $"at minimum {sorted.Count(f => f <= WeatherTuning.Balanced.MinimumSwingFactor) * 100f / sorted.Length:F0}% " +
                $"at maximum {sorted.Count(f => f >= WeatherTuning.Balanced.MaximumSwingFactor) * 100f / sorted.Length:F0}%");
            float At(float share) => sorted[(int)(share * (sorted.Length - 1))];
        }

        var forest = land.Where(t => t.Data.PrimaryBiome == BiomeDefOf.TemperateForest).ToList();
        sites["temperate coast"] = forest.OrderBy(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
        sites["temperate interior"] = forest.OrderByDescending(t => t.Factor).ThenBy(t => Math.Abs(t.Data.temperature - 12f)).First().Tile;
        sites["frost margin"] = forest.OrderBy(t => t.Data.temperature).First().Tile;
        sites["cold interior"] = land.Where(t => t.Data.PrimaryBiome.defName == "BorealForest")
            .OrderByDescending(t => t.Factor).ThenBy(t => t.Data.temperature).First().Tile;
        sites["dry interior"] = land.Where(t => t.Data.PrimaryBiome == BiomeDefOf.Desert)
            .OrderByDescending(t => t.Climate.Continentality).ThenBy(t => t.Climate.AridityRatio).First().Tile;
        foreach (int i in Enumerable.Range(0, Math.Min(ForestSample, forest.Count)))
            forests.Add(forest[(int)((long)i * (forest.Count - 1) / (Math.Min(ForestSample, forest.Count) - 1))].Tile);

        foreach (var (name, tile) in sites)
        {
            var t = land.Single(l => l.Tile == tile);
            Vector2 place = Find.WorldGrid.LongLatOf(tile);
            Log.Message($"[Local Weather test] site {name}: tile {tile.tileId} ({place.x:F2}°, {place.y:F2}°) {t.Data.PrimaryBiome.defName} " +
                $"mean={t.Data.temperature:F1}°C inland={t.Climate.Continentality:F2} aridity={t.Climate.AridityRatio:F2} factor={t.Factor:F3}");
        }
    }

    [Then("each tile's day and night offset is the game's own times its factor", TimeoutSeconds = 30)]
    public static void CheckOffsets(PickleContext ctx)
    {
        ctx.Assert(TemperatureSwingPatch.IsActive, "The temperature hook should be on.");
        Settings.DailyTemperature = true;
        bool sawLess = false, sawMore = false;
        foreach (PlanetTile tile in sites.Values.Concat(forests))
        {
            SwingModifier swing = TemperatureSwing.ForTile(tile);
            ctx.Assert(swing.Factor >= WeatherTuning.Balanced.MinimumSwingFactor && swing.Factor <= WeatherTuning.Balanced.MaximumSwingFactor &&
                (swing.Reason == FactorReason.Applied) == (swing.Factor != 1f), $"Unexpected factor on {tile}: {swing}");
            sawLess |= swing.Factor < 1f;
            sawMore |= swing.Factor > 1f;
            float live = 0f, control = 0f;
            for (int hour = 0; hour < 24; hour++)
            {
                int tick = 17 * GenDate.TicksPerDay + hour * Hour;
                float own = Unpatched(tick, tile), now = GenTemperature.OffsetFromSunCycle(tick, tile);
                ctx.Assert(now == own * swing.Factor && Math.Abs(now - own) <= LargestShift, $"{tile} hour {hour}: game {own}, live {now}, {swing}");
                live += now;
                control += own;
            }
            ctx.Assert(Math.Abs(live - control) / 24f < 0.001f, $"{tile} daily mean moved from {control / 24f} to {live / 24f}.");
        }
        ctx.Assert(sawLess && sawMore, "The fixture should cover both smaller and larger swings.");

        ctx.Assert(GenTemperature.OffsetFromSunCycle(Hour, PlanetTile.Invalid) == Unpatched(Hour, PlanetTile.Invalid),
            "The game's invalid-tile sentinel should keep its original offset.");
        // Vanilla can reject bad indexes and missing layer IDs before the postfix runs.
        foreach (PlanetTile bad in new[] { PlanetTile.Invalid, new PlanetTile(Find.WorldGrid.Surface.TilesCount), new PlanetTile(5, 987654) })
            ctx.Assert(TemperatureSwing.ForTile(bad) is { Factor: 1f, Reason: FactorReason.ClimateUnavailable }, $"{bad} should be neutral.");
        int otherLayers = 0;
        foreach (PlanetLayer layer in Find.WorldGrid.PlanetLayers.Values.Where(l => !l.IsRootSurface))
        {
            PlanetTile tile = new(0, layer);
            otherLayers++;
            ctx.Assert(TemperatureSwing.ForTile(tile).Factor == 1f && GenTemperature.OffsetFromSunCycle(Hour, tile) == Unpatched(Hour, tile),
                $"{layer} should keep the game's offset.");
        }
        ctx.Assert(otherLayers > 0 || !ModsConfig.OdysseyActive, "Odyssey worlds should have another layer to check.");
        Log.Message($"[Local Weather test] offsets checked on {sites.Count + forests.Count} tiles and {otherLayers} other layers");
    }

    [Then("missing and malformed swing inputs preserve the original solar offset")]
    public static void CheckSwingInputs(PickleContext ctx)
    {
        PlanetTile tile = sites["dry interior"];
        int id = tile.tileId;
        float[] inland = PlanetsmithClimateCache.Continentality!;
        float[] aridity = PlanetsmithClimateCache.AridityIndex!;
        float[] winter = PlanetsmithClimateCache.WinterMinimumTemperature!;
        float oldInland = inland[id], oldAridity = aridity[id], oldWinter = winter[id];
        var setAridity = AccessTools.PropertySetter(typeof(PlanetsmithClimateCache), nameof(PlanetsmithClimateCache.AridityIndex));
        int tick = ColdestTick(tile, 0) + GenTicks.TicksAbs - Find.TickManager.TicksGame;
        float vanilla = Unpatched(tick, tile);
        SwingModifier original = TemperatureSwing.ForTile(tile);
        ctx.Require(original.Reason == FactorReason.Applied && vanilla != 0f, "Expected a nonzero solar offset and an active swing.");
        try
        {
            foreach (float bad in new[] { GenerationContext.UNSET_SEASONAL_TEMPERATURE, float.NaN, float.PositiveInfinity })
            {
                inland[id] = bad;
                AssertNeutral("continentality");
                inland[id] = oldInland;
                aridity[id] = bad;
                AssertNeutral("aridity");
                aridity[id] = oldAridity;
            }

            setAridity.Invoke(null, [null]);
            AssertNeutral("missing aridity array");
            setAridity.Invoke(null, [new float[1]]);
            AssertNeutral("wrong-sized aridity array");
            setAridity.Invoke(null, [aridity]);

            winter[id] = GenerationContext.UNSET_SEASONAL_TEMPERATURE;
            ctx.Assert(TemperatureSwing.ForTile(tile) == original, "An unset seasonal field should be independent of the swing.");
            inland[id] = 0.5f;
            aridity[id] = 3f;
            ctx.Assert(TemperatureSwing.ForTile(tile).Factor ==
                TemperatureTendency.DailySwingFactor(0.5f, 0.8f, 1f, 0.85f, 1.15f),
                "A saturated aridity value should be valid and give no dry-air boost.");
        }
        finally
        {
            setAridity.Invoke(null, [aridity]);
            inland[id] = oldInland;
            aridity[id] = oldAridity;
            winter[id] = oldWinter;
        }

        void AssertNeutral(string input)
        {
            // Since fa066c6 the Terrain line says the climate is unavailable instead of disappearing.
            ctx.Assert(TileWeatherReadout.TryFormat(tile, tile.Tile, out string line, out _) &&
                line == "LocalWeather_TerrainLine".Translate("LocalWeather_ClimateUnavailable".Translate()).ToString(),
                $"Missing {input} should show the unavailable Terrain line.");
            ctx.Assert(TemperatureSwing.ForTile(tile) is { Factor: 1f, Reason: FactorReason.ClimateUnavailable } &&
                GenTemperature.OffsetFromSunCycle(tick, tile) == vanilla, $"{input} should fall back to the game's original solar offset.");
        }
    }

    [Then("averages, yearly extremes and the growing period stay the same", TimeoutSeconds = 30)]
    public static void CheckAverages(PickleContext ctx)
    {
        foreach (PlanetTile tile in sites.Values.Concat(forests))
        {
            string[] on = Describe(tile, true), off = Describe(tile, false);
            ctx.Assert(on.SequenceEqual(off), $"{tile} changed from {string.Join(" ", off)} to {string.Join(" ", on)}.");
        }
        Settings.DailyTemperature = true;

        static string[] Describe(PlanetTile tile, bool enabled)
        {
            Settings.DailyTemperature = enabled;
            Find.World.tileTemperatures.ClearCaches();
            return
            [
                .. Enumerable.Range(0, 12).Select(m => GenTemperature.AverageTemperatureAtTileForTwelfth(tile, (Twelfth)m).ToString("R")),
                .. Enumerable.Range(0, 12).Select(m => Find.World.tileTemperatures.AverageTemperatureForTwelfth(tile, (Twelfth)m).ToString("R")),
                GenTemperature.MinTemperatureAtTile(tile).ToString("R"), GenTemperature.MaxTemperatureAtTile(tile).ToString("R"),
                Find.World.tileTemperatures.GetSeasonalTemp(tile).ToString("R"), Zone_Growing.GrowingQuadrumsDescription(tile),
            ];
        }
    }

    [Then("turning local day and night temperatures off restores the game's offsets")]
    public static void CheckOff(PickleContext ctx)
    {
        Mod mod = LoadedModManager.ModHandles.Single(m => m is LocalWeatherMod);
        bool saved = LoadedModManager.ReadModSettings<LocalWeatherSettings>(mod.Content.FolderName, mod.GetType().Name).DailyTemperature;
        ctx.Assert(new LocalWeatherSettings().DailyTemperature, "The feature should be on by default.");
        try
        {
            Settings.DailyTemperature = false;
            foreach (PlanetTile tile in sites.Values.Concat(forests))
            {
                ctx.Assert(TemperatureSwing.ForTile(tile) is { Factor: 1f, Reason: FactorReason.FeatureOff }, $"{tile} should report the switch is off.");
                for (int hour = 0; hour < 24; hour++)
                    ctx.Assert(GenTemperature.OffsetFromSunCycle(hour * Hour, tile) == Unpatched(hour * Hour, tile), $"{tile} hour {hour} should match the game.");
            }
            CheckSaved(false);
            Settings.DailyTemperature = true;
            CheckSaved(true);
        }
        finally
        {
            Settings.DailyTemperature = saved;
            mod.WriteSettings();
            Settings.DailyTemperature = true;
        }

        void CheckSaved(bool value)
        {
            mod.WriteSettings();
            LocalWeatherSettings read = LoadedModManager.ReadModSettings<LocalWeatherSettings>(mod.Content.FolderName, mod.GetType().Name);
            ctx.Assert(read.DailyTemperature == value && read is { SeasonalRain: true, CoastalFog: true }, $"The switch should be saved as {value} on its own.");
        }
    }

    private sealed record Crop(string Name, ThingDef Def)
    {
        internal double Growth;
        internal int SowHours;
    }

    private sealed class Study
    {
        internal readonly Crop[] Crops = [.. new[] { "Plant_Rice", "Plant_Potato", "Plant_Corn" }.Select(n => new Crop(n, ThingDef.Named(n)))];
        internal float Lowest = float.MaxValue, Highest = float.MinValue;
        internal readonly int[] WarmMonthColdRiskHours = new int[12];
        internal int BelowFreezing, ColdRiskHours, WarmMonthFrostHours, ColdExposure, HotExposure;
        internal double HeatingDegreeHours;
    }

    /// <summary>
    /// One local year of the game's hourly outdoor temperatures, turned into growth with its own curves.
    /// Crops rest before 06:00 and after about 19:12, as in Plant.Resting.
    /// </summary>
    private static Study Run(PlanetTile tile, int localYear, bool enabled)
    {
        Settings.DailyTemperature = enabled;
        float longitude = Find.WorldGrid.LongLatOf(tile).x;
        float[] months = [.. Enumerable.Range(0, 12).Select(m => GenTemperature.AverageTemperatureAtTileForTwelfth(tile, (Twelfth)m))];
        Study study = new();
        int start = (localYear - GenDate.DefaultStartingYear) * GenDate.TicksPerYear -
            (int)GenDate.LocalTicksOffsetFromLongitude(longitude);
        for (int hour = 0; hour < HoursPerYear; hour++)
        {
            int tick = start + hour * Hour;
            float temperature = Find.World.tileTemperatures.OutdoorTemperatureAt(tile, tick);
            int month = (int)GenDate.Twelfth(tick, longitude);
            bool warmMonth = months[month] >= 6f;
            study.Lowest = Math.Min(study.Lowest, temperature);
            study.Highest = Math.Max(study.Highest, temperature);
            study.BelowFreezing += temperature < 0f ? 1 : 0;
            study.WarmMonthFrostHours += temperature < 0f && warmMonth ? 1 : 0;
            if (temperature < -10f)
            {
                // This counts exposure to the warm end of the crops' seeded cold-damage range.
                study.ColdRiskHours++;
                if (warmMonth)
                    study.WarmMonthColdRiskHours[month]++;
            }
            // Safe range of an unclothed human: comfortable 16–26 °C, plus the game's 10 °C margin.
            study.ColdExposure += temperature < 6f ? 1 : 0;
            study.HotExposure += temperature > 36f ? 1 : 0;
            study.HeatingDegreeHours += Math.Max(0f, 21f - temperature);

            float day = GenDate.DayPercent(tick, longitude);
            float glow = day is < 0.25f or > 0.8f ? 0f : GenCelestial.CelestialSunGlow(tile, tick);
            foreach (Crop crop in study.Crops)
            {
                crop.SowHours += temperature > crop.Def.plant.minGrowthTemperature && temperature < crop.Def.plant.maxGrowthTemperature ? 1 : 0;
                if (glow > 0f)
                    crop.Growth += PlantUtility.GrowthRateFactorFor_Temperature(crop.Def, temperature) * PlantUtility.GrowthRateFactorFor_Light(crop.Def, glow);
            }
        }
        Settings.DailyTemperature = true;
        return study;
    }

    [Then("near freezing the game's own thresholds control rain and snow")]
    public static void CheckFreezingWeather(PickleContext ctx)
    {
        Map map = Find.Maps.Single(m => m.Tile == sites["temperate coast"]);
        WeatherManager manager = map.weatherManager;
        int start = Find.TickManager.TicksGame;
        int absOffset = GenTicks.TicksAbs - start;
        bool temperature = Settings.DailyTemperature, rain = Settings.SeasonalRain, fog = Settings.CoastalFog;
        WeatherDef originalWeather = manager.curWeather, originalLast = manager.lastWeather;
        int originalAge = manager.curWeatherAge;
        Rand.PushState(5122);
        try
        {
            Settings.SeasonalRain = Settings.CoastalFog = false;
            foreach (WeatherDef weather in new[] { WeatherDef.Named("Rain"), WeatherDef.Named("SnowGentle") })
            {
                int crossing = -1;
                for (int tick = start; tick < start + GenDate.TicksPerYear; tick += Hour)
                {
                    Settings.DailyTemperature = false;
                    float off = Find.World.tileTemperatures.OutdoorTemperatureAt(map.Tile, tick + absOffset);
                    Settings.DailyTemperature = true;
                    float on = Find.World.tileTemperatures.OutdoorTemperatureAt(map.Tile, tick + absOffset);
                    if (weather.temperatureRange.Includes(off) != weather.temperatureRange.Includes(on))
                    {
                        crossing = tick;
                        break;
                    }
                }

                ctx.Require(crossing >= 0, $"Expected the solar offset to cross {weather.defName}'s temperature threshold.");
                foreach (bool enabled in new[] { false, true })
                {
                    Set(crossing, enabled);
                    float outdoor = map.mapTemperature.OutdoorTemp;
                    bool eligible = weather.temperatureRange.Includes(outdoor);
                    var decider = new WeatherDecider(map);
                    manager.curWeather = manager.lastWeather = WeatherDefOf.Clear;
                    float weight = (float)oddsMethod.Invoke(decider, [weather])!;
                    ctx.Assert((weight > 0f) == eligible, $"{weather.defName} at {outdoor:F2} °C has weight {weight}.");

                    // A new decider allows 10,000 ticks, shortened to 2,500 when the temperature is out of range.
                    manager.curWeather = manager.lastWeather = weather;
                    manager.curWeatherAge = 3000;
                    decider.WeatherDeciderTick();
                    ctx.Assert(eligible ? manager.curWeatherAge == 3000 : manager.curWeatherAge == 0,
                        $"{weather.defName} at {outdoor:F2} °C should follow vanilla's duration rule.");
                    Log.Message($"[Local Weather test] {weather.defName}, temperature {(enabled ? "on" : "off")}: {outdoor:F2} °C, weight {weight:F3}, age {manager.curWeatherAge}");
                }
            }
        }
        finally
        {
            manager.curWeather = originalWeather;
            manager.lastWeather = originalLast;
            manager.curWeatherAge = originalAge;
            manager.ResetSkyTargetLerpCache();
            Settings.SeasonalRain = rain;
            Settings.CoastalFog = fog;
            Set(start, temperature);
            Rand.PopState();
        }
    }

    [Then("temperate farms stay within the acceptance limits", TimeoutSeconds = 120)]
    public static void CheckFarms(PickleContext ctx)
    {
        PlanetTile[] tiles = [.. forests.Append(sites["temperate coast"]).Append(sites["temperate interior"]).Append(sites["frost margin"]).Distinct()];
        for (int year = FirstStudyYear; year < FirstStudyYear + StudyYears; year++)
        {
            List<float> growth = [], sow = [];
            int increases = 0;
            foreach (PlanetTile tile in tiles)
            {
                Study off = Run(tile, year, false), on = Run(tile, year, true);
                for (int month = 0; month < on.WarmMonthColdRiskHours.Length; month++)
                {
                    int delta = on.WarmMonthColdRiskHours[month] - off.WarmMonthColdRiskHours[month];
                    if (delta > 0)
                        increases++;
                    ctx.Assert(delta <= 0, $"{tile} in year {year}, twelfth {month + 1}, gained {delta} hours of cold risk below −10 °C.");
                }

                for (int i = 0; i < off.Crops.Length; i++)
                {
                    Crop control = off.Crops[i], changed = on.Crops[i];
                    ctx.Require(control.Growth > 0 && control.SowHours > 0, $"{control.Name} should grow on {tile} in {year}.");
                    float g = (float)(changed.Growth / control.Growth - 1) * 100f;
                    float s = (changed.SowHours / (float)control.SowHours - 1f) * 100f;
                    growth.Add(g);
                    sow.Add(s);
                    ctx.Assert(Math.Abs(g) <= 5f && Math.Abs(s) <= 5f,
                        $"{tile} {control.Name} in {year}: growth {g:F2}%, sowable hours {s:F2}%.");
                }
            }

            Log.Message($"[Local Weather test] farms on {tiles.Length} temperate forest tiles in local year {year}: " +
                $"growth {growth.Min():F2}% to {growth.Max():F2}%, sowable hours {sow.Min():F2}% to {sow.Max():F2}%, " +
                $"{increases} tile-months with increased cold risk in warm months");
        }
    }

    [Then("I log hourly extremes for the named sites", TimeoutSeconds = 30)]
    public static void LogSites(PickleContext ctx)
    {
        foreach (var (name, tile) in sites)
        {
            for (int year = FirstStudyYear; year < FirstStudyYear + StudyYears; year++)
            {
                foreach (bool enabled in new[] { false, true })
                {
                    Study s = Run(tile, year, enabled);
                    Log.Message($"[Local Weather test] {name} {year} {(enabled ? "on " : "off")}: low {s.Lowest:F1} high {s.Highest:F1} °C, hours below 0 {s.BelowFreezing} " +
                        $"(warm months {s.WarmMonthFrostHours}), below -10 {s.ColdRiskHours} (warm months {s.WarmMonthColdRiskHours.Sum()}), " +
                        $"unsafe cold {s.ColdExposure}, unsafe heat {s.HotExposure}, heating {s.HeatingDegreeHours:F0} degree-hours, " +
                        string.Join(", ", s.Crops.Select(c => $"{c.Name[6..]} growth {c.Growth:F0} sow {c.SowHours}")));
                }
            }
        }
    }

    [Then("maps and plants feel the local swing and caravans away from maps do not")]
    public static void CheckMapAndCaravan(PickleContext ctx)
    {
        int start = Find.TickManager.TicksGame;
        Plant? plant = null;
        Caravan? caravan = null;
        try
        {
            foreach (Map map in Find.Maps)
            {
                ctx.Assert(TemperatureSwing.TryGetModifier(map, out SwingModifier swing) && swing.Reason == FactorReason.Applied, $"{map.Tile} should have a local swing. {swing}");
                int coldest = ColdestTick(map.Tile, start);
                float off = OutdoorAt(map, coldest, false), on = OutdoorAt(map, coldest, true);
                float own = Unpatched(Find.TickManager.TicksAbs, map.Tile);
                ctx.Assert(Math.Abs(on - off - own * (swing.Factor - 1f)) < 0.001f && Math.Abs(on - off) > 0.1f, $"{map.Tile} night: {off} to {on}, {swing}");

                IntVec3 cell = map.AllCells.First(c => c.InBounds(map) && !c.Roofed(map) && c.Standable(map) && c.GetPlant(map) == null &&
                    c.GetRoom(map)?.UsesOutdoorTemperature == true);
                plant = (Plant)GenSpawn.Spawn(ThingDef.Named("Plant_Potato"), cell, map);
                ctx.Assert(plant.AmbientTemperature == on && plant.GrowthRateFactor_Temperature ==
                    PlantUtility.GrowthRateFactorFor_Temperature(plant.def, on), $"The plant should feel {on}, got {plant.AmbientTemperature}.");
                plant.Destroy();
                plant = null;
                Log.Message($"[Local Weather test] map {map.Tile} coldest hour of a day: {off:F2} to {on:F2} °C");

                bool isPocket = map.info.isPocketMap;
                map.info.isPocketMap = true;
                try
                {
                    ctx.Assert(TemperatureSwing.TryGetModifier(map, out swing) && swing is { Factor: 1f, Reason: FactorReason.PocketMap }, $"Pocket maps should be neutral. {swing}");
                }
                finally
                {
                    map.info.isPocketMap = isPocket;
                }
            }

            PlanetTile away = sites["temperate interior"];
            ctx.Require(Current.Game.FindMap(away) == null, "The caravan's tile should have no map.");
            Pawn pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            caravan = CaravanMaker.MakeCaravan([pawn], Faction.OfPlayer, away, true);
            int night = ColdestTick(away, start);
            ctx.Assert(TemperatureSwing.ForTile(away).Reason == FactorReason.Applied, "The caravan's tile should have a local swing to ignore.");
            foreach (bool enabled in new[] { false, true })
            {
                Set(night, enabled);
                ctx.Assert(pawn.AmbientTemperature == GenTemperature.GetTemperatureFromSeasonAtTile(Find.TickManager.TicksAbs, away),
                    $"A caravan should keep its normal temperature with the feature {(enabled ? "on" : "off")}, got {pawn.AmbientTemperature}.");
            }
            Map home = Find.Maps[0];
            caravan.Tile = home.Tile;
            float outdoors = OutdoorAt(home, night, true);
            ctx.Assert(pawn.AmbientTemperature == outdoors, $"A caravan at the colony should feel {outdoors}, got {pawn.AmbientTemperature}.");
        }
        finally
        {
            plant?.Destroy();
            caravan?.Destroy();
            Set(start, true);
        }

        static float OutdoorAt(Map map, int ticks, bool enabled)
        {
            Set(ticks, enabled);
            // Rooms keep their temperature between updates. The game refreshes them this way every 120 ticks.
            foreach (Room room in map.regionGrid.AllRooms)
                room.TempTracker.EqualizeTemperature();
            return map.mapTemperature.OutdoorTemp;
        }
    }

    [Then("an Odyssey pocket map keeps its fixed outdoor temperature", TimeoutSeconds = 45)]
    public static void CheckPocketMap(PickleContext ctx)
    {
        if (!ModsConfig.OdysseyActive)
            return;

        Map surface = Find.Maps.Single(m => m.Tile == sites["temperate coast"]);
        IntVec3 entrance = surface.AllCells.First(cell =>
            CellRect.CenteredOn(cell, 1).All(c => c.InBounds(surface) && c.Standable(surface) && !c.Roofed(surface)));
        var hatch = (AncientHatch)GenSpawn.Spawn(ThingDef.Named("AncientHatch"), entrance, surface);
        MapGeneratorDef generator = hatch.def.portal.pocketMapGenerator;
        bool original = Settings.DailyTemperature;
        Map? pocket = null;
        try
        {
            pocket = hatch.GetOtherMap();
            ctx.Assert(pocket.IsPocketMap && pocket.PocketMapParent.sourceMap == surface && !pocket.Tile.Valid,
                "A vanilla Odyssey pocket should link back to the surface map through its parent and have an invalid tile.");
            foreach (bool enabled in new[] { false, true })
            {
                Settings.DailyTemperature = enabled;
                ctx.Assert(pocket.mapTemperature.OutdoorTemp == generator.pocketMapProperties.temperature &&
                    TemperatureSwing.TryGetModifier(pocket, out SwingModifier swing) &&
                    swing is { Factor: 1f, Reason: FactorReason.PocketMap },
                    "The pocket should use its generator's fixed temperature with the setting on or off.");
            }
            Log.Message($"[Local Weather test] Odyssey pocket {pocket.Tile}: {pocket.mapTemperature.OutdoorTemp:F1} °C with either setting");
        }
        finally
        {
            Settings.DailyTemperature = original;
            if (pocket != null)
                PocketMapUtility.DestroyPocketMap(pocket);
            hatch.DeSpawn();
        }
    }

    [Then("reading the offset draws no random numbers and allocates nothing", TimeoutSeconds = 30)]
    public static void CheckCost(PickleContext ctx)
    {
        const int calls = 200000;
        PlanetTile tile = sites["dry interior"];
        float total = 0f;
        Loop(live: true);
        Loop(live: false);
        Rand.PushState(5122);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        double live = Loop(live: true);
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        int next = Rand.Int;
        Rand.PopState();
        Rand.PushState(5122);
        int untouched = Rand.Int;
        Rand.PopState();
        double control = Loop(live: false);
        ctx.Assert(next == untouched, "The random state should not move.");
        ctx.Assert(bytes == 0, $"{calls} reads allocated {bytes} bytes.");
        Log.Message($"[Local Weather test] offset read: game {control:F0} ns, with Local Weather {live:F0} ns, {bytes} bytes over {calls} reads ({total:F0})");

        double Loop(bool live)
        {
            long began = Stopwatch.GetTimestamp();
            for (int i = 0; i < calls; i++)
                total += live ? GenTemperature.OffsetFromSunCycle(i, tile) : Unpatched(i, tile);
            return Stopwatch.GetElapsedTime(began).TotalNanoseconds / calls;
        }
    }

    [Then("the Terrain tab describes the swing only where it is noticeable")]
    public static void CheckTerrainText(PickleContext ctx)
    {
        ctx.Assert(Text("dry interior", out string more, out string moreTip) && moreTip == "LocalWeather_SwingLargerTip".Translate(), $"Unexpected interior text {more}.");
        ctx.Assert(Text("temperate coast", out string less, out string lessTip) && lessTip == "LocalWeather_SwingSmallerTip".Translate(), $"Unexpected coast text {less}.");
        Log.Message($"[Local Weather test] Terrain tab: interior {more}, coast {less}");
        PlanetTile plain = forests.FirstOrDefault(t => Math.Abs(TemperatureSwing.ForTile(t).Factor - 1f) < 0.05f, PlanetTile.Invalid);
        ctx.Require(plain.Valid, "The fixture should include a tile with a nearly normal swing.");
        ctx.Assert(!TileWeatherReadout.TryFormatSwing(plain, plain.Tile, out _, out _), $"{plain} should have no swing line.");
        Settings.DailyTemperature = false;
        try
        {
            ctx.Assert(!Text("dry interior", out _, out _), "The line should go when the feature is off.");
        }
        finally
        {
            Settings.DailyTemperature = true;
        }

        static bool Text(string site, out string value, out string tip) =>
            TileWeatherReadout.TryFormatSwing(sites[site], sites[site].Tile, out value, out tip);
    }

    [Then("a failure inside the temperature hook falls back to the game's offsets")]
    public static void CheckFailure(PickleContext ctx)
    {
        Harmony harmony = new("iamkifojp.planetsmithlocalweather.tests.failure");
        MethodInfo reader = AccessTools.DeclaredMethod(typeof(TileClimateReader), nameof(TileClimateReader.TryGetSwingInputs));
        PlanetTile tile = sites["dry interior"];
        try
        {
            harmony.Patch(reader, prefix: new HarmonyMethod(typeof(DailyTemperatureSteps), nameof(Throw)));
            for (int hour = 0; hour < 24; hour++)
                ctx.Assert(GenTemperature.OffsetFromSunCycle(hour * Hour, tile) == Unpatched(hour * Hour, tile), "The game's own offset should apply.");
            ctx.Assert(!TemperatureSwingPatch.IsActive && WeatherOddsPatch.IsActive, "Only the temperature hook should switch itself off.");
            harmony.UnpatchAll(harmony.Id);
            ctx.Assert(TemperatureSwing.ForTile(tile) is { Factor: 1f, Reason: FactorReason.HookInactive }, "The tile should report that the hook is off.");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            setActive.Invoke(null, [true]);
        }
    }

    private static void Throw() => throw new InvalidOperationException("Injected by the Local Weather test.");

    [When("I inspect the dry interior on the world map", TimeoutSeconds = 30)]
    public static Task InspectInterior(PickleContext ctx) => Inspect(ctx, "dry interior");

    [When("I inspect the damp coast on the world map", TimeoutSeconds = 30)]
    public static Task InspectCoast(PickleContext ctx) => Inspect(ctx, "temperate coast");

    private static async Task Inspect(PickleContext ctx, string site)
    {
        foreach (Dialog_NodeTree dialog in Find.WindowStack.Windows.OfType<Dialog_NodeTree>().ToList())
            dialog.Close(doCloseSound: false);
        PlanetTile tile = sites[site];
        CameraJumper.TryShowWorld();
        await ctx.WaitUntil(() => WorldRendererUtility.WorldSelected && Find.WorldInterface.everReset, 10f);
        Find.WorldSelector.ClearSelection();
        Find.WorldSelector.SelectedLayer = tile.Layer;
        Find.WorldSelector.SelectedTile = tile;
        Find.WorldInterface.inspectPane.OpenTabType = typeof(WITab_Terrain);
        Find.WorldCameraDriver.JumpTo(tile);
        await ctx.WaitUntil(() => Find.WindowStack.IsOpen<WorldInspectPane>(), 10f);
        await ctx.WaitFrames(4);
    }

    [When("I leave the world map", TimeoutSeconds = 30)]
    public static async Task LeaveWorld(PickleContext ctx)
    {
        CameraJumper.TryHideWorld();
        await ctx.WaitFrames(4);
    }

    private static int ColdestTick(PlanetTile tile, int start) => Enumerable.Range(0, 24).Select(h => start + h * Hour)
        .MinBy(t => Unpatched(t + Find.TickManager.TicksAbs - Find.TickManager.TicksGame, tile));

    private static void Set(int ticks, bool enabled)
    {
        Settings.DailyTemperature = enabled;
        Find.TickManager.DebugSetTicksGame(ticks);
        Find.World.tileTemperatures.ClearCaches();
    }
}
