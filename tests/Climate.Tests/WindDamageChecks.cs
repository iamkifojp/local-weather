// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using static PlanetsmithLocalWeather.WindDamage;
using static PlanetsmithLocalWeather.WindDamageMode;

namespace PlanetsmithLocalWeather.Tests;

internal static class WindDamageChecks
{
    internal static void Check()
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        // Twelve synthetic cells, no map or game objects.
        int seen = 0;
        for (int i = 0; i < 12; i++)
        {
            var (x, z) = Cell(i, 4, 3);
            seen |= 1 << (z * 4 + x);
        }
        Require(seen == 0xfff, "The staggered pass omitted a cell");
        float score = Pattern(42, 1234, 2, 3);
        Require(score == Pattern(42, 1234, 2, 3) && score != Pattern(43, 1234, 2, 3), "Storm pattern identity");
        Require(WindDamage.Share(25) == .05f && WindDamage.Share(33) == .05f && Math.Abs(WindDamage.Share(70) - .2f) < 1e-6 && WindDamage.Share(90) == WindDamage.Share(70),
            "Scattered share bounds");
        Require(Loss(Balanced, WindTarget.Plant, .04f, 33, 1) > 0 && Loss(Balanced, WindTarget.Plant, .10f, 33, 1) == 0 &&
            Loss(Balanced, WindTarget.Plant, .10f, 50, 1) > 0 && Loss(Balanced, WindTarget.Plant, .10f, 33, 1) == 0,
            "Nested pattern through a gust");

        var flat = Wall(false, true, false, true);
        var end = Wall(false, true, false, false);
        var corner = Wall(false, true, true, false);
        Require(Loss(Realistic, flat, .9f, 50, 1) == 0 && Loss(Realistic, end, .9f, 50, 1) == 75 &&
            Loss(Realistic, corner, .9f, 50, 1) == 100, "New edges must bypass the scattered selection");
        Require(Loss(Balanced, corner, .9f, 50, 1) == 40 && Loss(None, corner, .01f, 80, 1) == 0,
            "Damage modes");
        Require(Loss(Realistic, flat, .01f, 50, .6f) == 30 && Loss(Realistic, corner, .01f, 50, 0) == 0,
            "Partial and full shelter");
        Require(Upwind(270).X == -1 && Upwind(90).X == 1 && Upwind(0).Z == 1 && Upwind(180).Z == -1,
            "Upwind direction after reversal");
        Require(Lift(Realistic, true, .8f, 65, 1) && !Lift(Realistic, false, .8f, 65, 1) &&
            !Lift(Realistic, true, .8f, 65, 0) && !Lift(Balanced, true, .01f, 80, 1) && !Lift(None, true, .01f, 80, 1),
            "Roof edge, shelter or mode");
    }
}
