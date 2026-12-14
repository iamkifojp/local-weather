using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed record RainYear(IReadOnlyList<Precipitation> Absent, IReadOnlyList<Precipitation> Local);

internal static class TileRain
{
    private readonly record struct Options(WeatherTuning Tuning, bool Rain, bool Fog, bool Swing);
    private static System.WeakReference<World>? world;
    private static Options options;
    private static readonly Dictionary<int, RainYear?> cache = new();

    internal static RainYear? ForTile(PlanetTile tile)
    {
        if (!TileClimateReader.TryGetRootSurface(tile, out var current, out var surface) ||
            surface.Tiles[tile.tileId] is not { WaterCovered: false } data ||
            !WeatherOddsPatch.IsActive || !TemperatureSwingPatch.IsActive)
            return null;

        var settings = LocalWeatherMod.Settings;
        Options active = new(settings.Tuning, settings.RainActive, settings.FogActive, settings.SwingActive);
        if (world == null || !world.TryGetTarget(out var previous) || previous != current || options != active)
        {
            world = new(current);
            options = active;
            cache.Clear();
        }
        if (cache.TryGetValue(tile.tileId, out var year))
            return year;
        if (!TileClimateReader.TryGetTileClimate(tile, out var climate))
            return null; // The climate cache may still be loading.
        return cache[tile.tileId] = Read(tile, data, climate);
    }

    private static RainYear? Read(PlanetTile tile, Tile data, TileClimate climate)
    {
        var method = AccessTools.DeclaredMethod(typeof(WeatherDecider), "CurrentWeatherCommonality", [typeof(WeatherDef)]);
        if (method == null || Harmony.GetPatchInfo(method)?.Owners.Any(id => id != "iamkifojp.planetsmithlocalweather") != false ||
            data.PrimaryBiome?.baseWeatherCommonalities is not { } records ||
            !climate.Has(ClimateFields.AnnualRainfall | ClimateFields.AnnualTemperature) ||
            (options.Rain && !climate.Has(ClimateFields.MonsoonShare)) ||
            (options.Fog && !climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence)))
            return null;

        List<WeatherChoice> choices = [];
        foreach (var def in DefDatabase<WeatherDef>.AllDefsListForReading)
        {
            float weight = 0;
            foreach (var record in records)
            {
                if (record.weather != def) continue;
                weight = record.commonality * (def.commonalityRainfallFactor?.Evaluate(data.rainfall) ?? 1f);
                break;
            }
            // A tile feature can introduce weather missing from the biome.
            foreach (var mutator in data.Mutators)
                mutator.Worker?.MutateWeatherCommonalityFor(def, tile, ref weight);
            if (weight == 0) continue;
            if (ModsConfig.AnomalyActive && def.minMonolithLevel > 0)
                return null;
            var feature = KnownWeather.FeatureFor(def);
            var duration = def.durationRange;
            if (duration.min <= 0 || duration.max < duration.min) return null;
            choices.Add(new(weight, (duration.min + (double)duration.max) / 2, def.repeatable,
                def.temperatureRange.min, def.temperatureRange.max, def.rainRate > 0 && def.snowRate <= 0,
                def.snowRate > 0, feature == WeatherFeature.SeasonalRain, feature == WeatherFeature.CoastalFog));
        }
        return SampleYear(tile, data, choices.ToArray());
    }

    private static RainYear? SampleYear(PlanetTile tile, Tile data, WeatherChoice[] choices)
    {
        const int interval = GenDate.TicksPerHour * 3;
        const int years = 5;
        const int count = years * GenDate.TicksPerQuadrum / interval;
        var baseline = new ClimateSample[count];
        var local = new ClimateSample[count];
        var absent = new Precipitation[4];
        var adjusted = new Precipitation[4];
        float longitude = Find.WorldGrid.LongLatOf(tile).x;
        int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(longitude);
        float swing = TemperatureSwing.ForTile(tile).Factor;
        float fog = options.Fog ? WeatherOdds.TileFactor(WeatherFeature.CoastalFog, tile, start, out _) : 1;
        for (int quarter = 0; quarter < 4; quarter++)
        {
            int first = start + quarter * GenDate.TicksPerQuadrum;
            int q = (int)GenDate.Quadrum(first, longitude);
            for (int i = 0; i < count; i++)
            {
                int tick = first + i / years * interval + interval / 2;
                float season = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
                float variation = Find.World.tileTemperatures.OffsetFromDailyRandomVariation(tile, tick + i % years * GenDate.TicksPerYear);
                float sun = GenTemperature.OffsetFromSunCycle(tick, tile);
                float rain = options.Rain ? WeatherOdds.TileFactor(WeatherFeature.SeasonalRain, tile, tick, out _) : 1;
                // The loaded sun offset already includes our multiplier. Undo only our own contribution.
                baseline[i] = new(data.PrimaryBiome.constantOutdoorTemperature ?? (season + variation + sun / swing), 1, 1);
                local[i] = new(data.PrimaryBiome.constantOutdoorTemperature ?? (season + variation + sun), rain, fog);
            }
            if (!RainEstimate.TryAverage(choices, baseline, out absent[q]) ||
                !RainEstimate.TryAverage(choices, local, out adjusted[q]))
                return null;
        }
        return new(Array.AsReadOnly(absent), Array.AsReadOnly(adjusted));
    }
}
