// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace PlanetsmithLocalWeather.Tests;

internal static class TyphoonPassageChecks
{
    private sealed class Crossing(WeatherMoment[] hours) : WeatherSource
    {
        protected override bool Has(long hour) => hour >= 0 && hour < hours.Length;
        protected override WeatherMoment Get(long hour) => hours[hour];
    }

    internal static void Check()
    {
        const int hour = AtmosphereStorm.Hour, middle = 5 * hour / 2;
        const double travel = 20 * AtmosphereStorm.Pace;
        static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static Crossing At(double longitude, double speed = 50, double land = 0, double northern = 0)
        {
            // The centre crosses 20 N exactly halfway between two samples. Fix the width at one.
            var storm = new AtmosphereStorm { Id = 7, Name = "5C crossing", Path = new StormFix[2] };
            double size = (4.72 + .018 * 8) / AtmosphereStormWinds.OwnSize(storm);
            for (int i = 0; i < 2; i++)
                storm.Path[i] = new(i * AtmosphereStorm.Step, 130, 20 + (6 * i - 2.5) * travel, 0, 20, speed, size, northern, land, .8);
            storm.MarkHours();
            var passages = new TyphoonPassage?[AtmosphereSystems.YearHours];
            var from = new double[passages.Length];
            var (mm, ms) = AtmosphereStormSite.Year([storm], longitude, 20, 0, from, passages);
            var hours = new WeatherMoment[6];
            for (int i = 0; i < hours.Length; i++)
                hours[i] = new(FallingKind.Rain, "rain", -1, 0, (float)mm[i], (float)ms[i], (float)from[i],
                    1, 1, 1, 1, 1, 1, 1, .8f, 1, (float)ms[i], (float)from[i], true, 10, passages[i]);
            return new(hours);
        }

        Crossing source = At(130);
        int offset = (int)Math.Round(AtmosphereStormWinds.Shape(50, 1).Peak / travel * hour);
        WeatherMoment first = source.At(middle - offset), eye = source.HourAt(middle), rear = source.At(middle + offset);
        Require(first.LocalMs > 49 && rear.LocalMs > 49 && first.Mm > 0 && rear.Mm > 0, "Missing eyewall");
        Require(Math.Abs(first.LocalFrom - rear.LocalFrom) > 179 && Math.Abs(first.LocalFrom - rear.LocalFrom) < 181, "Wind did not reverse");
        Require(first.Passage?.Id == 7 && first.Passage == eye.Passage && eye.Passage == rear.Passage, "Lost passage identity");
        Require(eye.Falling == FallingKind.None && eye.Mm == 0 && source.At(middle).LocalMs < .5f && eye.Shade == 0, "Centre not calm");
        Require(source.SkyAt(middle).To.Look == CloudLook.Clear, "Eye still overcast");
        var look = StormLooks.Of(eye, eye.Falling, StormPlace.Usual, 25, false, true);
        var sky = SkyReadout.Evaluate(eye, look, SkyControl.Controlled, SkyControlReason.None, SkyCloudStyle.Everyday);
        Require(look.Weather == StormWeather.Clear && SkyIcons.Storm(look) == "typhoon" && sky.HeadlineKey == "LocalWeather_SkyHead_Eye", "Eye warning lost");
        Require(source.HourAt(2 * hour).EyeClear == 0 && source.HourAt(3 * hour).EyeClear == 0, "Eye stretched to an hour");
        foreach (var miss in new[] { At(130.3), At(130, 32), At(130, land: .5), At(130, northern: .55) })
            Require(miss.HourAt(middle).EyeClear == 0 && miss.At(middle).Falling == FallingKind.Rain, "False eye");

        Crossing land = At(130, land: .5);
        WeatherMoment landFirst = land.At(middle - offset), landRear = land.At(middle + offset);
        Require(landFirst.LocalMs > 49 && landRear.LocalMs > 49, "Land passage missed eyewall wind");
        Require(Math.Abs(landFirst.LocalFrom - landRear.LocalFrom) > 179 && Math.Abs(landFirst.LocalFrom - landRear.LocalFrom) < 181,
            "Land passage did not reverse wind");
    }
}
