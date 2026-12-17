using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using Verse.Noise;
using Verse.Profile;

namespace LocalWeatherConsumer;

/// <summary>Task 10e: separate Absent vs Present (API-only, Off, Gentle, Balanced, Realistic, Extreme) controls.</summary>
[PickleSteps]
public static class WindAbsent10eSteps
{
    private const int WorldgenSeed = 5122;
    private const int MapSize = 75;
    private const int StepTicks = 250;
    private const int IntervalsPerYear = 14400;
    private const float TurbineCap = 1.5f;
    private const float LowOutputThreshold = 0.15f;
    private const string NamingHarmonyId = "iamkifojp.localweather.consumer.naming10e";

    private static readonly string[] FreshSeeds =
    [
        "local-weather-10e-balance-01",
        "local-weather-10e-balance-02",
        "local-weather-10e-balance-03",
    ];

    private static readonly string[] KeyArchetypes = ["doldrums", "sea_facing_coast", "strong_monsoon"];

    private static readonly FieldInfo WindNoiseField = AccessTools.Field(typeof(WindManager), "windNoise")!;
    private static readonly FieldInfo WeatherDurationField = AccessTools.Field(typeof(WeatherDecider), "curWeatherDuration")!;
    private static readonly FieldInfo RainCooldownField = AccessTools.Field(typeof(WeatherDecider), "ticksWhenRainAllowedAgain")!;

    private static Harmony? namingHarmony;
    private static (FieldInfo Field, object? Value)[]? lwSettingsBefore;

    private static bool LocalWeatherLoaded =>
        ModLister.GetActiveModWithIdentifier("iamkifojp.planetsmithlocalweather") != null;

    private static Type? FindType(string fullName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type? t = asm.GetType(fullName, throwOnError: false);
            if (t != null) return t;
        }
        return null;
    }

    private static bool SuppressNaming(ref bool __result)
    {
        __result = false;
        return false;
    }

    [BeforeScenario("@wind-10e-controls")]
    public static void BeforeScenario()
    {
        var method = AccessTools.Method(typeof(NamePlayerFactionAndSettlementUtility), "CanNameAnythingNow");
        if (method != null)
        {
            namingHarmony = new Harmony(NamingHarmonyId);
            namingHarmony.Patch(method, prefix: new HarmonyMethod(typeof(WindAbsent10eSteps), nameof(SuppressNaming)));
        }
        if (LocalWeatherLoaded)
        {
            object? settings = GetLwSettings();
            if (settings != null)
            {
                var fields = settings.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                lwSettingsBefore = fields.Select(f => (f, f.GetValue(settings))).ToArray();
            }
            SetLwStrength(0f);
        }
    }

    [AfterScenario("@wind-10e-controls")]
    public static void AfterScenario()
    {
        namingHarmony?.UnpatchAll(NamingHarmonyId);
        namingHarmony = null;
        if (LocalWeatherLoaded)
        {
            SetLwStrength(0f);
            object? settings = GetLwSettings();
            if (settings != null && lwSettingsBefore != null)
            {
                foreach (var (field, value) in lwSettingsBefore)
                    field.SetValue(settings, value);
            }
        }
    }

    private static object? GetLwSettings() =>
        FindType("PlanetsmithLocalWeather.LocalWeatherMod")?
            .GetProperty("Settings", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?
            .GetValue(null);

    private static void SetLwStrength(float k) =>
        FindType("PlanetsmithLocalWeather.TileWindFactor")?
            .GetProperty("Strength", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?
            .SetValue(null, k);

    private static float GetLwActiveStrength() =>
        (float)(FindType("PlanetsmithLocalWeather.TileWindFactor")?
            .GetProperty("ActiveStrength", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?
            .GetValue(null) ?? 0f);

    private static void ApplyLwPreset(string presetName)
    {
        object? settings = GetLwSettings();
        Type? presetEnum = FindType("PlanetsmithLocalWeather.WeatherPreset");
        if (settings == null || presetEnum == null)
            throw new InvalidOperationException("Could not resolve LocalWeather settings/preset via reflection.");
        object presetVal = Enum.Parse(presetEnum, presetName);
        settings.GetType().GetMethod("ApplyPreset", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(settings, [presetVal]);
    }

    private static object? PushDefaultPlanetsmithPending()
    {
        Type? paramType = FindType("Planetsmith.PlanetsmithWorldParameters");
        Type? settingsType = FindType("Planetsmith.PlanetsmithWorldSettings");
        PropertyInfo? pendingProp = paramType?.GetProperty("Pending", BindingFlags.Public | BindingFlags.Static);
        if (pendingProp == null || settingsType == null) return null;
        object? prev = pendingProp.GetValue(null);
        pendingProp.SetValue(null, Activator.CreateInstance(settingsType));
        return prev;
    }

    private static void PopPlanetsmithPending(object? prev)
    {
        Type? paramType = FindType("Planetsmith.PlanetsmithWorldParameters");
        paramType?.GetProperty("Pending", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prev);
    }

    private static string OutputDir()
    {
        string dir = Path.GetFullPath(Path.Combine(GenFilePaths.SaveDataFolderPath, ".."));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed record FixtureRef(string Archetype, int TileId, float Longitude, float Latitude);

    private static List<FixtureRef> LoadKeyFixtures(string seed)
    {
        string path = Path.Combine(OutputDir(), $"fixtures-{seed}.json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Expected frozen 10e fixtures at {path}. Run @wind-10e-balance first.");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var list = new List<FixtureRef>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            string arch = el.GetProperty("Archetype").GetString()!;
            if (!KeyArchetypes.Contains(arch)) continue;
            list.Add(new FixtureRef(arch, el.GetProperty("TileId").GetInt32(),
                el.GetProperty("Longitude").GetSingle(), el.GetProperty("Latitude").GetSingle()));
        }
        if (list.Count != KeyArchetypes.Length)
            throw new InvalidOperationException($"Expected {KeyArchetypes.Length} key fixtures in {path}, got {list.Count}.");
        return list;
    }

    private static async Task StartWorldOnTile(PickleContext ctx, string seed, int tileId)
    {
        Game? prevGame = Current.Game;
        object? prevPs = PushDefaultPlanetsmithPending();
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);

        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(WorldgenSeed);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game
                {
                    InitData = new GameInitData(),
                    Scenario = ScenarioDefOf.Crashlanded.scenario,
                };
                Find.Scenario.PreConfigure();
                Find.GameInitData.ResetWorldRelatedMapInitData();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                Current.Game.World = WorldGenerator.GenerateWorld(0.3f, seed, OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                Find.GameInitData.startingTile = new PlanetTile(tileId, Find.WorldGrid.Surface);
                Find.GameInitData.mapSize = MapSize;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally
            {
                Rand.PopState();
                PopPlanetsmithPending(prevPs);
            }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);

        await ctx.WaitUntil(() => Current.Game != null && !ReferenceEquals(Current.Game, prevGame) &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 180f);
        await ctx.WaitTicks(2);
    }

    private static void InstallExplicitNoise(WindManager wm, int variant)
    {
        int actualSeed = variant ^ Find.World.info.Seed;
        ModuleBase alt = new Perlin(4e-5, 2.0, 0.5, 4, actualSeed, QualityMode.Medium);
        alt = new ScaleBias(1.5, 0.5, alt);
        alt = new Clamp(0.04, 2.0, alt);
        WindNoiseField.SetValue(wm, alt);
    }

    private static (double AnnualWh, double[] QWh, double LowOutPct, double CapPct, double MeanWind) MeasureYear(
        Map map, float lon, float ratedPower, int baseStartTick, bool liveWeather)
    {
        var wm = map.weatherManager;
        var wd = map.weatherDecider;
        var wind = map.windManager;
        int savedTick = Find.TickManager.TicksGame;
        var savedCur = wm.curWeather;
        var savedLast = wm.lastWeather;
        int savedAge = wm.curWeatherAge;
        int savedDur = (int)WeatherDurationField.GetValue(wd)!;
        int savedCooldown = (int)RainCooldownField.GetValue(wd)!;

        int absDelta = GenTicks.TicksAbs - savedTick;
        double totalWh = 0;
        var qWh = new double[4];
        int low = 0, cap = 0;
        double sumW = 0;
        double hoursPerStep = StepTicks / (double)GenDate.TicksPerHour;

        Rand.PushState(WorldgenSeed);
        try
        {
            Find.World.tileTemperatures.ClearCaches();
            RainCooldownField.SetValue(wd, 0);
            wm.curWeather = wm.lastWeather = WeatherDefOf.Clear;
            wm.curWeatherAge = liveWeather ? 0 : 10000;
            WeatherDurationField.SetValue(wd, 10000);

            for (int i = 0; i < IntervalsPerYear; i++)
            {
                int gameTick = baseStartTick + i * StepTicks;
                int absTick = gameTick + absDelta;
                Find.TickManager.DebugSetTicksGame(gameTick);
                if (liveWeather)
                    Find.World.tileTemperatures.WorldComponentTick();
                wind.WindManagerTick();
                float s = wind.WindSpeed;
                float u = Math.Min(s, TurbineCap);
                double wh = ratedPower * u * hoursPerStep;
                totalWh += wh;
                qWh[(int)GenDate.Quadrum(absTick, lon)] += wh;
                if (u < LowOutputThreshold) low++;
                if (s >= TurbineCap) cap++;
                sumW += s;

                if (liveWeather)
                {
                    wm.curWeatherAge += StepTicks;
                    wd.WeatherDeciderTick();
                }
            }
        }
        finally
        {
            Rand.PopState();
            Find.TickManager.DebugSetTicksGame(savedTick);
            wm.curWeather = savedCur;
            wm.lastWeather = savedLast;
            wm.curWeatherAge = savedAge;
            WeatherDurationField.SetValue(wd, savedDur);
            RainCooldownField.SetValue(wd, savedCooldown);
            Find.World.tileTemperatures.ClearCaches();
            wind.WindManagerTick();
        }
        return (totalWh, qWh, 100.0 * low / IntervalsPerYear, 100.0 * cap / IntervalsPerYear, sumW / IntervalsPerYear);
    }

    [Then("I measure 10e wind controls with Local Weather absent", TimeoutSeconds = 900)]
    public static async Task MeasureAbsent(PickleContext ctx)
    {
        ctx.Require(!LocalWeatherLoaded, "Local Weather must be absent for @wind-10e-absent.");
        await MeasureControls(ctx, present: false);
    }

    [Then("I measure 10e wind controls with Local Weather present", TimeoutSeconds = 900)]
    public static async Task MeasurePresent(PickleContext ctx)
    {
        ctx.Require(LocalWeatherLoaded, "Local Weather must be present for @wind-10e-present-controls.");
        bool active = FindType("PlanetsmithLocalWeather.WindSpeedPatch")?
            .GetProperty("IsActive", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?
            .GetValue(null) is true;
        ctx.Require(active, "WindSpeedPatch must be active.");
        await MeasureControls(ctx, present: true);
    }

    private static async Task MeasureControls(PickleContext ctx, bool present)
    {
        float ratedPower = -DefDatabase<ThingDef>.GetNamed("WindTurbine").GetCompProperties<CompProperties_Power>().PowerConsumption;
        var csv = new StringBuilder();
        csv.AppendLine("profile,seed,archetype,tileId,weatherMode,noiseVariant,arm,strength,annualWh,q0Wh,q1Wh,q2Wh,q3Wh,lowOutPct,capPct,meanWind");

        foreach (string seed in FreshSeeds)
        {
            var fixtures = LoadKeyFixtures(seed);
            await StartWorldOnTile(ctx, seed, fixtures[0].TileId);

            foreach (var fx in fixtures)
            {
                PlanetTile pt = new(fx.TileId, Find.WorldGrid.Surface);
                Map map = Current.Game.FindMap(pt);
                bool spawned = false;
                if (map == null)
                {
                    if (Find.WorldObjects.MapParentAt(pt) == null)
                        SettleUtility.AddNewHome(pt, Faction.OfPlayer);
                    map = GetOrGenerateMapUtility.GetOrGenerateMap(pt, new IntVec3(MapSize, 1, MapSize), null);
                    spawned = true;
                }

                int baseStart = 10 * GenDate.TicksPerDay;
                var savedNoise = (ModuleBase?)WindNoiseField.GetValue(map.windManager);
                try
                {
                    if (!present)
                    {
                        foreach (int nv in new[] { 101, 0 })
                        {
                            if (nv == 0) WindNoiseField.SetValue(map.windManager, savedNoise);
                            else InstallExplicitNoise(map.windManager, nv);
                            foreach (bool liveW in new[] { false, true })
                            {
                                var m = MeasureYear(map, fx.Longitude, ratedPower, baseStart, liveW);
                                ctx.Assert(m.AnnualWh > 0, $"Zero absent energy on {seed}/{fx.Archetype}");
                                csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                    "absent,{0},{1},{2},{3},{4},absent,0.00,{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F4},{11:F4},{12:F6}",
                                    seed, fx.Archetype, fx.TileId, liveW ? "live_weather" : "fixed_clear", nv,
                                    m.AnnualWh, m.QWh[0], m.QWh[1], m.QWh[2], m.QWh[3], m.LowOutPct, m.CapPct, m.MeanWind));
                            }
                        }
                    }
                    else
                    {
                        var arms = new (string Name, string Preset, float ReqK, float RepK, bool RunDefaultNoise)[]
                        {
                            ("api_only", "ApiOnly", 0.30f, 0.00f, true),
                            ("off", "Balanced", 0.00f, 0.00f, true),
                            ("gentle", "Gentle", 0.05f, 0.05f, false),
                            ("balanced", "Balanced", 0.10f, 0.10f, true),
                            ("realistic", "Realistic", 0.20f, 0.20f, false),
                            ("extreme", "Extreme", 0.30f, 0.30f, true),
                        };

                        foreach (var (armName, preset, reqK, repK, runDef) in arms)
                        {
                            ApplyLwPreset(preset);
                            SetLwStrength(reqK);
                            if (armName == "api_only")
                                ctx.Assert(GetLwActiveStrength() == 0f, "API-only must force ActiveStrength == 0.");

                            InstallExplicitNoise(map.windManager, 101);
                            var mClear = MeasureYear(map, fx.Longitude, ratedPower, baseStart, false);
                            var mLive = MeasureYear(map, fx.Longitude, ratedPower, baseStart, true);
                            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                "present,{0},{1},{2},fixed_clear,101,{3},{4:F2},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F4},{11:F4},{12:F6}",
                                seed, fx.Archetype, fx.TileId, armName, repK,
                                mClear.AnnualWh, mClear.QWh[0], mClear.QWh[1], mClear.QWh[2], mClear.QWh[3], mClear.LowOutPct, mClear.CapPct, mClear.MeanWind));
                            csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                "present,{0},{1},{2},live_weather_own_preset,101,{3},{4:F2},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F4},{11:F4},{12:F6}",
                                seed, fx.Archetype, fx.TileId, armName, repK,
                                mLive.AnnualWh, mLive.QWh[0], mLive.QWh[1], mLive.QWh[2], mLive.QWh[3], mLive.LowOutPct, mLive.CapPct, mLive.MeanWind));

                            if (runDef)
                            {
                                WindNoiseField.SetValue(map.windManager, savedNoise);
                                var mDef = MeasureYear(map, fx.Longitude, ratedPower, baseStart, true);
                                csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                    "present,{0},{1},{2},live_weather_own_preset,0,{3},{4:F2},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F4},{11:F4},{12:F6}",
                                    seed, fx.Archetype, fx.TileId, armName, repK,
                                    mDef.AnnualWh, mDef.QWh[0], mDef.QWh[1], mDef.QWh[2], mDef.QWh[3], mDef.LowOutPct, mDef.CapPct, mDef.MeanWind));
                            }
                        }
                    }
                }
                finally
                {
                    if (present) SetLwStrength(0f);
                    WindNoiseField.SetValue(map.windManager, savedNoise);
                    if (spawned)
                    {
                        var parent = map.Parent;
                        Current.Game.DeinitAndRemoveMap(map, false);
                        if (parent != null && Find.WorldObjects.Contains(parent))
                            Find.WorldObjects.Remove(parent);
                    }
                }
            }
        }

        string fileName = present ? "controls-present.csv" : "controls-absent.csv";
        File.WriteAllText(Path.Combine(OutputDir(), fileName), csv.ToString());
        Log.Message($"[Wind 10e] Wrote {fileName}.");
    }
}
