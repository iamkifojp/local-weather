// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Planetsmith.Generation;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>A typhoon as the world map draws it, from either weather. Centres are directions from the middle of the planet.</summary>
internal abstract class MapStorm
{
    internal abstract ulong Id { get; }
    internal abstract long End { get; }
    /// <summary>The weather map to draw instead of a typhoon's circle and track, or null for a typhoon.</summary>
    internal virtual WinterTrack? Winter => null;

    /// <summary>Centre, strength from 0 to 1, and the middle and radius in degrees of its rain, or false when the storm is not alive.</summary>
    internal abstract bool At(long tick, out Vector3 centre, out float strength, out Vector3 middle, out float radius);
}

internal sealed class ScheduledMapStorm(TyphoonTrack track, StormTrack belts) : MapStorm
{
    internal override ulong Id => track.Id;
    internal override long End => track.EndTick;

    internal override bool At(long tick, out Vector3 centre, out float strength, out Vector3 middle, out float radius)
    {
        (centre, strength, middle, radius) = (default, 0f, default, 0f);
        if (track.CentreAt(tick) is not { } c)
            return false;
        (centre, strength, radius) = (TileTyphoons.Direction(TileTyphoons.SurfacePosition(belts, c.Longitude, c.Belt)),
            (float)c.Strength, (float)track.RainRadius(c.Strength));
        middle = centre;
        return true;
    }
}

internal sealed class LiveMapStorm(AtmosphereStorm storm) : MapStorm
{
    internal override ulong Id => storm.Id;
    internal override long End => storm.ShownEnd;

    internal override bool At(long tick, out Vector3 centre, out float strength, out Vector3 middle, out float radius)
    {
        (centre, strength, middle, radius) = (default, 0f, default, 0f);
        if (tick < storm.Start || tick >= End)
            return false;
        centre = Point(storm.CentreAt(tick));
        // The same scale as 1.1, where a full-strength storm has winds of about 50 m/s.
        strength = Mathf.Clamp01((float)storm.WindAt(tick) / 50f);
        var (about, reach) = AtmosphereStormSite.Circle(storm, tick);
        (middle, radius) = (Point(about), (float)reach);
        return true;
    }

    internal static Vector3 Point(Direction at) => TileTyphoons.Direction(new Vector2((float)at.Longitude, (float)at.Latitude));
}

/// <summary>A winter storm. Its circle is where it lowers the pressure by enough to matter.</summary>
internal sealed class WinterMapStorm(WinterTrack track) : MapStorm
{
    internal override ulong Id => track.Id;
    internal override long End => track.End;
    internal override WinterTrack? Winter => track;

    internal override bool At(long tick, out Vector3 centre, out float strength, out Vector3 middle, out float radius)
    {
        (centre, strength, middle, radius) = (default, 0f, default, 0f);
        if (tick < track.Formed || tick >= End)
            return false;
        var (hpa, reach) = track.SizeAt(tick);
        centre = middle = LiveMapStorm.Point(track.CentreAt(tick));
        // The deepest of them lower the pressure by about 32 hPa.
        (strength, radius) = (Mathf.Clamp01((float)hpa / 32f), (float)reach);
        return true;
    }
}

/// <summary>Which of the new weather's typhoons and winter storms the player may see on the world map.</summary>
internal static class LiveTyphoonMap
{
    private const int HalfHour = GenDate.TicksPerHour / 2;

    /// <summary>One colony's storms, from the warning until each is farther off than it was then, as in 1.1.</summary>
    private sealed class Contacts
    {
        internal WeatherSource? Source;
        internal long Checked = long.MinValue;
        internal (bool, bool) Shows;
        internal readonly List<(MapStorm Storm, long Warned, long Lost)> Storms = [];
    }

    private static readonly ConditionalWeakTable<Map, Contacts> Known = new();
    private static (AtmosphereWorld? World, long HalfHour, List<MapStorm> Storms) landing;

    /// <summary>True when the new weather, not 1.1, owns the typhoons on the map.</summary>
    internal static bool Applies => LiveAtmosphere.Active || LandingPlanet.Applies;

    /// <summary>Every storm there is now. For the ship before landing only. Null while the planet is being worked out.</summary>
    internal static List<MapStorm>? BeforeLanding(long now)
    {
        if (LandingPlanet.Ready() is not { } planet)
            return null;
        if (ReferenceEquals(landing.World, planet) && landing.HalfHour == now / HalfHour)
            return landing.Storms;
        List<MapStorm> found = [];
        int year = (int)(now / GenDate.TicksPerYear);
        if (!StormStagePatch.HasOtherOwner() && ScheduledWeather.LiveTyphoons)
            // Every storm since year 0, so one from the end of last year is included.
            foreach (AtmosphereStorm storm in planet.Storms(year))
                if (storm.Start <= now && now < storm.ShownEnd)
                    found.Add(new LiveMapStorm(storm));
        if (!StormStagePatch.HasOtherOwner() && ScheduledWeather.LiveStorms)
            foreach (WinterTrack storm in planet.WinterStorms(now))
                found.Add(new WinterMapStorm(storm));
        landing = (planet, now / HalfHour, found);
        return found;
    }

    internal static void Forget() => landing = (null, 0, []);

    internal static void AddTracked(Map map, Dictionary<ulong, long> visible, Dictionary<ulong, MapStorm> storms)
    {
        if (!map.IsPlayerHome || !AtmosphereColonies.Controls(map, out var source) ||
            AtmosphereAuthority.Read(map).Reason == AuthorityReason.ExternalWeatherMod)
            return;
        long now = GenTicks.TicksAbs;
        Contacts known = Known.GetOrCreateValue(map);
        if (!ReferenceEquals(known.Source, source) || known.Checked != now / HalfHour || known.Shows != (ScheduledWeather.LiveStorms, ScheduledWeather.LiveTyphoons))
        {
            (known.Source, known.Checked, known.Shows) = (source, now / HalfHour, (ScheduledWeather.LiveStorms, ScheduledWeather.LiveTyphoons));
            known.Storms.Clear();
            Vector3 home = map.Tile.Layer.GetTileCenter(map.Tile).normalized;
            Direction place = Direction.At(Mathf.Atan2(home.x, -home.z) * Mathf.Rad2Deg, Mathf.Asin(home.y) * Mathf.Rad2Deg);
            long settled = now - GenTicks.TicksGame + map.generationTick;
            if (ScheduledWeather.LiveTyphoons)
                foreach (var visit in TyphoonApproach.Visits(source, now))
                    if (visit.Last >= settled && visit.LostAt(place) is var lost && now < lost)
                        known.Storms.Add((new LiveMapStorm(visit.Passage.Storm), visit.Warning, lost));
            if (ScheduledWeather.LiveStorms)
                foreach (var visit in WinterApproach.Visits(source, now))
                    if (visit.Last >= settled && visit.LostAt(place) is var lost && now < lost)
                        known.Storms.Add((new WinterMapStorm(visit.Passage.Track), visit.Warning, lost));
        }
        foreach (var (storm, warned, lost) in known.Storms)
        {
            if (now < warned || now >= lost)
                continue;
            // Another colony can keep watching a storm this one has lost.
            if (!visible.TryGetValue(storm.Id, out long until) || lost > until)
                visible[storm.Id] = lost;
            storms.TryAdd(storm.Id, storm);
        }
    }
}
