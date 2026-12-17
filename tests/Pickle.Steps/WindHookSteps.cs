using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using LocalWeatherReleaseChecks;
using RimWorld;
using RimWorld.Planet;
using RimWorks.Pickle;
using UnityEngine;
using Verse;
using Verse.Noise;

namespace PlanetsmithLocalWeather.Tests;

/// <summary>Task 10c: the live regional wind hook, checked in isolation against the game and the 10a survey path.</summary>
[PickleSteps]
public static class WindHookSteps
{
    private const int Hour = 2500;
    private const int YearHours = 60 * 24;
    private static readonly MethodInfo BaseWindSpeedAt =
        AccessTools.DeclaredMethod(typeof(WindManager), "BaseWindSpeedAt", [typeof(int)])!;
    private static readonly FieldInfo WindNoise = AccessTools.Field(typeof(WindManager), "windNoise")!;

    private static int recordedStart;
    private static float[]? recorded;
    private static float[]? recordedFactors;
    private static float[]? recordedOriginal;
    private static RegionalWindScores recordedScores;
    private static (FieldInfo Field, object? Value)[]? settingsBefore;

    // Every field the settings class declares, including the private preset and the tuning's backing field.
    private static readonly FieldInfo[] SettingsFields = typeof(LocalWeatherSettings)
        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

    [BeforeScenario("@wind-hook")]
    public static void UseKnownPreset()
    {
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        settingsBefore = SettingsFields.Select(f => (f, f.GetValue(settings))).ToArray();
        TileWindFactor.Strength = 0f;
        settings.ApplyPreset(WeatherPreset.Balanced);
    }

    // Runs even when a step fails, so a profile's own settings, Custom included, are never left changed.
    [AfterScenario("@wind-hook")]
    public static void RestoreSettings()
    {
        TileWindFactor.ClearOverride();
        if (settingsBefore == null)
            return;
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore)
            field.SetValue(settings, value);
    }

    [Then("the settings from before the scenario are restored exactly")]
    public static void SettingsRestored(PickleContext ctx)
    {
        ctx.Require(settingsBefore != null, "No settings snapshot was taken.");
        RestoreSettings();
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        foreach (var (field, value) in settingsBefore!)
            ctx.Assert(Equals(field.GetValue(settings), value), $"Setting {field.Name} was not restored.");
        ctx.Assert(TileWindFactor.Override == null && TileWindFactor.Strength == settings.EffectiveWindStrength,
            "Regional wind should follow the restored settings again, with no test override left.");
    }

    [Given("a disposable colony for the wind hook", TimeoutSeconds = 180)]
    public static Task Start(PickleContext ctx) =>
        ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, ElapsedWeatherMatrix.WorldSeed,
            () => new PlanetTile(ModsConfig.OdysseyActive ? 39151 : 53393));

    [Then("the dormant wind hook leaves base wind exactly as the game makes it", TimeoutSeconds = 60)]
    public static void Dormant(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(WindSpeedPatch.IsActive, "The wind hook did not install.");
        ctx.Require(TileWindFactor.Strength == 0f, "Regional wind should start dormant.");
        int start = Find.TickManager.TicksAbs;
        int[] ticks = YearTicks(start);

        ctx.Assert(ticks.All(t => Live(map, t).Bits() == Original(map, t).Bits()), "Dormant hook changed base wind.");

        // API-only switches regional wind off whatever the internal strength.
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        ctx.Require(settings.Preset == WeatherPreset.Balanced, "The scenario should start on Balanced.");
        try
        {
            TileWindFactor.Strength = RegionalWind.MaximumStrength;
            settings.ApplyPreset(WeatherPreset.ApiOnly);
            ctx.Assert(TileWindFactor.ActiveStrength == 0f, "API-only should give zero strength.");
            ctx.Assert(ticks.All(t => Live(map, t).Bits() == Original(map, t).Bits()), "API-only changed base wind.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            // Back to the known gameplay preset for the active steps. The scenario's own settings return afterwards.
            settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    /// <summary>Task 10f-1: the saved opt-in and strength drive the hook, and TryGetWind reports what it does.</summary>
    [Then("regional wind follows the player's settings and the public wind sample", TimeoutSeconds = 60)]
    public static void FollowsSettings(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        int start = Find.TickManager.TicksAbs;
        int[] ticks = YearTicks(start).Where((_, i) => i % 24 == 0).ToArray();
        ctx.Require(TileWindFactor.TryGetScores(map.Tile, out _), "Expected regional wind inputs.");

        void Check(string label, bool on, WeatherPreset? preset, float? custom, float expected)
        {
            settings.RegionalWind = on;
            if (preset is { } named)
                settings.ApplyPreset(named);
            if (custom is { } k)
                settings.SetWindStrength(k);
            ctx.Assert(TileWindFactor.ActiveStrength == expected, $"{label}: strength {TileWindFactor.ActiveStrength}, expected {expected}.");
            ctx.Assert(ticks.All(t => Live(map, t).Bits() == (expected > 0f
                    ? RegionalWind.Adjust(Original(map, t), TileWindFactor.ForMap(map, t, expected), expected)
                    : Original(map, t)).Bits()),
                $"{label}: live base wind does not match the expected factor.");

            WeatherCapabilities active = LocalWeatherAPI.Capabilities.Active;
            ctx.Assert(((active & WeatherCapabilities.RegionalWind) != 0) == expected > 0f && (active & WeatherCapabilities.Wind) != 0,
                $"{label}: capabilities {active}.");
            ctx.Require(LocalWeatherAPI.TryGetWind(map, out WindSample wind), $"{label}: no wind sample.");
            float factor = expected > 0f ? TileWindFactor.ForMap(map, wind.SampleAbsTick, expected) : 1f;
            ctx.Assert(wind.RegionalWindEnabled == expected > 0f && wind.HasRegionalInputs && wind.RegionalFactor.Bits() == factor.Bits() &&
                wind.ObservedWindSpeed.Bits() == map.windManager.WindSpeed.Bits() && wind.SampleAbsTick == GenTicks.TicksAbs,
                $"{label}: sample {wind}, factor {factor}, map speed {map.windManager.WindSpeed}.");
        }

        try
        {
            TileWindFactor.ClearOverride();
            Check("opted out, Balanced", false, WeatherPreset.Balanced, null, 0f);
            Check("opted in, Balanced", true, WeatherPreset.Balanced, null, 0.10f);
            Check("opted in, Gentle", true, WeatherPreset.Gentle, null, 0.05f);
            Check("opted in, Extreme", true, WeatherPreset.Extreme, null, 0.30f);
            Check("opted in, Custom 17%", true, null, 0.17f, 0.17f);
            Check("opted in, Custom 0%", true, null, 0f, 0f);
            Check("opted in, API only", true, WeatherPreset.ApiOnly, null, 0f);
            Check("opted out, Extreme", false, WeatherPreset.Extreme, null, 0f);
            ctx.Assert(settings.RegionalWind == false && settings.Preset == WeatherPreset.Extreme, "The last preset should not have opted in.");

            // Direction is the prevailing "from" bearing on the Terrain tab's compass octant, never an observed heading.
            ctx.Require(LocalWeatherAPI.TryGetWind(map, out WindSample sample), "No wind sample.");
            PrevailingWind? terrain = TileWindReader.Read(map.Tile);
            ctx.Assert(sample.HasPrevailingDirection == terrain.HasValue &&
                (!sample.HasPrevailingDirection || (sample.PrevailingFromDegrees is >= 0f and <= 360f &&
                    (int)MathF.Round(sample.PrevailingFromDegrees / 45f) % 8 == terrain!.Value.FromOctant)),
                $"Prevailing direction {sample.PrevailingFromDegrees} does not match Terrain's {terrain?.FromOctant}.");
            ctx.Assert(!LocalWeatherAPI.TryGetWind(null, out _), "No map should give no sample.");

            // The one-time warning: silent on this valid surface map and off the root surface, and names each cause.
            ctx.Assert(TileWindFactor.MissingInputsReason(map.Tile) == null, "A valid surface map should have inputs.");
            ctx.Assert(TileWindFactor.MissingInputsReason(false, false, false) == null &&
                TileWindFactor.MissingInputsReason(true, false, true) == "root surface not found" &&
                TileWindFactor.MissingInputsReason(true, true, false) == "Planetsmith climate cache not valid" &&
                TileWindFactor.MissingInputsReason(true, false, false)!.Contains("root surface not found") &&
                TileWindFactor.MissingInputsReason(true, true, true) == null,
                "The warning should skip other layers and name whichever check failed.");
            Log.Message($"[Local Weather test] wind sample {sample}.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            settings.RegionalWind = false;
            settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    [Then("regional wind matches the 10a survey path at strength {float}", TimeoutSeconds = 120)]
    public static void MatchesSurvey(PickleContext ctx, float k)
    {
        Map map = Find.CurrentMap;
        PlanetTile tile = map.Tile;
        ctx.Require(TileWindFactor.TryGetScores(tile, out RegionalWindScores scores), "Expected regional wind inputs.");

        // Independent 10a path: whole-world saved-precision buffers and the survey's own season phase.
        var buffers = new WindSurveySteps.WorldBuffers(Find.WorldGrid.Surface);
        WindTileScores survey = buffers.EvaluateTile(tile.tileId, 1, new WindNeighborSample[128]).Scores;
        ctx.Assert(scores.Belt.Bits() == survey.Belt.Bits() && scores.Exposure.Bits() == survey.Exposure.Bits() &&
            scores.MonsoonWinter.Bits() == survey.MonsoonWinter.Bits() && scores.MonsoonSummer.Bits() == survey.MonsoonSummer.Bits(),
            $"Scores {scores} differ from the survey {survey}.");
        float longitude = Find.WorldGrid.LongLatOf(tile).x;

        // Every land tile, not just the colony: the shipped scores must equal the survey's.
        if (k == 0.10f)
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            var scratch = new WindNeighborSample[128];
            int land = 0, exposed = 0, monsoon = 0, mismatched = 0, south = 0;
            for (int id = 0; id < surface.TilesCount; id++)
            {
                if (surface.Tiles[id].WaterCovered)
                    continue;
                land++;
                var other = new PlanetTile(id, surface);
                WindTileScores want = buffers.EvaluateTile(id, 1, scratch).Scores;
                if (!TileWindFactor.TryGetScores(other, out RegionalWindScores got) || got.Belt.Bits() != want.Belt.Bits() ||
                    got.Exposure.Bits() != want.Exposure.Bits() || got.MonsoonSummer.Bits() != want.MonsoonSummer.Bits() ||
                    got.MonsoonWinter.Bits() != want.MonsoonWinter.Bits())
                {
                    if (mismatched++ < 5)
                        ctx.Assert(false, $"Tile {id}: {got} vs survey {want}.");
                    continue;
                }
                if (got.Exposure == 1f) exposed++;
                if (got.MonsoonSummer > 0f) monsoon++;

                // Season phase on a spread of tiles, including the southern hemisphere.
                Vector2 ll = surface.LongLatOf(id);
                if (id % 997 == 0 || (ll.y < 0f && south < 20))
                {
                    if (ll.y < 0f) south++;
                    foreach (int t in new[] { Find.TickManager.TicksAbs, Find.TickManager.TicksAbs + 17 * 60000 + 1234, Find.TickManager.TicksAbs + 41 * 60000 })
                    {
                        float a = TileWindFactor.SummerPhaseAt(other, t, out bool ha);
                        float b = WindSurveySteps.SummerPhaseForTick(other, ll.x, t, out bool hb);
                        ctx.Assert(ha == hb && a.Bits() == b.Bits(), $"Phase on tile {id} at {t}: {a} vs {b}.");
                    }
                }
            }
            Log.Message($"[Local Weather test] wind scores on {land} land tiles: {mismatched} differ, {exposed} exposed, {monsoon} monsoon, {south} southern phase tiles.");
            ctx.Assert(mismatched == 0, $"{mismatched} land tiles differ from the survey.");
            ctx.Assert(exposed > 0 && monsoon > 0 && south > 0, $"Expected exposed ({exposed}), monsoon ({monsoon}) and southern ({south}) tiles.");
        }

        int start = Find.TickManager.TicksAbs;
        int[] ticks = YearTicks(start);
        float[] expected = new float[ticks.Length];
        int changed = 0;
        for (int i = 0; i < ticks.Length; i++)
        {
            float phase = WindSurveySteps.SummerPhaseForTick(tile, longitude, ticks[i], out bool hasSeason);
            float factor = WindSurveyModel.CombineFactor(WindWeights.GateB, survey, phase, hasSeason, k);
            ctx.Assert(factor >= 1f - k && factor <= 1f + k, $"Factor {factor} outside ±{k}.");
            expected[i] = WindTrial.Adjust(Original(map, ticks[i]), factor, k);
        }

        ulong rand = SettlementTimingProbe.getRandState();
        try
        {
            TileWindFactor.Strength = k;
            float[] inOrder = ticks.Select(t => Live(map, t)).ToArray();
            // Reverse, then a stride through the year: a later query must never change an earlier one.
            int[] order = Enumerable.Range(0, ticks.Length).Select(i => (int)((i * 7919L) % ticks.Length)).Reverse().ToArray();
            float[] shuffled = new float[ticks.Length];
            foreach (int i in order)
                shuffled[i] = Live(map, ticks[i]);

            for (int i = 0; i < ticks.Length; i++)
            {
                ctx.Assert(inOrder[i].Bits() == expected[i].Bits(), $"Tick {ticks[i]}: hook {inOrder[i]}, survey {expected[i]}.");
                ctx.Assert(shuffled[i].Bits() == inOrder[i].Bits(), $"Tick {ticks[i]} changed with call order.");
                ctx.Assert(inOrder[i] is >= RegionalWind.MinimumSpeed and <= RegionalWind.MaximumSpeed, $"Speed {inOrder[i]} out of range.");
                if (inOrder[i] != Original(map, ticks[i]))
                    changed++;
            }
            ctx.Assert(changed > 0, "Expected regional wind to change some base speeds.");
            ctx.Assert(SettlementTimingProbe.getRandState() == rand, "Regional wind drew random numbers.");

            if (k == RegionalWind.MaximumStrength)
            {
                recordedStart = start;
                recorded = inOrder;
                recordedFactors = ticks.Select(t => TileWindFactor.ForMap(map, t, k)).ToArray();
                recordedOriginal = ticks.Select(t => Original(map, t)).ToArray();
                recordedScores = scores;
            }
            Log.Message($"[Local Weather test] wind hook tile={tile} k={k} scores={scores} changed={changed}/{ticks.Length} " +
                $"mean {ticks.Average(t => Original(map, t)):F4} -> {inOrder.Average():F4}");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
        }
    }

    [Then("weather, minimums and wind equipment still follow the adjusted base wind", TimeoutSeconds = 60)]
    public static void Downstream(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        WindManager wind = map.windManager;
        WeatherManager weather = map.weatherManager;
        int startGame = Find.TickManager.TicksGame;
        int offset = Find.TickManager.TicksAbs - startGame;
        WeatherDef current = weather.curWeather, last = weather.lastWeather;
        var equipment = new WindTrialSteps.Equipment(map);
        try
        {
            TileWindFactor.Strength = RegionalWind.MaximumStrength;
            int moderate = Enumerable.Range(0, YearHours).Select(h => startGame + h * Hour)
                .First(t => Live(map, t + offset) is > 0.5f and < 1f && Live(map, t + offset) != Original(map, t + offset));
            float Tick(WeatherDef def)
            {
                weather.curWeather = weather.lastWeather = def;
                Find.TickManager.DebugSetTicksGame(moderate);
                wind.WindManagerTick();
                return wind.WindSpeed;
            }

            float adjusted = Live(map, moderate + offset);
            float clear = Tick(WeatherDefOf.Clear);
            ctx.Assert(clear == adjusted, $"Clear wind {clear} should equal the adjusted base {adjusted}.");
            var reading = equipment.Read(ctx, clear);
            if (ModsConfig.IsActive("dubwise.dubsbadhygiene"))
                ctx.Assert(reading.Capacity is > 0f, "Expected a Dubs Bad Hygiene wind pump reading.");
            Log.Message($"[Local Weather test] adjusted clear wind {clear}: turbine {reading.Watts} W, pump {reading.Capacity?.ToString() ?? "absent"}.");
            WeatherDef rainDef = WeatherDef.Named("Rain");
            float rain = Tick(rainDef);
            ctx.Assert(rain == adjusted * weather.CurWindSpeedFactor, $"Rain wind {rain} should scale the adjusted base.");
            equipment.Read(ctx, rain);

            if (ModsConfig.OdysseyActive)
            {
                var windy = GameConditionMaker.MakeConditionPermanent(DefDatabase<GameConditionDef>.GetNamed("WindyGameCondition"));
                map.gameConditionManager.RegisterCondition(windy);
                try
                {
                    float minimum = Tick(WeatherDefOf.Clear);
                    ctx.Assert(minimum >= 1.5f, $"Windy fell to {minimum}.");
                    equipment.Read(ctx, minimum);
                }
                finally { windy.End(); }
            }
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            Find.TickManager.DebugSetTicksGame(startGame);
            weather.curWeather = current;
            weather.lastWeather = last;
            wind.WindManagerTick();
        }
    }

    // The game seeds its wind noise from the map object's hash, so vanilla base wind itself changes on reload.
    // The regional factor is what must repeat, applied to whatever noise the game now makes.
    [Then("regional wind repeats the recorded factors after reload", TimeoutSeconds = 60)]
    public static void AfterReload(PickleContext ctx)
    {
        Map map = Find.CurrentMap;
        ctx.Require(recorded != null && recordedFactors != null && recordedOriginal != null, "Nothing was recorded before saving.");
        ctx.Require(TileWindFactor.TryGetScores(map.Tile, out RegionalWindScores scores) && scores == recordedScores,
            $"Scores changed on reload: {scores} vs {recordedScores}.");
        int[] ticks = YearTicks(recordedStart);
        try
        {
            float k = RegionalWind.MaximumStrength;
            TileWindFactor.Strength = k;
            int noiseChanged = 0;
            for (int i = 0; i < ticks.Length; i++)
            {
                float original = Original(map, ticks[i]);
                if (original != recordedOriginal![i])
                    noiseChanged++;
                ctx.Assert(TileWindFactor.ForMap(map, ticks[i], k).Bits() == recordedFactors![i].Bits(),
                    $"Factor at tick {ticks[i]} differs after reload.");
                ctx.Assert(Live(map, ticks[i]).Bits() == RegionalWind.Adjust(original, recordedFactors[i], k).Bits(),
                    $"Tick {ticks[i]} is not the game's new speed times the recorded factor.");
                if (original == recordedOriginal[i])
                    ctx.Assert(Live(map, ticks[i]).Bits() == recorded![i].Bits(), $"Tick {ticks[i]} differs with unchanged noise.");
            }
            Log.Message($"[Local Weather test] vanilla base wind changed at {noiseChanged}/{ticks.Length} ticks on reload; factors repeated.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
        }
        ctx.Assert(ticks.All(t => Live(map, t).Bits() == Original(map, t).Bits()), "Dormant hook changed base wind after reload.");
    }

    [Then("regional wind distinguishes multiple surface maps and respects disabled wind", TimeoutSeconds = 120)]
    public static void MultipleMapsAndDisabledWind(PickleContext ctx)
    {
        Map first = Find.CurrentMap;
        ctx.Require(TileWindFactor.TryGetScores(first.Tile, out RegionalWindScores firstScores), "Expected regional wind inputs on first map.");

        PlanetLayer surface = Find.WorldGrid.Surface;
        PlanetTile secondTile = PlanetTile.Invalid;
        for (int id = 0; id < surface.TilesCount; id++)
        {
            if (id == first.Tile.tileId || surface.Tiles[id].WaterCovered)
                continue;
            var candidate = new PlanetTile(id, surface);
            if (!TileFinder.IsValidTileForNewSettlement(candidate))
                continue;
            if (TileWindFactor.TryGetScores(candidate, out RegionalWindScores candidateScores) &&
                candidateScores != firstScores &&
                MathF.Abs(RegionalWind.Factor(candidateScores, 0f, false, 0.10f) - RegionalWind.Factor(firstScores, 0f, false, 0.10f)) > 0.01f)
            {
                secondTile = candidate;
                break;
            }
        }
        ctx.Require(secondTile.Valid, "Expected a second settleable tile with distinct regional wind scores.");

        SettleUtility.AddNewHome(secondTile, Faction.OfPlayer);
        Map second = GetOrGenerateMapUtility.GetOrGenerateMap(secondTile, new IntVec3(75, 1, 75), null);
        ctx.Require(Find.Maps.Count >= 2, $"Expected at least 2 maps, got {Find.Maps.Count}.");

        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        int tick = Find.TickManager.TicksAbs;
        try
        {
            TileWindFactor.ClearOverride();
            settings.ApplyPreset(WeatherPreset.Balanced);
            settings.RegionalWind = true;

            float f1 = TileWindFactor.ForMap(first, tick, 0.10f);
            float f2 = TileWindFactor.ForMap(second, tick, 0.10f);
            ctx.Assert(f1 != f2, $"Expected distinct factors for two different maps, got {f1} and {f2}.");
            ctx.Assert(Live(first, tick).Bits() == RegionalWind.Adjust(Original(first, tick), f1, 0.10f).Bits(),
                "First map live base wind did not match its own factor.");
            ctx.Assert(Live(second, tick).Bits() == RegionalWind.Adjust(Original(second, tick), f2, 0.10f).Bits(),
                "Second map live base wind did not match its own factor.");

            ctx.Require(LocalWeatherAPI.TryGetWind(first, out WindSample s1), "Expected TryGetWind on first surface map.");
            ctx.Require(LocalWeatherAPI.TryGetWind(second, out WindSample s2), "Expected TryGetWind on second surface map.");
            ctx.Assert(s1.RegionalWindEnabled && s1.HasRegionalInputs && s1.RegionalFactor.Bits() == f1.Bits() && float.IsFinite(s1.ObservedWindSpeed),
                $"Unexpected first map wind sample: {s1}.");
            ctx.Assert(s2.RegionalWindEnabled && s2.HasRegionalInputs && s2.RegionalFactor.Bits() == f2.Bits() && float.IsFinite(s2.ObservedWindSpeed),
                $"Unexpected second map wind sample: {s2}.");

            settings.RegionalWind = false;
            ctx.Assert(Live(first, tick).Bits() == Original(first, tick).Bits() &&
                       Live(second, tick).Bits() == Original(second, tick).Bits(),
                "Disabled regional wind should leave both maps bit-for-bit vanilla.");
            ctx.Require(LocalWeatherAPI.TryGetWind(first, out WindSample off1), "Expected TryGetWind on first map with regional wind off.");
            ctx.Require(LocalWeatherAPI.TryGetWind(second, out WindSample off2), "Expected TryGetWind on second map with regional wind off.");
            ctx.Assert(!off1.RegionalWindEnabled && off1.RegionalFactor == 1f && !off2.RegionalWindEnabled && off2.RegionalFactor == 1f,
                $"Expected neutral TryGetWind when disabled: {off1}, {off2}.");
            Log.Message($"[Local Weather test] multi-map wind verified: tile {first.Tile.tileId} ({f1:F4}) vs tile {second.Tile.tileId} ({f2:F4}).");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            settings.RegionalWind = false;
            settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    [Then("regional wind updates cleanly after switching worlds", TimeoutSeconds = 180)]
    public static async Task WorldSwitching(PickleContext ctx)
    {
        await ReleaseMatrixSteps.GenerateWorldAndStartColony(ctx, "local-weather-10g-switch", () =>
        {
            PlanetLayer surface = Find.WorldGrid.Surface;
            for (int id = 0; id < surface.TilesCount; id++)
            {
                if (surface.Tiles[id].WaterCovered)
                    continue;
                var candidate = new PlanetTile(id, surface);
                if (TileFinder.IsValidTileForNewSettlement(candidate))
                    return candidate;
            }
            return new PlanetTile(0, surface);
        });

        Map map = Find.CurrentMap;
        ctx.Require(TileWindFactor.TryGetScores(map.Tile, out RegionalWindScores scores), "Expected regional wind inputs after world switch.");
        var buffers = new WindSurveySteps.WorldBuffers(Find.WorldGrid.Surface);
        WindTileScores survey = buffers.EvaluateTile(map.Tile.tileId, 1, new WindNeighborSample[128]).Scores;
        ctx.Assert(scores.Belt.Bits() == survey.Belt.Bits() && scores.Exposure.Bits() == survey.Exposure.Bits() &&
                   scores.MonsoonWinter.Bits() == survey.MonsoonWinter.Bits() && scores.MonsoonSummer.Bits() == survey.MonsoonSummer.Bits(),
            $"World-switch scores {scores} differ from survey {survey}.");

        LocalWeatherSettings settings = LocalWeatherMod.Settings;
        int tick = Find.TickManager.TicksAbs;
        try
        {
            TileWindFactor.ClearOverride();
            settings.ApplyPreset(WeatherPreset.Balanced);
            settings.RegionalWind = true;
            float factor = TileWindFactor.ForMap(map, tick, 0.10f);
            ctx.Assert(Live(map, tick).Bits() == RegionalWind.Adjust(Original(map, tick), factor, 0.10f).Bits(),
                "World-switch live base wind did not match the new world's factor.");
            Log.Message($"[Local Weather test] world-switch wind verified on tile {map.Tile.tileId}: scores={scores}, factor={factor:F4}.");
        }
        finally
        {
            TileWindFactor.Strength = 0f;
            settings.RegionalWind = false;
            settings.ApplyPreset(WeatherPreset.Balanced);
        }
    }

    // A year of hourly samples plus two days either side of the year boundary.
    private static int[] YearTicks(int start)
    {
        int wrap = (start / (YearHours * Hour) + 1) * YearHours * Hour;
        return Enumerable.Range(0, YearHours).Select(h => start + h * Hour)
            .Concat(Enumerable.Range(-48, 96).Select(h => wrap + h * Hour + 1250)).ToArray();
    }

    private static float Live(Map map, int ticksAbs) => (float)BaseWindSpeedAt.Invoke(map.windManager, [ticksAbs])!;

    private static float Original(Map map, int ticksAbs)
    {
        Live(map, ticksAbs); // makes sure the game has built its noise
        return (float)((ModuleBase)WindNoise.GetValue(map.windManager)!).GetValue(ticksAbs, 0.0, 0.0);
    }

    private static int Bits(this float value) => BitConverter.SingleToInt32Bits(value);
}
