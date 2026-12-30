// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5C-5: combined windowed check for eye passage, directional wind damage, river floods, live tornadoes and tick cost.</summary>
[PickleSteps]
public static class Typhoon5C5Steps
{
    private const int MapSize = 250, YearHours = AtmosphereSystems.YearHours, HourTicks = WeatherSource.TicksPerHour;
    private const string Folder = ".local/atmosphere/5c/verify";

    private static readonly FieldInfo ColoniesField = AccessTools.DeclaredField(typeof(LiveAtmosphere), "colonies");
    private static readonly FieldInfo RainLockField = AccessTools.DeclaredField(typeof(WeatherDecider), "ticksWhenRainAllowedAgain");
    private static readonly FieldInfo FireDangerField = AccessTools.DeclaredField(typeof(FireWatcher), "fireDanger");
    private static readonly AccessTools.FieldRef<TickManager, int> SettleTickRef = AccessTools.FieldRefAccess<TickManager, int>("lastSettleTicksInt");
    private static readonly AccessTools.FieldRef<Tornado, float> TornadoHeading = AccessTools.FieldRefAccess<Tornado, float>("direction");
    private static readonly AccessTools.FieldRef<Tornado, int> TornadoFading = AccessTools.FieldRefAccess<Tornado, int>("leftFadeOutTicks");

    private static Map? testMap;
    private static AtmospherePlace testPlace;
    private static WeatherMoment[]? yearHours;
    private static WeatherMoment[]? originalHours;
    private static int baseHour;
    private static int savedSettleTick;
    private static (bool Regional, bool Typhoons, bool Tornadoes, bool Floods, WindDamageMode Damage, bool Preview, bool Shadows) savedSettings;
    private static (double Median, double Max) baselineTick, damageTick, tornadoTick;
    private static double baselineMemMb;

    [AfterScenario]
    public static void Cleanup()
    {
        if (testMap == null)
            return;
        try
        {
            if (yearHours != null && originalHours != null && yearHours.Length == originalHours.Length)
                Array.Copy(originalHours, yearHours, originalHours.Length);
            if (LocalWeatherMod.Settings is { } s)
            {
                s.RegionalStorms = savedSettings.Regional;
                s.Typhoons = savedSettings.Typhoons;
                s.Tornadoes = savedSettings.Tornadoes;
                s.StormFloods = savedSettings.Floods;
                s.TyphoonDamage = savedSettings.Damage;
                s.ShowWeatherPreview = savedSettings.Preview;
                s.ShowCloudShadows = savedSettings.Shadows;
            }
            if (Find.TickManager != null)
                SettleTickRef(Find.TickManager) = savedSettleTick;
        }
        finally
        {
            testMap = null;
            yearHours = null;
            originalHours = null;
        }
    }

    private static double WidthOneSize(AtmosphereStorm storm, double lat) =>
        (4.72 + .018 * Math.Max(0, Math.Abs(lat) - 12)) / (Math.Exp(.216 * (Math.Abs(lat) - 20) / 10) * AtmosphereStormWinds.OwnSize(storm));

    private static void JumpToTick(long absTick)
    {
        int nextGame = (int)(GenTicks.TicksGame + absTick - GenTicks.TicksAbs);
        if (nextGame < 0)
            throw new InvalidOperationException($"JumpToTick({absTick}) would set TicksGame={nextGame} < 0.");
        Find.TickManager.DebugSetTicksGame(nextGame);
        Find.World.tileTemperatures.ClearCaches();
    }

    private static void Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            Find.TickManager.DoSingleTick();
    }

    private static (double Median, double Max) TimeTicks(int count)
    {
        var times = new double[count];
        for (int i = 0; i < count; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Find.TickManager.DoSingleTick();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(times);
        return (times[count / 2], times[^1]);
    }

    internal static void ClearConditions(Map map)
    {
        foreach (GameCondition c in map.gameConditionManager.ActiveConditions.ToList())
            c.End();
        foreach (GameCondition c in Find.World.gameConditionManager.ActiveConditions.ToList())
            c.End();
        RainLockField.SetValue(map.weatherDecider, 0);
        FireDangerField.SetValue(map.fireWatcher, 0f);
    }

    private static async Task Shoot(PickleContext ctx, string name)
    {
        await ctx.WaitFrames(3);
        Directory.CreateDirectory(Folder);
        string shot = Path.GetFullPath(Path.Combine(Folder, name + ".png"));
        File.Delete(shot);
        ScreenCapture.CaptureScreenshot(shot);
        await ctx.WaitUntil(() => File.Exists(shot) && new FileInfo(shot).Length > 0, 10f);
        Log.Message($"[5C-5] Saved {shot}");
    }

    private static string Tip(string name) =>
        ((string)AccessTools.DeclaredMethod(typeof(LiveSkyHud), name).Invoke(null, null)!).Replace("\r", "").Replace("\n", " | ");

    internal static WeatherMoment[] GetYearHours(PickleContext ctx, PlanetTile tile, int year)
    {
        Array colonies = (Array)ColoniesField.GetValue(null)!;
        object? colony = null;
        foreach (object item in colonies)
        {
            FieldInfo tileField = AccessTools.Field(item.GetType(), "Tile");
            if ((PlanetTile)tileField.GetValue(item)! == tile)
            {
                colony = item;
                break;
            }
        }
        ctx.Require(colony != null, $"LiveAtmosphere colony not found for {tile}.");
        FieldInfo yearsField = AccessTools.Field(colony!.GetType(), "years");
        var years = (Tuple<int, WeatherMoment[]>[])yearsField.GetValue(colony)!;
        foreach (var (y, hours) in years)
            if (y == year)
                return hours;
        throw new InvalidOperationException($"Year {year} not loaded for {tile}.");
    }

    private static WeatherMoment StormMoment(float ms, float from, float mm, FallingKind falling, TyphoonPassage? passage, TyphoonPassage? rainPassage = null, bool inTyphoon = true) =>
        new(falling, falling == FallingKind.None ? "clear" : "rain", -1, 0f, mm, ms, from,
            falling == FallingKind.None ? 0f : 1f, 0f, 0f, falling == FallingKind.None ? 0f : 1f,
            falling == FallingKind.None ? 0f : 0.7f, 0f, 0f, 0.8f, falling == FallingKind.None ? 0f : 0.6f,
            ms, from, inTyphoon, 10f, passage, 0f, rainPassage);

    private static int TornadoLetterCount()
    {
        string label = "LocalWeather_TornadoLetter".Translate().CapitalizeFirst();
        return Find.LetterStack.LettersListForReading.Count(l => l.Label.RawText == label)
            + Find.Archive.ArchivablesListForReading.Count(a => a is Letter l && l.Label.RawText == label && !Find.LetterStack.LettersListForReading.Contains(l));
    }

    private static void DestroyAllTornadoes(Map map)
    {
        if (TyphoonTornado.Def is not { } def)
            return;
        foreach (Thing t in map.listerThings.ThingsOfDef(def).ToList())
            t.Destroy();
    }

    private static void ClearFloods(Map map)
    {
        foreach (Thing flood in map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood).ToList())
            flood.Destroy();
        foreach (IntVec3 c in map.AllCells)
            if (map.terrainGrid.TempTerrainAt(c)?.HasTag("Flood") == true)
                map.terrainGrid.RemoveTempTerrain(c);
    }

    [When("a 5C-5 river-plains colony is prepared for controlled storm triggers", TimeoutSeconds = 180)]
    public static async Task PrepareColony(PickleContext ctx)
    {
        ctx.Require(ModsConfig.OdysseyActive, "5C-5 requires Odyssey active.");
        ctx.Require(RiverFloodPatch.IsActive && TornadoPatch.IsActive, "RiverFloodPatch and TornadoPatch must be active.");
        ctx.Require(LocalWeatherMod.Settings != null, "Settings missing.");

        var s = LocalWeatherMod.Settings!;
        savedSettings = (s.RegionalStorms, s.Typhoons, s.Tornadoes, s.StormFloods, s.TyphoonDamage, s.ShowWeatherPreview, s.ShowCloudShadows);
        s.RegionalStorms = true;
        s.Typhoons = true;
        s.Tornadoes = true;
        s.StormFloods = true;
        s.TyphoonDamage = WindDamageMode.Balanced;
        s.ShowWeatherPreview = true;
        s.ShowCloudShadows = true;
        savedSettleTick = SettleTickRef(Find.TickManager);

        PlanetTile chosen = PlanetTile.Invalid;
        AtmospherePlace chosenPlace = default;
        float bestPot = 0f, bestChance = 0f;
        int totalTiles = Find.WorldGrid.TilesCount;
        for (int i = 0; i < totalTiles; i++)
        {
            PlanetTile t = new(i);
            if (!TileClimateReader.TryGetRootSurface(t, out _, out _))
                continue;
            if (t.Tile is not SurfaceTile st || st.Rivers.NullOrEmpty() || st.WaterCovered || st.hilliness != Hilliness.Flat)
                continue;
            if (!PlanetsmithWorldTiles.TrySite(t, out var place, out _))
                continue;
            if (Math.Abs(place.LatitudeDeg) is < 22 or > 48)
                continue;
            if (!TileStormReader.TryRead(t, out var inputs, out _))
                continue;
            float pot = TornadoProfile.SupercellPotential(inputs, 1f);
            if (pot < 0.25f)
                continue;
            float chance = RiverFlood.ChanceAt(t, StormType.Typhoon, 0.9f, GenTicks.TicksAbs);
            if (chance < 0.15f)
                continue;
            chosen = t;
            chosenPlace = place;
            bestPot = pot;
            bestChance = chance;
            break;
        }
        ctx.Require(chosen.Valid, "No flat river-plains tile found with SupercellPotential >= 0.25 and flood chance >= 0.15.");

        SettleUtility.AddNewHome(chosen, Faction.OfPlayer);
        Map map = GetOrGenerateMapUtility.GetOrGenerateMap(chosen, new IntVec3(MapSize, 1, MapSize), null);
        CameraJumper.TryJump(map.Center, map);
        Ticks(1);
        await ctx.WaitUntil(() => AtmosphereColonies.Controls(map, out _), 30f);

        testMap = map;
        testPlace = chosenPlace;
        int startYear = Math.Max(0, GenTicks.TicksAbs / (YearHours * HourTicks));
        yearHours = GetYearHours(ctx, chosen, startYear);
        originalHours = (WeatherMoment[])yearHours.Clone();

        // Advance at least 10 days after settle so first-8-day protections are inactive by default.
        long minTick = Math.Max(GenTicks.TicksAbs, SettleTickRef(Find.TickManager) + 10L * GenDate.TicksPerDay + (GenTicks.TicksAbs - GenTicks.TicksGame));
        int minHour = (int)(minTick / HourTicks) + 2;
        if (minHour >= YearHours - 100)
            minHour = Math.Max(10, YearHours - 120);
        baseHour = minHour;
        // Put settle tick comfortably > 10 days before baseHour in game time.
        SettleTickRef(Find.TickManager) = (int)(baseHour * HourTicks - (GenTicks.TicksAbs - GenTicks.TicksGame) - 12L * GenDate.TicksPerDay);
        savedSettleTick = SettleTickRef(Find.TickManager);

        ClearConditions(map);
        for (int h = baseHour; h < baseHour + 80 && h < YearHours; h++)
            yearHours[h] = StormMoment(2f, 270f, 0f, FallingKind.None, null, null, inTyphoon: false);
        JumpToTick(baseHour * (long)HourTicks + 1200);
        Ticks(5);
        ctx.Require(RiverFlood.CanStart(map), $"RiverFlood.CanStart returned false on {chosen} (temp={map.mapTemperature.OutdoorTemp:F1}C).");

        baselineMemMb = GC.GetTotalMemory(true) / 1048576.0;
        baselineTick = TimeTicks(250);
        Log.Message($"[5C-5] Colony tile={chosen} lat={chosenPlace.LatitudeDeg:F2} lon={chosenPlace.LongitudeDeg:F2} " +
            $"supercellPotential={bestPot:F3} floodChance={bestChance:F3} baseHour={baseHour} " +
            $"temp={map.mapTemperature.OutdoorTemp:F1}C baselineTick median={baselineTick.Median:F3}ms max={baselineTick.Max:F3}ms mem={baselineMemMb:F1}MiB");
    }

    [Then("a direct typhoon passage resolves both eyewalls, calm eye, wind reversal and Sky HUD", TimeoutSeconds = 120)]
    public static async Task DirectPassage(PickleContext ctx)
    {
        Map map = testMap!;
        var s = LocalWeatherMod.Settings!;
        s.TyphoonDamage = WindDamageMode.None;
        s.Tornadoes = false;
        s.StormFloods = false;
        ClearConditions(map);
        CameraJumper.TryHideWorld();
        CameraJumper.TryJump(map.Center, map);

        double lon = testPlace.LongitudeDeg, lat = testPlace.LatitudeDeg;
        const double travel = 20 * AtmosphereStorm.Pace;
        int h0 = baseHour + 2;
        long eyeTick = h0 * (long)HourTicks + HourTicks / 2;

        var storm1 = new AtmosphereStorm { Id = 5001, Name = "5C-5 eye", Path = new StormFix[2] };
        double size = WidthOneSize(storm1, lat);
        storm1.Path[0] = new((h0 - 2) * (long)HourTicks, lon, lat - 2.5 * travel, 0, 20, 55, size, 0, 0, 0.8);
        storm1.Path[1] = new((h0 + 4) * (long)HourTicks, lon, lat + 3.5 * travel, 0, 20, 55, size, 0, 0, 0.8);
        storm1.MarkHours();

        var passages = new TyphoonPassage?[YearHours];
        var from = new double[YearHours];
        var (mm, ms) = AtmosphereStormSite.Year([storm1], lon, lat, 0, from, passages);
        for (int h = h0 - 2; h <= h0 + 3; h++)
        {
            yearHours![h] = new(FallingKind.Rain, "rain", -1, 0f, (float)Math.Max(mm[h], 10), (float)ms[h], (float)from[h],
                1, 1, 1, 1, 0.7f, 0, 0, 0.8f, 0.6f, (float)ms[h], (float)from[h], true, 10, passages[h]);
        }

        int offset = (int)Math.Round(AtmosphereStormWinds.Shape(55, 1).Peak / travel * HourTicks);
        ctx.Require(AtmosphereColonies.Controls(map, out var source), "Map not controlled.");

        // 1. First eyewall
        JumpToTick(eyeTick - offset - 10);
        Ticks(10);
        WeatherMoment first = source!.At(GenTicks.TicksAbs);
        await Shoot(ctx, "01-eyewall-first");
        string firstWindTip = Tip("WindTip");
        Log.Message($"[5C-5] First eyewall: LocalMs={first.LocalMs:F1} from={first.LocalFrom:F1} weather={map.weatherManager.curWeather.defName} WindTip={firstWindTip}");
        ctx.Assert(first.LocalMs > 48f, $"First eyewall wind too low: {first.LocalMs:F1}");
        ctx.Assert(map.weatherManager.curWeather == KnownWeather.ForStage(StormWeather.RainyThunderstorm),
            $"Expected RainyThunderstorm in first eyewall, got {map.weatherManager.curWeather.defName}");

        // 2. Calm eye
        JumpToTick(eyeTick - 30);
        Ticks(30);
        WeatherMoment eyeHour = source.HourAt(GenTicks.TicksAbs);
        WeatherMoment eyeLive = source.At(GenTicks.TicksAbs);
        await Shoot(ctx, "02-eye-calm");
        string eyeSkyTip = Tip("SkyTip"), eyeThirdTip = Tip("ThirdTip");
        Log.Message($"[5C-5] Calm eye: EyeClear={eyeHour.EyeClear:F2} LocalMs={eyeLive.LocalMs:F2} weather={map.weatherManager.curWeather.defName} " +
            $"lerp={map.weatherManager.TransitionLerpFactor:F2} skyTo={source.SkyAt(GenTicks.TicksAbs).To.Look} SkyTip={eyeSkyTip} ThirdTip={eyeThirdTip}");
        ctx.Assert(eyeHour.EyeClear > 0.9f && eyeLive.LocalMs < 1.0f, $"Eye not calm: EyeClear={eyeHour.EyeClear:F2} LocalMs={eyeLive.LocalMs:F2}");
        ctx.Assert(map.weatherManager.curWeather == WeatherDefOf.Clear && map.weatherManager.TransitionLerpFactor >= 0.95f,
            $"Eye weather not clear: {map.weatherManager.curWeather.defName} lerp={map.weatherManager.TransitionLerpFactor:F2}");
        ctx.Assert(source.SkyAt(GenTicks.TicksAbs).To.Look == CloudLook.Clear, "Eye sky look not Clear.");
        ctx.Assert(eyeSkyTip.Contains("Eye of the typhoon") && eyeSkyTip.Contains("Strong winds can return from the other direction."),
            $"Eye SkyTip missing warning: {eyeSkyTip}");
        ctx.Assert(eyeThirdTip.Contains("Eye of the typhoon"), $"Eye ThirdTip missing title: {eyeThirdTip}");

        // 3. Returning eyewall
        JumpToTick(eyeTick + offset - 10);
        Ticks(10);
        WeatherMoment rear = source.At(GenTicks.TicksAbs);
        await Shoot(ctx, "03-eyewall-rear");
        string rearWindTip = Tip("WindTip");
        float delta = Math.Abs(MathF.IEEERemainder(rear.LocalFrom - first.LocalFrom, 360f));
        Log.Message($"[5C-5] Rear eyewall: LocalMs={rear.LocalMs:F1} from={rear.LocalFrom:F1} delta={delta:F1} weather={map.weatherManager.curWeather.defName} WindTip={rearWindTip}");
        ctx.Assert(rear.LocalMs > 48f, $"Rear eyewall wind too low: {rear.LocalMs:F1}");
        ctx.Assert(delta is >= 175f and <= 185f, $"Wind did not reverse ~180°: delta={delta:F1}");
        ctx.Assert(map.weatherManager.curWeather == KnownWeather.ForStage(StormWeather.RainyThunderstorm),
            $"Expected RainyThunderstorm in rear eyewall, got {map.weatherManager.curWeather.defName}");
        ctx.Assert(rearWindTip != firstWindTip, $"HUD WindTip did not update on reversal: {rearWindTip}");
    }

    [Then("directional wind damage verifies pattern stability, breaches, shelter, roofs and modes", TimeoutSeconds = 180)]
    public static async Task DirectionalWindDamage(PickleContext ctx)
    {
        Map map = testMap!;
        var s = LocalWeatherMod.Settings!;
        s.Tornadoes = false;
        s.StormFloods = false;
        ClearConditions(map);

        double lon = testPlace.LongitudeDeg, lat = testPlace.LatitudeDeg;
        int hBase = baseHour + 8;
        // Off-center storm (1.5 deg east) so Passage is non-null while radius > 2, preserving exact test LocalMs/LocalFrom.
        var stormDmg = new AtmosphereStorm { Id = 5002, Name = "5C-5 dmg", Path = new StormFix[8] };
        double size = WidthOneSize(stormDmg, lat);
        for (int i = 0; i < stormDmg.Path.Length; i++)
            stormDmg.Path[i] = new((hBase - 2) * (long)HourTicks + i * (long)AtmosphereStorm.Step, lon + 1.5, lat, 0, 0, 60, size, 0, 0, 0.8);
        stormDmg.MarkHours();
        var dmgPassage = new TyphoonPassage(stormDmg, lon, lat, AtmosphereStormSite.Pass(stormDmg, lon, lat));

        int nextHour = hBase;
        void RunDamageHour(WindDamageMode mode, float ms, float fromDeg, bool measure = false)
        {
            int h = nextHour++;
            yearHours![h] = StormMoment(ms, fromDeg, 12f, FallingKind.Rain, dmgPassage);
            yearHours![h + 1] = StormMoment(ms, fromDeg, 12f, FallingKind.Rain, dmgPassage);
            s.TyphoonDamage = mode;
            JumpToTick(h * (long)HourTicks);
            if (measure)
                damageTick = TimeTicks(HourTicks);
            else
                Ticks(HourTicks);
        }

        float Score(int x, int z) => WindDamage.Pattern(5002, map.Tile.tileId, x, z);

        var used = new HashSet<IntVec3>();
        bool LaneClear(int x0, int x1, int z0, int z1)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    IntVec3 c = new(x, 0, z);
                    if (used.Contains(c) || !c.InBounds(map) || !c.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy) ||
                        c.GetTerrain(map).IsWater || c.Roofed(map) || c.GetEdifice(map) != null)
                        return false;
                }
            return true;
        }

        void ClearRect(int x0, int x1, int z0, int z1)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    IntVec3 c = new(x, 0, z);
                    map.roofGrid.SetRoof(c, null);
                    foreach (Thing t in c.GetThingList(map).ToList())
                        if (t is not Pawn)
                            t.Destroy();
                }
        }

        Building PlaceBuilding(ThingDef def, IntVec3 c, ThingDef? stuff = null, Rot4? rot = null)
        {
            Building b = (Building)ThingMaker.MakeThing(def, stuff);
            b.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(b, c, map, rot ?? Rot4.North);
            return b;
        }

        Plant PlacePlant(ThingDef def, IntVec3 c, bool sown, float growth)
        {
            map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
            Plant p = (Plant)ThingMaker.MakeThing(def);
            p.Growth = growth;
            p.sown = sown;
            GenSpawn.Spawn(p, c, map);
            return p;
        }

        // Find clear cells by score across a spacious band of the map.
        IntVec3 FindCell(Func<int, int, bool> match, int padLeft = 10, int padRight = 2, int padY = 2)
        {
            for (int z = 25; z < MapSize - 25; z++)
                for (int x = 25; x < MapSize - 25; x++)
                {
                    IntVec3 c = new(x, 0, z);
                    if (used.Contains(c) || !match(x, z))
                        continue;
                    if (!LaneClear(x - padLeft, x + padRight, z - padY, z + padY))
                        continue;
                    for (int ux = x - padLeft; ux <= x + padRight; ux++)
                        for (int uz = z - padY; uz <= z + padY; uz++)
                            used.Add(new IntVec3(ux, 0, uz));
                    return c;
                }
            throw new InvalidOperationException("Could not find a clear test station cell matching criteria.");
        }

        ThingDef cornDef = DefDatabase<ThingDef>.GetNamed("Plant_Corn");
        ThingDef oakDef = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
        ThingDef grassDef = DefDatabase<ThingDef>.GetNamed("Plant_Grass");
        ThingDef heaterDef = DefDatabase<ThingDef>.GetNamed("Heater");
        ThingDef coolerDef = DefDatabase<ThingDef>.GetNamed("Cooler");
        ThingDef fenceDef = DefDatabase<ThingDef>.GetNamed("Fence");

        // 1. Nested & fixed scattered crop pattern (20 exposed sown corn plants).
        var lowCells = new List<IntVec3>();
        var midCells = new List<IntVec3>();
        var highCells = new List<IntVec3>();
        for (int i = 0; i < 5; i++) lowCells.Add(FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1));
        for (int i = 0; i < 5; i++) midCells.Add(FindCell((x, z) => Score(x, z) is > 0.11f and < 0.16f, 9, 1, 1));
        for (int i = 0; i < 10; i++) highCells.Add(FindCell((x, z) => Score(x, z) > 0.50f, 9, 1, 1));
        var allCropCells = lowCells.Concat(midCells).Concat(highCells).ToList();
        var crops = new Dictionary<IntVec3, Plant>();
        foreach (IntVec3 c in allCropCells)
        {
            ClearRect(c.x - 9, c.x, c.z, c.z);
            crops[c] = PlacePlant(cornDef, c, sown: true, growth: 0.8f);
        }
        ctx.Require(allCropCells.All(c => !crops[c].Destroyed && crops[c].HitPoints == crops[c].MaxHitPoints),
            "Crops damaged before wind hour.");
        void HealCrops()
        {
            foreach (var p in crops.Values)
                p.HitPoints = p.MaxHitPoints;
        }
        HashSet<IntVec3> DamagedCrops() => allCropCells.Where(c => crops[c].Destroyed || crops[c].HitPoints < crops[c].MaxHitPoints).ToHashSet();

        RunDamageHour(WindDamageMode.Balanced, 45f, 270f);
        var setLow1 = DamagedCrops();
        if (!setLow1.SetEquals(lowCells))
        {
            var extra = setLow1.Except(lowCells).Concat(lowCells.Except(setLow1));
            Log.Message("[5C-5] Unexpected crop cells: " + string.Join(", ", extra.Select(c =>
                $"({c.x},{c.z} score={Score(c.x, c.z):F4} hp={crops[c].HitPoints}/{crops[c].MaxHitPoints} dead={crops[c].Destroyed})")));
        }
        HealCrops();
        RunDamageHour(WindDamageMode.Balanced, 65f, 270f);
        var setHigh = DamagedCrops();
        HealCrops();
        RunDamageHour(WindDamageMode.Balanced, 45f, 270f);
        var setLow2 = DamagedCrops();
        Log.Message($"[5C-5] Crop pattern: low1={setLow1.Count} high={setHigh.Count} low2={setLow2.Count}");
        ctx.Assert(setLow1.SetEquals(lowCells), $"Expected exactly 5 low-score crops hit at 45 m/s, got {setLow1.Count}.");
        ctx.Assert(setHigh.SetEquals(lowCells.Concat(midCells)), $"Expected 10 low+mid crops hit at 65 m/s, got {setHigh.Count}.");
        ctx.Assert(setLow2.SetEquals(setLow1), "Returning to 45 m/s did not hit the exact same 5 crop cells.");

        // 2. Continuous wall vs newly exposed breach edge.
        IntVec3 wallMid = FindCell((x, z) => Score(x, z) > 0.60f, 9, 1, 4);
        ClearRect(wallMid.x - 9, wallMid.x + 1, wallMid.z - 4, wallMid.z + 4);
        var wallRun = new Dictionary<int, Building>();
        for (int dz = -3; dz <= 3; dz++)
            wallRun[dz] = PlaceBuilding(ThingDefOf.Wall, wallMid + new IntVec3(0, 0, dz), ThingDefOf.Steel);
        int midMaxHp = wallRun[0].MaxHitPoints;
        RunDamageHour(WindDamageMode.Realistic, 55f, 270f);
        int midHpBeforeBreach = wallRun[0].HitPoints;
        wallRun[-1].Destroy();
        RunDamageHour(WindDamageMode.Realistic, 55f, 270f);
        int midLossAfterBreach = midHpBeforeBreach - wallRun[0].HitPoints;
        int expectedEndLoss = WindDamage.Loss(WindDamageMode.Realistic, WindTarget.End, Score(wallMid.x, wallMid.z), 55f, 1f);
        Log.Message($"[5C-5] Breach test: midHpBefore={midHpBeforeBreach}/{midMaxHp} lossAfterBreach={midLossAfterBreach} expectedEnd={expectedEndLoss}");
        ctx.Assert(midHpBeforeBreach == midMaxHp, "Continuous wall took damage despite high score.");
        ctx.Assert(midLossAfterBreach == expectedEndLoss && midLossAfterBreach > 0, $"Breach exposed edge mismatch: got {midLossAfterBreach}, expected {expectedEndLoss}.");

        // 3. Shelter, cooler, mature/young tree, fence, wild grass, conduit, and wind reversal.
        IntVec3 expCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(expCell.x - 9, expCell.x + 1, expCell.z - 1, expCell.z + 1);
        Building expHeater = PlaceBuilding(heaterDef, expCell);

        IntVec3 wallShCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(wallShCell.x - 9, wallShCell.x + 1, wallShCell.z - 1, wallShCell.z + 1);
        PlaceBuilding(ThingDefOf.Wall, wallShCell + new IntVec3(-2, 0, 0), ThingDefOf.Steel);
        Building wallShHeater = PlaceBuilding(heaterDef, wallShCell);

        IntVec3 coolShCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(coolShCell.x - 9, coolShCell.x + 1, coolShCell.z - 1, coolShCell.z + 1);
        PlaceBuilding(coolerDef, coolShCell + new IntVec3(-1, 0, 0));
        Building coolShHeater = PlaceBuilding(heaterDef, coolShCell);

        IntVec3 encCenter = FindCell((x, z) => Score(x, z) < 0.04f, 9, 3, 3);
        ClearRect(encCenter.x - 9, encCenter.x + 3, encCenter.z - 3, encCenter.z + 3);
        for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
            {
                IntVec3 rc = encCenter + new IntVec3(dx, 0, dz);
                if (Math.Abs(dx) == 2 || Math.Abs(dz) == 2)
                    PlaceBuilding(ThingDefOf.Wall, rc, ThingDefOf.Steel);
                map.roofGrid.SetRoof(rc, RoofDefOf.RoofConstructed);
            }
        Building encHeater = PlaceBuilding(heaterDef, encCenter);

        IntVec3 fenceCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(fenceCell.x - 9, fenceCell.x + 1, fenceCell.z - 1, fenceCell.z + 1);
        PlaceBuilding(fenceDef, fenceCell + new IntVec3(-2, 0, 0), ThingDefOf.WoodLog);
        Building fenceHeater = PlaceBuilding(heaterDef, fenceCell);

        IntVec3 youngTreeCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(youngTreeCell.x - 9, youngTreeCell.x + 1, youngTreeCell.z - 1, youngTreeCell.z + 1);
        PlacePlant(oakDef, youngTreeCell + new IntVec3(-2, 0, 0), sown: false, growth: 0.2f);
        Building youngTreeHeater = PlaceBuilding(heaterDef, youngTreeCell);

        IntVec3 matureTreeCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(matureTreeCell.x - 9, matureTreeCell.x + 1, matureTreeCell.z - 1, matureTreeCell.z + 1);
        PlacePlant(oakDef, matureTreeCell + new IntVec3(-2, 0, 0), sown: false, growth: 1.0f);
        Building matureTreeHeater = PlaceBuilding(heaterDef, matureTreeCell);

        IntVec3 expTreeCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(expTreeCell.x - 9, expTreeCell.x + 1, expTreeCell.z - 1, expTreeCell.z + 1);
        Plant expTree = PlacePlant(oakDef, expTreeCell, sown: false, growth: 1.0f);

        IntVec3 shTreeCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(shTreeCell.x - 9, shTreeCell.x + 1, shTreeCell.z - 1, shTreeCell.z + 1);
        PlaceBuilding(ThingDefOf.Wall, shTreeCell + new IntVec3(-2, 0, 0), ThingDefOf.Steel);
        Plant shTree = PlacePlant(oakDef, shTreeCell, sown: false, growth: 1.0f);

        IntVec3 grassCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(grassCell.x - 9, grassCell.x + 1, grassCell.z - 1, grassCell.z + 1);
        Plant wildGrass = PlacePlant(grassDef, grassCell, sown: false, growth: 0.8f);

        IntVec3 condCell = FindCell((x, z) => Score(x, z) < 0.04f, 9, 1, 1);
        ClearRect(condCell.x - 9, condCell.x + 1, condCell.z - 1, condCell.z + 1);
        Building conduit = PlaceBuilding(ThingDefOf.PowerConduit, condCell);

        // Wind reversal pair: wall at revMid, heaters 2 west and 2 east, both with score < 0.04.
        IntVec3 revMid = FindCell((x, z) => Score(x - 2, z) < 0.04f && Score(x + 2, z) < 0.04f, 11, 11, 1);
        ClearRect(revMid.x - 11, revMid.x + 11, revMid.z - 1, revMid.z + 1);
        PlaceBuilding(ThingDefOf.Wall, revMid, ThingDefOf.Steel);
        Building revWest = PlaceBuilding(heaterDef, revMid + new IntVec3(-2, 0, 0));
        Building revEast = PlaceBuilding(heaterDef, revMid + new IntVec3(2, 0, 0));

        // 4. Roof compound: 6x6 Granite room with RoofConstructed and 1 windward RoofRockThick cell.
        ThingDef granite = ThingDef.Named("BlocksGranite");
        IntVec3 roofOrigin = FindCell((_, _) => true, 9, 8, 8);
        ClearRect(roofOrigin.x - 9, roofOrigin.x + 8, roofOrigin.z - 8, roofOrigin.z + 8);
        var roofCells = new List<IntVec3>();
        IntVec3 thickCell = new(roofOrigin.x, 0, roofOrigin.z + 2);
        var roofWalls = new List<Building>();
        for (int dx = 0; dx < 6; dx++)
            for (int dz = 0; dz < 6; dz++)
            {
                IntVec3 rc = roofOrigin + new IntVec3(dx, 0, dz);
                if (dx == 0 || dx == 5 || dz == 0 || dz == 5)
                    roofWalls.Add(PlaceBuilding(ThingDefOf.Wall, rc, granite));
                map.roofGrid.SetRoof(rc, rc == thickCell ? RoofDefOf.RoofRockThick : RoofDefOf.RoofConstructed);
                roofCells.Add(rc);
            }
        void ResetRoofCompound()
        {
            foreach (Building w in roofWalls)
                w.HitPoints = w.MaxHitPoints;
            foreach (IntVec3 rc in roofCells)
                map.roofGrid.SetRoof(rc, rc == thickCell ? RoofDefOf.RoofRockThick : RoofDefOf.RoofConstructed);
        }
        int ConstructedRoofCount() => roofCells.Count(c => map.roofGrid.RoofAt(c) == RoofDefOf.RoofConstructed);
        int InitialConstructedRoofs = ConstructedRoofCount();

        // Mode: None at 75 m/s
        RunDamageHour(WindDamageMode.None, 75f, 270f);
        ctx.Assert(expHeater.HitPoints == expHeater.MaxHitPoints && expTree.HitPoints == expTree.MaxHitPoints &&
            ConstructedRoofCount() == InitialConstructedRoofs && map.windManager.WindSpeed >= 1.9f,
            $"No-damage mode failed: heater={expHeater.HitPoints}/{expHeater.MaxHitPoints} wind={map.windManager.WindSpeed:F2}");

        // Realistic 48 m/s west wind for shelter & reversal check.
        RunDamageHour(WindDamageMode.Realistic, 48f, 270f);
        int Dmg(Thing t) => t.Destroyed ? t.MaxHitPoints : t.MaxHitPoints - t.HitPoints;
        int expDmg = Dmg(expHeater), wallShDmg = Dmg(wallShHeater), coolShDmg = Dmg(coolShHeater), encDmg = Dmg(encHeater);
        int fenceDmg = Dmg(fenceHeater), youngDmg = Dmg(youngTreeHeater), matureDmg = Dmg(matureTreeHeater);
        int revW1 = Dmg(revWest), revE1 = Dmg(revEast);
        Log.Message($"[5C-5] Shelter (48 m/s W): exp={expDmg} wallSh={wallShDmg} coolerSh={coolShDmg} enc={encDmg} fence={fenceDmg} youngTree={youngDmg} matureTree={matureDmg} " +
            $"expTree={Dmg(expTree)} shTree={Dmg(shTree)} grass={Dmg(wildGrass)} conduit={Dmg(conduit)} revW={revW1} revE={revE1}");
        ctx.Assert(expDmg > 0 && wallShDmg == 0 && coolShDmg == 0 && encDmg == 0,
            $"Shelter failed: exp={expDmg} wall={wallShDmg} cooler={coolShDmg} enc={encDmg}");
        ctx.Assert(fenceDmg == expDmg && youngDmg == expDmg && matureDmg > 0 && matureDmg < expDmg,
            $"Windbreak rules failed: exp={expDmg} fence={fenceDmg} young={youngDmg} mature={matureDmg}");
        ctx.Assert(Dmg(expTree) > 0 && Dmg(shTree) == 0 && Dmg(wildGrass) == 0 && Dmg(conduit) == 0,
            $"Vegetation/conduit failed: expTree={Dmg(expTree)} shTree={Dmg(shTree)} grass={Dmg(wildGrass)} conduit={Dmg(conduit)}");
        ctx.Assert(revW1 > 0 && revE1 == 0, $"West wind reversal wrong: revW={revW1} revE={revE1}");

        // Reverse wind to East (90°).
        revWest.HitPoints = revWest.MaxHitPoints;
        revEast.HitPoints = revEast.MaxHitPoints;
        RunDamageHour(WindDamageMode.Realistic, 48f, 90f);
        int revW2 = Dmg(revWest), revE2 = Dmg(revEast);
        Log.Message($"[5C-5] Reversal (48 m/s E): revW={revW2} revE={revE2}");
        ctx.Assert(revW2 == 0 && revE2 > 0, $"East wind reversal wrong: revW={revW2} revE={revE2}");

        // Balanced mode at 65 m/s: walls take damage, 0 constructed roofs stripped directly.
        ResetRoofCompound();
        int balancedBefore = roofWalls.Sum(w => w.HitPoints);
        RunDamageHour(WindDamageMode.Balanced, 65f, 270f);
        int balancedRoofAfter = ConstructedRoofCount();
        int balancedLoss = balancedBefore - roofWalls.Sum(w => w.HitPoints);
        ctx.Assert(balancedLoss > 0 && balancedRoofAfter == InitialConstructedRoofs,
            $"Balanced mode roof rule failed: wallLoss={balancedLoss} roofs={balancedRoofAfter}/{InitialConstructedRoofs}");

        // Realistic mode at 70 m/s: measure tick cost + verify windward & interior constructed roofs lift, thick roof intact.
        ResetRoofCompound();
        RunDamageHour(WindDamageMode.Realistic, 70f, 270f, measure: true);
        int afterRealistic1 = ConstructedRoofCount();
        foreach (Building w in roofWalls)
            w.HitPoints = w.MaxHitPoints;
        RunDamageHour(WindDamageMode.Realistic, 70f, 270f);
        int afterRealistic2 = ConstructedRoofCount();
        bool interiorRemoved = roofCells.Any(c => c.x >= roofOrigin.x + 1 && c.x <= roofOrigin.x + 4 &&
            c.z >= roofOrigin.z + 1 && c.z <= roofOrigin.z + 4 && map.roofGrid.RoofAt(c) == null);
        bool thickIntact = map.roofGrid.RoofAt(thickCell) == RoofDefOf.RoofRockThick;
        Log.Message($"[5C-5] Roofs: initial={InitialConstructedRoofs} balanced={balancedRoofAfter} real1={afterRealistic1} real2={afterRealistic2} " +
            $"interiorRemoved={interiorRemoved} thickIntact={thickIntact} damageTick median={damageTick.Median:F3}ms max={damageTick.Max:F3}ms");
        ctx.Assert(afterRealistic1 < InitialConstructedRoofs, "Realistic 70 m/s lifted no constructed roofs in hour 1.");
        ctx.Assert(interiorRemoved, "Realistic 70 m/s did not lift any interior constructed roof behind intact windward wall (Fix #1).");
        ctx.Assert(thickIntact, "Overhead mountain roof was removed!");

        CameraJumper.TryJump(roofOrigin + new IntVec3(3, 0, 3), map);
        await Shoot(ctx, "04-wind-damage-realistic");
    }

    [Then("sustained typhoon rain triggers one Odyssey river flood without duplication", TimeoutSeconds = 120)]
    public static async Task RiverFloodTrigger(PickleContext ctx)
    {
        Map map = testMap!;
        var s = LocalWeatherMod.Settings!;
        s.TyphoonDamage = WindDamageMode.None;
        s.Tornadoes = false;
        s.StormFloods = true;
        s.RegionalStorms = true;
        s.Typhoons = true;
        ClearConditions(map);
        ClearFloods(map);

        double lon = testPlace.LongitudeDeg, lat = testPlace.LatitudeDeg;
        int hFlood = baseHour + 22;
        float chance = RiverFlood.ChanceAt(map.Tile, StormType.Typhoon, 0.7f, hFlood * HourTicks);
        ctx.Require(chance > 0f, $"Flood chance is 0 on {map.Tile}.");
        ulong floodId = 6000;
        while (!StormFlood.Floods(floodId, chance * 0.5f))
            floodId++;

        // Non-hour-aligned birth (+500 ticks) verifies Fix #2 (SampleEndTick expiry).
        var storm2 = new AtmosphereStorm { Id = floodId, Name = "5C-5 flood", Path = new StormFix[3] };
        double size = WidthOneSize(storm2, lat);
        long startTick = (hFlood - 1) * (long)HourTicks + 500;
        storm2.Path[0] = new(startTick, lon + 0.5, lat, 0, 0, 50, size, 0, 0, 0.9);
        storm2.Path[1] = new(startTick + 6L * HourTicks, lon + 0.5, lat, 0, 0, 50, size, 0, 0, 0.9);
        storm2.Path[2] = new(startTick + 12L * HourTicks, lon + 0.5, lat, 0, 0, 50, size, 0, 0, 0.9);
        storm2.MarkHours();
        var passage2 = new TyphoonPassage(storm2, lon, lat, AtmosphereStormSite.Pass(storm2, lon, lat));
        ctx.Require(passage2.FloodStrength >= TyphoonSchedule.Weakest, $"FloodStrength too low: {passage2.FloodStrength:F2}");

        for (int h = hFlood; h <= hFlood + 14; h++)
            yearHours![h] = StormMoment(20f, 270f, 24f, FallingKind.Rain, passage2, rainPassage: passage2);

        string floodTitle = "LetterLabelSeasonalFlooding".Translate();
        var lettersBefore = Find.LetterStack.LettersListForReading.ToList();

        // End of hour 0: 1.5 units (< 3.0) -> no flood.
        JumpToTick(hFlood * (long)HourTicks + HourTicks - 10);
        Ticks(12);
        ctx.Assert(map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood).Count == 0, "Flood started after only 1.5 rain units.");

        // End of hour 1: 3.0 units -> exactly 1 flood + letter.
        JumpToTick((hFlood + 1) * (long)HourTicks + HourTicks - 10);
        Ticks(12);
        int floodCount = map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood).Count;
        var newLetters = Find.LetterStack.LettersListForReading.Except(lettersBefore).Select(l => l.Label.ToString()).ToList();
        Log.Message($"[5C-5] Flood trigger: id={floodId} strength={passage2.FloodStrength:F2} count={floodCount} letters={string.Join("|", newLetters)}");
        ctx.Assert(floodCount == 1, $"Expected 1 SeasonalFlood, got {floodCount}.");
        ctx.Assert(newLetters.Contains(floodTitle), $"Expected flood letter '{floodTitle}'.");
        CameraJumper.TryJump(map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood)[0].Position, map);
        await Shoot(ctx, "05-odyssey-flood");

        // Destroy flood and verify no duplicate spawns across remaining hours, including final sampled hour.
        ClearFloods(map);
        long lastHour = AtmosphereStorm.HourAfter(passage2.EndTick) - 1;
        for (long h = hFlood + 2; h <= lastHour && h < YearHours; h++)
        {
            JumpToTick(h * HourTicks + HourTicks - 2);
            Ticks(4);
            ctx.Assert(map.listerThings.ThingsOfDef(ThingDefOf.SeasonalFlood).Count == 0, $"Duplicate flood spawned at hour {h}.");
        }
        Log.Message($"[5C-5] Flood deduplication passed through final sampled hour {lastHour}.");
    }

    [Then("live typhoon spin-ups and 1.2 squall supercells respect switches, caps, steering and fade", TimeoutSeconds = 120)]
    public static async Task LiveTornadoes(PickleContext ctx)
    {
        Map map = testMap!;
        var s = LocalWeatherMod.Settings!;
        s.TyphoonDamage = WindDamageMode.None;
        s.StormFloods = false;
        s.RegionalStorms = true;
        s.Typhoons = true;
        s.Tornadoes = true;
        ClearConditions(map);
        DestroyAllTornadoes(map);

        double lon = testPlace.LongitudeDeg, lat = testPlace.LatitudeDeg;
        const double travel = 20 * AtmosphereStorm.Pace;
        int hTorn = baseHour + 40;
        ulong tornId = 7000;
        while (!(TyphoonTornado.Draw((long)tornId, map, StormType.Typhoon, 41) < 0.015 &&
                 TyphoonTornado.Draw((long)tornId, map, StormType.Typhoon, 42) is >= 0.055 and < 0.12))
            tornId++;

        var storm3 = new AtmosphereStorm { Id = tornId, Name = "5C-5 torn", Path = new StormFix[2] };
        double size = WidthOneSize(storm3, lat);
        long eyeTick3 = (hTorn + 2) * (long)HourTicks + HourTicks / 2;
        storm3.Path[0] = new(hTorn * (long)HourTicks, lon, lat - 2.5 * travel, 0, 20, 60, size, 0, 0, 0.8);
        storm3.Path[1] = new((hTorn + 6) * (long)HourTicks, lon, lat + 3.5 * travel, 0, 20, 60, size, 0, 0, 0.8);
        storm3.MarkHours();
        var p3 = new TyphoonPassage(storm3, lon, lat, AtmosphereStormSite.Pass(storm3, lon, lat));

        yearHours![hTorn] = StormMoment(40f, 270f, 16f, FallingKind.Rain, p3);
        yearHours![hTorn + 1] = StormMoment(60f, 270f, 20f, FallingKind.Rain, p3);
        var (mm3, ms3) = AtmosphereStormSite.Year([storm3], lon, lat, 0, null, new TyphoonPassage?[YearHours]);
        yearHours![hTorn + 2] = new(FallingKind.Rain, "rain", -1, 0f, (float)Math.Max(mm3[hTorn + 2], 10), (float)ms3[hTorn + 2], 270f,
            1, 1, 1, 1, 0.7f, 0, 0, 0.8f, 0.6f, (float)ms3[hTorn + 2], 270f, true, 10, p3);

        int lettersBefore = TornadoLetterCount();
        JumpToTick(hTorn * (long)HourTicks - 1);
        tornadoTick = TimeTicks(50);
        List<Tornado> spawned = map.listerThings.ThingsOfDef(TyphoonTornado.Def!).OfType<Tornado>().ToList();
        ctx.Assert(spawned.Count == 1, $"Expected 1st typhoon tornado at 40 m/s, got {spawned.Count}.");
        ctx.Assert(TyphoonTornado.TryGetProfile(spawned[0], out var prof1) && prof1.Kind == TornadoKind.Typhoon, "1st tornado not Typhoon.");
        ctx.Assert(TornadoLetterCount() == lettersBefore + 1, "Expected exactly 1 tornado letter on 1st spawn.");

        // 2nd tornado at 60 m/s, silent, capped at 2.
        JumpToTick((hTorn + 1) * (long)HourTicks - 1);
        Ticks(200);
        spawned = map.listerThings.ThingsOfDef(TyphoonTornado.Def!).OfType<Tornado>().ToList();
        float headingMod = GenMath.PositiveMod(TornadoHeading(spawned[0]), 360f);
        Log.Message($"[5C-5] Typhoon tornadoes: id={tornId} count={spawned.Count} heading0={headingMod:F1} lettersDelta={TornadoLetterCount() - lettersBefore} " +
            $"tornadoTick median={tornadoTick.Median:F3}ms max={tornadoTick.Max:F3}ms");
        ctx.Assert(spawned.Count == 2, $"Expected 2 typhoon tornadoes (capped at 2), got {spawned.Count}.");
        ctx.Assert(TornadoLetterCount() == lettersBefore + 1, "2nd typhoon tornado sent a duplicate letter.");
        CameraJumper.TryJump(spawned[0].Position, map);
        await Shoot(ctx, "06-typhoon-tornado");

        // Calm eye fades active typhoon tornadoes.
        JumpToTick(eyeTick3 - 5);
        Ticks(15);
        foreach (Tornado t in map.listerThings.ThingsOfDef(TyphoonTornado.Def!).OfType<Tornado>())
            ctx.Assert(TornadoFading(t) > 0, "Typhoon tornado did not fade in calm eye.");
        DestroyAllTornadoes(map);

        // Tornadoes switch off blocks spawn.
        s.Tornadoes = false;
        ulong tornOffId = tornId + 1;
        while (TyphoonTornado.Draw((long)tornOffId, map, StormType.Typhoon, 41) >= 0.015)
            tornOffId++;
        var storm4 = new AtmosphereStorm { Id = tornOffId, Name = "5C-5 torn off", Path = new StormFix[2] };
        storm4.Path[0] = new((hTorn + 4) * (long)HourTicks, lon + 1.5, lat, 0, 0, 60, size, 0, 0, 0.8);
        storm4.Path[1] = new((hTorn + 8) * (long)HourTicks, lon + 1.5, lat, 0, 0, 60, size, 0, 0, 0.8);
        storm4.MarkHours();
        var p4 = new TyphoonPassage(storm4, lon, lat, AtmosphereStormSite.Pass(storm4, lon, lat));
        yearHours![hTorn + 4] = StormMoment(60f, 270f, 16f, FallingKind.Rain, p4);
        yearHours![hTorn + 5] = StormMoment(60f, 270f, 16f, FallingKind.Rain, p4);
        JumpToTick((hTorn + 4) * (long)HourTicks - 1);
        Ticks(100);
        ctx.Assert(map.listerThings.ThingsOfDef(TyphoonTornado.Def!).Count == 0, "Tornado spawned with Tornadoes=false.");
        s.Tornadoes = true;

        // 1.2 Squall supercell.
        float pot = TyphoonTornado.SupercellPotential(map);
        int hSq = -1;
        for (int h = hTorn + 8; h < hTorn + 40 && h + 3 < YearHours; h++)
        {
            if (TyphoonTornado.Draw(h * (long)HourTicks, map, StormType.Squall, 1) < TyphoonTornado.SupercellChance * pot * 0.9f)
            {
                hSq = h;
                break;
            }
        }
        ctx.Require(hSq > 0, $"Could not find a squall supercell roll on {map.Tile} (pot={pot:F3}).");
        yearHours![hSq - 1] = StormMoment(2f, 270f, 0f, FallingKind.None, null, null, inTyphoon: false);
        for (int h = hSq; h <= hSq + 2; h++)
            yearHours![h] = new(FallingKind.Rain, "rain", -1, 0f, 24f, 8f, 270f, 1f, 0f, 0f, 1f, 0.8f, 1f, 1f, 0.8f, 0.7f, 8f, 270f, false, 10f);

        // First-8-day protection blocks supercell.
        int origSettle = SettleTickRef(Find.TickManager);
        JumpToTick((hSq + 1) * (long)HourTicks - 2);
        SettleTickRef(Find.TickManager) = GenTicks.TicksGame;
        Ticks(5);
        ctx.Assert(map.listerThings.ThingsOfDef(TyphoonTornado.Def!).Count == 0, "Supercell spawned during colony's first 8 days (Fix #3).");
        SettleTickRef(Find.TickManager) = origSettle;

        // After day 8: 1 supercell spawns + letter.
        int sqLettersBefore = TornadoLetterCount();
        JumpToTick((hSq + 1) * (long)HourTicks - 2);
        Ticks(5);
        var sqList = map.listerThings.ThingsOfDef(TyphoonTornado.Def!).OfType<Tornado>().ToList();
        Log.Message($"[5C-5] Supercell: hSq={hSq} pot={pot:F3} count={sqList.Count} lettersDelta={TornadoLetterCount() - sqLettersBefore}");
        ctx.Assert(sqList.Count == 1 && TyphoonTornado.TryGetProfile(sqList[0], out var sqProf) && sqProf.Kind == TornadoKind.Supercell,
            $"Expected 1 Supercell tornado, got {sqList.Count}.");
        ctx.Assert(TornadoLetterCount() == sqLettersBefore + 1, "Expected 1 letter for supercell tornado.");
        CameraJumper.TryJump(sqList[0].Position, map);
        await Shoot(ctx, "07-supercell-tornado");

        // No duplicate in same squall run.
        JumpToTick((hSq + 2) * (long)HourTicks - 2);
        Ticks(5);
        ctx.Assert(map.listerThings.ThingsOfDef(TyphoonTornado.Def!).Count == 1, "Duplicate supercell spawned in same squall run.");

        // Disabling RegionalStorms fades active 1.2 supercell (Fix #3).
        s.RegionalStorms = false;
        Ticks(3);
        ctx.Assert(TornadoFading(sqList[0]) > 0, "Active 1.2 supercell did not fade when RegionalStorms was turned off.");
        s.RegionalStorms = true;
        DestroyAllTornadoes(map);
    }

    [Then("5C-5 settings round-trip and tick costs are recorded")]
    public static void SettingsAndSummary(PickleContext ctx)
    {
        string path = Path.Combine(Path.GetTempPath(), $"local-weather-5c5-{Guid.NewGuid():N}.xml");
        try
        {
            foreach (WindDamageMode mode in new[] { WindDamageMode.None, WindDamageMode.Realistic, WindDamageMode.Balanced })
            {
                var save = new LocalWeatherSettings { TyphoonDamage = mode };
                Scribe.saver.InitSaving(path, "ModSettings");
                save.ExposeData();
                Scribe.saver.FinalizeSaving();

                var load = new LocalWeatherSettings();
                Scribe.loader.InitLoading(path);
                load.ExposeData();
                Scribe.loader.FinalizeLoading();
                ctx.Assert(load.TyphoonDamage == mode, $"TyphoonDamage round-trip failed for {mode}: got {load.TyphoonDamage}.");
            }
            var reset = new LocalWeatherSettings { TyphoonDamage = WindDamageMode.None };
            reset.ResetStorms();
            ctx.Assert(reset.TyphoonDamage == WindDamageMode.Balanced, "ResetStorms did not restore Balanced.");
            reset.TyphoonDamage = WindDamageMode.Realistic;
            reset.ResetAll();
            ctx.Assert(reset.TyphoonDamage == WindDamageMode.Balanced, "ResetAll did not restore Balanced.");
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        double memMb = GC.GetTotalMemory(true) / 1048576.0;
        Log.Message($"[5C-5] SUMMARY baseline={baselineTick.Median:F3}/{baselineTick.Max:F3}ms " +
            $"damage={damageTick.Median:F3}/{damageTick.Max:F3}ms tornado={tornadoTick.Median:F3}/{tornadoTick.Max:F3}ms " +
            $"memBefore={baselineMemMb:F1}MiB memAfter={memMb:F1}MiB");
    }
}
