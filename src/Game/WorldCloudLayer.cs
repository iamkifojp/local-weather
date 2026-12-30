// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using HarmonyLib;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The new weather's cloud on the world map. There is one sky for the whole planet. The ship before landing and colonists in space
/// see all of it, and a colony sees what lies within <see cref="SightKm"/>. Pictures are made in the background once a game hour
/// and only while the map is open. Main thread only.
/// </summary>
internal static class WorldCloudLayer
{
    /// <summary>How far an average typhoon travels in the 12 hours between its warning and its arrival, about 7 tiles.</summary>
    internal const float UsualSightKm = 230f;
    /// <summary>Sight this far or farther shows the whole planet.</summary>
    internal const float MostSightKm = 2000f;
    internal static float SightKm
    {
        get;
        set
        {
            if (field != value)
                looked = -1;
            field = value;
        }
    } = UsualSightKm;

    private const int TilesAFrame = 16384, Queue = 3541;
    // Above hills and below storm signs and settlements, which it would otherwise hide. The net must be fine to lie this low.
    private const float Height = .0175f, FadeSeconds = 1.5f;
    private static readonly PlanetTile Everywhere = PlanetTile.Invalid;

    /// <summary>One area of cloud. The old picture fades into the new one.</summary>
    private sealed class View(Mesh mesh)
    {
        internal readonly Mesh Mesh = mesh;
        internal readonly Material[] Inks = [Ink(), Ink()];
        internal int Newest;
        internal bool Filled, HasOld;
        internal float Since;

        internal void Show(PlanetClouds.Picture picture)
        {
            (HasOld, Newest, Since) = (Filled, 1 - Newest, Time.realtimeSinceStartup);
            Filled = true;
            var texture = (Texture2D?)Inks[Newest].mainTexture;
            if (texture == null)
                Inks[Newest].mainTexture = texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, false)
                    { name = "LocalWeatherClouds", wrapModeU = Mesh.name == "all" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Clamp };
            texture.SetPixelData(picture.Rgba, 0);
            texture.Apply(false);
        }

        internal void Draw(Vector3 origin, float opacity)
        {
            float t = HasOld ? Mathf.Clamp01((Time.realtimeSinceStartup - Since) / FadeSeconds) : 1f;
            // The new layer covers opacity * t of an opaque cloud. Compensate only for that much at this zoom.
            Put(1 - Newest, (1f - t) / (1f - opacity * t));
            Put(Newest, t);

            void Put(int which, float share)
            {
                if (share <= 0f)
                    return;
                Inks[which].color = new Color(1f, 1f, 1f, opacity * share);
                Graphics.DrawMesh(Mesh, origin, Quaternion.identity, Inks[which], WorldCameraManager.WorldLayer);
            }
        }

        internal void Destroy()
        {
            foreach (Material ink in Inks)
            {
                UnityEngine.Object.Destroy(ink.mainTexture);
                UnityEngine.Object.Destroy(ink);
            }
            UnityEngine.Object.Destroy(Mesh);
        }

        // The game's lit map shader drops everything less than a tenth solid, which cuts a hard line around each cloud.
        private static Material Ink() => new(DefDatabase<ShaderDef>.GetNamedSilentFail("LocalWeatherClouds")?.Shader ?? ShaderDatabase.WorldOverlayTransparentLit) { renderQueue = Queue };
    }

    private readonly record struct Wanted(AtmosphereWorld Planet, long Hour, bool Whole, float Sight, int Homes);
    private readonly record struct Made(Wanted For, List<(PlanetTile Tile, PlanetClouds.Picture Picture)> Pictures, double Ms);

    private static readonly Dictionary<PlanetTile, View> views = [];
    private static readonly List<(PlanetTile Tile, AtmospherePlace Place)> homes = [];
    private static AtmosphereWorld? owner, preview;
    private static PlanetLayer? surface;
    private static PlanetCells? cells;
    private static int nextTile, looked = -1;
    private static bool whole, failed;
    private static Wanted shown;
    private static Task<Made>? work;

    /// <summary>For tests: how long the last pictures took in the background, and putting them on screen.</summary>
    internal static (double WorkMs, double ShowMs) Took { get; private set; }
    internal static bool IsReady => views.Count > 0;
    internal static bool ShowsCircle(PlanetTile tile) => !whole && tile.Valid && views.TryGetValue(tile, out var view) && view.Filled;
    internal static bool ShowsAll => whole && views.ContainsKey(Everywhere);

    internal static void Draw()
    {
        if (failed || !LiveTyphoonMap.Applies || StormStagePatch.HasOtherOwner() || (LiveAtmosphere.Planet ?? LandingPlanet.Ready()) is not { } planet)
        {
            if (owner != null)
                Clear();
            return;
        }
        if (!WorldRendererUtility.WorldSelected)
        {
            // Closed. The pictures stay for next time, and the working memory goes back.
            preview = null;
            return;
        }
        try
        {
            if (!ReferenceEquals(owner, planet) || surface != Find.WorldGrid.Surface)
            {
                Clear();
                (owner, surface) = (planet, Find.WorldGrid.Surface);
            }
            Work(planet);
            // Thick from space, and thin enough to read the ground through when close.
            float opacity = Mathf.Lerp(.25f, .95f, Mathf.InverseLerp(0f, .5f, Find.WorldCameraDriver.AltitudePercent)) *
                LocalWeatherMod.Settings.CloudOpacity;
            // Hidden clouds are still kept ready, so the game's fixed ones stay away and the player's return at once.
            if (opacity <= 0f)
                return;
            foreach (var (tile, view) in views)
                if (view.Filled && tile.Valid != whole)
                    view.Draw(surface!.Origin, opacity);
        }
        catch (Exception exception)
        {
            Clear();
            failed = true;
            Log.Warning($"[Local Weather] Clouds are not shown on the world map this session. {exception}");
        }
    }

    private static void Work(AtmosphereWorld planet)
    {
        if (work is { IsCompleted: true } done)
        {
            work = null;
            Made made = done.GetAwaiter().GetResult();
            if (made.For.Sight == SightKm)
                Show(made);
        }
        if (looked < 0 || Time.frameCount - looked >= 30)
            Look();
        if (whole && !Survey() || !whole && homes.Count == 0 || work != null)
            return;
        int key = 17;
        foreach (var (tile, _) in homes)
            key = key * 31 + tile.tileId;
        var wanted = new Wanted(planet, Math.Max(0, GenTicks.TicksAbs) / GenDate.TicksPerHour, whole, SightKm, whole ? 0 : key);
        if (wanted == shown)
            return;
        AtmosphereWorld from = preview ??= planet.Preview();
        PlanetCells? ground = cells;
        (PlanetTile Tile, AtmospherePlace Place)[] places = [.. homes];
        work = Task.Run(() =>
        {
            long start = Stopwatch.GetTimestamp();
            PlanetClouds clouds = from.Clouds(wanted.Hour);
            List<(PlanetTile, PlanetClouds.Picture)> pictures = [];
            if (wanted.Whole)
                pictures.Add((Everywhere, clouds.Whole(ground!)));
            else
                foreach (var (tile, place) in places)
                    pictures.Add((tile, clouds.Around(place, wanted.Sight / PlanetClouds.KmPerDeg)));
            return new Made(wanted, pictures, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        });
    }

    /// <summary>Finds out who is looking.</summary>
    private static void Look()
    {
        looked = Time.frameCount;
        homes.Clear();
        whole = TileTyphoons.BeforeLanding || SightKm >= MostSightKm;
        foreach (Map map in Find.Maps)
        {
            if (map.Disposed || !map.Tile.Valid)
                continue;
            if (map.Tile.LayerDef.isSpace)
                whole |= map.mapPawns.FreeColonistsSpawnedCount > 0;
            else if (SightKm > 0f && map.IsPlayerHome && AtmosphereColonies.Controls(map, out _) &&
                AtmosphereAuthority.Read(map).Reason != AuthorityReason.ExternalWeatherMod && PlanetsmithWorldTiles.TryPlace(map.Tile, out var place))
                homes.Add((map.Tile, place));
        }
        foreach (PlanetTile tile in new List<PlanetTile>(views.Keys))
            if (tile.Valid && !homes.Exists(h => h.Tile == tile))
            {
                views[tile].Destroy();
                views.Remove(tile);
                // Restoring sight while paused needs a fresh picture even at the same hour.
                shown = default;
            }
    }

    /// <summary>Reads the ground for the whole planet, some of it each frame. True when it is ready.</summary>
    private static bool Survey()
    {
        int count = surface!.TilesCount;
        if (nextTile >= count)
            return true;
        cells ??= new();
        float[]? winter = PlanetsmithClimateCache.WinterMinimumTemperature, summer = PlanetsmithClimateCache.SummerMaximumTemperature;
        float[]? damp = PlanetsmithClimateCache.AridityIndex, inland = PlanetsmithClimateCache.Continentality, monsoon = PlanetsmithClimateCache.MonsoonStrength;
        if (winter?.Length != count || summer?.Length != count || damp?.Length != count || inland?.Length != count || monsoon?.Length != count)
            throw new InvalidOperationException("The planet's climate is incomplete.");
        int end = Math.Min(count, nextTile + TilesAFrame);
        for (int i = nextTile; i < end; i++)
        {
            Tile tile = surface.Tiles[i];
            if (!float.IsFinite(tile.elevation + winter[i] + summer[i]))
                continue;
            Vector2 at = surface.LongLatOf(new PlanetTile(i));
            bool sea = tile.WaterCovered;
            float Land(float value, float sea) => tile.WaterCovered || !float.IsFinite(value) ? sea : Mathf.Max(0f, value);
            cells.Add(at.x, at.y, sea ? 0 : tile.elevation, winter[i], summer[i], Land(damp[i], 1.2f), Land(inland[i], 0f), Land(monsoon[i], 0f));
        }
        nextTile = end;
        if (end < count)
            return false;
        cells.Finish();
        return true;
    }

    private static void Show(in Made made)
    {
        long start = Stopwatch.GetTimestamp();
        foreach (var (tile, picture) in made.Pictures)
        {
            // Sight that has changed needs a new outline.
            if (views.TryGetValue(tile, out View? view) && tile.Valid && made.For.Sight != shown.Sight)
            {
                view.Destroy();
                views.Remove(tile);
                view = null;
            }
            if (view == null)
                views[tile] = view = new(tile.Valid ? Circle(tile, made.For.Sight / (float)PlanetClouds.KmPerDeg) : Sphere());
            view.Show(picture);
        }
        shown = made.For;
        Took = (made.Ms, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private static Mesh Sphere()
    {
        const int across = 360, up = 180;
        var corners = new List<(Vector3, Vector2)>();
        for (int y = 0; y <= up; y++)
            for (int x = 0; x <= across; x++)
                corners.Add((TileTyphoons.Direction(new(-180f + 360f * x / across, -90f + 180f * y / up)), new(x / (float)across, y / (float)up)));
        return Net("all", corners, across, up);
    }

    private static Mesh Circle(PlanetTile home, float radiusDeg)
    {
        const int side = 24;
        Vector2 at = surface!.LongLatOf(home);
        float lon = at.x * Mathf.Deg2Rad, lat = at.y * Mathf.Deg2Rad;
        Vector3 middle = TileTyphoons.Direction(at), east = new(Mathf.Cos(lon), 0f, Mathf.Sin(lon));
        Vector3 north = new(-Mathf.Sin(lat) * Mathf.Sin(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Cos(lon));
        var corners = new List<(Vector3, Vector2)>();
        for (int y = 0; y <= side; y++)
            for (int x = 0; x <= side; x++)
            {
                float right = 2f * x / side - 1f, up = 2f * y / side - 1f, far = Mathf.Sqrt(right * right + up * up), angle = far * radiusDeg * Mathf.Deg2Rad;
                corners.Add((far < 1e-6f ? middle : Mathf.Cos(angle) * middle + Mathf.Sin(angle) / far * (right * east + up * north),
                    new(x / (float)side, y / (float)side)));
            }
        return Net("circle", corners, side, side);
    }

    private static Mesh Net(string name, List<(Vector3 Way, Vector2 Uv)> corners, int across, int up)
    {
        var tris = new List<int>();
        for (int y = 0; y < up; y++)
            for (int x = 0; x < across; x++)
            {
                int a = y * (across + 1) + x, b = a + across + 1;
                Vector3 centre = corners[a].Way + corners[b].Way + corners[a + 1].Way + corners[b + 1].Way;
                // Planets with less coverage have no ground beyond this.
                if (surface!.ViewAngle < 180f && Vector3.Angle(surface.ViewCenter, centre) > surface.ViewAngle)
                    continue;
                tris.AddRange([a, b, b + 1, a, b + 1, a + 1]);
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(corners.ConvertAll(c => c.Way * (surface!.Radius + Height)));
        mesh.SetNormals(corners.ConvertAll(c => c.Way));
        mesh.SetUVs(0, corners.ConvertAll(c => c.Uv));
        mesh.SetTriangles(tris, 0);
        return mesh;
    }

    internal static void Clear()
    {
        List<View> old = [.. views.Values];
        views.Clear();
        homes.Clear();
        (owner, preview, surface, cells, work, shown, nextTile, looked, whole) = (null, null, null, null, null, default, 0, -1, false);
        if (old.Count == 0)
            return;
        // A world can be dropped from a loading thread. Unity's objects wait for the main one.
        if (UnityData.IsInMainThread)
            Release();
        else
            LongEventHandler.ExecuteWhenFinished(Release);

        void Release()
        {
            foreach (View view in old)
                view.Destroy();
        }
    }
}

/// <summary>The game paints a fixed picture of cloud over a planet seen from orbit. It steps aside while the real sky is shown.</summary>
internal static class GameCloudPatch
{
    internal static void Install(Harmony harmony)
    {
        try
        {
            var opacity = AccessTools.DeclaredMethod(typeof(WorldDrawLayer_Clouds), "GetTargetOpacity", []) ??
                throw new MissingMethodException(typeof(WorldDrawLayer_Clouds).FullName, "GetTargetOpacity");
            harmony.Patch(opacity, postfix: new HarmonyMethod(typeof(GameCloudPatch), nameof(StepAside)));
        }
        catch (Exception exception)
        {
            Log.Warning($"[Local Weather] The game's own clouds stay over the planet in orbit. {exception}");
        }
    }

    private static void StepAside(WorldDrawLayer_Clouds __instance, ref float __result)
    {
        if (__instance.planetLayer.IsRootSurface && WorldRendererUtility.WorldSelected && WorldCloudLayer.ShowsAll)
            __result = 0f;
    }
}
