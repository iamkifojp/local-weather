// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class TurbineWindInput
{
    private static readonly ConditionalWeakTable<Map, TurbineWindInput> inputs = new();
    private readonly List<GameCondition> conditions = [];
    private float noise, factor, offset;

    // Capture the same sample as WindManagerTick, before local speed replaces the noise.
    internal static void Remember(Map map, float original)
    {
        var input = inputs.GetOrCreateValue(map);
        input.noise = original;
        input.factor = map.weatherManager.CurWindSpeedFactor;
        input.offset = map.weatherManager.CurWindSpeedOffset;
    }

    internal static float For(float wind, CompPowerPlantWind turbine)
    {
        var parent = turbine.parent;
        if (parent.def.defName != "WindTurbine" || turbine.GetType() != typeof(CompPowerPlantWind) ||
            !LiveAtmosphere.Active || !AtmosphereColonies.Controls(parent.Map, out var source) ||
            !inputs.TryGetValue(parent.Map, out var input))
            return wind;

        var settings = LocalWeatherMod.Settings;
        var map = parent.Map;
        float condition = input.Minimum(map);
        float artificial = ArtificialWind(map);
        float native = Math.Max(artificial, TurbinePower.NativeWind(input.noise, input.factor, Math.Max(input.offset, condition)));
        if (settings.TurbineSpeed == TurbineMode.Vanilla && settings.TurbineDirection == TurbineMode.Vanilla)
            return native;
        var local = source.At(GenTicks.TicksAbs);
        float speed = TurbinePower.Speed(settings.TurbineSpeed, native, local.LocalMs, Math.Max(condition, artificial));
        return TurbinePower.Output(settings.TurbineDirection, speed, local.LocalFrom, parent.Rotation.IsHorizontal);
    }

    private float Minimum(Map map)
    {
        conditions.Clear();
        map.gameConditionManager.GetAllGameConditionsAffectingMap(map, conditions);
        float minimum = 0f;
        foreach (var condition in conditions)
            minimum = Math.Max(minimum, condition.MinWindSpeed());
        return minimum;
    }

    private static float ArtificialWind(Map map)
    {
        float speed = 0f;
        foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.WindSource))
            speed = Math.Max(speed, thing.TryGetComp<CompWindSource>().wind);
        return speed;
    }
}
