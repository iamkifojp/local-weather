// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// What the landing screen and Weather tab say about a site in the new weather. Each site is worked out once in the
/// background. Main thread only.
/// </summary>
internal static class SiteForecast
{
    internal const string Waiting = "LocalWeather_SiteWait";
    private const int Kept = 64;

    private readonly record struct Rules(bool Incidents, bool Sand, bool OtherOwner);
    private readonly record struct Result(RainYear? Year, string? Reason);

    private static readonly Dictionary<int, Result> cache = [];
    private static readonly Queue<int> order = [];
    private static AtmosphereWorld? owner, preview;
    private static Rules rules;
    private static Task<SiteClimate>? work;
    private static int working;
    private static bool warned;

    /// <summary>True when forecasts must describe the new weather, even while it is still being worked out.</summary>
    internal static bool Applies => LiveTyphoonMap.Applies;

    /// <summary>The site, or null with the reason. Ask again each frame while the reason is <see cref="Waiting"/>.</summary>
    internal static RainYear? Read(PlanetTile tile, out string? reason)
    {
        reason = Waiting;
        if ((LiveAtmosphere.Planet ?? LandingPlanet.Ready()) is not { } planet)
            return null;
        if (!ReferenceEquals(owner, planet) || rules.Incidents != Incidents)
        {
            Clear();
            (owner, rules) = (planet, new(Incidents, KnownWeather.ForStage(StormWeather.Sandstorm) != null, StormStagePatch.HasOtherOwner()));
        }
        if (work is { IsCompleted: true } done)
        {
            work = null;
            try
            {
                Save(working, new(Describe(done.GetAwaiter().GetResult()), null));
            }
            catch (Exception exception)
            {
                Fail(working, exception);
            }
            // In play this is asked rarely, so the memory goes back.
            if (LiveAtmosphere.Active)
                preview = null;
        }
        if (cache.TryGetValue(tile.tileId, out var known))
        {
            reason = known.Reason;
            return known.Year;
        }
        if (work != null)
            return null;
        try
        {
            if (Inputs(tile, out string? why) is not { } site)
            {
                Save(tile.tileId, new(null, reason = why));
                return null;
            }
            AtmosphereWorld from = preview ??= planet.Preview();
            working = tile.tileId;
            work = Task.Run(() => SiteClimate.Of(from, site));
        }
        catch (Exception exception)
        {
            Fail(tile.tileId, exception);
        }
        return null;
    }

    private static bool Incidents => TemperatureExtremesPatch.IncidentsActive && TemperatureExtremes.IncidentsEnabled;

    private static SiteInputs? Inputs(PlanetTile tile, out string? why)
    {
        why = "LocalWeather_SiteOtherMod";
        if (rules.OtherOwner)
            return null;
        if ((why = TileRain.PermanentCondition(tile.Tile)) != null)
            return null;
        why = "LocalWeather_RainClimate";
        if (!PlanetsmithWorldTiles.TrySite(tile, out var place, out var local) || !TemperatureExtremes.TryMultiplier(tile, out float m))
            return null;
        var season = new float[AtmosphereSystems.YearHours];
        for (int h = 0; h < season.Length; h++)
            season[h] = GenTemperature.GetTemperatureFromSeasonAtTile(h * GenDate.TicksPerHour, tile);
        why = null;
        bool incidents = rules.Incidents;
        return new(place, local, season, tile.Tile.PrimaryBiome.constantOutdoorTemperature,
            GenDate.LocalTicksOffsetFromLongitude(Find.WorldGrid.LongLatOf(tile).x), rules.Sand,
            incidents ? m * TemperatureRange.HeatPerVariation : TemperatureRange.VanillaHeatWave,
            incidents ? m * TemperatureRange.ColdPerVariation : TemperatureRange.VanillaColdSnap,
            incidents ? m * TemperatureRange.VolcanicPerVariation : TemperatureRange.VanillaVolcanicWinter);
    }

    // The chart, rain numbers and season letters read the same record as 1.1's.
    private static RainYear Describe(SiteClimate site) =>
        new(site.Quarters, site.Quarters, site.Months, site.Months) { Range = site.Range, QuadrumRanges = site.QuarterRanges, Live = site };

    private static void Save(int tile, Result result)
    {
        if (!cache.ContainsKey(tile))
        {
            if (order.Count >= Kept)
                cache.Remove(order.Dequeue());
            order.Enqueue(tile);
        }
        cache[tile] = result;
    }

    private static void Fail(int tile, Exception exception)
    {
        Save(tile, new(null, "LocalWeather_RainSampling"));
        if (warned)
            return;
        warned = true;
        Log.Warning($"[Local Weather] The new weather at tile {tile} could not be described. {exception}");
    }

    internal static void Clear()
    {
        cache.Clear();
        order.Clear();
        (owner, preview, rules, work) = (null, null, default, null);
    }
}
