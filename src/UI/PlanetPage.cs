// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PlanetsmithLocalWeather;

/// <summary>
/// The settings page about the player's planet: what the weather read from it, what the check changed, and a report to copy
/// into a bug report. The page is translated. The report is always in English with plain numbers.
/// </summary>
internal static class PlanetPage
{
    // ERA5 and the observed yearly storms over the same ocean. See docs/atmosphere/6c5-checker.md.
    private static readonly SeaPattern Earth = new(26.7, 2.5, 1.4);
    private const int EarthStorms = 78;
    // What this mod makes of ERA5's climate, over eight seeds. Docs as above, page.csv.
    private static readonly PlanetWinds EarthWinds = new(3.1, 1.7, 4.4, 4, 0);
    private static readonly Color Changed = new(.55f, .85f, .55f);

    private enum State { NoPlanet, Old, ApiOnly, Working, Stopped, Ready }

    internal static AtmosphereWorld? World => Current.ProgramState == ProgramState.Playing ? LiveAtmosphere.Planet : LandingPlanet.Ready();

    private static State Now(PlanetReport? report) =>
        Find.World == null || (Current.ProgramState != ProgramState.Playing && !TileTyphoons.BeforeLanding) ? State.NoPlanet :
        LocalWeatherMod.Settings.IsApiOnly ? State.ApiOnly :
        !ColonyWeather.Chosen ? State.Old :
        report != null ? State.Ready :
        Current.ProgramState == ProgramState.Playing ? LiveAtmosphere.Working ? State.Working : State.Stopped :
        LandingPlanet.Applies ? State.Working : State.Stopped;

    internal static void Draw(Listing_Standard listing, Action<string, bool> heading)
    {
        PlanetReport? report = World?.Report;
        State state = Now(report);
        if (report == null || state != State.Ready)
        {
            listing.Label(("LocalWeather_Planet" + state).Translate());
            if (state == State.NoPlanet)
                return;
            if (state == State.Stopped && Trouble() is { } why)
                listing.Label("LocalWeather_PlanetWhy".Translate(why.Split('\n')[0]));
            Copy();
            return;
        }

        // The verdict first, for a player who reads one line.
        listing.Label((report.Changed ? "LocalWeather_PlanetChanged" : "LocalWeather_PlanetUntouched").Translate());
        if (report is { Own: { } own, Used: { } used })
        {
            if (used.MeanC != own.MeanC) Point("Hot", Degrees(own.MeanC), Degrees(used.MeanC));
            if (used.FallC != own.FallC) Point("Even", Difference(own.FallC), Difference(used.FallC));
            if (used.RangeC != own.RangeC) Point("Seasons", Difference(own.RangeC), Difference(used.RangeC));
        }
        else
            Point("NoSea");
        if (report.StormsChanged) Point("Storms", Storms(report.StormsFound), Storms(report.StormsUsed));
        if (report.MilderC != 0) Point("Cold");
        if (Find.World.PlanetCoverage < 1f) Point("Partial");
        if (ColonyWeather.Typhoons.Now != TyphoonDial.Normal) Point("Dial");

        if (report.Winds is { } wind)
        {
            heading("LocalWeather_PlanetEveryday", false);
            Row("", "LocalWeather_PlanetYours".Translate(), "", "LocalWeather_PlanetEarth".Translate(), false, null);
            Row("LocalWeather_PlanetWind".Translate(), Speed(wind.MeanMs), "", Speed(EarthWinds.MeanMs), false, "LocalWeather_PlanetWindTip");
            Row("LocalWeather_PlanetCalm".Translate(), Speed(wind.CalmMs), "", Speed(EarthWinds.CalmMs), false, "LocalWeather_PlanetCalmTip");
            Row("LocalWeather_PlanetWindy".Translate(), Speed(wind.WindyMs), "", Speed(EarthWinds.WindyMs), false, "LocalWeather_PlanetWindyTip");
            Row("LocalWeather_PlanetPassing".Translate(), Storms(wind.Lows), "", Storms(EarthWinds.Lows), false, "LocalWeather_PlanetPassingTip");
        }

        heading("LocalWeather_PlanetNumbers", false);
        Row("", "LocalWeather_PlanetYours".Translate(), "LocalWeather_PlanetCalculated".Translate(), "LocalWeather_PlanetEarth".Translate(), false, null);
        if (report is { Own: { } sea, Used: { } felt })
        {
            Row("LocalWeather_PlanetSea".Translate(), Degrees(sea.MeanC), Degrees(felt.MeanC), Degrees(Earth.MeanC), felt.MeanC != sea.MeanC, "LocalWeather_PlanetSeaTip");
            Row("LocalWeather_PlanetFall".Translate(), Difference(sea.FallC), Difference(felt.FallC), Difference(Earth.FallC), felt.FallC != sea.FallC, "LocalWeather_PlanetFallTip");
            Row("LocalWeather_PlanetRange".Translate(), Difference(sea.RangeC), Difference(felt.RangeC), Difference(Earth.RangeC), felt.RangeC != sea.RangeC, "LocalWeather_PlanetRangeTip");
        }
        Row("LocalWeather_PlanetTyphoons".Translate(), Storms(report.StormsFound), Storms(report.StormsUsed), Storms(EarthStorms), report.StormsChanged, "LocalWeather_PlanetTyphoonsTip");

        Copy();

        heading("LocalWeather_PlanetHow", false);
        Point("Read", report.Tiles.ToString("N0"));
        Point("Winds");
        Point("Lows");
        if (report.StormsUsed > 0)
            Point("Grow", (report.StormsUsed * PlanetCheck.Years).ToString("N0"), PlanetCheck.Years);
        else
            Point("NoTyphoons");
        Point("Colony");

        void Point(string key, params NamedArgument[] values) => listing.Label("• " + ("LocalWeather_Planet" + key).Translate(values));

        void Row(string label, string yours, string use, string earth, bool changed, string? tip)
        {
            Rect row = listing.GetRect(Text.LineHeight + 2f);
            float width = row.width * .2f, x = row.x + row.width - 3f * width;
            Widgets.Label(new(row.x, row.y, x - row.x, row.height), label);
            Text.Anchor = TextAnchor.UpperRight;
            Color plain = tip == null ? Color.gray : Color.white;
            Cell(yours, plain);
            Cell(use, changed ? Changed : plain);
            Cell(earth, Color.gray);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (tip == null)
                return;
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, tip.Translate(26f.ToStringTemperature("F0")));

            void Cell(string text, Color color)
            {
                GUI.color = color;
                Widgets.Label(new(x, row.y, width, row.height), text);
                x += width;
            }
        }

        void Copy()
        {
            heading("LocalWeather_PlanetHelp", false);
            listing.Label("LocalWeather_PlanetHelpText".Translate());
            listing.Gap(4f);
            if (Widgets.ButtonText(listing.GetRect(30f).LeftPart(.6f), "LocalWeather_PlanetCopy".Translate()))
            {
                GUIUtility.systemCopyBuffer = Report();
                Messages.Message("LocalWeather_PlanetCopied".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }
        }
    }

    private static string Degrees(double c) => ((float)c).ToStringTemperature("F1");
    private static string Difference(double c) => ((float)c).ToStringTemperatureOffset("F1").TrimStart('+');
    private static string Speed(double ms) => ms.ToString("F1") + " m/s";
    private static string Storms(double count) => Math.Round(count).ToString("N0");
    private static string? Trouble() => Current.ProgramState == ProgramState.Playing ? LiveAtmosphere.Trouble : LandingPlanet.Trouble;

    /// <summary>Everything needed to see from afar what is wrong with a player's map. Holds no names of people or colonies.</summary>
    internal static string Report()
    {
        AtmosphereWorld? world = World;
        PlanetReport? report = world?.Report;
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        static string Version(string id) => ModLister.GetActiveModWithIdentifier(id) is { } mod ? mod.ModVersion.NullOrEmpty() ? "active" : mod.ModVersion : "not active";

        Line($"Local Weather planet report");
        Line($"Local Weather {Version("iamkifojp.localweather")}, Planetsmith {Version("aspctt.planetsmith")}, RimWorld {VersionControl.CurrentVersionStringWithRev}");
        Line($"Weather model: {(ColonyWeather.Chosen ? "1.2" : "1.1")}. State: {Now(report)}");
        if (Trouble() is { } why)
            Line($"Problem: {why}");
        if (Find.World?.info is { } info)
        {
            Line($"Planet: seed \"{info.seedString}\" ({info.Seed}), coverage {info.planetCoverage:P0}, rainfall {info.overallRainfall}, temperature {info.overallTemperature}");
        }
        if (report != null)
        {
            Line($"Tiles: {report.Tiles}, land {report.Land:P1}, ocean {report.Ocean:P1}, code {report.Print:x16}");
            Line($"Tile temperatures {report.ColdestC:F1} to {report.HottestC:F1} C, highest tile {report.HighestM:F0} m");
            if (report.Winds is { } wind)
                Line($"Everyday wind on land: mean {wind.MeanMs:F2} m/s, calm places {wind.CalmMs:F2}, windy places {wind.WindyMs:F2}. Lows past a place each year {wind.Lows:F1}. From {wind.Places} places, never adjusted");
            if (report is { Own: { } own, Used: { } used })
            {
                Line($"Tropical sea, own: mean {own.MeanC:F3} C, fall to 20 degrees {own.FallC:F3}, seasonal range {own.RangeC:F3}");
                Line($"Tropical sea, typhoons use: mean {used.MeanC:F3} C, fall {used.FallC:F3}, range {used.RangeC:F3}{(report.SeaChanged ? " (CHANGED)" : " (unchanged)")}");
            }
            else
                Line($"Tropical sea: too little to check");
            Line($"Typhoons a year: found {report.StormsFound:F2}, goal {report.StormsGoal:F2}, used {report.StormsUsed:F2}, chance x{report.Rate:F4}{(report.StormsChanged ? " (CHANGED)" : " (unchanged)")}");
            Line($"Typhoon settings (number, strength), with the tick of each change: {ColonyWeather.Typhoons.Save() ?? TyphoonDial.Normal.ToString()}");
            var (turned, eased, refused) = world!.Guards;
            Line($"Safety limits used so far: equator {turned}, strongest wind {eased}, full year {refused}");
            Line($"Rain timing reads a planet {report.MilderC:F2} C milder{(report.MilderC != 0 ? " (CHANGED)" : " (unchanged)")}");
            if (Current.ProgramState == ProgramState.Playing)
                Line($"Worked out in {report.Seconds:F1} s. Last loading: world read {LiveAtmosphere.Took.CopyMs:F0} ms, weather {LiveAtmosphere.Took.WorkMs:F0} ms");
            else
                Line($"Worked out in {report.Seconds:F1} s");
        }
        if (Current.ProgramState == ProgramState.Playing)
        {
            Line($"Tick {GenTicks.TicksAbs}");
            foreach (Map map in Find.Maps)
                if (LiveAtmosphere.Fits(map))
                    Site(map.Tile);
        }
        return text.ToString();

        void Site(PlanetTile tile)
        {
            if (!PlanetsmithWorldTiles.TryPlace(tile, out var p))
            {
                Line($"Colony tile {tile.tileId}: climate incomplete");
                return;
            }
            Line($"Colony tile {tile.tileId}: lat {p.LatitudeDeg:F2}, lon {p.LongitudeDeg:F2}, {p.ElevationM:F0} m, {Find.WorldGrid[tile].hilliness}, {Find.WorldGrid[tile].PrimaryBiome?.defName}");
            Line($"  winter {p.WinterC:F1} C, summer {p.SummerC:F1} C, rain {p.AnnualRainMm:F0} mm, dampness {p.Dampness:F2}, inland {p.Inland:F2}, monsoon {p.Monsoon:F2}");
        }
    }
}
