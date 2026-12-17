using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class WindTrialSteps
{
    private static WindManager? target;
    private static float factor;

    // Only the disposable map in this scenario can receive the experimental factor.
    private static void Adjust(WindManager __instance, ref float __result)
    {
        if (__instance == target)
            __result = WindTrial.Adjust(__result, factor);
    }

    [Given("a disposable colony for the wind trial", TimeoutSeconds = 180)]
    public static Task Start(PickleContext ctx) =>
        ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, ElapsedWeatherMatrix.WorldSeed,
            () => new PlanetTile(ModsConfig.OdysseyActive ? 39151 : 53393));

    [Then("trial wind respects game bounds and drives wind equipment", TimeoutSeconds = 60)]
    public static void Measure(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(TileClimateReader.TryGetTileClimate(map.Tile, out var climate) &&
            climate.Has(ClimateFields.Continentality), "Missing continentality");
        var wind = map.windManager;
        var weather = map.weatherManager;
        var harmony = new Harmony("iamkifojp.localweather.tests.wind");
        var method = AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)]);
        int start = Find.TickManager.TicksGame;
        var current = weather.curWeather;
        var last = weather.lastWeather;
        float Sample(int hour)
        {
            Find.TickManager.DebugSetTicksGame(start + hour * 2500);
            wind.WindManagerTick();
            return wind.WindSpeed;
        }

        try
        {
            TileWindFactor.Strength = 0f; // pin off before control: a fresh profile may have opted in
            ctx.Require(TileWindFactor.ActiveStrength == 0f, "Regional wind must be off before a test postfix on base wind.");
            weather.curWeather = weather.lastWeather = WeatherDefOf.Clear;
            ctx.Require(weather.CurWindSpeedFactor == 1f && weather.CurWindSpeedOffset == 0f, "Need neutral weather");
            float[] control = Enumerable.Range(0, 1440).Select(Sample).ToArray();
            int moderate = Array.FindIndex(control, x => x is > 0.5f and < 1f);
            ctx.Require(moderate >= 0, "No usable wind sample");
            var equipment = new Equipment(map);
            var baseline = equipment.Read(ctx, Sample(moderate));

            harmony.Patch(method, postfix: new HarmonyMethod(typeof(WindTrialSteps), nameof(Adjust)));
            factor = WindTrial.Factor(climate.Continentality);
            target = wind;
            float[] trial = Enumerable.Range(0, control.Length).Select(Sample).ToArray();
            ctx.Assert(trial.SequenceEqual(control.Select(x => WindTrial.Adjust(x, factor))) &&
                trial.Average() != control.Average(), "Expected paired hourly adjustment");
            var adjusted = equipment.Read(ctx, Sample(moderate));
            Log.Message($"Wind trial tile={map.Tile} lonLat={Find.WorldGrid.LongLatOf(map.Tile)} inland={climate.Continentality} factor={factor} annual={control.Average()}->{trial.Average()} watts/pump={baseline}->{adjusted}");

            weather.curWeather = weather.lastWeather = DefDatabase<WeatherDef>.GetNamed("Rain");
            float rain = Sample(moderate);
            ctx.Assert(rain == trial[moderate] * weather.CurWindSpeedFactor, $"Unexpected rainy wind {rain}");
            weather.curWeather = weather.lastWeather = WeatherDefOf.Clear;
            target = null;
            ctx.Assert(control.SequenceEqual(Enumerable.Range(0, control.Length).Select(Sample)), "Off changed wind");
            if (ModsConfig.OdysseyActive)
            {
                target = wind;
                var def = DefDatabase<GameConditionDef>.GetNamed("WindyGameCondition");
                var windy = GameConditionMaker.MakeConditionPermanent(def);
                map.gameConditionManager.RegisterCondition(windy);
                try
                {
                    float minimum = Sample(moderate);
                    ctx.Assert(minimum >= 1.5f, $"Windy fell to {minimum}");
                    equipment.Read(ctx, minimum);
                }
                finally { windy.End(); }
            }
        }
        finally
        {
            target = null;
            harmony.Unpatch(method, HarmonyPatchType.Postfix, harmony.Id);
            Find.TickManager.DebugSetTicksGame(start);
            weather.curWeather = current;
            weather.lastWeather = last;
            wind.WindManagerTick();
        }
    }

    internal sealed class Equipment
    {
        private readonly CompPowerPlantWind turbine;
        private readonly ThingComp? pump;

        internal Equipment(Map map)
        {
            ThingWithComps Spawn(string name, int offset)
            {
                var def = DefDatabase<ThingDef>.GetNamed(name);
                var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
                var center = map.Center + new IntVec3(offset, 0, 0);
                foreach (var cell in WindTurbineUtility.CalculateWindCells(center, Rot4.North, def.size))
                {
                    map.roofGrid.SetRoof(cell, null);
                    foreach (var blocker in cell.GetThingList(map).Where(t => t.def.blockWind).ToArray())
                        blocker.Destroy();
                }
                return (ThingWithComps)GenSpawn.Spawn(thing, center, map, Rot4.North);
            }

            turbine = Spawn("WindTurbine", -15).GetComp<CompPowerPlantWind>();
            if (ModsConfig.IsActive("dubwise.dubsbadhygiene"))
                pump = Spawn("WindPump", 15).AllComps.Single(c => c.GetType().Name == "CompWindPump");
        }

        internal (float Watts, float? Capacity) Read(PickleContext ctx, float speed)
        {
            for (int i = 0; i < 250; ++i)
            {
                turbine.CompTick();
                pump?.CompTick();
            }
            turbine.UpdateDesiredPowerOutput();
            float usable = Math.Min(speed, 1.5f);
            float watts = turbine.PowerOutput;
            ctx.Assert(watts > 0 && Math.Abs(watts + turbine.Props.PowerConsumption * usable) <= 0.01f,
                $"Turbine {watts} W at {speed}");
            if (pump == null) return (watts, null);
            float rating = (float)AccessTools.Field(pump.props.GetType(), "Capacity").GetValue(pump.props)!;
            float water = (float)AccessTools.Property(pump.GetType(), "Capacity").GetValue(pump)!;
            ctx.Assert(water > 0 && Math.Abs(water - rating * usable) <= 0.01f, $"Pump {water} at {speed}");
            return (watts, water);
        }
    }
}
