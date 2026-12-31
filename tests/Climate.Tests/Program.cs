using System;
using System.Linq;
using PlanetsmithLocalWeather;
using PlanetsmithLocalWeather.Tests;

// Run with no arguments for the checks, or with "report" to compare rain curves and presets.
// Exit code 1 means at least one check failed.

const float Full = 1f;
const int TicksPerDay = 60000;
const int Year = 60 * TicksPerDay;
int passed = 0, failed = 0;

if (args is ["save-6a"])
{
    TyphoonRain rain = new();
    rain.Record(1438, 12);
    rain.Record(1439, 0);
    rain.Record(1440, 12);
    string record = rain.Save(ulong.MaxValue, 4000000);
    if (!TyphoonRain.TryLoad(record, out var loaded) || loaded.Id != ulong.MaxValue || loaded.End != 4000000 ||
        loaded.Rain.Record(1440, 24) || loaded.Rain.Record(1444, 12) || !loaded.Rain.Record(1445, 12) ||
        !TyphoonRain.TryLoad(loaded.Rain.Save(1, loaded.End), out var spent) || spent.Rain.Record(1446, 24) ||
        TyphoonRain.TryLoad("bad", out _))
        throw new Exception("Flood record failed");
    Console.WriteLine("6A flood record passed.");
    return 0;
}

if (args is ["live-tornado"])
{
    LiveTornadoChecks.Check();
    Console.WriteLine("Live tornado checks passed.");
    return 0;
}

if (args is ["earth-sea"])
{
    EarthSeaChecks.Check();
    return 0;
}

if (args is ["orbital-filter"])
{
    OrbitalFilterChecks.Check();
    return 0;
}
if (args is ["typhoon-settings"])
{
    TyphoonSettingsChecks.Check();
    return 0;
}
if (args is ["planet-check"])
{
    PlanetCheckChecks.Check();
    return 0;
}
if (args is ["planet-clouds"])
{
    PlanetCloudChecks.Check();
    return 0;
}
if (args is ["site-climate"])
{
    SiteClimateChecks.Check();
    return 0;
}
if (args is ["typhoon-approach"])
{
    TyphoonApproachChecks.Check();
    Console.WriteLine("Typhoon approach checks passed.");
    return 0;
}

if (args is ["winter-approach"])
{
    WinterApproachChecks.Check();
    return 0;
}

if (args is ["typhoon-flood"])
{
    TyphoonFloodChecks.Check();
    Console.WriteLine("Typhoon flood checks passed.");
    return 0;
}

if (args is ["wind-damage"])
{
    WindDamageChecks.Check();
    Console.WriteLine("Wind damage checks passed.");
    return 0;
}

if (args is ["typhoon-passage"])
{
    TyphoonPassageChecks.Check();
    Console.WriteLine("Typhoon passage checks passed.");
    return 0;
}

if (args is ["turbine"])
{
    TurbineChecks.Check();
    Console.WriteLine("Turbine checks passed.");
    return 0;
}

if (args is ["sky-readout"])
{
    SkyReadoutChecks.Check();
    Console.WriteLine("Sky readout checks passed.");
    return 0;
}

if (args is ["report"])
{
    Report();
    return 0;
}

if (args is ["regions", var root])
{
    StormChecks.Report(root);
    return 0;
}
if (args is ["storms"])
{
    StormScheduleChecks.Report();
    return 0;
}
if (args is ["families", var fixtures])
{
    FamilyReplay.Report(fixtures);
    return 0;
}
if (args is ["storm-presentation"])
{
    StormPresentationChecks.Check();
    Console.WriteLine("Storm presentation checks passed.");
    return 0;
}
if (args is ["storm-flood", ..])
{
    if (args.Length > 1) StormFloodChecks.Report(args[1]);
    else StormFloodChecks.Check();
    Console.WriteLine("Storm flood checks passed.");
    return 0;
}
if (args is ["temperature-whiskers", var whiskerFixtures])
{
    TemperatureRangeChecks.Report(whiskerFixtures);
    return 0;
}
FamilyReplay.Check();
StormChecks.Check();
StormScheduleChecks.Check();
TyphoonReachChecks.Check();
StormPresentationChecks.Check();
StormFloodChecks.Check();
TornadoProfileChecks.Check();
TemperatureRangeChecks.Check();
WeatherTransitionsChecks.Check();
StormLooksChecks.Check();
CloudPatternChecks.Check();
CloudTypeChecks.Check();
SkyReadoutChecks.Check();
Share();
Phase();
RecordedSeasons();
Rain();
Fog();
Preview();
DailySwing();
Tuning();
Weights();
Quadrums();
Wind();
WindSurvey();
RegionalWindModel();
NoAllocation();
Baseline();
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

void Check(bool condition, string message)
{
    if (condition)
    {
        passed++;
        return;
    }
    failed++;
    Console.WriteLine($"FAIL {message}");
}

void Near(double actual, double expected, double tolerance, string message) =>
    Check(Math.Abs(actual - expected) <= tolerance, $"{message}: expected {expected} ± {tolerance}, got {actual}");

void Wind()
{
    WindNeighbor[] neighbors = [new(1, -1f, true, 5f), new(3, 0.9f, false, 10f), new(2, 0.9f, true, -10f)];
    for (int i = 0; i < 8; i++)
    {
        float boundary = 45f * i + 22.5f;
        foreach (float delta in new[] { -0.001f, 0f, 0.001f })
        {
            int expected = (i + (delta < 0 ? 0 : delta > 0 ? 1 : i % 2)) % 8;
            Check(PrevailingWind.Evaluate(boundary + delta, neighbors, 0.4f) ==
                new PrevailingWind(expected, neighbors[2], 0.4f), $"source boundary {boundary + delta}");
        }
    }
    Check(PrevailingWind.Evaluate(360f, neighbors[..1], null) == new PrevailingWind(0, null, null),
        "north wrap without upwind evidence");
    Check(PrevailingWind.Evaluate(float.NaN, [], null) == null, "missing heading");
    foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, -1f, 2f })
    {
        Check(WindTrial.Factor(invalid) == 1f, "invalid exposure");
        Check(WindTrial.Adjust(0.5f, invalid) == 0.5f, "invalid factor");
    }
    Check(WindTrial.Adjust(0f, 1.1f) == 0f, "calm");
    Check(WindTrial.Adjust(0.04f, 0.9f) == 0.04f && WindTrial.Adjust(2f, 1.1f) == 2f, "clamps");
    for (int i = 4; i <= 200; i++)
    {
        float speed = i / 100f;
        float exposed = WindTrial.Adjust(speed, WindTrial.Factor(0f));
        float sheltered = WindTrial.Adjust(speed, WindTrial.Factor(1f));
        Check(WindTrial.Adjust(speed, WindTrial.Factor(0.5f)) == speed &&
            0.04f <= sheltered && sheltered <= speed && speed <= exposed && exposed <= 2f, "wind order");
    }
    // Parameterized 30% strength endpoints and fallbacks
    Check(WindTrial.Adjust(1f, 0.70f, 0.30f) == 0.70f, "30% lower endpoint reaches result");
    Check(WindTrial.Adjust(1f, 1.30f, 0.30f) == 1.30f, "30% upper endpoint reaches result");
    Check(WindTrial.Adjust(1f, 0.69f, 0.30f) == 1f, "below 30% lower endpoint falls back");
    Check(WindTrial.Adjust(1f, 1.31f, 0.30f) == 1f, "above 30% upper endpoint falls back");
    Check(WindTrial.Adjust(1f, 1.15f, 0.10f) == 1f, "10% guard rejects 1.15");
    Check(WindTrial.Factor(0f, 0.30f) == 1.30f && WindTrial.Factor(1f, 0.30f) == 0.70f &&
        WindTrial.Factor(0.5f, 0.30f) == 1f && WindTrial.Factor(0f, 0f) == 1f, "30% continentality factor");
}

void RegionalWindModel()
{
    // The shipped factor must equal the Gate B weights in the survey model bit for bit.
    float[] belts = [-0.80f, -0.75f, -0.3f, 0f, 0.15f, 0.6f, 1f];
    float[] phases = [-1f, -0.966f, -0.5f, 0f, 0.259f, 0.707f, 1f];
    float[] monsoons = [0f, 0.2f, 0.8f, 1f];
    float[] strengths = [0f, 0.05f, 0.10f, 0.20f, 0.30f];
    int compared = 0;
    foreach (float belt in belts)
    foreach (float exposure in new[] { 0f, 1f })
    foreach (float monsoon in monsoons)
    foreach (float phase in phases)
    foreach (bool hasSeason in new[] { true, false })
    foreach (float k in strengths)
    {
        var survey = new WindTileScores(belt, exposure, 0f, monsoon, 0.4f, 0.6f, 0.3f, 0.5f, 0.7f, 0.2f, 1f);
        float expected = WindSurveyModel.CombineFactor(WindWeights.GateB, survey, phase, hasSeason, k);
        var scores = new RegionalWindScores(belt, exposure, 0f, monsoon);
        float actual = RegionalWind.Factor(scores, phase, hasSeason, k);
        Check(BitConverter.SingleToInt32Bits(RegionalWind.Factor(scores, phase, hasSeason, k, 0.45f)) == BitConverter.SingleToInt32Bits(
            WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, survey, phase, hasSeason, k)), "10a baseline still reproduces");
        if (monsoon == 0f)
            Check(BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(
                RegionalWind.Factor(scores, phase, hasSeason, k, 0.45f)), "Belt and Exposure unchanged by the Monsoon weight");
        if (BitConverter.SingleToInt32Bits(actual) != BitConverter.SingleToInt32Bits(expected))
            Check(false, $"regional factor parity belt {belt} exposure {exposure} monsoon {monsoon} phase {phase} season {hasSeason} k {k}: {actual} vs {expected}");
        compared++;
        Check(actual >= 1f - k && actual <= 1f + k, $"regional factor bounded at k {k}");
        if (k == 0f)
            Check(actual == 1f, "zero strength is exactly neutral");
    }
    Check(compared == 7 * 2 * 4 * 7 * 2 * 5, "regional parity grid size");

    var neutral = new RegionalWindScores(0f, 0f, 0f, 0f);
    Check(RegionalWind.Factor(neutral, 1f, true, 0.30f) == 1f, "neutral scores give exactly 1");
    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -0.01f, 0.31f })
        Check(RegionalWind.Factor(new RegionalWindScores(1f, 1f, 0f, 1f), 1f, true, bad) == 1f, $"invalid strength {bad}");
    Check(RegionalWind.Factor(new RegionalWindScores(float.NaN, 0f, 0f, 0f), 0f, true, 0.10f) == 1f, "invalid score");
    Check(RegionalWind.Factor(new RegionalWindScores(1f, 1f, 0f, 1f), 1f, true, 0.30f) == 1.30f, "strong site saturates at 1 + k");
    Check(RegionalWind.Factor(new RegionalWindScores(-0.80f, 0f, 0f, 0f), 0f, true, 0.10f) == 1f + 0.10f * (0.60f * -0.80f),
        "doldrums at Balanced");

    Check(RegionalWind.Factor(new(0, 0, 0, 1), 1, true, 0.1f, 0.60f) == 1.06f, "candidate summer weight");
    // Monsoon raises only the wet season.
    var monsoonSite = new RegionalWindScores(0f, 0f, 0f, 1f);
    Check(RegionalWind.Factor(monsoonSite, -1f, true, 0.10f) == 1f, "monsoon winter neutral");
    Check(RegionalWind.Factor(monsoonSite, 1f, true, 0.10f) == 1f + 0.10f * 0.60f, "monsoon summer");
    Check(RegionalWind.Factor(monsoonSite, 1f, false, 0.10f) == 1f, "no season, no monsoon");

    Check(RegionalWind.Adjust(1f, 0.70f, 0.30f) == 0.70f && RegionalWind.Adjust(1f, 1.30f, 0.30f) == 1.30f, "30% endpoints reach the speed");
    Check(RegionalWind.Adjust(1f, 1.31f, 0.30f) == 1f && RegionalWind.Adjust(1f, 0.89f, 0.10f) == 1f, "out-of-bound factor falls back");
    Check(RegionalWind.Adjust(0.03f, 1.1f, 0.10f) == 0.03f && RegionalWind.Adjust(2.1f, 0.9f, 0.10f) == 2.1f, "out-of-range speed untouched");
    Check(RegionalWind.Adjust(0.04f, 0.9f, 0.10f) == 0.04f && RegionalWind.Adjust(2f, 1.1f, 0.10f) == 2f, "result clamped to the game's range");
    Check(RegionalWind.Adjust(0.5f, 1f, 0.30f) == 0.5f && RegionalWind.Adjust(0.5f, 1.05f, 0f) == 0.5f, "neutral and zero strength untouched");
    for (float speed = 0.04f; speed <= 2f; speed += 0.0137f)
        Check(RegionalWind.Adjust(speed, 1.1f, 0.10f) == WindTrial.Adjust(speed, 1.1f, 0.10f) &&
            RegionalWind.Adjust(speed, 0.7f, 0.30f) == WindTrial.Adjust(speed, 0.7f, 0.30f), $"adjust matches the trial at {speed}");
    Check(RegionalWind.QuantizeHalf(0.1f) == (float)(Half)0.1f, "half rounding");
}

void WindSurvey()
{
    // Belt score control points, symmetry, bounds and invalid inputs
    Near(WindSurveyModel.BeltScore(0f), -0.80, 1e-6, "belt doldrums");
    Near(WindSurveyModel.BeltScore(15f), 0.15, 1e-6, "belt trade winds");
    Near(WindSurveyModel.BeltScore(30f), -0.75, 1e-6, "belt horse latitudes");
    Near(WindSurveyModel.BeltScore(47f), 1.00, 1e-6, "belt storm track");
    Near(WindSurveyModel.BeltScore(60f), 0.10, 1e-6, "belt polar front");
    Near(WindSurveyModel.BeltScore(75f), 0.35, 1e-6, "belt polar easterlies");
    Near(WindSurveyModel.BeltScore(90f), -0.20, 1e-6, "belt pole");
    for (int lat = 0; lat <= 90; lat++)
    {
        float n = WindSurveyModel.BeltScore(lat);
        float s = WindSurveyModel.BeltScore(-lat);
        Check(n == s && n is >= -1f and <= 1f, $"belt symmetry and range at {lat}");
        float g = WindSurveyModel.CharacterGain(lat);
        Check(g == WindSurveyModel.CharacterGain(-lat) && g is >= 0.8f and <= 1.2f, $"character gain at {lat}");
    }
    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
    {
        Check(WindSurveyModel.BeltScore(bad) == 0f, $"belt invalid {bad}");
        Check(WindSurveyModel.CharacterGain(bad) == 1f, $"character invalid {bad}");
        Check(WindSurveyModel.TempContrastScoreFromGradient(bad) == 0f, $"temp contrast invalid {bad}");
        Check(WindSurveyModel.MoistureContrastScoreFromGradient(bad) == 0f, $"moist contrast invalid {bad}");
    }

    // Exposure
    Check(WindSurveyModel.ExposureScore(true, true) == 1f &&
        WindSurveyModel.ExposureScore(true, false) == 0f &&
        WindSurveyModel.ExposureScore(false, true) == 0f, "exposure score");

    // Monsoon two-value seasonal pair
    Check(WindSurveyModel.MonsoonPair(0.8f, 1f) == (0f, 0.8f), "monsoon normal");
    Check(WindSurveyModel.MonsoonPair(1.5f, 1f) == (0f, 1f), "monsoon clamped to 1");
    Check(WindSurveyModel.MonsoonPair(0.8f, 0f) == (0f, 0f), "monsoon zero tuning");
    Check(WindSurveyModel.MonsoonPair(float.NaN, 1f) == (0f, 0f), "monsoon NaN");

    // Quantization & elevation lapse-rate add-back
    Check(WindSurveyModel.QuantizeElevation(0.2f, false) == 1f, "land minimum 1m");
    Check(WindSurveyModel.QuantizeElevation(-120.4f, true) == -120f, "water elevation");
    Near(WindSurveyModel.QuantizeAnnualTemperature(14.34f), 14.3, 1e-4, "annual temp tenths");
    Near(WindSurveyModel.SeaLevelTemperature(10f, 200f, 1f), 10.0, 1e-6, "below 250m no lapse");
    Near(WindSurveyModel.SeaLevelTemperature(10f, 2250f, 1f), 22.0, 1e-5, "2250m adds 12C");
    Near(WindSurveyModel.SeaLevelTemperature(10f, 2250f, 0f), 10.0, 1e-6, "zero elevationCooling adds 0");
    Near(WindSurveyModel.SeaLevelTemperature(10f, 10000f, 1f), 55.0, 1e-5, "lapse capped at 45C");
    Check(float.IsNaN(WindSurveyModel.SeaLevelTemperature(10f, 2250f, 1f, supportsStandardLapse: false)), "unsupported lapse returns NaN");

    // Contrast all-neighbors vs land-only
    WindNeighborSample[] mix =
    [
        new(15f, 25f, 3f, 1, IsWater: true),
        new(11f, 21f, 0.5f, 1, IsWater: false),
    ];
    var (tAll, tLand) = WindSurveyModel.ComputeTempContrast(10f, mix, summer: false);
    Check(tAll > tLand && tAll is >= 0f and <= 1f && tLand is >= 0f and <= 1f, "temp contrast all vs land");
    var (mAll, mLand) = WindSurveyModel.ComputeMoistureContrast(0.5f, mix);
    Check(mAll > 0f && mLand == 0f, "moisture contrast coastal ocean jump vs flat land");

    // Seasonal combiner out-of-order & missing season
    Near(WindSurveyModel.CombineSeasonal(0.2f, 0.8f, 1f, true), 0.8, 1e-6, "midsummer");
    Near(WindSurveyModel.CombineSeasonal(0.2f, 0.8f, -1f, true), 0.2, 1e-6, "midwinter");
    Near(WindSurveyModel.CombineSeasonal(0.2f, 0.8f, 0f, true), 0.5, 1e-6, "equinox");
    Check(WindSurveyModel.CombineSeasonal(0.2f, 0.8f, 1f, false) == 0f, "no season is neutral");

    // Combined factor bounds and neutral bypass
    var high = new WindTileScores(1f, 1f, 0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1.2f);
    var low = new WindTileScores(-0.8f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.8f);
    Near(WindSurveyModel.CombineFactor(WindWeights.Default, high, 1f, true, 0.10f), 1.10, 1e-6, "Balanced upper clamp");
    Near(WindSurveyModel.CombineFactor(WindWeights.Default, high, 1f, true, 0.30f), 1.30, 1e-6, "30% upper clamp");
    Check(WindSurveyModel.CombineFactor(WindWeights.Default, high, 1f, true, 0f) == 1f, "zero strength exact 1");
    Check(WindSurveyModel.CombineFactor(WindWeights.Default, low, 0f, true, 0.10f) is >= 0.90f and < 1f, "low belt below 1");

    // Proposed 0.60 / 0.40 / 0.45 weights
    var seaWest = new WindTileScores(1f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1.2f);
    Near(WindSurveyModel.CombineFactor(WindWeights.ProposedBeltOnly, seaWest, 0f, true, 0.10f), 1.06, 1e-6, "proposed belt 0.60");
    Near(WindSurveyModel.CombineFactor(WindWeights.ProposedBeltExposure, seaWest, 0f, true, 0.10f), 1.10, 1e-6, "proposed belt+exp 1.00");
    Near(WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, seaWest, 0f, true, 0.30f), 1.30, 1e-6, "proposed 3score 30% cap");
    Check(WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, high, 1f, true, 0f) == 1f, "proposed 3score zero strength");
    var monOnly = new WindTileScores(0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 1f);
    Near(WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, monOnly, 1f, true, 0.10f) -
         WindSurveyModel.CombineFactor(WindWeights.Proposed3Score, monOnly, -1f, true, 0.10f), 0.045, 1e-6, "proposed monsoon 0.45 swing");

    // Character shaping & order of operations
    Check(WindSurveyModel.ShapeAndScale(0.8f, 1f, 1f) == 0.8f, "neutral shape and scale exact");
    Check(WindSurveyModel.ShapeAndScale(0.8f, 1.2f, 1.2f, maxStrength: 0f) == 0.8f, "zero strength bypasses shaping");
    float steady = WindSurveyModel.ShapeAndScale(1.0f, 1f, 0.8f);
    float gusty = WindSurveyModel.ShapeAndScale(1.0f, 1f, 1.2f);
    Check(steady < 1.0f && gusty > 1.0f && steady >= 0.04f && gusty <= 2f, "character narrowing vs widening");
    Near(WindSurveyModel.ShapeAndScale(1.0f, 0.70f, 1f), 0.70, 1e-6, "ShapeAndScale 0.70 endpoint");
    Near(WindSurveyModel.ShapeAndScale(1.0f, 1.30f, 1f), 1.30, 1e-6, "ShapeAndScale 1.30 endpoint");
}

void Tuning()
{
    Check(WeatherTuning.ApiOnly.Normalize() == WeatherTuning.ApiOnly, "API-only zero strengths survive normalization");
    Check(WeatherTuning.Gentle.Normalize() == WeatherTuning.Gentle, "Gentle survives normalization");
    Check(WeatherTuning.Balanced.Normalize() == WeatherTuning.Balanced, "Balanced survives normalization");
    Check(WeatherTuning.Realistic.Normalize() == WeatherTuning.Realistic, "Realistic survives normalization");
    Check(WeatherTuning.Extreme.Normalize() == WeatherTuning.Extreme, "Extreme survives normalization");
    WeatherTuning corrupt = new(float.NaN, float.NegativeInfinity, float.PositiveInfinity, float.NaN,
        float.PositiveInfinity, float.NaN, float.NegativeInfinity);
    Check(corrupt.Normalize() == WeatherTuning.Balanced, "nonfinite settings fall back to Balanced");
    WeatherTuning wide = new(10f, 0f, 10f, 10f, 10f, 0f, 10f);
    Check(wide.Normalize() == WeatherTuning.Extreme,
        "loaded settings stay within allowed weather and temperature limits");
    WeatherTuning reversed = new(-1f, 2f, 0f, -1f, -1f, 2f, 0f);
    Check(reversed.Normalize() == WeatherTuning.ApiOnly, "limits on the wrong side of neutral clamp to neutral");
}

void Share()
{
    // Planetsmith brings 1400 mm × raw strength × the world's monsoon tuning.
    // Recorded on seeds local-weather-monsoon and local-weather-second-world, tile 4984 (Task 02).
    Near(WeatherTendency.MonsoonShare(1400f * 0.4533f, 1819.069f), 0.3488, 0.0001, "recorded monsoon tile share");
    Check(WeatherTendency.MonsoonShare(0f, 289.946f) == 0f, "recorded zero-tuning tile share");
    Near(WeatherTendency.MonsoonShare(1400f * 0.75f, 2000f), 0.525, 1e-6, "plan §2 share");
    Check(WeatherTendency.MonsoonShare(1400f * 0.9f * 0f, 2000f) == 0f, "zero tuning on a strong tile");
    Check(WeatherTendency.MonsoonShare(2100f, 1400f) == 1f, "share is capped at 1");
    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, 0f })
    {
        Check(WeatherTendency.MonsoonShare(bad, 1000f) == 0f, $"monsoon rain {bad}");
        Check(WeatherTendency.MonsoonShare(1000f, bad) == 0f, $"annual rain {bad}");
    }
}

// The installed game's formula: GenTemperature.OffsetFromSeasonCycle, coldest at the start of twelfth 11.
static float GameOffset(int absTick, float signedAmplitude) =>
    MathF.Cos(MathF.PI * 2f * (absTick / 60000f % 60f / 60f - 10f / 12f)) * -signedAmplitude;

float PhaseAt(int absTick, float amplitude)
{
    Check(WeatherTendency.TryGetSummerPhase(GameOffset(absTick, amplitude), amplitude, out float phase),
        $"phase available at {absTick} with amplitude {amplitude}");
    return phase;
}

void Phase()
{
    Near(PhaseAt(20 * TicksPerDay, 12f), 1, 1e-5, "northern midsummer");
    Near(PhaseAt(50 * TicksPerDay, 12f), -1, 1e-5, "northern midwinter");
    Near(PhaseAt(20 * TicksPerDay, -12f), -1, 1e-5, "southern midwinter");
    Near(PhaseAt(50 * TicksPerDay, -12f), 1, 1e-5, "southern midsummer");
    Near(PhaseAt(5 * TicksPerDay, 12f), 0, 1e-5, "spring midpoint");

    for (int day = 0; day <= 60; day += 3)
    {
        float north = PhaseAt(day * TicksPerDay, 8f);
        Near(PhaseAt(day * TicksPerDay, -8f), -north, 1e-6, $"hemispheres oppose on day {day}");
        Near(PhaseAt(day * TicksPerDay, 0.5f), north, 1e-5, $"phase ignores the size of the swing on day {day}");
        Near(PhaseAt(day * TicksPerDay + 7 * Year, 8f), north, 1e-4, $"phase repeats after seven years on day {day}");
    }
    Near(PhaseAt(Year - 1, 8f), PhaseAt(Year, 8f), 1e-4, "no jump at the new year");

    float limit = WeatherTendency.MinimumSeasonalAmplitude;
    Check(WeatherTendency.TryGetSummerPhase(limit, limit, out float edge) && edge == 1f, "smallest usable swing");
    Check(WeatherTendency.TryGetSummerPhase(9f, 3f, out float above) && above == 1f, "phase capped at +1");
    Check(WeatherTendency.TryGetSummerPhase(-9f, 3f, out float below) && below == -1f, "phase capped at −1");
    foreach (var (offset, amplitude) in new[]
    {
        (1f, 0f), (1f, limit * 0.99f), (1f, -limit * 0.99f), (float.NaN, 5f), (1f, float.NaN),
        (float.PositiveInfinity, 5f), (1f, float.NegativeInfinity),
    })
    {
        Check(!WeatherTendency.TryGetSummerPhase(offset, amplitude, out float phase) && phase == 0f,
            $"unavailable phase for offset {offset}, amplitude {amplitude}");
    }
}

// Monthly averages recorded from GenTemperature in RimWorld 1.7.5028 during Task 03 (30% coverage).
// They confirm the season formula above and the hemisphere signs against real game output.
void RecordedSeasons()
{
    var tiles = new (string Name, int Hemisphere, float Mean, float[] Months)[]
    {
        ("alpha 5215", 1, 21.89043f,
            [20.34424f, 24.14989f, 27.35012f, 29.08743f, 28.89631f, 26.82797f, 23.43662f, 19.63097f, 16.43074f, 14.69344f, 14.88456f, 16.9529f]),
        ("gamma 44497", 1, -3.660649f,
            [-7.821033f, 2.418966f, 11.02994f, 15.70458f, 15.19032f, 9.624957f, 0.4997331f, -9.740266f, -18.35124f, -23.02588f, -22.51162f, -16.94626f]),
        ("alpha 63252", -1, 27.06345f,
            [27.93627f, 25.78799f, 23.98149f, 23.00078f, 23.10867f, 24.27624f, 26.19064f, 28.3389f, 30.14542f, 31.12612f, 31.01823f, 29.85066f]),
        ("beta 10177", -1, 32.35806f,
            [33.10015f, 31.27363f, 29.73768f, 28.90386f, 28.99558f, 29.98828f, 31.61597f, 33.44249f, 34.97844f, 35.81226f, 35.72054f, 34.72785f]),
    };
    foreach (var (name, hemisphere, mean, months) in tiles)
    {
        // Fit the size of the swing from its range, then predict all twelve months with the expected sign.
        double[] shape = [.. Enumerable.Range(0, 12).Select(month => MonthOffset(month, 1f))];
        float amplitude = (float)((months.Max() - months.Min()) / (shape.Max() - shape.Min())) * hemisphere;
        for (int month = 0; month < 12; month++)
        {
            Near(mean + MonthOffset(month, amplitude), months[month], 0.01, $"{name} recorded month {month + 1}");
            if (Math.Abs(months[month] - mean) < 0.1f)
                continue;
            Check(WeatherTendency.TryGetSummerPhase(months[month] - mean, amplitude, out float phase) &&
                Math.Sign(phase) == Math.Sign(months[month] - mean), $"{name} warm months are summer, month {month + 1}");
        }
    }

    static double MonthOffset(int month, float amplitude) =>
        Enumerable.Range(0, 120).Average(i => GameOffset(300000 * month + 30000 + 2500 * i, amplitude));
}

void Rain()
{
    float Balanced(float share, float phase) => WeatherTendency.RainFactor(share, phase, 1f, 0.25f, 1.75f);

    Check(Balanced(Full, 1f) == 1.75f && Balanced(Full, -1f) == 0.25f, "full-strength summer and winter");
    Near(Balanced(0.525f, 1f), 1.39375, 1e-6, "plan §2 tile in summer");
    Check(Balanced(0f, 1f) == 1f && Balanced(Full, 0f) == 1f, "no monsoon or mid-season is neutral");
    Check(WeatherTendency.RainFactor(Full, 1f, 0f, 1f, 1f) == 1f, "API-only preset is neutral");
    Check(WeatherTendency.RainFactor(Full, 1f, 0f, 0.1f, 2.5f) == 1f, "zero contrast is neutral with wide bounds");
    Check(Balanced(5f, 5f) == 1.75f && Balanced(5f, -5f) == 0.25f, "out-of-range share and phase are limited");

    foreach (var (name, contrast, minimum, maximum) in Presets())
    {
        float previous = 0f;
        for (int step = -20; step <= 20; step++)
        {
            float phase = step / 20f;
            float factor = WeatherTendency.RainFactor(Full, phase, contrast, minimum, maximum);
            Check(factor >= minimum && factor <= maximum && factor >= previous, $"{name} bounded and rising at phase {phase}");
            previous = factor;
            for (int s = 1; s <= 10; s++)
            {
                float weak = WeatherTendency.RainFactor((s - 1) / 10f, phase, contrast, minimum, maximum);
                float strong = WeatherTendency.RainFactor(s / 10f, phase, contrast, minimum, maximum);
                Check(phase >= 0f ? strong >= weak : strong <= weak, $"{name} grows with share {s / 10f} at phase {phase}");
            }
        }
    }

    float[] bad = [float.NaN, float.PositiveInfinity, float.NegativeInfinity];
    foreach (float value in bad)
    {
        Check(Balanced(value, 1f) == 1f, $"share {value}");
        Check(Balanced(Full, value) == 1f, $"phase {value}");
        Check(WeatherTendency.RainFactor(Full, 1f, value, 0.25f, 1.75f) == 1f, $"contrast {value}");
        Check(WeatherTendency.RainFactor(Full, 1f, 1f, value, 1.75f) == 1f, $"minimum {value}");
        Check(WeatherTendency.RainFactor(Full, 1f, 1f, 0.25f, value) == 1f, $"maximum {value}");
    }
    Check(Balanced(-0.5f, 1f) == 1f, "negative share");
    Check(WeatherTendency.RainFactor(Full, 1f, -1f, 0.25f, 1.75f) == 1f, "negative contrast never reverses the seasons");
    Check(WeatherTendency.RainFactor(Full, -1f, 1f, 0f, 1.75f) == 1f, "zero minimum would remove rain");
    Check(WeatherTendency.RainFactor(Full, 1f, 1f, 1.75f, 0.25f) == 1f, "swapped bounds");
    Check(WeatherTendency.RainFactor(Full, 1f, 1f, 1.2f, 1.75f) == 1f, "minimum above neutral");
    Check(WeatherTendency.RainFactor(Full, 1f, 1f, 0.25f, 0.9f) == 1f, "maximum below neutral");
    Check(WeatherTendency.RainFactor(Full, 1f, float.MaxValue, 0.25f, 1.75f) == 1.75f, "huge contrast stays bounded");
}

void Fog()
{
    // Tile 60 on seed local-weather-monsoon recorded an anomaly of −1 (Task 02).
    Check(WeatherTendency.FogFactor(-1f, 1f, 0.25f) == 1.25f, "recorded upwelling coast");
    Near(WeatherTendency.FogFactor(-0.5f, 1f, 0.25f), 1.125, 1e-6, "weaker upwelling");
    Near(WeatherTendency.FogFactor(-1f, 0.5f, 0.25f), 1.125, 1e-6, "coastal influence halved");
    Check(WeatherTendency.FogFactor(-1f, 2f, 0.25f) == 1.25f, "raised influence stays within the boost");
    Check(WeatherTendency.FogFactor(-1f, 0f, 0.25f) == 1f, "coastal influence off");
    Check(WeatherTendency.FogFactor(-1f, 1f, 0f) == 1f, "zero intensity");
    Check(WeatherTendency.FogFactor(1f, 1f, 0.25f) == 1f && WeatherTendency.FogFactor(0f, 1f, 0.25f) == 1f,
        "mild and inland tiles unchanged");
    float previous = 1f;
    for (int step = 0; step <= 20; step++)
    {
        float factor = WeatherTendency.FogFactor(-step / 20f, 1f, 0.75f);
        Check(factor >= previous && factor <= 1.75f, $"fog rises with upwelling at {step / 20f}");
        previous = factor;
    }
    foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
    {
        Check(WeatherTendency.FogFactor(value, 1f, 0.25f) == 1f, $"anomaly {value}");
        Check(WeatherTendency.FogFactor(-1f, value, 0.25f) == 1f, $"influence {value}");
        Check(WeatherTendency.FogFactor(-1f, 1f, value) == 1f, $"boost {value}");
    }
    Check(WeatherTendency.FogFactor(-1f, -1f, 0.25f) == 1f && WeatherTendency.FogFactor(-1f, 1f, -0.25f) == 1f,
        "negative influence or boost");
}

void Preview()
{
    TileWeatherPreview Eval(
        bool rainOn = true, bool biomeRain = true, bool hasShare = true, float share = 0.75f,
        float amp = 5f, float mean = 25f, float contrast = 1f, float min = 0.25f, float max = 1.75f,
        bool fogOn = true, bool biomeFog = true, bool hasCoast = true, float anomaly = 0f,
        float influence = 1f, float maxBoost = 0.25f) =>
        WeatherPreview.EvaluateTile(rainOn, biomeRain, hasShare, share, amp, mean, contrast, min, max,
            fogOn, biomeFog, hasCoast, anomaly, influence, maxBoost);

    TileWeatherPreview strong = Eval(share: 0.75f, amp: 5f, mean: 25f);
    Check(strong.Rain == RainPreviewKind.StrongSeasonal && strong.Fog == FogPreviewKind.None && strong.HasAny,
        $"strong seasonal tropical site: {strong}");
    Near(strong.SummerRainFactor, 1.5625, 1e-6, "strong summer factor");
    Near(strong.WinterRainFactor, 0.4375, 1e-6, "strong winter factor");

    Check(Eval(share: 0.35f, amp: 5f, mean: 25f).Rain == RainPreviewKind.ModerateSeasonal, "moderate seasonal site");
    Check(Eval(share: 0.20f, amp: 5f, mean: 25f) is { Rain: RainPreviewKind.None, HasAny: false }, "low share stays silent");

    Check(Eval(share: 0.75f, amp: 15f, mean: 10f).Rain == RainPreviewKind.StrongWetSummer,
        "freezing winter omits dry-winter claim (strong)");
    Check(Eval(share: 0.35f, amp: 15f, mean: 10f).Rain == RainPreviewKind.ModerateWetSummer,
        "freezing winter omits dry-winter claim (moderate)");
    Check(Eval(share: 0.75f, amp: -15f, mean: 10f).Rain == RainPreviewKind.StrongWetSummer,
        "southern hemisphere negative amplitude uses abs amplitude");
    Check(Eval(share: 0.75f, amp: 10f, mean: -15f).Rain == RainPreviewKind.None, "all-freezing tile omits rain trait");
    Check(Eval(share: 0.75f, amp: 0.05f, mean: 25f).Rain == RainPreviewKind.None, "negligible amplitude omits rain trait");

    Check(Eval(rainOn: false).Rain == RainPreviewKind.None, "rain disabled omits rain trait");
    Check(Eval(biomeRain: false).Rain == RainPreviewKind.None, "ineligible biome omits rain trait");
    Check(Eval(hasShare: false).Rain == RainPreviewKind.None, "missing share omits rain trait");
    Check(Eval(contrast: 0f).Rain == RainPreviewKind.None, "API-only zero contrast omits rain trait");

    TileWeatherPreview fog = Eval(share: 0f, anomaly: -0.8f);
    Check(fog is { Rain: RainPreviewKind.None, Fog: FogPreviewKind.MoreFrequent, HasAny: true }, $"coastal fog: {fog}");
    Near(fog.FogFactor, 1.20, 1e-6, "coastal fog factor");

    Check(Eval(share: 0f, anomaly: -0.1f).Fog == FogPreviewKind.None, "tiny fog boost stays silent");
    Check(Eval(share: 0f, anomaly: 0.8f).Fog == FogPreviewKind.None, "warm coast omits fog trait");
    Check(Eval(share: 0f, anomaly: -0.8f, influence: 0f).Fog == FogPreviewKind.None, "zero coastal influence omits fog trait");
    Check(Eval(share: 0f, anomaly: -0.8f, fogOn: false).Fog == FogPreviewKind.None, "fog disabled omits fog trait");
    Check(Eval(share: 0f, anomaly: -0.8f, biomeFog: false).Fog == FogPreviewKind.None, "desert omits fog trait");
    Check(Eval(share: 0f, anomaly: -0.8f, hasCoast: false).Fog == FogPreviewKind.None, "missing coastal data omits fog trait");

    TileWeatherPreview both = Eval(share: 0.75f, anomaly: -0.8f);
    Check(both is { Rain: RainPreviewKind.StrongSeasonal, Fog: FogPreviewKind.MoreFrequent, HasAny: true }, "combined rain and fog");

    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
    {
        TileWeatherPreview badPreview = Eval(share: bad, amp: bad, mean: bad, anomaly: bad);
        Check(!badPreview.HasAny && badPreview.SummerRainFactor == 1f && badPreview.WinterRainFactor == 1f && badPreview.FogFactor == 1f,
            $"malformed preview input {bad}");
    }

    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, 1.45f, true, 25f) == LiveRainState.WetterNow, "live wet season");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, 0.55f, true, 25f) == LiveRainState.DrierNow, "live dry season");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, 1.05f, true, 25f) == LiveRainState.NearAverage, "live transition season");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, 0.55f, true, -2f) == LiveRainState.None, "live freezing outdoors silent");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, 1.45f, false, 25f) == LiveRainState.None, "live unapplied silent");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.None, 1.45f, true, 25f) == LiveRainState.None, "live low-share silent");
    Check(WeatherPreview.EvaluateLiveRain(RainPreviewKind.StrongSeasonal, float.NaN, true, 25f) == LiveRainState.None, "live NaN factor silent");
}

void Weights()
{
    Check(WeatherTendency.Apply(2f, 1.5f) == 3f, "eligible weight scales");
    Check(WeatherTendency.Apply(1.7f, 1f) == 1.7f, "neutral factor is exact");
    Check(WeatherTendency.Apply(float.MaxValue, 1.25f) == float.MaxValue, "overflow keeps the original weight");
    Check(WeatherTendency.Apply(float.Epsilon, 0.25f) == float.Epsilon, "underflow keeps the original weight");
    Check(WeatherTendency.Apply(float.Epsilon, 2f) == 2f * float.Epsilon, "a usable subnormal weight still scales");
    foreach (float weight in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        Check(WeatherTendency.Apply(weight, 1.5f).Equals(weight), $"weight {weight} is left alone");
    foreach (float factor in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        Check(WeatherTendency.Apply(2f, factor) == 2f, $"factor {factor} cannot change a weight");
}

void DailySwing()
{
    static float Balanced(float inland, float aridity) => TemperatureTendency.DailySwingFactor(inland, aridity, 1f, 0.85f, 1.15f);
    static float Raw(float inland, float aridity, float intensity = 1f) =>
        TemperatureTendency.DailySwingFactor(inland, aridity, intensity, 0.1f, 10f);

    Near(Raw(0f, 0.8f), 0.65, 1e-6, "damp coast");
    Near(Raw(1f, 0f), 1.45, 1e-6, "dry interior");
    Near(Raw(1f, 3f), 1.25, 1e-6, "damp interior");
    Near(Raw(0.5f, 0.4f), 1.05, 1e-6, "half way on both");
    Near(Raw(1f, 0f, 0.5f), 1.225, 1e-6, "half intensity halves the change");
    Near(Raw(0f, 0.8f, 0.5f), 0.825, 1e-6, "half intensity halves a reduction");
    Check(Balanced(0f, 3f) == 0.85f && Balanced(1f, 0f) == 1.15f, "Balanced bounds");
    Check(TemperatureTendency.DailySwingFactor(0f, 0.8f, WeatherTuning.Realistic.SwingIntensity,
        WeatherTuning.Realistic.MinimumSwingFactor, WeatherTuning.Realistic.MaximumSwingFactor) is >= 0.65f and <= 1.45f,
        "Realistic damp coast within bounds");
    Near(TemperatureTendency.DailySwingFactor(0f, 0.8f, WeatherTuning.Realistic.SwingIntensity,
        WeatherTuning.Realistic.MinimumSwingFactor, WeatherTuning.Realistic.MaximumSwingFactor), 0.65, 1e-6, "Realistic damp coast");
    Near(TemperatureTendency.DailySwingFactor(1f, 0f, WeatherTuning.Realistic.SwingIntensity,
        WeatherTuning.Realistic.MinimumSwingFactor, WeatherTuning.Realistic.MaximumSwingFactor), 1.45, 1e-6, "Realistic dry interior");
    Near(TemperatureTendency.DailySwingFactor(0f, 0.8f, WeatherTuning.Extreme.SwingIntensity,
        WeatherTuning.Extreme.MinimumSwingFactor, WeatherTuning.Extreme.MaximumSwingFactor), 0.55, 1e-6, "Extreme damp coast");
    Near(TemperatureTendency.DailySwingFactor(1f, 0f, WeatherTuning.Extreme.SwingIntensity,
        WeatherTuning.Extreme.MinimumSwingFactor, WeatherTuning.Extreme.MaximumSwingFactor), 1.60, 1e-6, "Extreme dry interior");
    // Planetsmith's frozen ground reads as very damp, so it never gets the dry boost.
    Check(Raw(0.5f, 3f) == Raw(0.5f, 0.8f), "dampness stops counting at 0.8");

    float previousInland = 0f;
    for (float inland = 0f; inland <= 1f; inland += 0.05f)
    {
        float previousAridity = float.MaxValue;
        Check(Raw(inland, 1f) > previousInland, $"swing grows inland at {inland}");
        previousInland = Raw(inland, 1f);
        for (float aridity = 0f; aridity <= 3f; aridity += 0.1f)
        {
            float factor = Balanced(inland, aridity);
            Check(factor is >= 0.85f and <= 1.15f, $"bounded at {inland}, {aridity}");
            Check(Raw(inland, aridity) <= previousAridity, $"swing shrinks with damp at {inland}, {aridity}");
            previousAridity = Raw(inland, aridity);
        }
    }

    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -0.01f })
    {
        Check(Balanced(bad, 0.5f) == 1f, $"continentality {bad}");
        Check(Balanced(0f, bad) == 1f, $"aridity {bad}");
        Check(TemperatureTendency.DailySwingFactor(0f, 1f, bad, 0.85f, 1.15f) == 1f, $"intensity {bad}");
        Check(TemperatureTendency.DailySwingFactor(0f, 1f, 1f, bad, 1.15f) == 1f, $"minimum {bad}");
        Check(TemperatureTendency.DailySwingFactor(0f, 1f, 1f, 0.85f, bad) == 1f, $"maximum {bad}");
    }
    Check(Balanced(1.01f, 0.5f) == 1f, "continentality above 1");
    Check(TemperatureTendency.DailySwingFactor(0f, 1f, 0f, 0.85f, 1.15f) == 1f, "zero intensity is exact");
    Check(TemperatureTendency.DailySwingFactor(0f, 1f, 1f, 0f, 1.15f) == 1f, "zero minimum is rejected");
    Check(TemperatureTendency.DailySwingFactor(0f, 1f, 1f, 1.1f, 1.15f) == 1f, "minimum above 1 is rejected");
    Check(TemperatureTendency.DailySwingFactor(1f, 0f, 1f, 0.85f, 0.9f) == 1f, "maximum below 1 is rejected");
    Check(TemperatureTendency.DailySwingFactor(1f, 0f, 1f, 1f, 1f) == 1f, "API-only bounds are exact");

    // The installed game's formula: GenTemperature.OffsetFromSunCycle.
    foreach (float factor in new[] { Balanced(0f, 1f), 1f, Balanced(1f, 0f), 1.6f })
    {
        float[] offsets = [.. Enumerable.Range(0, 24).Select(hour => MathF.Cos(MathF.PI * 2f * (hour / 24f + 0.32f)) * 7f * factor)];
        Near(offsets.Average(), 0, 1e-5, $"24-hour mean at factor {factor}");
    }

    Check(!TemperatureTendency.IsNoticeable(1f) && !TemperatureTendency.IsNoticeable(1.04f) && !TemperatureTendency.IsNoticeable(float.NaN),
        "small swings stay off the Terrain tab");
    Check(TemperatureTendency.IsNoticeable(0.85f) && TemperatureTendency.IsNoticeable(1.15f), "large swings show on the Terrain tab");
    Check(TemperatureTendency.IsNoticeable(0.95f) && TemperatureTendency.IsNoticeable(1.05f), "both 5% endpoints show on the Terrain tab");
    Check(!TemperatureTendency.IsNoticeable(MathF.BitIncrement(0.95f)) &&
        !TemperatureTendency.IsNoticeable(MathF.BitDecrement(1.05f)), "values just below a 5% change stay off the Terrain tab");
}

void NoAllocation()
{
    float total = Calculate();
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < 10000; i++)
        total += Calculate();
    Check(GC.GetAllocatedBytesForCurrentThread() == before && total > 0f, "hot path allocates nothing");

    static float Calculate()
    {
        WeatherTendency.TryGetSummerPhase(3f, -5f, out float phase);
        float share = WeatherTendency.MonsoonShare(700f, 1400f);
        TileWeatherPreview preview = WeatherPreview.EvaluateTile(true, true, true, share, 5f, 25f, 1f, 0.25f, 1.75f,
            true, true, true, -0.5f, 1f, 0.25f);
        _ = WeatherPreview.EvaluateLiveRain(preview.Rain, 1.3f, true, 25f);
        _ = TemperatureTendency.DailySwingFactor(0.4f, 0.5f, 1f, 0.85f, 1.15f);
        return WeatherTendency.Apply(2f, WeatherTendency.RainFactor(share, phase, 1f, 0.25f, 1.75f)) +
            WeatherTendency.Apply(1f, WeatherTendency.FogFactor(-0.5f, 1f, 0.25f));
    }
}

// Reproduces design_review.md and the one-year view from the plan's Claude addendum C. Both models sample
// randomly with different generators. Single years vary a lot (about 11 points between seeds), so those
// references come from weather_sanity.py's trial model rerun with YEARS = 1 and 30,000 seeds. The addendum's
// 3,000-seed table reads up to 0.4 points higher.
void Baseline()
{
    static float Neutral(float share, float phase) => WeatherTendency.RainFactor(share, phase, 0f, 0.25f, 1.75f);
    static float Balanced(float share, float phase) => WeatherTendency.RainFactor(share, phase, 1f, 0.25f, 1.75f);

    foreach (var (mm, strength, curve, summer, winter) in new (int, float, WeatherSimulation.RainCurve, double, double)[]
    {
        (1400, 1f, Neutral, 15.3, 15.3), (1400, 1f, Balanced, 20.4, 8.7),
        (2600, 0.6f, Neutral, 20.9, 20.9), (2600, 0.6f, Balanced, 23.0, 18.5),
        (4000, 1f, Neutral, 26.1, 25.9), (4000, 1f, Balanced, 28.8, 22.8),
    })
    {
        string name = $"{mm} mm, strength {strength}, {(curve == Neutral ? "baseline" : "Balanced")}";
        var (run, _) = WeatherSimulation.Average(mm, strength, curve, years: 30, seeds: 100);
        Console.WriteLine($"{name}: summer {run.Summer:F2}%, winter {run.Winter:F2}%, annual {run.Annual:F2}%");
        Near(run.Summer, summer, 0.6, $"{name} summer");
        Near(run.Winter, winter, 0.6, $"{name} winter");
        if (curve == Balanced)
        {
            var (control, _) = WeatherSimulation.Average(mm, strength, Neutral, years: 30, seeds: 100);
            Near(run.Annual, control.Annual, 2.0, $"{name} annual drift target");
            Check(mm != 1400 || run.Separation >= 5, $"{name} seasonal separation target");
        }
    }

    foreach (var (mm, strength, separation, wetter) in new[]
    {
        (1400, 1f, 11.83, 86.8), (2000, 0.75f, 7.01, 72.9), (2600, 0.6f, 4.77, 65.3), (2000, 0f, 0.16, 50.6),
    })
    {
        string name = $"{mm} mm, strength {strength}, single years";
        var (run, wetterSummers) = WeatherSimulation.Average(mm, strength, Balanced, years: 1, seeds: 30000);
        Console.WriteLine($"{name}: summer minus winter {run.Separation:F2} points, wetter summer in {wetterSummers:F1}% of years");
        Near(run.Separation, separation, 0.3, $"{name} separation");
        Near(wetterSummers, wetter, 1.2, $"{name} wetter summers");
    }
}

static (string Name, float Contrast, float Minimum, float Maximum)[] Presets() =>
[
    ("Gentle", 0.5f, 0.7f, 1.3f),
    ("Balanced", 1f, 0.25f, 1.75f),
    ("Realistic", 1.25f, 0.15f, 2f),
    ("Extreme", 1.75f, 0.1f, 2.5f),
];

// Compares the plan's linear rain curve with a log-symmetric one: base^(share × phase × contrast).
void Report()
{
    // The last three shares are the median-to-p90 range measured on monsoon land in Task 03.
    var tiles = new[] { (1400, 1f), (1600, 0.857f), (2000, 0.414f), (2000, 0.186f) };
    Console.WriteLine("share  preset     curve     summer%  winter%  drift  separation  wetter summers (one-year runs)");
    foreach (var (mm, strength) in tiles)
    {
        float share = WeatherTendency.MonsoonShare(1400f * strength, mm);
        var (control, controlWetter) = WeatherSimulation.Average(mm, strength, (_, _) => 1f, years: 1, seeds: 30000);
        Console.WriteLine($"{share:F2}   {"none",-10} {"-",-8} {control.Summer,7:F1} {control.Winter,8:F1} {0,6:F1} {control.Separation,11:F1} {controlWetter,11:F0}%");
        foreach (var (name, contrast, minimum, maximum) in Presets())
        {
            Row(name, "linear", (s, p) => WeatherTendency.RainFactor(s, p, contrast, minimum, maximum));
            Row(name, "log 1.75", (s, p) => Math.Clamp(MathF.Pow(1.75f, s * p * contrast), minimum, maximum));
            Row(name, "log 3", (s, p) => Math.Clamp(MathF.Pow(3f, s * p * contrast), minimum, maximum));
        }

        void Row(string name, string label, WeatherSimulation.RainCurve curve)
        {
            var (run, wetter) = WeatherSimulation.Average(mm, strength, curve, years: 1, seeds: 30000);
            Console.WriteLine($"{share:F2}   {name,-10} {label,-8} {run.Summer,7:F1} {run.Winter,8:F1} {run.Annual - control.Annual,6:F1} {run.Separation,11:F1} {wetter,11:F0}%");
        }
    }
}

void Quadrums()
{
    WeatherChoice clear = new(1, 10, 10, true, -100, 100, false, false);
    WeatherChoice rain = new(1, 20, 20, false, 0, 100, true, false, ScaleRain: true);
    WeatherChoice snow = new(1, 20, 20, false, -100, -0.5f, false, true);
    ClimateSample warm = new(1, 1, 1), cold = new(-5, 1, 1);
    var result = new Precipitation[4];
    bool Run(WeatherChoice[] choices, ClimateSample[] samples) =>
        RainEstimate.TryYear(choices, samples, 1, samples.Length / 4, result);
    ClimateSample[] constant = Enumerable.Repeat(warm, 4000).ToArray();
    var plan = Enumerable.Range(0, 50).Select(i => i % 10 == 0 ? 1 : -1).ToArray();
    Check(RainEstimate.TryYear([clear, rain], constant[..40], 1, 10, result, scheduled: plan), "Scheduled rain");
    Near(result[3].Rain, .1, 1e-10, "One rain sample forces ordinary clear after expiry");
    Check(!RainEstimate.TryYear([clear], constant[..40], 1, 10, result, scheduled: plan), "Missing scheduled def");
    Check(RainEstimate.TryYear([clear, snow], constant[..40], 1, 10, result, scheduled: plan), "Warm snow veto");
    Near(result[0].Snow, 0, 1e-10, "Warm snow stays out");
    Check(RainRange.Estimate([clear], [], 1, 10, null) == null &&
        RainRange.Estimate([clear], constant[..40], 1, 10, plan) == null, "Invalid range inputs");
    var bands = new RainRange[4];
    var seasons = Enumerable.Range(0, 50).Select(i => i is >= 20 and < 30 ? 1 : 0).ToArray();
    Check(RainRange.Estimate([clear, rain], constant[..40], 1, 10, seasons, bands) == new RainRange(.25, .25) &&
        bands[1] == new RainRange(1, 1) && bands[0] == default && bands[2] == default && bands[3] == default,
        "Quadrum ranges follow local calendar after lead-in");
    var range = RainRange.Estimate([clear, rain], constant, 1, 1000, null);
    Check(range is { Low: > 0 and < .5, High: > .5 and < 1 } &&
        range == RainRange.Estimate([clear, rain], constant, 1, 1000, null), "Reproducible annual spread");
    Check(RainRange.Estimate([clear, rain], constant[..40], 1, 10, plan) == new RainRange(.1, .1),
        "Annual range includes the schedule and excludes the lead-in");
    Check(RainRange.Estimate([clear, snow], constant, 1, 1000, null) == new RainRange(0, 0),
        "No liquid rain");
    Check(Run([clear, rain, snow], constant), "Stationary climate");
    Near(result[0].Rain, 0.5, 1e-10, "Non-repeatable rain with double duration");
    Near(result[0].Snow, 0, 1e-10, "Snow excluded");
    Check(Run([clear, rain], Enumerable.Repeat(new ClimateSample(0, 2, 1), 4000).ToArray()),
        "Inclusive temperature boundary");
    Near(result[0].Rain, 4.0 / 7, 1e-10, "Seasonal odds before repeat correction");
    Check(Run([clear, rain with { Repeatable = true }], constant), "Repeatable weather");
    Near(result[0].Rain, 2.0 / 3, 1e-10, "Repeatable duration weighting");

    // Each 20-step block starts in rain. Freezing begins at age 2, so the spell
    // survives to age 5. Snow then lasts until the next warm block at age 15.
    var freeze = Enumerable.Range(0, 80).Select(i => i % 20 < 2 ? warm : cold).ToArray();
    var liquid = rain with { Repeatable = true };
    var frozen = snow with { Repeatable = true };
    Check(Run([liquid, frozen], freeze), "Freezing during an active spell");
    Near(result[0].Rain, 0.25, 1e-10, "Rain continues until quarter duration");
    Near(result[0].Snow, 0.75, 1e-10, "Snow expires immediately after late thaw");
    Check(result[0].TypicalRain == null, "Rare thaw windows use words");
    var brief = Enumerable.Range(0, 80).Select(i => i % 20 == 2 ? cold : warm).ToArray();
    Check(Run([liquid, frozen], brief), "Short freeze before quarter duration");
    Near(result[0].Rain, 1, 1e-10, "Early transient freeze does not truncate rain");
    Check(result[0].TypicalRain == 1, "Rain stays reportable with brief freezing");
    var wrap = Enumerable.Repeat(cold, 80).ToArray();
    wrap[^1] = warm;
    Check(Run([liquid, frozen with { MinTicks = 1, MaxTicks = 1 }], wrap), "New year carryover");
    Near(result[0].Rain, 4.0 / 20, 1e-10, "Late Decembary rain continues into Aprimay");
    Near(result[3].Rain, 1.0 / 20, 1e-10, "Only the start belongs to Decembary");

    var rare = liquid with { Weight = 0.01, MinTicks = 1, MaxTicks = 1 };
    Check(Run([clear with { MinTicks = 1, MaxTicks = 1 }, rare], brief), "Rare intermittent rain");
    Check(result[0].Rain is > 0 and < 0.02 && result[0].TypicalRain == null, "Intermittent small share uses words");
    // Local midnight one tick before an absolute twelfth boundary, with two-tick
    // intervals. The first rain sample splits between the last and first months
    // when the local year starts one tick before the absolute year.
    var months = new Precipitation[12];
    var shifted = Enumerable.Repeat(cold, 24).ToArray();
    shifted[0] = warm;
    WeatherChoice[] instant = [liquid with { MinTicks = 2, MaxTicks = 2 },
        frozen with { MinTicks = 2, MaxTicks = 2 }];
    var original = new Precipitation[4];
    Check(RainEstimate.TryYear(instant, shifted, 2, 6, original), "Quadrums alone");
    Check(RainEstimate.TryYear(instant, shifted, 2, 6, result, months, 47), "Offset twelfths");
    Check(original.SequenceEqual(result), "Twelfths leave quadrums unchanged");
    Near(months[0].Rain, .25, 1e-12, "Rain after absolute New Year");
    Near(months[11].Rain, .25, 1e-12, "Rain before absolute New Year");
    Check(months.All(m => m.TypicalRain == null), "Sparse months are withheld");
    Check(!RainEstimate.TryYear(instant, shifted, 2, 6, result, new Precipitation[11]), "Missing twelfth");
    Check(!Run([rain], constant), "No legal successor");
    Check(!Run([clear], []), "Missing temperatures");
    Check(!Run([clear with { Weight = double.NaN }], constant), "Bad odds");
    Check(!Run([clear with { MinTicks = 0 }], constant), "Bad duration");
    Check(!Run([clear], [warm, cold, warm, warm with { Temperature = float.NaN }]), "Bad temperature");
}
