// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed record RainYear(IReadOnlyList<Precipitation> Absent, IReadOnlyList<Precipitation> Local,
    IReadOnlyList<Precipitation> AbsentTwelfths, IReadOnlyList<Precipitation> LocalTwelfths)
{
    internal IReadOnlyList<Precipitation>? WithoutEpisodes { get; init; }
    internal IReadOnlyList<RainRange>? QuadrumRanges { get; init; }
    internal RainRange? Range { get; init; }
    internal bool SeasonalRainDisabled { get; init; }
    /// <summary>The whole site when the new weather supplied these numbers.</summary>
    internal SiteClimate? Live { get; init; }
}

internal static class TileRain
{
    internal const int StormYears = 20;
    private readonly record struct Options(WeatherTuning Tuning, bool Rain, bool Fog, bool Swing,
        int HighestLevel, bool AmbientHorror, int Years, bool Episodes, bool Typhoons, bool Variation);
    private readonly record struct Result(RainYear? Year, string? Reason);
    private static System.WeakReference<World>? world;
    private static Options options;
    private static RainCompatibility compatibility = new();
    private static readonly Dictionary<int, Result> cache = new();

    internal static RainYear? ForTile(PlanetTile tile) => ForTile(tile, out _, out _);

    internal static RainYear? ForTile(PlanetTile tile, out RainCompatibility? policy, out string? reason)
    {
        policy = null;
        reason = "LocalWeather_RainUnavailable";
        if (!TileClimateReader.TryGetRootSurface(tile, out var current, out var surface) ||
            surface.Tiles[tile.tileId] is not { WaterCovered: false } data)
            return null;
        if (SiteForecast.Applies)
            return SiteForecast.Read(tile, out reason);
        if (!WeatherOddsPatch.IsActive || !TemperatureSwingPatch.IsActive)
            return null;

        var settings = LocalWeatherMod.Settings;
        // Setup installs the storyteller before site selection. Find.Anomaly itself
        // dereferences Current.Game, and its mode getter assumes a storyteller.
        int level = 0;
        bool ambient = false;
        if (ModsConfig.AnomalyActive && Current.Game != null)
        {
            level = Find.Anomaly?.HighestLevelReached ?? 0;
            ambient = Find.Storyteller?.difficulty?.AnomalyPlaystyleDef == AnomalyPlaystyleDefOf.AmbientHorror;
        }
        Options active = new(settings.Tuning, settings.RainActive, settings.FogActive, settings.SwingActive,
            level, ambient, ScheduledWeather.ExtendedTrial ? StormYears : 5,
            ScheduledWeather.ExtendedTrial && ScheduledWeather.IsActive,
            ScheduledWeather.TyphoonTrial && ScheduledWeather.IsActive,
            TemperatureExtremesPatch.VariationActive && TemperatureExtremes.VariationEnabled);
        if (world == null || !world.TryGetTarget(out var previous) || previous != current || options != active || compatibility.Changed())
        {
            world = new(current);
            options = active;
            cache.Clear();
            compatibility = RainCompatibility.Inspect();
        }
        policy = compatibility;
        if (policy.Blockers != null) return null;
        if (!cache.TryGetValue(tile.tileId, out var result))
        {
            reason = "LocalWeather_RainClimate";
            if (!TileClimateReader.TryGetTileClimate(tile, out var climate))
                return null; // Retry while the climate cache is loading.
            result = cache[tile.tileId] = Read(tile, data, climate);
        }
        reason = result.Reason;
        return result.Year;
    }

    private static Result Read(PlanetTile tile, Tile data, TileClimate climate)
    {
        if (data.PrimaryBiome?.baseWeatherCommonalities is not { } records ||
            !climate.Has(ClimateFields.AnnualRainfall | ClimateFields.AnnualTemperature) ||
            (options.Rain && !climate.Has(ClimateFields.MonsoonShare)) ||
            (options.Fog && !climate.Has(ClimateFields.CoastalAnomaly | ClimateFields.CoastalInfluence)))
            return new(null, "LocalWeather_RainClimate");

        if (PermanentCondition(data) is { } condition)
            return new(null, condition);

        List<WeatherChoice> choices = [];
        List<WeatherDef>? defs = options.Episodes ? [] : null;
        bool removedRain = false, removedSeasonal = false;
        foreach (var def in DefDatabase<WeatherDef>.AllDefsListForReading)
        {
            if (ModsConfig.AnomalyActive && def.minMonolithLevel > options.HighestLevel &&
                !(def.canOccurInAmbientHorror && options.AmbientHorror))
                continue;
            float weight = BaseWeight(tile, data, records, def, data.rainfall);
            if (weight == 0) continue;
            bool rain = def.rainRate > 0 && def.snowRate <= 0;
            var feature = KnownWeather.FeatureFor(def);
            if (compatibility.Disabled(def.defName))
            {
                removedRain |= rain;
                removedSeasonal |= feature == WeatherFeature.SeasonalRain;
                continue;
            }
            var duration = def.durationRange;
            if (duration.min <= 0 || duration.max < duration.min)
                return new(null, "LocalWeather_RainInvalidWeather");
            defs?.Add(def);
            choices.Add(new(weight, duration.min, duration.max, def.repeatable,
                def.temperatureRange.min, def.temperatureRange.max, rain,
                def.snowRate > 0, feature == WeatherFeature.SeasonalRain, feature == WeatherFeature.CoastalFog));
        }
        var year = SampleYear(tile, data, choices.ToArray(), defs, removedRain && !choices.Exists(c => c.Rain));
        if (year == null) return new(null, "LocalWeather_RainSampling");
        if (removedSeasonal && !choices.Exists(c => c.ScaleRain))
            year = year with { SeasonalRainDisabled = true };
        return new(year, null);
    }

    // Permanent map conditions can veto the biome odds before mutators run.
    // Odyssey Windy, for example, suppresses Fog and FoggyRain.
    internal static string? PermanentCondition(Tile data)
    {
        foreach (var mutator in data.Mutators)
            if (mutator.additionalGameConditions is { Count: > 0 })
                return mutator.additionalGameConditions.Exists(c => c.defName == "WindyGameCondition")
                    ? "LocalWeather_RainWindy" : "LocalWeather_RainCondition";
        return null;
    }

    /// <summary>The tile's own weight for a weather before any live condition: biome, rainfall and tile features.</summary>
    internal static float BaseWeight(PlanetTile tile, Tile data, List<WeatherCommonalityRecord> records,
        WeatherDef def, float rainfall)
    {
        float weight = 0;
        foreach (var record in records)
        {
            if (record.weather != def) continue;
            weight = record.commonality * (def.commonalityRainfallFactor?.Evaluate(rainfall) ?? 1f);
            break;
        }
        // A tile feature can introduce weather missing from the biome.
        foreach (var mutator in data.Mutators)
            mutator.Worker?.MutateWeatherCommonalityFor(def, tile, ref weight);
        return weight;
    }

    private static RainYear? SampleYear(PlanetTile tile, Tile data, WeatherChoice[] choices, List<WeatherDef>? defs, bool rainDisabled)
    {
        const int interval = GenDate.TicksPerHour * 2;
        int years = options.Years;
        const int quarter = GenDate.TicksPerQuadrum / interval;
        const int year = GenDate.TicksPerYear / interval;
        var baseline = new ClimateSample[years * year];
        var local = new ClimateSample[years * year];
        var absent = new Precipitation[4];
        var adjusted = new Precipitation[4];
        var absentMonths = new Precipitation[12];
        var localMonths = new Precipitation[12];
        float longitude = Find.WorldGrid.LongLatOf(tile).x;
        int start = GenDate.TicksPerYear - (int)GenDate.LocalTicksOffsetFromLongitude(longitude);
        float swing = TemperatureSwing.ForTile(tile).Factor;
        float variety = TemperatureExtremes.VariationFor(tile);
        float fog = options.Fog ? WeatherOdds.TileFactor(WeatherFeature.CoastalFog, tile, start, out _) : 1;
        var temperatures = Find.World.tileTemperatures;
        bool landing = Current.ProgramState != ProgramState.Playing;
        var variation = landing ? LandingTemperature.ForTile(tile) : null;
        if (landing && variation == null) return null;
        for (int i = 0; i < year; i++)
        {
            int tick = start + i * interval + interval / 2;
            float season = GenTemperature.GetTemperatureFromSeasonAtTile(tick, tile);
            float sun = GenTemperature.OffsetFromSunCycle(tick, tile);
            float rain = options.Rain ? WeatherOdds.TileFactor(WeatherFeature.SeasonalRain, tile, tick, out _) : 1;
            for (int y = 0; y < years; y++)
            {
                int sampleTick = tick + y * GenDate.TicksPerYear;
                float daily = variation?.Invoke(sampleTick) ?? temperatures.OffsetFromDailyRandomVariation(tile, sampleTick);
                // Undo only our own multipliers for the absent trajectory.
                baseline[i + y * year] = new(data.PrimaryBiome.constantOutdoorTemperature ?? (season + daily / variety + sun / swing), 1, 1);
                local[i + y * year] = new(data.PrimaryBiome.constantOutdoorTemperature ?? (season + daily + sun), rain, fog);
            }
        }
        int[]? scheduled = null;
        if (defs != null)
        {
            // Typical local year over the same local temperature trajectories, including a lead-in.
            int from = start - GenDate.TicksPerQuadrum;
            if (!ScheduledWeather.TryPlan(tile, from, start + years * GenDate.TicksPerYear, out var episodes)) return null;
            // Long-term climate includes the same ocean tracks before and after landing.
            // The temporary settlement grace period is not a property of the tile.
            var passes = options.Typhoons ? TileTyphoons.Between(tile, from, start + years * GenDate.TicksPerYear) : null;
            bool torrential = passes is { Count: > 0 } && TileStormReader.TryRead(tile, out var inputs, out _) &&
                inputs.Supported.HasFlag(StormPotential.Torrential);
            scheduled = new int[local.Length + quarter];
            Array.Fill(scheduled, -1);
            for (int i = 0; i < scheduled.Length; i++)
            {
                int tick = from + i * interval + interval / 2;
                StormWeather weather;
                if (passes is { Count: > 0 } && TyphoonSchedule.WeatherAt(passes, tick) is { } tropical)
                    weather = ScheduledWeather.ResolveTorrential(tropical, torrential);
                else
                {
                    if (StormSchedule.At(episodes, tick) is not { } stage) continue;
                    float temp = local[(i + local.Length - quarter) % local.Length].Temperature;
                    weather = ScheduledWeather.LocalWeather(stage, temp);
                }
                if (KnownWeather.ForStage(weather) is { } def)
                    // Our torrential rain in temperate forest is not among the biome's own weathers, so it counts as rain.
                    scheduled[i] = defs.IndexOf(KnownWeather.AskFor(def, data.PrimaryBiome));
            }
        }
        if (!RainEstimate.TryYear(choices, baseline, interval, quarter, absent, absentMonths, start) ||
            !RainEstimate.TryYear(choices, local, interval, quarter, adjusted, localMonths, start, scheduled))
            return null;
        // Keep all local weather settings identical when isolating the net effect of episodes.
        Precipitation[]? ordinary = null;
        // Even when another mod disables liquid rain, snow can still gain a storm cap.
        if (scheduled != null && (!rainDisabled || Array.Exists(choices, c => c.Snow)))
        {
            ordinary = new Precipitation[4];
            if (!RainEstimate.TryYear(choices, local, interval, quarter, ordinary, startTick: start))
                return null;
        }
        // No eligible samples normally means uncertain thaw dates. A settings
        // veto on every rain choice instead gives a known zero in both years.
        if (rainDisabled)
        {
            foreach (var periods in new[] { absent, adjusted, absentMonths, localMonths })
                for (int i = 0; i < periods.Length; i++)
                    periods[i] = periods[i] with { Reliable = true };
        }
        // The whole-year spread can be useful even when uncertain thaw dates rule out a quarterly estimate.
        var quadrums = new RainRange[4];
        var range = !rainDisabled && Array.Exists(choices, c => c.Rain)
            ? RainRange.Estimate(choices, local, interval, quarter, scheduled, quadrums) : null;
        return new(Array.AsReadOnly(absent), Array.AsReadOnly(adjusted),
            Array.AsReadOnly(absentMonths), Array.AsReadOnly(localMonths))
        {
            WithoutEpisodes = ordinary == null ? null : Array.AsReadOnly(ordinary),
            Range = range,
            QuadrumRanges = range.HasValue ? Array.AsReadOnly(quadrums) : null
        };
    }
}
