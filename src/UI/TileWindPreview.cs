// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Owned by one Weather tab for one world. All RimWorld reads happen on the UI thread.</summary>
internal sealed class TileWindPreview
{
    internal sealed record Result(TurbineEstimate? Estimate);
    internal static readonly Result Pending = new(null), Unavailable = new(null);

    private readonly Dictionary<(int, TurbineMode, TurbineMode), Result> cache = [];
    private readonly Queue<(int, TurbineMode, TurbineMode)> order = [];
    private AtmosphereSystems? systems;
    private Task<TurbineEstimate?>? work;
    private (int, TurbineMode, TurbineMode) working;
    private bool failed;

    internal Result Read(PlanetTile tile)
    {
        if (failed) return Unavailable;
        try
        {
            var settings = LocalWeatherMod.Settings;
            var key = (tile.tileId, settings.TurbineSpeed, settings.TurbineDirection);
            if (work is { IsCompleted: true })
            {
                var result = work.GetAwaiter().GetResult();
                Save(working, result == null ? Unavailable : new(result));
                work = null;
            }
            if (cache.TryGetValue(key, out var saved))
                return saved;
            if (work != null) return Pending;
            if (systems == null)
            {
                systems = LiveAtmosphere.PreviewSystems();
                if (systems == null)
                {
                    if (!LandingPlanet.Applies) return Unavailable;
                    systems = LandingPlanet.Ready()?.PreviewSystems();
                    if (systems == null) return Pending;
                }
            }
            var climate = systems;
            if (!PlanetsmithWorldTiles.TrySite(tile, out var place, out var local))
                return Save(key, Unavailable);
            working = key;
            work = Task.Run(() => TurbineEstimate.Calculate(climate, place, local, key.TurbineSpeed, key.TurbineDirection));
            return Pending;
        }
        catch (Exception e)
        {
            failed = true;
            Log.Warning($"[Local Weather] Wind estimates unavailable for this world. {e}");
            return Unavailable;
        }
    }

    private Result Save((int, TurbineMode, TurbineMode) key, Result result)
    {
        if (order.Count >= 32) cache.Remove(order.Dequeue());
        order.Enqueue(key);
        return cache[key] = result;
    }
}
