using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

// 10b-2 audit: observe how the public Atmosphere Overhaul build consumes map wind.
// Reflection only, so the steps assembly never references Atmosphere Overhaul.
[PickleSteps]
public static class AtmosphereWindSteps
{
    private const string PackageId = "acutus.AtmosphereOverhaul.release";
    private const float TrialFactor = 1.1f;
    private static WindManager? target;

    private static void Scale(WindManager __instance, ref float __result)
    {
        if (__instance == target)
            __result *= TrialFactor;
    }

    private static Type Need(PickleContext ctx, string name)
    {
        var type = AccessTools.TypeByName(name);
        ctx.Require(type != null, $"Missing {name}");
        return type!;
    }

    // Same world and tile as the wind trial, with the tile's biome logged before the map is made.
    [Given("a disposable Atmosphere Overhaul colony", TimeoutSeconds = 180)]
    public static Task Start(PickleContext ctx) =>
        ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, LocalWeatherReleaseChecks.ElapsedWeatherMatrix.WorldSeed, () =>
        {
            // Atmosphere Overhaul builds the full globe, so tile IDs differ. Use the wind trial's coordinates.
            var layer = Find.WorldGrid.Surface;
            float lon = -22.04f * Mathf.Deg2Rad, lat = 17.39f * Mathf.Deg2Rad;
            var goal = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), -Mathf.Cos(lat) * Mathf.Cos(lon));
            var tile = RimWorld.Planet.PlanetTile.Invalid;
            float best = float.MaxValue;
            for (int i = 0; i < layer.TilesCount; i++)
            {
                var candidate = new RimWorld.Planet.PlanetTile(i);
                float distance = Vector3.Angle(layer.GetTileCenter(candidate).normalized, goal);
                if (distance < best && !layer.Tiles[i].WaterCovered && RimWorld.Planet.TileFinder.IsValidTileForNewSettlement(candidate))
                {
                    best = distance;
                    tile = candidate;
                }
            }
            var data = Find.WorldGrid[tile];
            Log.Message($"[AO audit] nearest land {Find.WorldGrid.LongLatOf(tile)} degrees={best:R}");
            var empty = DefDatabase<BiomeDef>.AllDefs.Where(b => b.baseWeatherCommonalities.NullOrEmpty()).Select(b => b.defName);
            Log.Message($"[AO audit] tile={tile} count={Find.WorldGrid.Surface.TilesCount} biome={data?.PrimaryBiome?.defName} " +
                $"weathers={data?.PrimaryBiome?.baseWeatherCommonalities?.Count} water={data?.WaterCovered} biomesWithoutWeather={string.Join(",", empty)}");
            return tile;
        });

    [Then("Atmosphere Overhaul wind ownership is recorded", TimeoutSeconds = 900)]
    public static async Task Record(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive(PackageId), "Atmosphere Overhaul is not active.");
        Map map = Find.CurrentMap;
        var component = map.components.FirstOrDefault(c => c.GetType().FullName == "AtmosphereOverhaul.RimWorld.AtmosphereMapComponent");
        ctx.Require(component != null, "No Atmosphere Overhaul map component.");
        var componentType = component!.GetType();
        var ambientMethod = AccessTools.Method(componentType, "GetAmbientWind");
        var ambientField = AccessTools.Field(componentType, "ambientWind");
        var choice = Need(ctx, "AtmosphereOverhaul.Simulation.Global.WeatherEngineChoice");
        var usesSimulator = AccessTools.Property(choice, "UsesSimulator");
        var globalWeather = AccessTools.Property(Need(ctx, "AtmosphereOverhaul.Patches.GlobalMapWeather"), "Enabled");
        var driven = (IDictionary)AccessTools.Field(Need(ctx, "AtmosphereOverhaul.Patches.WeatherDecider_GlobalWeatherPatch"), "driven").GetValue(null)!;
        var sampleMethod = Need(ctx, "AtmosphereOverhaul.RimWorld.GlobalAtmosphereInterface").GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "TryGetSample" && m.GetParameters() is { Length: 3 } p && p[0].ParameterType == typeof(Map));
        var cellWind = AccessTools.Method(Need(ctx, "AtmosphereOverhaul.RimWorld.AtmosphereInterface"), "TryGetWind");
        var settingsProperty = AccessTools.Property(Need(ctx, "AtmosphereOverhaul.AtmosphereOverhaulMod"), "Settings");
        var settings = settingsProperty.GetValue(null)!;
        var engineField = AccessTools.Field(settings.GetType(), "weatherEngine");
        var capture = AccessTools.Method(choice, "Capture");
        var cachedOutput = AccessTools.Field(typeof(CompPowerPlantWind), "cachedPowerOutput");
        ctx.Require(new object?[] { ambientMethod, ambientField, usesSimulator, globalWeather, sampleMethod, cellWind, engineField, capture, cachedOutput }
            .All(x => x != null), "An Atmosphere Overhaul member used by the audit is missing.");

        // One unobstructed turbine at the map centre, as in the wind trial.
        var def = DefDatabase<ThingDef>.GetNamed("WindTurbine");
        var center = map.Center;
        foreach (var cell in WindTurbineUtility.CalculateWindCells(center, Rot4.North, def.size))
        {
            map.roofGrid.SetRoof(cell, null);
            foreach (var blocker in cell.GetThingList(map).Where(t => t.def.blockWind).ToArray())
                blocker.Destroy();
        }
        var turbine = ((ThingWithComps)GenSpawn.Spawn(ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)), center, map, Rot4.North))
            .GetComp<CompPowerPlantWind>();

        string Snapshot(string label)
        {
            object?[] args = [map, Find.TickManager.TicksGame, null];
            bool global = (bool)sampleMethod!.Invoke(null, args)!;
            var ambient = (Vector2)ambientMethod.Invoke(component, null)!;
            var stored = (Vector2)ambientField.GetValue(component)!;
            var cells = turbine.parent.OccupiedRect().Cells.Select(c =>
            {
                object?[] a = [map, c, null];
                return (bool)cellWind.Invoke(null, a)! ? ((Vector2)a[2]!).magnitude : float.NaN;
            }).ToArray();
            string line = $"[AO audit] {label} tick={Find.TickManager.TicksGame} usesSimulator={usesSimulator.GetValue(null)} " +
                $"globalDrivesMapWeather={globalWeather.GetValue(null)} globalSample={global} " +
                $"weatherDriven={(driven.Contains(map.uniqueID) ? driven[map.uniqueID] : "unset")} weather={map.weatherManager.curWeather.defName} " +
                $"mapWind={map.windManager.WindSpeed:R} ambient={ambient.magnitude:R} storedAmbient={stored.magnitude:R} " +
                $"turbineCellWind={string.Join("/", cells.Select(x => x.ToString("R")))} turbineW={(float)cachedOutput.GetValue(turbine)!:R}";
            Log.Message(line);
            return line;
        }

        async Task Play(int ticks)
        {
            int until = Find.TickManager.TicksGame + ticks;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            while (Find.TickManager.TicksGame < until)
                await ctx.WaitTicks(250);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }

        var harmony = new Harmony("iamkifojp.localweather.tests.ao-audit");
        var method = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]);
        int engine = (int)engineField.GetValue(settings)!;
        try
        {
            // Default settings: simulator weather engine and global map weather.
            await Play(2 * GenDate.TicksPerHour);
            Snapshot("default");

            // Paired response at the same tick: does a base speed change reach AO's ambient wind?
            TileWindFactor.Strength = 0f; // pin off: a fresh profile may have opted in
            ctx.Require(TileWindFactor.ActiveStrength == 0f, "Regional wind must be off before a test postfix on base wind.");
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(AtmosphereWindSteps), nameof(Scale)));
            Vector2 Ambient() => (Vector2)ambientMethod.Invoke(component, null)!;
            float Pair(out float vanillaBefore, out float vanillaAfter, out float ambientBefore)
            {
                target = null;
                map.windManager.WindManagerTick();
                vanillaBefore = map.windManager.WindSpeed;
                ambientBefore = Ambient().magnitude;
                target = map.windManager;
                map.windManager.WindManagerTick();
                vanillaAfter = map.windManager.WindSpeed;
                float after = Ambient().magnitude;
                target = null;
                map.windManager.WindManagerTick();
                return after;
            }

            float ambientAfter = Pair(out float v0, out float v1, out float a0);
            Log.Message($"[AO audit] default paired mapWind={v0:R}->{v1:R} ambient={a0:R}->{ambientAfter:R}");
            ctx.Assert(Math.Abs(v1 - v0 * TrialFactor) <= 1e-5f * Math.Max(1f, v0), "Base wind factor did not reach map wind.");

            // Atmosphere Overhaul's vanilla-derived weather engine, chosen in its own settings.
            engineField.SetValue(settings, 1);
            capture.Invoke(null, [settings]);
            ambientAfter = Pair(out v0, out v1, out a0);
            Log.Message($"[AO audit] vanilla-derivation paired mapWind={v0:R}->{v1:R} ambient={a0:R}->{ambientAfter:R} " +
                $"storedAmbient={((Vector2)ambientField.GetValue(component)!).magnitude:R}");
            target = map.windManager;
            await Play(GenDate.TicksPerHour);
            Snapshot("vanilla-derivation with factor");
        }
        finally
        {
            target = null;
            harmony.Unpatch(method, HarmonyPatchType.Postfix, harmony.Id);
            engineField.SetValue(settings, engine);
            capture.Invoke(null, [settings]);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }
    }
}
