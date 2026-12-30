// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// Small gusts that race downwind over the cells a storm's wind is damaging, so a player sees where the damage comes from.
/// Started by <see cref="TyphoonWindDamage"/> alone. Draws only, and saves nothing.
/// </summary>
internal static class WindStreaks
{
    private readonly record struct Streak(Vector3 At, Vector3 Way, float Born, float Life, float Size, bool Hit, bool Flip);

    // Seconds on screen, cells travelled, and how many at once. A hit may take the place of a plain one.
    private const float Seconds = .75f, Travel = 5f;
    private const int Most = 90;
    private const float Alpha = .80f, HitAlpha = 1f;

    private static readonly List<Streak> streaks = [];
    private static readonly MaterialPropertyBlock block = new();
    private static Material? ink;
    private static int mapId = -1;
    // Runs with real time but stops while the game is paused, so a streak is as easy to see at any game speed.
    private static float clock;

    /// <summary>How many are on screen, and how many of those mark a hit. For tests.</summary>
    internal static (int All, int Hits) Shown => (streaks.Count, streaks.FindAll(s => s.Hit).Count);

    internal static void Clear() => streaks.Clear();

    internal static bool InView(Map map, IntVec3 cell) =>
        map == Find.CurrentMap && Find.CameraDriver.CurrentViewRect.ExpandedBy(3).Contains(cell);

    /// <param name="dx">Towards the wind's source.</param>
    /// <param name="hit">Something here was damaged by this gust.</param>
    internal static void Add(Map map, IntVec3 cell, float dx, float dz, bool hit)
    {
        if (!InView(map, cell))
            return;
        if (map.uniqueID != mapId)
        {
            streaks.Clear();
            mapId = map.uniqueID;
        }
        // The hit's own streak replaces the plain one that the same visit has just started.
        if (hit)
            streaks.RemoveAll(s => !s.Hit && s.Born == clock && s.At == cell.ToVector3Shifted());
        if (streaks.Count >= Most)
        {
            int plain = hit ? streaks.FindIndex(static s => !s.Hit) : -1;
            if (plain < 0)
                return;
            streaks.RemoveAt(plain);
        }
        // Not the game's own random numbers, which must not change with what is on screen.
        int noise = Gen.HashCombineInt(cell.x * 7919 + cell.z, Time.frameCount) & 0xFFFF;
        float vary = noise / 65535f;
        streaks.Add(new(cell.ToVector3Shifted(), new Vector3(-dx, 0f, -dz).normalized, clock, Seconds * (.8f + .4f * vary),
            hit ? 1.15f : .8f + .3f * vary, hit, (noise & 1) != 0));
    }

    internal static void Draw(Map map)
    {
        if (streaks.Count == 0)
            return;
        if (map.uniqueID != mapId)
        {
            streaks.Clear();
            return;
        }
        if (!Find.TickManager.Paused)
            clock += Mathf.Min(Time.deltaTime, .1f);
        streaks.RemoveAll(static s => clock - s.Born >= s.Life);
        ink ??= new Material(ShaderDatabase.TransparentPostLight) { mainTexture = Picture() };
        // White lines would glare at night.
        float light = Mathf.Lerp(.5f, 1f, map.skyManager.CurSkyGlow);
        foreach (Streak s in streaks)
        {
            float age = (clock - s.Born) / s.Life;
            // Passes over the cell itself at its brightest.
            float shine = Mathf.Clamp01(1.6f * Mathf.Sin(Mathf.PI * age));
            Vector3 at = s.At + s.Way * ((age - .5f) * Travel);
            // Above the falling snow and rain, which would hide lines this thin.
            at.y = AltitudeLayer.Weather.AltitudeFor() + .05f;
            block.SetColor(ShaderPropertyIDs.Color, new Color(.93f, .96f, 1f, (s.Hit ? HitAlpha : Alpha) * light * shine));
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(at, Quaternion.LookRotation(s.Way), new Vector3((s.Flip ? -.75f : .75f) * s.Size, 1f, 3.2f * s.Size)),
                ink, 0, null, 0, block);
        }
    }

    // Three hair-thin lines of different lengths along the picture's height, bright near the front and trailing off behind.
    // A faint dark edge keeps them clear over snow and sand.
    private static Texture2D Picture()
    {
        const int wide = 32, tall = 128;
        Texture2D picture = new(wide, tall, TextureFormat.RGBA32, false) { name = "LocalWeather_Gust", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[wide * tall];
        (float X, float From, float To, float Light)[] lines = [(.22f, .18f, .72f, .7f), (.52f, .02f, .97f, 1f), (.80f, .32f, .84f, .6f)];
        for (int y = 0; y < tall; y++)
            for (int x = 0; x < wide; x++)
            {
                float v = (y + .5f) / tall, best = 0f, edge = 0f;
                foreach (var (at, from, to, light) in lines)
                {
                    float t = (v - from) / (to - from);
                    if (t is <= 0f or >= 1f)
                        continue;
                    float off = ((x + .5f) / wide - at - .035f * Mathf.Sin(5f * v + 9f * at)) / .055f;
                    float along = light * Mathf.Pow(t, 1.2f) * Mathf.Clamp01((1f - t) / .12f);
                    best = Mathf.Max(best, along * Mathf.Exp(-off * off));
                    edge = Mathf.Max(edge, .4f * along * Mathf.Exp(-off * off / 5f));
                }
                float solid = best + edge * (1f - best);
                byte tone = (byte)(solid > 0f ? Mathf.Lerp(60f, 255f, best / solid) : 60f);
                pixels[y * wide + x] = new Color32(tone, tone, tone, (byte)(255f * solid));
            }
        picture.SetPixels32(pixels);
        picture.Apply(false);
        return picture;
    }
}
