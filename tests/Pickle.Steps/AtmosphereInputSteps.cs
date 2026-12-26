// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Planetsmith;
using Planetsmith.Generation;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using Verse;

namespace PlanetsmithLocalWeather.Tests;

[PickleSteps]
public static class AtmosphereInputSteps
{
    [Then("the atmosphere trial reads only the opted-in Beijing twin and follows game seasons", TimeoutSeconds = 180)]
    public static void CheckInput(PickleContext ctx)
    {
        ctx.Require(UnityData.IsInMainThread, "Generate the trial on the main thread.");
        ctx.Require(ModsConfig.IsActive("mrk.earthlikeplanet"), "The earth30 fixture needs Earth-like planet.");
        var previous = PlanetsmithWorldParameters.Pending;
        bool dev = Prefs.DevMode;
        World? world = null;
        Rand.PushState(5122);
        try
        {
            Game.ClearCaches();
            Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Easy);
            PlanetsmithWorldParameters.Pending = new PlanetsmithWorldSettings
                { isSeaLevelControlEnabled = true, targetLandFraction = .3f };
            world = Current.Game.World = WorldGenerator.GenerateWorld(1f, "local-weather-11-dev",
                OverallRainfall.Normal, OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);

            PlanetTile tile = new(314338);
            Prefs.DevMode = false;
            ctx.Require(!AtmosphereTrial.TryEnable(tile, out _), "Trial enabled outside developer mode.");
            Prefs.DevMode = true;
            ctx.Require(!AtmosphereTrial.TryRead(tile, out _), "Trial defaulted on.");
            bool available = PlanetsmithWorldInput.TryRead(tile, out var sample);
            Log.Message($"[T1] Available={available} {sample}");
            ctx.Require(AtmosphereTrial.TryEnable(tile, out var site), $"Expected Beijing twin. Got {sample}");
            ctx.Require(AtmosphereTrial.TryRead(tile, out var again) && again == site &&
                !AtmosphereTrial.TryRead(new PlanetTile(314339), out _), "Trial selection or repeat read changed.");
            ctx.Assert(Math.Abs(site.AnnualRainfallMm - 526.383f) < .01f && site.Hilliness == 4 &&
                Math.Abs(site.ElevationM - 277f) <= .51f && Math.Abs(site.BeltLatitudeDeg - 33.988f) < .02f &&
                Math.Abs(site.WinterMinimumC + 2.28f) < .01f && Math.Abs(site.SummerMaximumC - 26.84f) < .01f &&
                Math.Abs(site.Continentality - .450f) < .001f && Math.Abs(site.AridityMoisture - .728f) < .001f &&
                Math.Abs(site.MonsoonStrength - .027707f) < .0001f && site.RainShadow == 0 && site.CoastalAnomaly == 0,
                $"Mismatch with the 11g and 2B exports. {site}");
            foreach (int day in new[] { 5, 20, 35, 50, 60, 80 })
            {
                float actual = GenTemperature.GetTemperatureFromSeasonAtTile(day * 60000, tile);
                ctx.Assert(Math.Abs(site.SeasonalMeanC(day * 60000) - actual) < .001f,
                    $"Trial differs from game on day {day}, expected {actual}.");
            }
            AtmosphereTrial.Disable();
            ctx.Assert(!AtmosphereTrial.TryRead(tile, out _), "Disabled trial returned data.");
        }
        finally
        {
            AtmosphereTrial.Disable();
            Prefs.DevMode = dev;
            Current.Game = null;
            Game.ClearCaches();
            world?.Dispose();
            PlanetsmithWorldParameters.Pending = previous;
            Rand.PopState();
        }
    }
}
