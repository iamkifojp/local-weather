// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>5D-1: when a colony first sees and is first warned of a typhoon, and the high cloud ahead of it.</summary>
internal static class TyphoonApproachChecks
{
    private const int Hour = AtmosphereStorm.Hour;

    private sealed class Hours(WeatherMoment[] hours) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= 0 && hour < hours.Length;
        protected override WeatherMoment Get(long hour) => hours[hour];
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    // Moves due north at 6 m/s along 130 E, starting this many degrees south of the colony at 20 N.
    private static (WeatherMoment[] Hours, double[] Cloud, AtmosphereStorm Storm) Pass(double south, double speed = 40, double longitude = 130, int born = 0)
    {
        const double travel = 6 * AtmosphereStorm.Pace;
        var storm = new AtmosphereStorm { Id = 11, Name = "5D approach", Path = new StormFix[40] };
        double size = (4.72 + .018 * 8) / AtmosphereStormWinds.OwnSize(storm);
        for (int i = 0; i < storm.Path.Length; i++)
            storm.Path[i] = new(born * Hour + i * (long)AtmosphereStorm.Step, 130, 20 - south + 6 * i * travel, 0, 6, speed, size, 0, 0, .8);
        storm.MarkHours();
        var passages = new TyphoonPassage?[AtmosphereSystems.YearHours];
        var from = new double[passages.Length];
        var cloud = new double[passages.Length];
        var (mm, ms) = AtmosphereStormSite.Year([storm], longitude, 20, 0, from, passages, highCloud: cloud);
        var hours = new WeatherMoment[passages.Length];
        for (int i = 0; i < hours.Length; i++)
        {
            bool inside = ms[i] > 0 || mm[i] >= .5;
            hours[i] = new(mm[i] >= .5 ? FallingKind.Rain : FallingKind.None, "clear", -1, 0, (float)mm[i], (float)ms[i], (float)from[i],
                0, 0, (float)cloud[i], 0, 0, 0, 0, 1, 0, (float)ms[i], (float)from[i], inside, 10, inside ? passages[i] : null);
        }
        return (hours, cloud, storm);
    }

    internal static void Check()
    {
        var (hours, cloud, storm) = Pass(16);
        var source = new Hours(hours);
        int edge = Array.FindIndex(hours, h => h.InTyphoon);
        long arrival = edge * (long)Hour;
        Require(edge > 48, "The storm started too close for this check");
        Require(TyphoonApproach.Next(source, arrival - 36 * Hour - 1) == null, "Seen before 36 hours");
        for (int lead = 36; lead > 0; lead--)
            Require(TyphoonApproach.Next(source, arrival - lead * Hour) is { } a && a.Arrival == arrival && a.Passage.Id == 11 && a.Strong, $"Lost at {lead} hours");
        Require(TyphoonApproach.Next(source, arrival) == null, "Still coming after it came");
        var next = TyphoonApproach.Next(source, arrival - 20 * Hour)!.Value;
        var pass = new TyphoonPass(next.Passage.Id, 0, next.Arrival, 1f, false, next.Passage.Formed);
        Require(pass.Warning == arrival - 12 * Hour, "Warning is not 12 hours ahead");
        Require(next.HasEye(source), "Direct hit has no eye");
        Require(!TyphoonApproach.Next(new Hours(Pass(16, 15).Hours), Array.FindIndex(Pass(16, 15).Hours, h => h.InTyphoon) * (long)Hour - Hour)!.Value.Strong, "Weak storm called strong");

        // A break in the outer rain, or in what is known, is not a second storm.
        var broken = (WeatherMoment[])hours.Clone();
        for (int i = edge + 2; i < edge + 6; i++)
            broken[i] = broken[i] with { InTyphoon = false, Passage = null };
        Require(TyphoonApproach.Next(new Hours(broken), arrival + 3 * Hour) == null, "Warned twice for one storm");
        // The same planet made again gives the same answer.
        Require(TyphoonApproach.Next(new Hours(Pass(16).Hours), arrival - 20 * Hour)!.Value.Arrival == arrival, "Reload changed the arrival");

        // A storm that forms nearby gives only the notice it can.
        const int born = 100;
        var near = Pass(6, born: born).Hours;
        int nearEdge = Array.FindIndex(near, h => h.InTyphoon);
        Require(nearEdge > born && nearEdge < born + 36, "Nearby storm is in the wrong place");
        Require(TyphoonApproach.Next(new Hours(near), born * (long)Hour - 1) == null, "Known before it formed");
        Require(TyphoonApproach.Next(new Hours(near), born * (long)Hour) is { } close && close.Passage.Formed == born * (long)Hour, "Missed after it formed");

        // High cloud: none far off, and always some in the last day. By the last hours it is a sheet.
        Require(cloud[0] == 0, "Cloud too far out");
        for (int i = edge - 24; i < edge; i++)
            Require(CloudTypes.High(hours[i]) != CloudType.Clear, $"No high cloud {edge - i} hours ahead");
        Require(CloudTypes.High(hours[edge - 2]) == CloudType.Cirrostratus, "No sheet just before the edge");
        Require(AtmosphereStormWinds.HighCloudAt(.6, 5, 0, 20) >= .35 && AtmosphereStormWinds.HighCloudAt(7, 12, 0, 20) == 0, "Wrong reach");
        double least = 1, most = 0;
        for (double angle = 0; angle < 6.3; angle += .05)
        {
            double v = AtmosphereStormWinds.HighCloudAt(1.2, 5, angle, 20);
            (least, most) = (Math.Min(least, v), Math.Max(most, v));
            Require(Math.Abs(v - AtmosphereStormWinds.HighCloudAt(1.2, 5, -angle, -20)) < 1e-9, "South is not a mirror image");
        }
        Require(least >= .12 && least < .35 && most >= .35, "No spiral bands 130 km out");

        // 5D-2: the ship's list, the map's contact and the alert name the same storm and hour.
        long day = arrival - 24 * Hour, alert = arrival - 12 * Hour;
        Require(TyphoonApproach.Within(source, day, 120) is [var listed] && listed.Arrival == arrival && listed.Passage.Id == 11, "Ship lists another arrival");
        Require(TyphoonApproach.Within(source, arrival - 130 * Hour, 120).Count == 0, "Ship sees past five days");
        Require(TyphoonApproach.Within(source, arrival + 2 * Hour, 120) is [var over] && over.Arrival == arrival + 2 * Hour, "Storm overhead is not listed as here now");
        Require(TyphoonApproach.Visits(source, alert - Hour).Count == 0, "On the map before the warning");
        var visit = TyphoonApproach.Visits(source, alert) is [var one] ? one : throw new Exception("Not on the map at the warning");
        Require(visit.Arrival == arrival && visit.Warning == pass.Warning && ReferenceEquals(visit.Passage.Storm, storm), "Map and alert disagree");
        int gone = Array.FindLastIndex(hours, h => h.InTyphoon);
        Require(visit.Last == gone * (long)Hour, "Wrong last hour");
        Direction home = Direction.At(130, 20);
        long lost = visit.LostAt(home);
        double range = AtmosphereStorm.Distance(storm.CentreAt(alert), home);
        Require(lost >= visit.Last + Hour && lost < storm.ShownEnd && AtmosphereStorm.Distance(storm.CentreAt(lost), home) > range &&
            (lost == visit.Last + Hour || AtmosphereStorm.Distance(storm.CentreAt(lost - Hour / 2), home) <= range), "Lost at the wrong distance");
        Require(TyphoonApproach.Visits(source, lost) is [var late] && late.LostAt(home) == lost, "Contact changed after the storm passed");
        // The drawn circle ends where the colony's storm begins, to within the hour's travel.
        var (middle, drawn) = AtmosphereStormSite.Circle(storm, arrival);
        double away = AtmosphereStorm.Distance(middle, home);
        Require(away <= drawn + .02 && drawn - away < .25, $"Circle {drawn:F2} against {away:F2}");

        // A planet is only reused when no tile changed.
        static AtmosphereTiles Tiles(double height) => new([1, 2], [3, 4], [true, false], [false, true], [height, 0], [5, 6], [7, 8], [9], [10]);
        Require(Tiles(1).Fingerprint() == Tiles(1).Fingerprint() && Tiles(1).Fingerprint() != Tiles(2).Fingerprint(), "Fingerprint missed an edit");

        // One that passes by brings the cloud without ever arriving.
        var miss = Pass(16, longitude: 141);
        Require(!Array.Exists(miss.Hours, h => h.InTyphoon) && Array.Exists(miss.Cloud, c => c >= .12), "A miss should still show cirrus");
        for (int i = 0; i < 240; i++)
            Require(TyphoonApproach.Next(new Hours(miss.Hours), i * (long)Hour) == null, "Warned of a miss");
    }
}
