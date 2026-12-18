using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace LocalWeatherReleaseChecks;

// Compiled into both LocalWeather.Steps and LocalWeather.ConsumerSmoke.
// Must use only game, Pickle and BCL types so it runs cleanly when Local Weather is absent.
internal static class StormFixtureBaseline
{
    internal const string DevWorldSeed = "local-weather-11-dev";
    internal const float DevWorldCoverage = 0.5f;
    internal const string ConfirmWorldSeed = "local-weather-11-confirm";
    internal const float ConfirmWorldCoverage = 0.5f;
    internal const int WorldgenSeed = 5122;
    internal const int MapSize = 75;
    internal const int StepTicks = 250;
    internal const int WeatherSeedStart = 5122;
    internal const int WeatherSeedCount = 100;

    internal readonly record struct SiteSpec(string Code, string Name, int TileId);

    // Locked from deterministic discovery on local-weather-11-dev (50% coverage, all-dlcs).
    internal static readonly SiteSpec[] DevSites =
    [
        new("1", "afternoon_thunder", 177348),
        new("2", "rainy_season", 15617),
        new("3", "grey_windy_rain", 274818),
        new("4a", "snowy_windward_coast", 55673),
        new("4b", "cold_blizzard", 232147),
        new("5", "dry_thunder", 294167),
        new("6", "dust_storm", 13445),
        new("7", "typhoon", 3331),
        new("8", "settled_weather", 164709),
    ];

    internal static readonly string[] TrackedWeathers =
    [
        "Clear", "Fog", "Rain", "FoggyRain", "RainyThunderstorm", "DryThunderstorm",
        "SnowGentle", "SnowHard", "Overcast", "Windy", "Sandstorm", "Blizzard",
        "TorrentialRain", "GrayPall",
    ];

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly FieldInfo DurationField = typeof(WeatherDecider).GetField("curWeatherDuration", PrivateInstance)!;
    private static readonly FieldInfo RainCooldownField = typeof(WeatherDecider).GetField("ticksWhenRainAllowedAgain", PrivateInstance)!;
    private static readonly MethodInfo ChooseNextMethod = typeof(WeatherDecider).GetMethod("ChooseNextWeather", PrivateInstance)!;

    internal sealed record SiteBaseline(
        string Arm,
        string Profile,
        string WorldSeed,
        float Coverage,
        string Code,
        string Name,
        int TileId,
        string Biome,
        float Longitude,
        float Latitude,
        bool HasRiver,
        string[] Mutators,
        bool OdysseyActive,
        bool AnomalyActive,
        int AnomalyLevel,
        bool AmbientHorror,
        int YearCount,
        int StartAbsTick,
        int StepTicksValue,
        double[] PerYearRainShare,
        double[] PerYearSnowShare,
        double[] PerYearClearShare,
        double[] PerYearLongestNoPrecipHours,
        double[] PerYearLongestClearHours,
        double[] QuadrumRainShare,
        double[] QuadrumSnowShare,
        double[] QuadrumMeanTempC,
        Dictionary<string, long> WeatherTicks,
        Dictionary<string, int> WeatherStarts,
        int RainyThunderStarts,
        int AfternoonRainyThunderStarts,
        int DryThunderStarts,
        double MeanWeatherWindFactor,
        long ForcedOrInterruptedTicks);

    internal sealed record VisitedNpcSettlementCheck(
        int TileId,
        string Faction,
        string Biome,
        string CurWeather,
        int OtherUnloadedCount);

    internal static string RequireValidatedProfileTag(PickleContext ctx)
    {
        bool royalty = ModsConfig.RoyaltyActive;
        bool ideology = ModsConfig.IdeologyActive;
        bool biotech = ModsConfig.BiotechActive;
        bool anomaly = ModsConfig.AnomalyActive;
        bool odyssey = ModsConfig.OdysseyActive;
        if (!royalty && !ideology && !biotech && !anomaly && !odyssey)
            return "core";
        if (royalty && ideology && biotech && anomaly && odyssey)
            return "all-dlcs";
        ctx.Require(false,
            $"Unsupported DLC set for 11a-3 fixtures (Royalty={royalty}, Ideology={ideology}, Biotech={biotech}, Anomaly={anomaly}, Odyssey={odyssey}). Expected Core-only or all 5 DLCs.");
        return string.Empty;
    }

    internal static string FixturesDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "fixtures"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    internal static string SavesDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, "..", "..", "saves"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    internal static void WriteJson<T>(string fileName, T data)
    {
        string path = Path.Combine(FixturesDir(), fileName);
        File.WriteAllText(path, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static Dictionary<string, Map> OpenMaps(PickleContext ctx, SiteSpec[] sites)
    {
        ctx.Require(UnityData.IsInMainThread, "Open storm fixture maps on the game thread.");
        if (ModsConfig.AnomalyActive)
            ElapsedWeatherMatrix.ConfigureAnomaly(ctx);

        Dictionary<string, Map> maps = [];
        Rand.PushState(WorldgenSeed);
        try
        {
            foreach (SiteSpec site in sites)
            {
                PlanetTile tile = new(site.TileId);
                ctx.Require(tile.Valid && !tile.Tile.WaterCovered && tile.Tile.PrimaryBiome != null,
                    $"Expected {site.Code} ({site.Name}) tile {site.TileId} to be valid land with a biome.");
                Map? map = Current.Game.FindMap(tile);
                if (map == null)
                {
                    if (Find.WorldObjects.MapParentAt(tile) == null)
                        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                    map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                }
                ctx.Require(map.Size.x == MapSize && map.Size.z == MapSize &&
                    map.gameConditionManager.ActiveConditions.Count == 0,
                    $"Unexpected map size or active conditions at {site.Code} ({site.Name}).");
                maps.Add(site.Code, map);
            }
            ctx.Require(Find.World.gameConditionManager.ActiveConditions.Count == 0,
                "Expected an incident-free fixture world.");
            return maps;
        }
        finally
        {
            Rand.PopState();
        }
    }

    internal static SiteBaseline MeasureSite(
        PickleContext ctx,
        string arm,
        string profile,
        string worldSeed,
        float coverage,
        SiteSpec site,
        Map map)
    {
        ctx.Require(!map.fireWatcher.LargeFireDangerPresent, $"Large fire danger present on {site.Code}.");
        ctx.Require(map.gameConditionManager.ActiveConditions.Count == 0, $"Active conditions on {site.Code}.");

        var clock = Find.TickManager;
        var manager = map.weatherManager;
        var decider = map.weatherDecider;
        var original = (
            Tick: clock.TicksGame,
            manager.curWeather,
            manager.lastWeather,
            manager.curWeatherAge,
            Duration: DurationField.GetValue(decider),
            Cooldown: RainCooldownField.GetValue(decider));

        var location = Find.WorldGrid.LongLatOf(map.Tile);
        long localOffset = GenDate.LocalTicksOffsetFromLongitude(location.x);
        int yearStartAbs = GenDate.TicksPerYear - (int)localOffset;
        int burnInSteps = GenDate.TicksPerQuadrum / StepTicks;
        int yearSteps = GenDate.TicksPerYear / StepTicks;
        int totalSteps = burnInSteps + yearSteps;
        int absToGame = clock.TicksAbs - clock.TicksGame;
        int burnInGameStart = yearStartAbs - GenDate.TicksPerQuadrum - absToGame;
        ctx.Require(burnInGameStart >= 10 * GenDate.TicksPerDay,
            $"Burn-in start {burnInGameStart} is not past day 8 opening on {site.Code}.");

        try
        {
            var temperatures = Find.World.tileTemperatures;
            temperatures.ClearCaches();
            RainCooldownField.SetValue(decider, 0);

            float[] outdoor = new float[totalSteps];
            int[] quadrums = new int[yearSteps];
            int[] localHours = new int[yearSteps];
            double[] quadrumTempSum = new double[4];
            int[] quadrumTempCount = new int[4];

            for (int i = 0; i < totalSteps; i++)
            {
                int absTick = yearStartAbs - GenDate.TicksPerQuadrum + i * StepTicks;
                float temp = map.Biome.constantOutdoorTemperature ?? temperatures.OutdoorTemperatureAt(map.Tile, absTick);
                outdoor[i] = temp;
                if (i >= burnInSteps)
                {
                    int yi = i - burnInSteps;
                    int q = (int)GenDate.Quadrum(absTick, location.x);
                    quadrums[yi] = q;
                    localHours[yi] = GenDate.HourOfDay(absTick, location.x);
                    quadrumTempSum[q] += temp;
                    quadrumTempCount[q]++;
                }
            }

            double[] perYearRain = new double[WeatherSeedCount];
            double[] perYearSnow = new double[WeatherSeedCount];
            double[] perYearClear = new double[WeatherSeedCount];
            double[] perYearNoPrecip = new double[WeatherSeedCount];
            double[] perYearClearRun = new double[WeatherSeedCount];
            long[] qRain = new long[4];
            long[] qSnow = new long[4];
            long[] qTotal = new long[4];
            Dictionary<string, long> weatherTicks = [];
            Dictionary<string, int> weatherStarts = [];
            int rainyThunderStarts = 0;
            int afternoonRainyThunderStarts = 0;
            int dryThunderStarts = 0;
            double windFactorSum = 0.0;
            long totalMeasuredSteps = 0;
            double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

            for (int s = 0; s < WeatherSeedCount; s++)
            {
                int seed = WeatherSeedStart + s;
                using var _ = Rand.Block(seed);
                temperatures.ClearCaches();
                manager.curWeather = WeatherDefOf.Clear;
                manager.lastWeather = WeatherDefOf.Clear;
                manager.curWeatherAge = 0;

                int step = 0;
                long yRain = 0, ySnow = 0, yClear = 0;
                int curNoPrecip = 0, maxNoPrecip = 0;
                int curClear = 0, maxClear = 0;

                while (step < totalSteps)
                {
                    clock.DebugSetTicksGame(burnInGameStart + step * StepTicks);
                    temperatures.WorldComponentTick();
                    WeatherDef weather = (WeatherDef)ChooseNextMethod.Invoke(decider, null)!;
                    manager.lastWeather = manager.curWeather;
                    manager.curWeather = weather;
                    int duration = weather.durationRange.RandomInRange;
                    int began = step;

                    if (step >= burnInSteps)
                    {
                        weatherStarts[weather.defName] = weatherStarts.TryGetValue(weather.defName, out int c) ? c + 1 : 1;
                        if (weather.defName == "RainyThunderstorm")
                        {
                            rainyThunderStarts++;
                            int hr = localHours[step - burnInSteps];
                            if (hr >= 12 && hr <= 18)
                                afternoonRainyThunderStarts++;
                        }
                        else if (weather.defName == "DryThunderstorm")
                        {
                            dryThunderStarts++;
                        }
                    }

                    bool isSnow = weather.snowRate > 0f;
                    bool isLiquidRain = weather.rainRate > 0f && weather.snowRate <= 0f;
                    bool isClear = weather == WeatherDefOf.Clear;
                    bool isNoPrecip = weather.rainRate <= 0f && weather.snowRate <= 0f;

                    do
                    {
                        if (step >= burnInSteps)
                        {
                            int yi = step - burnInSteps;
                            int q = quadrums[yi];
                            qTotal[q] += StepTicks;
                            if (isSnow) { ySnow += StepTicks; qSnow[q] += StepTicks; }
                            else if (isLiquidRain) { yRain += StepTicks; qRain[q] += StepTicks; }
                            if (isClear) yClear += StepTicks;

                            weatherTicks[weather.defName] = weatherTicks.TryGetValue(weather.defName, out long wt) ? wt + StepTicks : StepTicks;
                            windFactorSum += weather.windSpeedFactor;
                            totalMeasuredSteps++;

                            if (isNoPrecip) { curNoPrecip++; if (curNoPrecip > maxNoPrecip) maxNoPrecip = curNoPrecip; }
                            else curNoPrecip = 0;

                            if (isClear) { curClear++; if (curClear > maxClear) maxClear = curClear; }
                            else curClear = 0;
                        }

                        step++;
                        manager.curWeatherAge = (step - began) * StepTicks;
                    }
                    while (step < totalSteps && manager.curWeatherAge <= duration &&
                        (manager.curWeatherAge <= (int)(duration * 0.25f) || weather.temperatureRange.Includes(outdoor[step])));
                }

                double yearTicks = yearSteps * (double)StepTicks;
                perYearRain[s] = yRain / yearTicks;
                perYearSnow[s] = ySnow / yearTicks;
                perYearClear[s] = yClear / yearTicks;
                perYearNoPrecip[s] = maxNoPrecip * hoursPerStep;
                perYearClearRun[s] = maxClear * hoursPerStep;
            }

            double[] qRainShare = new double[4];
            double[] qSnowShare = new double[4];
            double[] qMeanTemp = new double[4];
            for (int q = 0; q < 4; q++)
            {
                qRainShare[q] = qTotal[q] > 0 ? qRain[q] / (double)qTotal[q] : 0.0;
                qSnowShare[q] = qTotal[q] > 0 ? qSnow[q] / (double)qTotal[q] : 0.0;
                qMeanTemp[q] = quadrumTempCount[q] > 0 ? quadrumTempSum[q] / quadrumTempCount[q] : 0.0;
            }

            bool hasRiver = map.TileInfo is SurfaceTile st && !st.Rivers.NullOrEmpty();
            string[] mutators = map.TileInfo.Mutators.Select(m => m.defName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

            return new SiteBaseline(
                Arm: arm,
                Profile: profile,
                WorldSeed: worldSeed,
                Coverage: coverage,
                Code: site.Code,
                Name: site.Name,
                TileId: site.TileId,
                Biome: map.Biome.defName,
                Longitude: location.x,
                Latitude: location.y,
                HasRiver: hasRiver,
                Mutators: mutators,
                OdysseyActive: ModsConfig.OdysseyActive,
                AnomalyActive: ModsConfig.AnomalyActive,
                AnomalyLevel: ModsConfig.AnomalyActive ? (Find.Anomaly?.HighestLevelReached ?? 0) : 0,
                AmbientHorror: ModsConfig.AnomalyActive && (Find.Anomaly?.AmbientHorrorMode ?? false),
                YearCount: WeatherSeedCount,
                StartAbsTick: yearStartAbs,
                StepTicksValue: StepTicks,
                PerYearRainShare: perYearRain,
                PerYearSnowShare: perYearSnow,
                PerYearClearShare: perYearClear,
                PerYearLongestNoPrecipHours: perYearNoPrecip,
                PerYearLongestClearHours: perYearClearRun,
                QuadrumRainShare: qRainShare,
                QuadrumSnowShare: qSnowShare,
                QuadrumMeanTempC: qMeanTemp,
                WeatherTicks: weatherTicks,
                WeatherStarts: weatherStarts,
                RainyThunderStarts: rainyThunderStarts,
                AfternoonRainyThunderStarts: afternoonRainyThunderStarts,
                DryThunderStarts: dryThunderStarts,
                MeanWeatherWindFactor: totalMeasuredSteps > 0 ? windFactorSum / totalMeasuredSteps : 0.0,
                ForcedOrInterruptedTicks: 0);
        }
        finally
        {
            manager.curWeather = original.curWeather;
            manager.lastWeather = original.lastWeather;
            manager.curWeatherAge = original.curWeatherAge;
            DurationField.SetValue(decider, original.Duration);
            RainCooldownField.SetValue(decider, original.Cooldown);
            clock.DebugSetTicksGame(original.Tick);
            Find.World.tileTemperatures.ClearCaches();
        }
    }

    internal static VisitedNpcSettlementCheck CheckVisitedNpcSettlement(PickleContext ctx)
    {
        PlanetLayer surface = Find.WorldGrid.Surface;
        List<Settlement> npc = Find.WorldObjects.Settlements
            .Where(s => s.Faction != null && !s.Faction.IsPlayer && s.Tile.Layer == surface && !s.Tile.Tile.WaterCovered)
            .OrderBy(s => s.Tile.tileId)
            .ToList();
        ctx.Require(npc.Count >= 2, $"Expected at least 2 NPC settlements, found {npc.Count}.");
        ctx.Assert(npc.All(s => Current.Game.FindMap(s.Tile) == null),
            "Expected all NPC settlements to be unloaded before visiting.");

        Settlement target = npc[0];
        Map visited = GetOrGenerateMapUtility.GetOrGenerateMap(target.Tile, new IntVec3(MapSize, 1, MapSize), null);
        ctx.Assert(visited.weatherManager.curWeather != null, "Visited NPC settlement map has no active weather.");
        int otherUnloaded = npc.Skip(1).Count(s => Current.Game.FindMap(s.Tile) == null);
        ctx.Assert(otherUnloaded == npc.Count - 1, "Unloaded NPC settlements unexpectedly generated maps.");

        Log.Message($"[Storm fixtures] visited NPC settlement tile={target.Tile.tileId} faction={target.Faction.Name} " +
            $"biome={visited.Biome.defName} weather={visited.weatherManager.curWeather!.defName} otherUnloaded={otherUnloaded}");

        return new VisitedNpcSettlementCheck(
            TileId: target.Tile.tileId,
            Faction: target.Faction.Name,
            Biome: visited.Biome.defName,
            CurWeather: visited.weatherManager.curWeather!.defName,
            OtherUnloadedCount: otherUnloaded);
    }
}
