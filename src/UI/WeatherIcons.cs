// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>The weather icons the Sky HUD and the Weather tab share. tools/icons draws them.</summary>
internal static class WeatherIcons
{
    private static readonly Dictionary<string, Texture2D> textures = [];

    internal static Texture2D Get(string name)
    {
        if (!textures.TryGetValue(name, out var texture))
            textures[name] = texture = ContentFinder<Texture2D>.Get("PlanetsmithLocalWeather/Icons/" + name);
        return texture;
    }

    internal static void Draw(Rect rect, SkyIcon icon)
    {
        GUI.DrawTexture(rect, Get(icon.Name));
        if (MarkName(icon.Mark) is { } mark)
            GUI.DrawTexture(rect, Get(mark));
    }

    internal static string? MarkName(SkyMark mark) => mark switch
    {
        SkyMark.LessGood => "mark-less_good",
        SkyMark.LessBad => "mark-less_bad",
        SkyMark.MoreBad => "mark-more_bad",
        SkyMark.ExtremeBad => "mark-extreme_bad",
        _ => null,
    };
}
