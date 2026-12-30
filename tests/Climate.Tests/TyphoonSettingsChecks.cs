// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>The typhoon settings: normal changes nothing, a change leaves the past alone, and a loaded save gets the same weather.</summary>
internal static class TyphoonSettingsChecks
{
    private const int Hours = AtmosphereSystems.YearHours;
    private static readonly TyphoonDial Most = new(TyphoonNumber.Unlimited, TyphoonStrength.Unlimited), Least = new(TyphoonNumber.Half, TyphoonStrength.Weak);
    private const long Year = Hours * (long)AtmosphereStorm.Hour;

    private static void Require(bool ok, string what)
    {
        if (!ok)
            throw new Exception(what);
    }

    internal static void Check()
    {
        foreach (string? bad in new[] { null, "", "2,2", "99,Weak", "Half,99", "Half,Weak;5000:99,Balanced",
            "Half", "Half,Weak;5000", "Half,Weak;7500:Half,Balanced;5000:Half,Weak", "Half,Weak;2501:Half,Balanced", "x,y", "Half,Weak;-2500:Half,Balanced", "100:Half,Weak" })
            Require(TyphoonHistory.Load(bad).Same(TyphoonHistory.Normal), $"'{bad}' is not read as normal");
        Require(TyphoonHistory.Normal.Save() == null, "Normal typhoons are written to the save");

        // Warmer than the other checks use, for a planet with plenty of typhoons.
        AtmosphereTiles tiles = PlanetCheck.Warmer(PlanetCloudChecks.Tiles(), 4);
        AtmosphereWorld planet = AtmosphereWorld.Checked(tiles, 77);
        Require(ReferenceEquals(planet, planet.With(TyphoonHistory.Load(null))), "Normal settings make another planet");
        // Worked out separately, normal settings must give the very same storms.
        AtmosphereWorld strongAll = planet.With(new(new TyphoonDial(TyphoonNumber.Realistic, TyphoonStrength.Unlimited)));
        AtmosphereWorld back = strongAll.With(TyphoonHistory.Normal);
        Require(Paths(planet.Storms(2)).SequenceEqual(Paths(back.Storms(2))) && planet.Storms(2).Length > 0, "Normal storms differ");

        double[] counts = [.. Enum.GetValues<TyphoonNumber>().Select(n => planet.TyphoonsAYear(new(n, TyphoonStrength.Realistic)))];
        Require(counts.Zip(counts.Skip(1)).All(p => p.First < p.Second) && counts[2] == planet.Report!.StormsUsed, $"Counts: {string.Join(", ", counts)}");
        double[] winds = [.. Enum.GetValues<TyphoonStrength>().Select(n => planet.With(new(new TyphoonDial(TyphoonNumber.Realistic, n))).Storms(9).Average(s => s.Path.Max(f => f.WindMs)))];
        Require(winds.Zip(winds.Skip(1)).All(p => p.First < p.Second), $"Winds: {string.Join(", ", winds)}");

        // On the path of a storm in the middle of some year, so that storms pass on both sides of the change.
        AtmosphereStorm through = planet.Storms(9).Where(s => s.Start > Year && s.Start % Year > Year / 6 && s.Start % Year < Year / 2).MaxBy(s => s.Path[..s.Shown].Max(f => f.WindMs))!;
        int at = (int)(through.Start / Year);
        long origin = at * Year;
        StormFix peak = through.Path[..through.Shown].MaxBy(f => f.WindMs);
        AtmospherePlace place = new(peak.Longitude, peak.Latitude, 300, 16, 28, 1800, .8, 0, 0);
        Require(planet.Expected(place) > 0, "No typhoon rain anywhere");
        WeatherMoment[] Lived(AtmosphereWorld w, int year) => w.Lived(place, year, null, []);
        WeatherMoment[] old = Lived(planet, at);
        long[] wet = [.. Enumerable.Range(0, Hours).Where(h => old[h].InTyphoon).Select(h => (long)h)];
        Require(wet.Length > 2, "No typhoon to change");

        // A change in the middle of a typhoon, then another.
        long first = wet[wet.Length / 2], second = Math.Min(Hours - 100, first + 200);
        TyphoonHistory one = TyphoonHistory.Normal.Change(origin + (first - 1) * AtmosphereStorm.Hour + 700, Most);
        TyphoonHistory two = one.Change(origin + (second - 1) * AtmosphereStorm.Hour, Least);
        Require(one.Changed == origin + first * AtmosphereStorm.Hour && two.Count == 3, "A change starts at the wrong hour");
        Require(two.Change(two.Changed - 1, Most).Same(one), "A change taken back before it began is still there");
        AtmosphereWorld after = planet.With(one), later = after.With(two);
        WeatherMoment[] a = Lived(after, at), b = Lived(later, at);
        Require(a.All(m => float.IsFinite(m.Mm + m.WindMs + m.LocalMs)), "The strongest typhoons have a broken hour");
        Same(old[..(int)first], a[..(int)first], "The past changed");
        Same(a[..(int)second], b[..(int)second], "The past changed the second time");
        Require(Differ(old, a, (int)first) && Differ(a, b, (int)second), "A change did nothing");
        Same(Lived(planet, at - 1), Lived(later, at - 1), "An earlier year changed");
        Require(Differ(Lived(planet, at + 1), Lived(later, at + 1), 0), "The next year stayed the same");
        // Storms born before the change keep their paths.
        var born = planet.Storms(at).Where(s => s.Start < one.Changed).ToArray();
        Require(born.Length > 0 && Paths(born).SequenceEqual(Paths(after.Storms(at).Where(s => s.Start < one.Changed))), "An older storm moved");

        // What a loaded save works out from a fresh planet.
        AtmosphereWorld loaded = AtmosphereWorld.Checked(tiles, 77).With(TyphoonHistory.Load(two.Save()));
        Require(loaded.Typhoons.Same(two), $"Saved as {two.Save()}");
        for (int year = at - 1; year <= at + 1; year++)
            Same(Lived(later, year), Lived(loaded, year), $"Loading changed year {year}");
        // The usual weather of a place knows only today's settings.
        Require(later.Expected(place) == planet.With(new(Least)).Expected(place) &&
            later.Usual().Storms(at).Length == planet.With(new(Least)).Storms(at).Length, "Usual weather mixes settings");

        // A colony ten years in, with three changes this year.
        TyphoonHistory busy = TyphoonHistory.Normal;
        for (int n = 1; n <= 3; n++)
            busy = busy.Change(10 * Year + n * 200 * AtmosphereStorm.Hour, new((TyphoonNumber)(n % 3), (TyphoonStrength)(3 - n)));
        long start = Stopwatch.GetTimestamp();
        Lived(planet.With(busy), 10);
        Console.WriteLine($"Typhoon settings passed. A year {string.Join(", ", counts.Select(c => c.ToString("F0")))}; strongest wind {string.Join(", ", winds.Select(w => w.ToString("F0")))} m/s. " +
            $"Typhoon rain {planet.Expected(place):F0} mm. Year 10 with three changes: {Stopwatch.GetElapsedTime(start).TotalSeconds:F1} s.");
    }

    private static IEnumerable<string> Paths(IEnumerable<AtmosphereStorm> storms) => storms.Select(s => $"{s.Id}:{string.Join(";", s.Path)}");

    // Passages are made anew each time, so compare which storm they belong to.
    private static (WeatherMoment, ulong?, ulong?, ulong?) Plain(WeatherMoment m) =>
        (m with { Passage = null, RainPassage = null, Winter = null }, m.Passage?.Id, m.RainPassage?.Id, m.Winter?.Id);

    private static void Same(WeatherMoment[] a, WeatherMoment[] b, string what)
    {
        Require(a.Length == b.Length, what);
        for (int i = 0; i < a.Length; i++)
            Require(Plain(a[i]).Equals(Plain(b[i])), $"{what} at hour {i}: {a[i]} / {b[i]}");
    }

    private static bool Differ(WeatherMoment[] a, WeatherMoment[] b, int from) => Enumerable.Range(from, a.Length - from).Any(i => !Plain(a[i]).Equals(Plain(b[i])));
}
