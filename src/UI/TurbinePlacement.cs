// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

internal sealed class TurbinePlacement
{
    private static readonly ConditionalWeakTable<WeatherSource, TurbinePlacement> cache = new();
    private const int Year = AtmosphereSystems.YearHours * WeatherSource.TicksPerHour;
    private int year = -1;
    private readonly int[] prevailing = new int[5];

    internal static void Draw()
    {
        if (Find.DesignatorManager.SelectedDesignator is not Designator_Build { PlacingDef.defName: "WindTurbine" } ||
            LocalWeatherMod.Settings.TurbineDirection == TurbineMode.Vanilla ||
            !AtmosphereColonies.Controls(Find.CurrentMap, out var source))
            return;

        int tick = GenTicks.TicksAbs;
        var hint = cache.GetOrCreateValue(source);
        if (hint.year != tick / Year)
            hint.Count(source, tick / Year);
        string Direction(int i) => hint.prevailing[i] < 0 ? "—" : ("LocalWeather_WindDirection" + hint.prevailing[i]).Translate();
        string label = "LocalWeather_TurbinePlacement".Translate(Direction(0), Direction(1 + tick % Year / (Year / 4)));
        GameFont font = Text.Font;
        TextAnchor anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            float width = Mathf.Min(UI.screenWidth, Text.CalcSize(label).x + 24f);
            float height = Text.LineHeight + 12f;
            float x = Mathf.Clamp((UI.screenWidth - width) / 2f, 0f, Mathf.Max(0f, UI.screenWidth - width));
            // The colonist bar owns the top edge, so the banner sits below it.
            Rect box = new(x, 112f, width, height);
            Widgets.DrawWindowBackground(box);
            Widgets.Label(box, label);
        }
        finally
        {
            Text.Anchor = anchor;
            Text.Font = font;
        }
    }

    // Most frequent wind origin for this model year and each of its four quadrums.
    private void Count(WeatherSource source, int currentYear)
    {
        int[,] counts = new int[5, 8];
        for (int hour = 0; hour < AtmosphereSystems.YearHours; hour++)
        {
            long tick = (long)currentYear * Year + hour * WeatherSource.TicksPerHour;
            if (!source.Covers(tick))
                continue;
            var moment = source.HourAt(tick);
            if (!float.IsFinite(moment.LocalFrom) || moment.LocalMs <= 0f)
                continue;
            int sector = (int)MathF.Floor(moment.LocalFrom / 45f + .5f) & 7;
            counts[0, sector]++;
            counts[1 + hour / 360, sector]++;
        }
        for (int i = 0; i < prevailing.Length; i++)
        {
            prevailing[i] = -1;
            int best = 0;
            for (int sector = 0; sector < 8; sector++)
                if (counts[i, sector] > best)
                {
                    best = counts[i, sector];
                    prevailing[i] = sector;
                }
        }
        year = currentYear;
    }
}
