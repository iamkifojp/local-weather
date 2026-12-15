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

// Compiled into both harnesses. This file uses only game and Pickle types, including in the absent process.
internal static class ElapsedWeatherMatrix
{
    internal const string WorldSeed = "local-weather-parity-beta";
    internal const int WorldgenSeed = 5122;
    internal const int StartGameTick = 10 * GenDate.TicksPerDay;
    private const int MapSize = 75;
    private const int StepTicks = 250;
    private const double HoursPerStep = StepTicks / (double)GenDate.TicksPerHour;
    private const int FirstWeatherSeed = 5122;
    private const int WarmSiteSeedCount = 200;
    private const int OtherSiteSeedCount = 100;

    // Preserve the six tiles used in the original Task 09 run so both processes sample exactly the same sites.
    internal static readonly (string Name, int TileId, string Biome)[] Sites =
    [
        ("tropical_monsoon", 53393, "TropicalRainforest"),
        ("non_monsoon_control", 39151, "TropicalRainforest"),
        ("southern_monsoon", 65731, "TemperateForest"),
        ("cold_coast", 10428, "TemperateForest"),
        ("desert_coast", 8689, "Desert"),
        ("mixed_snow_rain", 94487, "Desert"),
    ];

    internal static readonly (string Name, int TileId, string Biome)[] QuadrumSites =
    [
        .. Sites,
        ("wet_900", 79912, "TemperateForest"),
        ("wet_1200", 13726, "TemperateForest"),
        ("wet_1600", 99466, "TemperateForest"),
        ("wet_2000", 91324, "TemperateForest"),
        ("mild_1100", 62884, "TemperateForest"),
    ];

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly FieldInfo durationField = typeof(WeatherDecider).GetField("curWeatherDuration", PrivateInstance)!;
    private static readonly FieldInfo rainCooldownField = typeof(WeatherDecider).GetField("ticksWhenRainAllowedAgain", PrivateInstance)!;
    private static readonly MethodInfo chooseNext = typeof(WeatherDecider).GetMethod("ChooseNextWeather", PrivateInstance)!;

    internal static PlanetTile FirstTile => new(Sites[0].TileId);

    internal static void ConfigureAnomaly(PickleContext ctx)
    {
        bool ambient = Environment.GetEnvironmentVariable("LW_AMBIENT") == "1";
        Find.Storyteller.difficulty.AnomalyPlaystyleDef = ambient
            ? AnomalyPlaystyleDefOf.AmbientHorror : AnomalyPlaystyleDefOf.Standard;
        ctx.Require(Find.Anomaly.HighestLevelReached == 0 && Find.Anomaly.AmbientHorrorMode == ambient,
            "Expected a fresh Anomaly game with the requested playstyle");
    }

    internal static Dictionary<string, Map> OpenMaps(PickleContext ctx, bool quadrumStudy = false)
    {
        if (quadrumStudy && ModsConfig.AnomalyActive)
            ConfigureAnomaly(ctx);
        Dictionary<string, Map> maps = [];
        Rand.PushState(WorldgenSeed);
        try
        {
            foreach (var (name, id, biome) in quadrumStudy ? QuadrumSites : Sites)
            {
                PlanetTile tile = new(id);
                // Odyssey can replace the Core biome on the same surface tile. Keep the ID
                // fixed and compare the actual biome between paired runs in each DLC profile.
                ctx.Require(tile.Valid && !tile.Tile.WaterCovered && tile.Tile.PrimaryBiome != null &&
                    ((quadrumStudy && ModsConfig.OdysseyActive) || tile.Tile.PrimaryBiome.defName == biome),
                    $"Expected {WorldSeed} tile {id} ({name}) to be land with a valid biome (Core: {biome}).");
                Map? map = Current.Game.FindMap(tile);
                if (map == null)
                {
                    if (Find.WorldObjects.MapParentAt(tile) == null)
                        SettleUtility.AddNewHome(tile, Faction.OfPlayer);
                    map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(MapSize, 1, MapSize), null);
                }
                ctx.Require(map.Size.x == MapSize && map.Size.z == MapSize &&
                    map.gameConditionManager.ActiveConditions.Count == 0, $"Unexpected map size or conditions at {name}.");
                maps.Add(name, map);
            }
            ctx.Require(Find.World.gameConditionManager.ActiveConditions.Count == 0, "Expected an incident-free matrix world.");
            return maps;
        }
        finally
        {
            Rand.PopState();
        }
    }

    internal static List<Row> Measure(string preset, Dictionary<string, Map> maps)
    {
        List<Row> rows = [];
        foreach (var (name, map) in maps)
        {
            int count = name is "tropical_monsoon" or "southern_monsoon" ? WarmSiteSeedCount : OtherSiteSeedCount;
            for (int seed = FirstWeatherSeed; seed < FirstWeatherSeed + count; seed++)
                Sample(rows, preset, name, map, seed);
        }
        return rows;
    }

    // Separate from the historical half-year gate, which keeps its original seeds and rain definition.
    internal sealed record QuadrumRow(string Preset, string Site, int Tile, string Biome, float Longitude,
        float Latitude, bool Odyssey, int Seed, int StartAbsTick, int[] TotalTicks, int[] RainTicks, int[] SnowTicks,
        int[] HalfTicks, int[] HalfRainTicks, int[] HalfSnowTicks);

    internal static List<QuadrumRow> MeasureQuadrums(string preset, Dictionary<string, Map> maps)
    {
        List<QuadrumRow> rows = [];
        foreach (var (site, map) in maps)
        {
            var clock = Find.TickManager;
            var manager = map.weatherManager;
            var decider = map.weatherDecider;
            var original = (clock.TicksGame, manager.curWeather, manager.curWeatherAge, Cooldown: rainCooldownField.GetValue(decider));
            var location = Find.WorldGrid.LongLatOf(map.Tile);
            const int steps = 5 * GenDate.TicksPerYear / StepTicks;
            try
            {
                clock.DebugSetTicksGame(StartGameTick);
                // Align the sampling grid with every local quadrum boundary.
                int firstTick = StartGameTick + (StepTicks - clock.TicksAbs % StepTicks) % StepTicks;
                clock.DebugSetTicksGame(firstTick);
                int start = clock.TicksAbs;
                var temperatures = Find.World.tileTemperatures;
                temperatures.ClearCaches();
                rainCooldownField.SetValue(decider, 0);
                // Incident-free temperatures and calendar boundaries are identical across seeds.
                float[] outdoor = new float[steps];
                int[] quadrums = new int[steps], halves = new int[steps];
                for (int i = 0; i < steps; i++)
                {
                    int tick = start + i * StepTicks;
                    outdoor[i] = map.Biome.constantOutdoorTemperature ?? temperatures.OutdoorTemperatureAt(map.Tile, tick);
                    // Use the game phase independently of the estimator's twelfth indexes.
                    halves[i] = GenTemperature.OffsetFromSeasonCycle(tick + StepTicks / 2, map.Tile) > 0 ? 0 : 1;
                    quadrums[i] = (int)GenDate.Quadrum(tick, location.x);
                }

                int pall = 0;
                for (int seed = 967100; seed < 967300; seed++)
                {
                    using var state = Rand.Block(seed);
                    temperatures.ClearCaches();
                    manager.curWeather = WeatherDefOf.Clear;
                    int[] total = new int[4], rain = new int[4], snow = new int[4];
                    int[] half = new int[2], halfRain = new int[2], halfSnow = new int[2];
                    int step = 0;
                    while (step < steps)
                    {
                        clock.DebugSetTicksGame(firstTick + step * StepTicks);
                        temperatures.WorldComponentTick();
                        var weather = (WeatherDef)chooseNext.Invoke(decider, null)!;
                        if (weather.defName == "GrayPall") pall++;
                        manager.curWeather = weather;
                        int duration = weather.durationRange.RandomInRange;
                        int began = step;
                        do
                        {
                            int h = halves[step];
                            half[h] += StepTicks;
                            if (weather.snowRate > 0) halfSnow[h] += StepTicks;
                            else if (weather.rainRate > 0) halfRain[h] += StepTicks;
                            int q = quadrums[step++];
                            total[q] += StepTicks;
                            if (weather.snowRate > 0) snow[q] += StepTicks;
                            else if (weather.rainRate > 0) rain[q] += StepTicks;
                            manager.curWeatherAge = (step - began) * StepTicks;
                        }
                        while (step < steps && manager.curWeatherAge <= duration &&
                            (manager.curWeatherAge <= (int)(duration * 0.25f) || weather.temperatureRange.Includes(outdoor[step])));
                    }
                    rows.Add(new(preset, site, map.Tile.tileId, map.Biome.defName, location.x, location.y,
                        ModsConfig.OdysseyActive, seed, start, total, rain, snow, half, halfRain, halfSnow));
                }
                if (ModsConfig.AnomalyActive)
                    Log.Message($"[Quadrums] {preset} {site} ambient={Find.Anomaly.AmbientHorrorMode} GrayPall={pall}");
            }
            finally
            {
                manager.curWeather = original.curWeather;
                manager.curWeatherAge = original.curWeatherAge;
                rainCooldownField.SetValue(decider, original.Cooldown);
                clock.DebugSetTicksGame(original.TicksGame);
                Find.World.tileTemperatures.ClearCaches();
            }
        }
        return rows;
    }

    internal static void WriteReport<T>(string fileName, List<T> rows) =>
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, fileName),
            JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));

    private static void Sample(List<Row> rows, string preset, string site, Map map, int seed)
    {
        var ticks = Find.TickManager;
        WeatherManager manager = map.weatherManager;
        WeatherDecider decider = map.weatherDecider;
        var original = (Tick: ticks.TicksGame, manager.curWeather, manager.lastWeather, manager.curWeatherAge,
            Duration: durationField.GetValue(decider), RainCooldown: rainCooldownField.GetValue(decider));

        Rand.PushState(seed);
        try
        {
            ticks.DebugSetTicksGame(StartGameTick);
            int startAbsTick = ticks.TicksAbs;
            Find.World.tileTemperatures.ClearCaches();
            rainCooldownField.SetValue(decider, 0);
            // All configurations start with the same previous weather. Each uses the same RNG stream.
            manager.curWeather = WeatherDefOf.Clear;
            WeatherDef initial = (WeatherDef)chooseNext.Invoke(decider, null)!;
            manager.lastWeather = manager.curWeather = initial;
            manager.curWeatherAge = 0;
            durationField.SetValue(decider, initial.durationRange.RandomInRange);

            var coordinates = Find.WorldGrid.LongLatOf(map.Tile);
            float amplitude = Math.Abs(GenTemperature.SeasonalShiftAmplitudeAt(map.Tile));
            var allYears = new Span();
            var year = new Span();
            const int stepsPerYear = GenDate.TicksPerYear / StepTicks;
            for (int step = 0; step < 5 * stepsPerYear; step++)
            {
                ticks.DebugSetTicksGame(StartGameTick + step * StepTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                bool summer = float.IsFinite(amplitude) && amplitude >= 0.1f &&
                    GenTemperature.OffsetFromSeasonCycle(ticks.TicksAbs, map.Tile) >= 0f;
                WeatherDef weather = manager.curWeather;
                allYears.Observe(summer, map, weather);
                year.Observe(summer, map, weather);

                ticks.DebugSetTicksGame(StartGameTick + (step + 1) * StepTicks);
                Find.World.tileTemperatures.WorldComponentTick();
                manager.curWeatherAge += StepTicks;
                int duration = (int)durationField.GetValue(decider)!;
                if (map.fireWatcher.LargeFireDangerPresent ||
                    !weather.temperatureRange.Includes(map.mapTemperature.OutdoorTemp) ||
                    (ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging))
                    duration = (int)(duration * 0.25f);

                if (manager.curWeatherAge > duration)
                {
                    WeatherDef next = (WeatherDef)chooseNext.Invoke(decider, null)!;
                    manager.lastWeather = weather;
                    manager.curWeather = next;
                    manager.curWeatherAge = 0;
                    durationField.SetValue(decider, next.durationRange.RandomInRange);
                }

                if ((step + 1) % stepsPerYear == 0)
                {
                    int yearNumber = (step + 1) / stepsPerYear;
                    AddRow(yearNumber, year);
                    year = new Span();
                }
            }

            AddRow(0, allYears);
            return;

            void AddRow(int yearNumber, Span span) => rows.Add(new Row(
                preset, site, map.Tile.tileId, map.Biome.defName, coordinates.x, coordinates.y, WorldSeed, WorldgenSeed,
                seed, StartGameTick, startAbsTick, initial.defName, yearNumber,
                span.RainPct, span.Summer.RainPct, span.Winter.RainPct, span.Summer.Hours, span.Winter.Hours,
                span.LongestDrySteps * HoursPerStep, span.Summer.LongestDrySteps * HoursPerStep,
                span.Winter.LongestDrySteps * HoursPerStep, span.FogSteps * HoursPerStep,
                span.Summer.FogSteps * HoursPerStep, span.Winter.FogSteps * HoursPerStep,
                span.SnowSteps * HoursPerStep, span.StormSteps * HoursPerStep,
                span.RainRateHours, span.SnowRateHours, span.DaylightSteps * HoursPerStep, span.Starts));
        }
        finally
        {
            Rand.PopState();
            manager.curWeather = original.curWeather;
            manager.lastWeather = original.lastWeather;
            manager.curWeatherAge = original.curWeatherAge;
            durationField.SetValue(decider, original.Duration);
            rainCooldownField.SetValue(decider, original.RainCooldown);
            ticks.DebugSetTicksGame(original.Tick);
            Find.World.tileTemperatures.ClearCaches();
        }
    }

    private sealed class Season
    {
        internal int Steps, RainSteps, FogSteps, DrySteps, LongestDrySteps;
        internal double Hours => Steps * HoursPerStep;
        internal double? RainPct => Steps == 0 ? null : 100.0 * RainSteps / Steps;
    }

    private sealed class Span
    {
        internal readonly Season Summer = new();
        internal readonly Season Winter = new();
        internal int FogSteps => Summer.FogSteps + Winter.FogSteps;
        internal int LongestDrySteps, SnowSteps, StormSteps, DaylightSteps;
        internal double RainRateHours, SnowRateHours;
        internal readonly SortedDictionary<string, int> Starts = new(StringComparer.Ordinal);
        internal double RainPct => 100.0 * (Summer.RainSteps + Winter.RainSteps) / (Summer.Steps + Winter.Steps);
        private int drySteps;
        private bool? previousSummer;
        private WeatherDef? previousWeather;

        internal void Observe(bool summer, Map map, WeatherDef weather)
        {
            if (previousSummer != summer)
                (summer ? Summer : Winter).DrySteps = 0;
            previousSummer = summer;
            Season season = summer ? Summer : Winter;
            season.Steps++;
            if (previousWeather != weather || map.weatherManager.curWeatherAge == 0)
                Starts[weather.defName] = Starts.GetValueOrDefault(weather.defName) + 1;
            previousWeather = weather;

            if (weather.defName is "Rain" or "FoggyRain" or "RainyThunderstorm")
            {
                season.RainSteps++;
                season.DrySteps = drySteps = 0;
            }
            else
            {
                season.LongestDrySteps = Math.Max(season.LongestDrySteps, ++season.DrySteps);
                LongestDrySteps = Math.Max(LongestDrySteps, ++drySteps);
            }
            if (weather.defName == "Fog")
                season.FogSteps++;
            if (weather.snowRate > 0f)
                SnowSteps++;
            if (weather.defName is "RainyThunderstorm" or "DryThunderstorm")
                StormSteps++;

            RainRateHours += map.weatherManager.RainRate * HoursPerStep;
            SnowRateHours += map.weatherManager.SnowRate * HoursPerStep;
            if (GenCelestial.CelestialSunGlow(map.Tile, GenTicks.TicksAbs) > 0.5f)
                DaylightSteps++;
        }
    }

    // Year 0 aggregates all five elapsed years. Year 1 doubles as the 60-day smoke measurement.
    internal sealed record Row(
        string Preset, string Site, int Tile, string Biome, float Longitude, float Latitude, string World,
        int WorldgenSeed, int WeatherSeed, int StartGameTick, int StartAbsTick, string InitialWeather, int ElapsedYear,
        double RainPct, double? SummerRainPct, double? WinterRainPct, double SummerHours, double WinterHours,
        double LongestDryHours, double SummerLongestDryHours, double WinterLongestDryHours, double FogHours,
        double SummerFogHours, double WinterFogHours, double SnowHours, double StormHours,
        double RainRateHours, double SnowRateHours, double DaylightHours, SortedDictionary<string, int> Starts)
    {
        public double? SeparationPoints => SummerRainPct - WinterRainPct;
    }
}
