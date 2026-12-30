// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The new weather of a planet the player is still choosing a site on. It is worked out once in the background, shared by
/// everything on the landing screen, and handed to the game when it starts. Main thread only.
/// </summary>
internal static class LandingPlanet
{
    private sealed class SiteYears(AtmosphereWorld planet, PlanetTile tile, int first, WeatherMoment[][] years) : WeatherSource
    {
        internal readonly AtmosphereWorld Planet = planet;
        internal readonly PlanetTile Tile = tile;
        internal readonly int First = first;
        private readonly long start = (long)first * AtmosphereSystems.YearHours;

        protected override bool Has(long hour) => hour >= start && hour < start + years.Length * (long)AtmosphereSystems.YearHours;
        protected override WeatherMoment Get(long hour) =>
            years[(int)((hour - start) / AtmosphereSystems.YearHours)][(int)((hour - start) % AtmosphereSystems.YearHours)];
    }

    private const int TilesAFrame = 16384;
    private static System.WeakReference<World>? owner;
    private static object? climate;
    private static AtmosphereTiles? copy;
    private static int start, frame = -1;
    private static ulong print;
    private static Task<AtmosphereWorld>? work;
    // The same planet with the typhoon settings of new games, when they are not normal.
    private static Task<AtmosphereWorld>? tuned;
    private static SiteYears? site;
    private static bool failed;

    /// <summary>Why the landing screen shows the 1.1 weather, or null. In English, for support.</summary>
    internal static string? Trouble { get; private set; }

    /// <summary>Whether the landing screen should speak for the new weather. False once it cannot run, because 1.1 will.</summary>
    internal static bool Applies => LiveAtmosphere.Wanted && TileTyphoons.BeforeLanding && Find.World is { } world && !(failed && Owns(world));

    private static bool Owns(World world) => owner != null && owner.TryGetTarget(out var mine) && ReferenceEquals(mine, world) &&
        ReferenceEquals(climate, PlanetsmithClimateCache.StormTrack);

    /// <summary>The planet, or null while it is still being worked out. Asking moves the work on by one step a frame.</summary>
    internal static AtmosphereWorld? Ready()
    {
        if (!Applies)
            return null;
        World world = Find.World;
        if (!Owns(world))
        {
            Clear();
            (owner, climate) = (new(world), PlanetsmithClimateCache.StormTrack);
        }
        try
        {
            if (work != null)
                return work.IsCompleted ? Tuned(work.GetAwaiter().GetResult()) : null;
            if (frame == Time.frameCount)
                return null;
            frame = Time.frameCount;
            if (!PlanetsmithWorldTiles.CopyBatch(ref copy, ref start, TilesAFrame, out string why) || copy == null)
                throw new InvalidOperationException(why);
            if (start < copy.LatitudeDeg.Length)
                return null;
            AtmosphereTiles tiles = copy;
            int seed = world.info.Seed;
            (copy, print) = (null, tiles.Fingerprint());
            work = Task.Run(() => AtmosphereWorld.Checked(tiles, seed));
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
        return null;
    }

    private static AtmosphereWorld? Tuned(AtmosphereWorld planet)
    {
        TyphoonHistory wanted = ColonyWeather.Typhoons;
        if (planet.Typhoons.Same(wanted))
            return planet;
        if (tuned is { IsCompleted: false })
            return null;
        if (tuned?.GetAwaiter().GetResult() is { } made && made.Typhoons.Same(wanted))
            return made;
        tuned = Task.Run(() => planet.With(wanted));
        return null;
    }

    /// <summary>The hours a colony on this tile would live through, for the year of landing and the next. Null while unknown.</summary>
    internal static WeatherSource? Hours(PlanetTile tile, long tick)
    {
        if (Ready() is not { } planet || tick < 0)
            return null;
        int year = (int)(tick / GenDate.TicksPerYear);
        if (site is { } known && known.Tile == tile && known.First == year && ReferenceEquals(known.Planet, planet))
            return known;
        try
        {
            if (!PlanetsmithWorldTiles.TrySite(tile, out var place, out var local))
                return null;
            double usual = planet.Expected(place);
            // The next year only when a five-day look ahead can reach it.
            bool late = tick % GenDate.TicksPerYear >= GenDate.TicksPerYear - 6L * GenDate.TicksPerDay;
            WeatherMoment[][] years = late ? [planet.Year(place, usual, year, local), planet.Year(place, usual, year + 1, local)]
                : [planet.Year(place, usual, year, local)];
            return site = new(planet, tile, year, years);
        }
        catch (Exception exception)
        {
            Fail(exception);
            return null;
        }
    }

    /// <summary>Hands the planet to the starting game, finished or not, if it was made from exactly these tiles. It is let go either way.</summary>
    internal static Task<AtmosphereWorld>? Take(World world, AtmosphereTiles tiles)
    {
        var made = Owns(world) && work is { IsFaulted: false } && print == tiles.Fingerprint() ? work : null;
        Clear();
        return made;
    }

    internal static void Clear()
    {
        (owner, climate, copy, start, frame, print, work, tuned, site, failed) = (null, null, null, 0, -1, 0, null, null, null, false);
        Trouble = null;
        LiveTyphoonMap.Forget();
        SiteForecast.Clear();
    }

    private static void Fail(Exception exception)
    {
        (copy, work, tuned, site, failed) = (null, null, null, null, true);
        Trouble = exception.ToString();
        Log.Warning($"[Local Weather] The new weather could not be worked out for the landing screen, which shows the 1.1 weather. {exception}");
    }
}
