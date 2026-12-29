// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;
using Verse.Noise;
using Verse.Profile;

namespace PowerBaseline;

[PickleSteps]
public static class PowerYear
{
    private static PlanetTile Coast()
    {
        var grid = Find.WorldGrid;
        List<PlanetTile> neighbors = [];
        var sites = new List<(int id, double score)>();
        for (int i = 0; i < grid.Surface.TilesCount; ++i)
        {
            PlanetTile t = new(i);
            var tile = grid[t];
            if (tile.hilliness != Hilliness.Flat || tile.PrimaryBiome?.defName != "Grasslands")
                continue;
            grid.GetTileNeighbors(t, neighbors);
            int sea = neighbors.Count(n => grid[n].PrimaryBiome == BiomeDefOf.Ocean);
            if (sea < 1 || sea > 3) continue;
            var p = grid.LongLatOf(t);
            // Prefer the same latitude and local calendar in each profile.
            sites.Add((i, Math.Abs(p.y - 40) + .001 * Math.Abs(p.x)));
        }
        foreach (var site in sites.OrderBy(x => x.score))
        {
            PlanetTile t = new(site.id);
            if (!TileFinder.IsValidTileForNewSettlement(t)) continue;
            grid.GetTileNeighbors(t, neighbors);
            var sea = neighbors.Where(n => grid[n].PrimaryBiome == BiomeDefOf.Ocean);
            Log.Message($"[PowerYear] tile {site.id} {grid.LongLatOf(t)} elevation {grid[t].elevation} sea {string.Join(", ",sea.Select(n=>grid.LongLatOf(n)))}");
            return t;
        }
        throw new InvalidOperationException("No flat grassland coast.");
    }

    [Given("a flat grassland coast for power measurements", TimeoutSeconds = 420)]
    public static async Task Start(PickleContext ctx)
    {
        await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 30f);
        var previous = Current.Game;
        LongEventHandler.QueueLongEvent(() =>
        {
            MemoryUtility.ClearAllMapsAndWorld();
            Rand.PushState(5122);
            try
            {
                Current.ProgramState = ProgramState.Entry;
                Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
                Find.Scenario.PreConfigure();
                Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
                Current.Game.World = WorldGenerator.GenerateWorld(1f, "local-weather-11-dev", OverallRainfall.Normal,
                    OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
                Find.GameInitData.startingTile = Coast();
                Find.GameInitData.startingSeason = Season.Summer;
                Find.GameInitData.mapSize = 250;
                Find.Scenario.PostIdeoChosen();
                PageUtility.InitGameStart();
            }
            finally { Rand.PopState(); }
        }, "GeneratingMap", false, GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        await ctx.WaitUntil(() => Current.Game != null && Current.Game != previous &&
            Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
            Find.CurrentMap != null, 360f);
        await ctx.WaitTicks(2);
        var lw = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("PlanetsmithLocalWeather.LiveAtmosphere")).FirstOrDefault(t => t != null);
        if (GenFilePaths.SaveDataFolderPath.TrimEnd('/').EndsWith("v12"))
            ctx.Require(lw != null && (bool)AccessTools.Property(lw,"Active").GetValue(null)!, "1.2 inactive");
        Log.Message($"[PowerYear] {Find.CurrentMap.Tile} {GenTicks.TicksAbs} {string.Join(", ",LoadedModManager.RunningModsListForReading.Select(m => m.RootDir))}");
    }

    [Then("record sixty days of stock generation", TimeoutSeconds = 5400)]
    public static async Task Measure(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        var clock = Find.TickManager;
        clock.CurTimeSpeed = TimeSpeed.Paused;
        var origin = GenRadial.RadialCellsAround(map.Center, 75, true).First(c =>
            CellRect.CenteredOn(c, 12, 12).All(x => !x.Roofed(map) && x.GetEdifice(map) == null &&
                x.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy)));
        var turbine = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        var strip = WindTurbineUtility.CalculateWindCells(origin, Rot4.North, turbine.size).ToArray();
        void Maintain()
        {
            foreach (var cell in strip)
                foreach (var tree in cell.GetThingList(map).Where(t => t.def.blockWind && t is Plant).ToArray())
                    tree.Destroy();
        }
        Maintain();
        ThingWithComps Build(string name, int dx, int dz = 0)
        {
            var def = DefDatabase<ThingDef>.GetNamed(name);
            var pos = origin + new IntVec3(dx, 0, dz);
            foreach (var cell in GenAdj.OccupiedRect(pos, Rot4.North, def.size))
                foreach (var plant in cell.GetThingList(map).OfType<Plant>().ToArray()) plant.Destroy();
            var thing = ThingMaker.MakeThing(def, name == "Wall" ? ThingDefOf.BlocksGranite : GenStuff.DefaultStuffFor(def));
            thing.SetFactionDirect(Faction.OfPlayer);
            return (ThingWithComps)GenSpawn.Spawn(thing, pos, map, Rot4.North);
        }
        var wind = Build("WindTurbine", 0);
        var sun = Build("SolarGenerator", 6);
        // Hidden conduits avoid the separate storyteller short circuit. The battery
        // needs a supported roof before it is ever connected, even in clear weather.
        for (int x = 1; x < 10; x++)
            if ((origin + new IntVec3(x, 0, 0)).GetEdifice(map) == null)
                Build("HiddenConduit", x);
        var footprint = GenAdj.OccupiedRect(origin + new IntVec3(10, 0, 0), Rot4.North,
            DefDatabase<ThingDef>.GetNamed("Battery").size);
        foreach (var cell in footprint.ExpandedBy(1).EdgeCells)
            Build("Wall", cell.x - origin.x, cell.z - origin.z);
        var cells = footprint.ToArray();
        foreach (var cell in cells) map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
        var battery = Build("Battery", 10);
        var w = wind.GetComp<CompPowerPlantWind>();
        var s = sun.GetComp<CompPowerPlantSolar>();
        var b = battery.GetComp<CompPowerBattery>();
        map.powerNetManager.UpdatePowerNetsAndConnections_First();
        // Use the game's Perlin formula with a shared seed instead of a per-process map hash.
        ModuleBase noise = new Clamp(.04,2,new ScaleBias(1.5,.5,new Perlin(3.9999998989515007E-05,2,.5,4,101,QualityMode.Medium)));
        AccessTools.Field(typeof(WindManager),"windNoise").SetValue(map.windManager, noise);
        void CheckShelter()
        {
            if (!battery.Spawned || !cells[0].Roofed(map) || !cells[1].Roofed(map))
                throw new InvalidOperationException($"Battery missing or exposed at {GenTicks.TicksAbs}");
        }
        ctx.Require(cells.Length == 2 && cells.All(c => battery.OccupiedRect().Contains(c)), "Unexpected battery footprint");
        for (int i = 0; i < 251; i++)
        {
            CheckShelter();
            clock.DoSingleTick();
        }
        CheckShelter();
        ctx.Require(w.PowerNet != null && w.PowerNet == s.PowerNet && s.PowerNet == b.PowerNet,"Disconnected grid");
        b.SetStoredEnergyPct(.5f);
        float previousCharge = b.StoredEnergy;
        int start = GenTicks.TicksAbs;
        Log.Message($"[PowerYear] start {start} at {origin} {map.TileInfo.PrimaryBiome} {map.TileInfo.hilliness}");
        using var output = File.CreateText(Path.Combine(GenFilePaths.SaveDataFolderPath,"power.csv"));
        output.WriteLine("tick,weather,previous,blend,noise,wind,glow,temperature,windW,solarW,storedWd,windFault,solarFault,batteryFault,roofed");
        bool Repair(ThingWithComps thing)
        {
            if (!thing.Spawned) return true;
            if (thing.HitPoints < thing.MaxHitPoints) thing.HitPoints = thing.MaxHitPoints;
            var comp = thing.GetComp<CompBreakdownable>();
            if (comp?.BrokenDown != true) return false;
            comp.Notify_Repaired();
            return true;
        }
        var weather = map.weatherManager;
        for (int interval=1;interval<=14400;interval++)
        {
            // Pickle may advance a few ticks between frames. Sample at absolute deadlines.
            int target = start + 250 * interval;
            CheckShelter();
            while (GenTicks.TicksAbs < target)
            {
                // Fast stepping does not render. Refresh daylight for the stock panel.
                if ((target - GenTicks.TicksAbs) % 50 == 1) map.skyManager.SkyManagerUpdate();
                clock.DoSingleTick();
                CheckShelter();
            }
            int now = GenTicks.TicksAbs;
            // No live consumers. Normal loss at 5 W is only 0.021 Wd per sample.
            // CompPowerBattery.ReceiveCompSignal drains all charge on mechanical breakdown.
            // Read the fault before Repair clears it. Fail on every unexplained drop.
            if (previousCharge - b.StoredEnergy >= 0.1f)
            {
                bool broken = battery.GetComp<CompBreakdownable>().BrokenDown;
                Log.Message($"[PowerYear] drop {now} {previousCharge} to {b.StoredEnergy} Wd, " +
                    $"broken={broken} roof={cells.All(c => c.Roofed(map))} rain={weather.RainRate}");
                ctx.Require(broken, $"Unexpected battery discharge at {now}: {previousCharge} to {b.StoredEnergy} Wd");
            }
            previousCharge = b.StoredEnergy;
            // Replace lost instruments after logging the outage. Never substitute theoretical watts.
            bool windLost = !wind.Spawned, sunLost = !sun.Spawned;
            output.WriteLine(FormattableString.Invariant($"{now},{weather.curWeather.defName},{weather.lastWeather.defName},{weather.TransitionLerpFactor},{noise.GetValue(now,0,0)},{map.windManager.WindSpeed},{map.skyManager.CurSkyGlow},{map.mapTemperature.OutdoorTemp},{(windLost ? 0 : w.PowerOutput)},{(sunLost ? 0 : s.PowerOutput)},{b.StoredEnergy},{Repair(wind)},{Repair(sun)},{Repair(battery)},{cells.All(c => c.Roofed(map))}"));
            if (windLost || sunLost)
            {
                Log.Message($"[PowerYear] replace at {now} wind={windLost} solar={sunLost}");
                if (windLost) w = (wind = Build("WindTurbine", 0)).GetComp<CompPowerPlantWind>();
                if (sunLost) s = (sun = Build("SolarGenerator", 6)).GetComp<CompPowerPlantSolar>();
                map.powerNetManager.UpdatePowerNetsAndConnections_First();
            }
            if(interval%24==0)
            {
                Maintain();
                output.Flush();
                ctx.Require(now == start + interval*250 && wind.Spawned && sun.Spawned && battery.Spawned, $"Invalid station or tick {now} at {interval}");
                if(interval%240==0) Log.Message($"[PowerYear] day {interval/240}");
                await ctx.WaitFrames(1);
            }
        }
    }
}
