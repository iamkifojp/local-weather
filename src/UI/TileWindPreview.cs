// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>Owned by one Weather tab for one world. All RimWorld reads happen on the UI thread.</summary>
internal sealed class TileWindPreview
{
    internal sealed record Result(TurbineEstimate? Estimate);
    internal static readonly Result Pending = new(null), Unavailable = new(null);

    private readonly Dictionary<(int, TurbineMode, TurbineMode), Result> cache = [];
    private readonly Queue<(int, TurbineMode, TurbineMode)> order = [];
    private AtmosphereTiles? copy;
    private int start, frame = -1;
    private Task<AtmosphereSystems>? systems;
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
                if (LiveAtmosphere.PreviewSystems() is { } live)
                {
                    copy = null;
                    systems = Task.FromResult(live);
                }
                else
                {
                    if (Current.ProgramState == ProgramState.Playing) return Unavailable;
                    if (frame == Time.frameCount) return Pending;
                    frame = Time.frameCount;
                    if (!PlanetsmithWorldTiles.CopyBatch(ref copy, ref start, 16384, out _) || copy == null)
                    {
                        copy = null;
                        failed = true;
                        return Unavailable;
                    }
                    if (start < copy.LatitudeDeg.Length) return Pending;
                    systems = Prepare(copy, Find.World.info.Seed);
                    copy = null;
                }
            }
            if (!systems.IsCompleted) return Pending;
            var climate = systems.GetAwaiter().GetResult();
            if (!PlanetsmithWorldTiles.TrySite(tile, out var place, out var local))
                return Save(key, Unavailable);
            working = key;
            work = Task.Run(() => TurbineEstimate.Calculate(climate, place, local, key.TurbineSpeed, key.TurbineDirection));
            return Pending;
        }
        catch (Exception e)
        {
            failed = true;
            copy = null;
            Log.Warning($"[Local Weather] Wind estimates unavailable for this world. {e}");
            return Unavailable;
        }
    }

    private static Task<AtmosphereSystems> Prepare(AtmosphereTiles tiles, int seed) =>
        Task.Run(() => new AtmosphereSystems(new AtmosphereWinds(AtmosphereGrid.Build(tiles)), seed));

    private Result Save((int, TurbineMode, TurbineMode) key, Result result)
    {
        if (order.Count >= 32) cache.Remove(order.Dequeue());
        order.Enqueue(key);
        return cache[key] = result;
    }
}
