using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

public static partial class StormScheduleSteps
{
    // Probe only. Never install a RainRate patch in the runtime mod or edit shared Defs.
    private static void HeavyRain(WeatherManager __instance, ref float __result)
    {
        var map = __instance.map;
        if (ScheduledWeather.IsActive && ScheduledWeather.Current(map) is { Weather: StormWeather.RainyThunderstorm } s &&
            __instance.curWeather.defName == "RainyThunderstorm" &&
            Duration(map.weatherDecider) - __instance.curWeatherAge + 1 == s.End - GenTicks.TicksAbs)
            __result += .5f * __instance.TransitionLerpFactor;
    }

    [Then("I compare heavier scheduled rain with the normal rain rate", TimeoutSeconds = 180)]
    public static void CompareRate(PickleContext ctx)
    {
        var manager = MapAt(home).weatherManager;
        while (GenTicks.TicksAbs < storm.Start + 4100) Find.TickManager.DoSingleTick();
        var def = manager.curWeather;
        var overlays = def.Worker.overlays.ToArray();
        var volume = AccessTools.Method(typeof(WeatherManager), "VolumeOfAmbientSound");
        float[] Volumes() => def.ambientSounds.Select(sound => (float)volume.Invoke(manager, [sound])!).ToArray();
        var sounds = Volumes();
        ctx.Require(def.defName == "RainyThunderstorm" && manager.RainRate == 1, "Full thunderstorm expected");
        var getter = AccessTools.PropertyGetter(typeof(WeatherManager), nameof(WeatherManager.RainRate));
        var patch = new Harmony(HarmonyId + ".intensity");
        var ordinary = MapAt(coldCoast);
        Ordinary(ordinary, "RainyThunderstorm", 5000);
        var target = MapAt(near);
        void CompareFire(string label)
        {
            var trials = Enumerable.Range(1, 4).Select(seed => Burn(target, .8, seed, StormWeather.RainyThunderstorm)).ToArray();
            Log.Message($"[Intensity] {label} relief={string.Join(",", trials.Select(r => r.Relief))} ticks");
        }
        try
        {
            patch.Patch(getter, postfix: new HarmonyMethod(typeof(StormScheduleSteps), nameof(HeavyRain)));
            ctx.Assert(manager.RainRate == 1.5f && def.rainRate == 1 && ordinary.weatherManager.RainRate == 1,
                "Rate isolated to the scheduled storm");
            ctx.Assert(overlays.SequenceEqual(def.Worker.overlays) && sounds.SequenceEqual(Volumes()),
                "Changing rain rate should leave overlays and sound mix alone");
            Log.Message($"[Intensity] scheduled={manager.RainRate} ordinary={ordinary.weatherManager.RainRate} overlays={overlays.Length} sounds={sounds.Length}");
            Burn(target, .8, 1, null);
            CompareFire("heavy");
        }
        finally { patch.Unpatch(getter, HarmonyPatchType.Postfix, patch.Id); }
        CompareFire("normal");
    }
}
