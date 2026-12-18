using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class WindBalance10eSteps
{
    [Then("I verify live storm lulls and gusts on DBH and VFE Power", TimeoutSeconds = 300)]
    public static async Task StormEquipment(PickleContext ctx)
    {
        ctx.Require(ModsConfig.IsActive("vanillaexpanded.vfepower") && ModsConfig.IsActive("dubwise.dubsbadhygiene"),
            "Use the combined VFE Power and DBH profile");
        LocalWeatherMod.Settings.ApplyPreset(WeatherPreset.Balanced);
        var (_, map) = await StartFreshWorld(ctx, FreshSeeds[0], "sea_facing_coast");
        var pos = map.Center + new IntVec3(-5, 0, 0);
        var def = DefDatabase<ThingDef>.GetNamed("VFE_AdvancedWindTurbine");
        var cells = WindTurbineUtility.CalculateWindCells(pos, Rot4.North, def.size).ToList();
        var turbine = SpawnClearWindBuilding(map, def.defName, pos, cells).GetComp<CompPowerPlant>();
        var (pump, _, _, _, _) = SetupDbhNetwork(map, map.Center + new IntVec3(10, 0, 0));
        var capacity = AccessTools.Property(pump.GetType(), "Capacity");
        float rated = (float)AccessTools.Field(pump.props.GetType(), "Capacity").GetValue(pump.props)!;
        var settings = AccessTools.TypeByName("VanillaPowerExpanded.VanillaPowerExpanded_Settings");
        float multiplier = (float)AccessTools.Field(settings, "advWindmillOutputMultiplier").GetValue(null)!;
        var results = new List<object>();
        int saved = GenTicks.TicksGame;
        try
        {
            TileWindFactor.Strength = 0.10f;
            map.weatherManager.curWeather = map.weatherManager.lastWeather = WeatherDefOf.Clear;
            int tick = FindTickWithSpeed(map, saved, s => s is > 0.45f and < 0.65f);
            int high = FindTickWithSpeed(map, saved, s => s >= 1.5f);
            float Measure(int at, StormType family, bool enabled, bool bounded)
            {
                Find.TickManager.DebugSetTicksGame(at);
                bool lull = family == StormType.Settled;
                map.weatherManager.curWeather = map.weatherManager.lastWeather =
                    lull ? WeatherDefOf.Clear : WeatherDef.Named("Rain");
                int now = GenTicks.TicksAbs;
                StormPresentationState.WindTrialEnabled = enabled;
                StormPresentationState.WindBoundedToTask10 = bounded;
                StormPresentationState.EffectOverride = m => m == map
                    ? new ScheduledWeather.ActiveStormEffect(family, lull ? StormWeather.Clear : StormWeather.Rain,
                        lull ? 0 : 1, lull ? 1 : 2, 1f, now - 10000, now + 10000, now - 5000, now + 5000, false)
                    : null;
                map.windManager.WindManagerTick();
                float speed = map.windManager.WindSpeed;
                for (int i = 0; i < 250; i++)
                {
                    turbine.CompTick();
                    pump.CompTick();
                }
                turbine.UpdateDesiredPowerOutput();
                float litersPerDay = (float)capacity.GetValue(pump)!;
                float usable = Math.Min(speed, TurbineCap);
                ctx.Assert(Math.Abs(turbine.PowerOutput + turbine.Props.PowerConsumption * multiplier * usable) < 0.01f,
                    $"VFE output mismatch at {speed}");
                ctx.Assert(Math.Abs(litersPerDay - rated * usable) < 0.01f, $"DBH capacity mismatch at {speed}");
                results.Add(new { family = family.ToString(), enabled, bounded, speed, watts = turbine.PowerOutput, litersPerDay });
                return speed;
            }
            foreach (var family in new[] { StormType.Settled, StormType.Squall })
            {
                float off = Measure(tick, family, false, false);
                float limited = Measure(tick, family, true, true);
                float full = Measure(tick, family, true, false);
                ctx.Assert(family == StormType.Settled ? full < off && limited <= off : full > off && limited >= off,
                    $"Wrong wind response for {family}");
            }
            ctx.Assert(Measure(high, StormType.Squall, true, false) >= TurbineCap, "Missing cap sample");
            Directory.CreateDirectory(".local/11e");
            File.WriteAllText(".local/11e/equipment.json", JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            Find.TickManager.DebugSetTicksGame(saved);
            StormPresentationState.Reset();
            TileWindFactor.ClearOverride();
        }
    }
}
