// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The new weather in a running game. The planet is worked out on the loading screen when the player has ticked the box,
/// and each colony keeps its current year by the hour. The forecast is rebuilt on load. Without it, or if anything is missing, 1.1 applies.
/// </summary>
internal static class LiveAtmosphere
{
    // Days into the year when the next one is worked out in the background.
    private const int PrepareDay = 45;
    private const int TicksPerDay = 24 * WeatherSource.TicksPerHour;

    private sealed class WorkCount
    {
        internal int Active;
    }

    /// <summary>A colony's known years. Reading is safe on any thread while the next year is being made.</summary>
    private sealed class Colony(AtmosphereWorld atmosphere, PlanetTile tile, AtmospherePlace place, AtmosphereLocalWind local, WorkCount workCount) : WeatherSource
    {
        private const int YearHours = AtmosphereSystems.YearHours;

        private volatile Tuple<int, WeatherMoment[]>[] years = [];
        private readonly Dictionary<TyphoonDial, double> usual = [];
        private Task? work;

        internal readonly PlanetTile Tile = tile;
        internal (PlanetTile, AtmospherePlace, AtmosphereLocalWind) Site => (Tile, place, local);

        internal override StormPlace Place { get; } = new((float)place.Dampness, (float)place.Inland, (float)place.Monsoon, (float)place.LatitudeDeg);

        protected override bool Has(long hour) => Find(hour) != null;

        protected override WeatherMoment Get(long hour) =>
            Find(hour) is { } year ? year[(int)(hour - Math.DivRem(hour, YearHours).Quotient * YearHours)]
                : throw new InvalidOperationException($"Hour {hour} is not ready.");

        private WeatherMoment[]? Find(long hour)
        {
            if (hour < 0)
                return null;
            foreach (var (year, hours) in years)
                if (year == hour / YearHours)
                    return hours;
            return null;
        }

        internal void Make(int year)
        {
            var made = Tuple.Create(year, atmosphere.Lived(place, year, local, usual));
            // A reload just after New Year can land in a storm that already had its flood or tornado opportunity.
            // Only recover the earlier year when the starting colony actually has a cross-year passage.
            long first = (long)year * YearHours;
            if (year > 0 && years.Length == 0 && (TornadoThresholds.Thunderstorm(made.Item2[0]) ||
                Array.Exists(made.Item2, m => m.RainPassage?.FirstHour < first || m.Passage?.FirstHour < first)))
                years = [Tuple.Create(year - 1, atmosphere.Lived(place, year - 1, local, usual))];
            // The year before stays until the one after is ready.
            years = [.. Array.FindAll(years, y => Math.Abs(y.Item1 - year) == 1), made];
        }

        private void MakeLater(int year)
        {
            Interlocked.Increment(ref workCount.Active);
            try
            {
                Make(year);
            }
            finally
            {
                if (Interlocked.Decrement(ref workCount.Active) == 0)
                    atmosphere.Rest();
            }
        }

        /// <summary>Main thread. Starts whatever will be needed soon, never two at once.</summary>
        internal void Prepare(long tick)
        {
            if (work is { IsCompleted: false })
                return;
            if (work is { IsFaulted: true })
                throw new InvalidOperationException("A year of weather could not be worked out.", work.Exception);
            work = null;
            if (tick < 0)
                return;
            int year = (int)(tick / TicksPerDay / 60), day = (int)(tick / TicksPerDay % 60);
            if (!Covers(tick))
                work = Task.Run(() => MakeLater(year));
            else if (day >= PrepareDay && !Covers(tick + (60L - PrepareDay) * TicksPerDay))
                work = Task.Run(() => MakeLater(year + 1));
        }
    }

    private static System.WeakReference<World>? owner;
    private static AtmosphereWorld? atmosphere;
    private static Colony[] colonies = [];
    private static WorkCount workCount = new();
    // Counts starts, so a result that arrives after a newer start or a stop is thrown away.
    private static int run;
    private static bool working;

    /// <summary>What the last preparation took, for tests and the log.</summary>
    internal static (double CopyMs, double WorkMs) Took { get; private set; }

    /// <summary>The planet in play, or null while 1.1 applies.</summary>
    internal static AtmosphereWorld? Planet => Active ? atmosphere : null;

    internal static AtmosphereSystems? PreviewSystems() => Active ? atmosphere!.PreviewSystems() : null;

    /// <summary>Whether a planet is being worked out now.</summary>
    internal static bool Working => working;

    /// <summary>Why the new weather could not run in this game, or null. In English, for the log and support.</summary>
    internal static string? Trouble { get; private set; }

    internal static bool Wanted => ColonyWeather.Chosen && !LocalWeatherMod.Settings.IsApiOnly;

    /// <summary>True while the new weather runs on the current world.</summary>
    internal static bool Active
    {
        get
        {
            if (atmosphere == null)
                return false;
            if (owner != null && owner.TryGetTarget(out var world) && ReferenceEquals(world, Find.World))
                return true;
            if (UnityData.IsInMainThread)
                Stop();
            return false;
        }
    }

    internal static bool Controls(PlanetTile tile, long tick, [NotNullWhen(true)] out WeatherSource? source)
    {
        source = null;
        if (!Active)
            return false;
        Colony[] all = colonies;
        for (int i = 0; i < all.Length; i++)
            if (all[i].Tile == tile && all[i].Covers(tick))
            {
                source = all[i];
                return true;
            }
        return false;
    }

    internal static bool Fits(Map? map) => map is { Disposed: false, IsPocketMap: false } && map.Tile.Valid &&
        TileClimateReader.TryGetRootSurface(map.Tile, out _, out _);

    /// <summary>Called from each map's weather clock. Adds new colonies, drops lost ones and gets the next year ready.</summary>
    internal static void Prepare(Map map)
    {
        if (!Active)
            return;
        try
        {
            foreach (Colony known in colonies)
                if (known.Tile == map.Tile)
                {
                    known.Prepare(GenTicks.TicksAbs);
                    return;
                }
            if (!Fits(map))
                return;
            if (!PlanetsmithWorldTiles.TrySite(map.Tile, out var place, out var local))
            {
                // The two kinds of weather never share a world, because 1.1 storms are on or off for all of it.
                Stop();
                WarnIncomplete(map.Tile);
                return;
            }
            Colony colony = new(atmosphere!, map.Tile, place, local, workCount);
            colonies = [.. Array.FindAll(colonies, c => Find.Maps.Exists(m => m.Tile == c.Tile)), colony];
            colony.Prepare(GenTicks.TicksAbs);
            Find.World.tileTemperatures.ClearCaches();
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    /// <summary>A game was started or loaded. The world is read once the loading steps before this one are over.</summary>
    internal static void GameReady()
    {
        ColonyWeather.Begin(Current.Game);
        Stop();
        if (Wanted)
            LongEventHandler.ExecuteWhenFinished(Start);
        else
        {
            LandingPlanet.Clear();
            ColonyWeather.TellOnce();
        }
    }

    /// <summary>The settings window was closed.</summary>
    internal static void SettingsChanged()
    {
        bool changed = ColonyWeather.ApplyTyphoons();
        if (!Wanted)
            Stop();
        else if (Current.ProgramState != ProgramState.Playing)
            return;
        else if (working ? changed : !Active)
            Start();
        else if (changed)
            Change();
    }

    private static void Start()
    {
        Stop();
        if (!Wanted || Current.ProgramState != ProgramState.Playing || Find.World is not { } world)
            return;
        long start = Stopwatch.GetTimestamp();
        List<(PlanetTile Tile, AtmospherePlace Place, AtmosphereLocalWind Local)> places = [];
        if (!PlanetsmithWorldTiles.TryCopy(out var tiles, out string why))
        {
            LandingPlanet.Clear();
            Trouble = why;
            ColonyWeather.Fallback();
            Log.Warning($"[Local Weather] The new weather cannot run here: {why}. The 1.1 weather applies.");
            return;
        }
        // The landing screen may have worked this planet out already.
        var begun = LandingPlanet.Take(world, tiles);
        foreach (Map map in Find.Maps)
            if (Fits(map) && !places.Exists(p => p.Tile == map.Tile))
            {
                if (!PlanetsmithWorldTiles.TrySite(map.Tile, out var place, out var local))
                {
                    WarnIncomplete(map.Tile);
                    return;
                }
                places.Add((map.Tile, place, local));
            }
        int seed = world.info.Seed;
        double copied = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Work(world, places, copied, () =>
        {
            AtmosphereWorld calculated;
            try
            {
                calculated = begun?.GetAwaiter().GetResult() ?? AtmosphereWorld.Checked(tiles, seed);
            }
            catch (Exception) when (begun is { IsFaulted: true })
            {
                calculated = AtmosphereWorld.Checked(tiles, seed);
            }
            (tiles, begun) = (null, null);      // the game may hold on to this step for a while
            return calculated;
        });
    }

    /// <summary>The typhoon settings changed. The same planet goes on, and only what comes next is different.</summary>
    private static void Change()
    {
        AtmosphereWorld? planet = atmosphere;
        Work(Find.World, [.. Array.ConvertAll(colonies, c => c.Site)], 0, () =>
        {
            var from = planet!;
            planet = null;
            return from;
        });
    }

    private static void Work(World world, List<(PlanetTile Tile, AtmospherePlace Place, AtmosphereLocalWind Local)> places, double copied, Func<AtmosphereWorld> read)
    {
        List<Colony> found = [];
        WorkCount count = new();
        TyphoonHistory typhoons = ColonyWeather.Typhoons;
        int tick = Math.Max(0, GenTicks.TicksAbs), year = tick / TicksPerDay / 60, day = tick / TicksPerDay % 60, mine = ++run;
        AtmosphereWorld? made = null;
        working = true;
        LongEventHandler.QueueLongEvent(() =>
        {
            long from = Stopwatch.GetTimestamp();
            AtmosphereWorld calculated = read().With(typhoons);
            foreach (var (tile, place, local) in places)
            {
                Colony colony = new(calculated, tile, place, local, count);
                colony.Make(year);
                if (day >= PrepareDay)
                    colony.Make(year + 1);
                found.Add(colony);
            }
            calculated.Rest();
            CloudShadows.Prepare();
            Took = (copied, Stopwatch.GetElapsedTime(from).TotalMilliseconds);
            made = calculated;
        }, "LocalWeather_PreparingWeather", true, exception =>
        {
            working = false;
            Fail(exception);
        }, callback: () =>
        {
            working = false;
            if (made == null || mine != run || !Wanted || !ReferenceEquals(world, Find.World))
                return;
            try
            {
                AtmosphereTrial.Disable();
                AtmospherePatches.Install();
                (owner, colonies, atmosphere, workCount) = (new(world), [.. found], made, count);
                // The game keeps a temperature for 60 ticks. One from before this weather could turn snow into rain on loading.
                world.tileTemperatures.ClearCaches();
                Log.Message($"[Local Weather] New weather ready for {found.Count} map(s). Read the world in {Took.CopyMs:F0} ms, worked out the weather in {Took.WorkMs:F0} ms. The planet check {(made.Report!.Changed ? "made changes, listed in the settings" : "changed nothing")}.");
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        });
    }

    internal static void Stop()
    {
        run++;
        working = false;
        Trouble = null;
        bool was = atmosphere != null;
        (owner, colonies, atmosphere, workCount) = (null, [], null, new());
        AtmosphereAuthority.Clear();
        SiteForecast.Clear();
        if (was)
            AtmospherePatches.Remove();
    }

    private static void WarnIncomplete(PlanetTile tile)
    {
        Trouble = $"colony tile {tile} has no complete climate";
        ColonyWeather.Fallback();
        Log.Warning($"[Local Weather] The new weather cannot run here: colony tile {tile} has no complete climate. The 1.1 weather applies to the whole world.");
    }

    internal static void Fail(Exception exception)
    {
        Stop();
        Trouble = exception.ToString();
        ColonyWeather.Fallback();
        Log.Warning($"[Local Weather] The new weather stopped. The 1.1 weather applies. {exception}");
    }
}
