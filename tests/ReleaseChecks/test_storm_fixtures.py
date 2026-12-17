"""Positive and negative validation tests for Task 11a-3 analyze_storm_fixtures.py."""
import copy
import json
import pathlib
import sys
import tempfile
import unittest

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import analyze_storm_fixtures as asf


def make_valid_bundle(root: pathlib.Path):
    """Write a complete, valid synthetic 11a-3 fixture bundle to root."""
    for profile in asf.PROFILES:
        is_dlc = profile == "all-dlcs"
        meta_sites = []
        arms = {arm: [] for arm in asf.ARMS}

        for idx, (code, name, tile_id) in enumerate(asf.LOCKED_SITES):
            lat = -10.0 - idx if code in ("1", "2", "3", "4a", "4b", "8") else 15.0 + idx
            lon = -20.0 + idx * 5.0
            has_river = code in ("2", "4b", "7")
            biome = "TemperateForest"
            mutators = ["Coast"] if code in ("1", "2", "3", "4a", "7") else []

            meta_sites.append({
                "Code": code,
                "Name": name,
                "TileId": tile_id,
                "Biome": biome,
                "Longitude": lon,
                "Latitude": lat,
                "HasRiver": has_river,
                "Mutators": mutators,
                "TileRainSummary": {
                    "AbsentAnnualRain": 0.12,
                    "AbsentAnnualSnow": 0.01,
                    "LocalAnnualRain": 0.12,
                    "LocalAnnualSnow": 0.01,
                    "LocalQuadrumRain": [0.12, 0.12, 0.12, 0.12],
                    "LocalQuadrumSnow": [0.01, 0.01, 0.01, 0.01],
                    "LocalQuadrumReliable": [True, True, True, True],
                },
            })

            # Distinct per-seed values so reversing an array is always detectable.
            rain_series = [round(0.05 + (i % 10) * 0.01 + idx * 0.001, 6) for i in range(asf.EXPECTED_YEAR_COUNT)]
            snow_series = [round(0.01 + (i % 5) * 0.002, 6) for i in range(asf.EXPECTED_YEAR_COUNT)]
            clear_series = [round(0.80 - (i % 10) * 0.01, 6) for i in range(asf.EXPECTED_YEAR_COUNT)]
            dry_series = [200.0 + i for i in range(asf.EXPECTED_YEAR_COUNT)]
            clr_series = [150.0 + i for i in range(asf.EXPECTED_YEAR_COUNT)]

            base_row = {
                "Profile": profile,
                "WorldSeed": asf.EXPECTED_WORLD_SEED,
                "Coverage": asf.EXPECTED_COVERAGE,
                "Code": code,
                "Name": name,
                "TileId": tile_id,
                "Biome": biome,
                "Longitude": lon,
                "Latitude": lat,
                "HasRiver": has_river,
                "Mutators": list(mutators),
                "OdysseyActive": is_dlc,
                "AnomalyActive": is_dlc,
                "AnomalyLevel": 0,
                "AmbientHorror": False,
                "YearCount": asf.EXPECTED_YEAR_COUNT,
                "StartAbsTick": 3_600_000,
                "StepTicksValue": asf.EXPECTED_STEP_TICKS,
                "PerYearRainShare": rain_series,
                "PerYearSnowShare": snow_series,
                "PerYearClearShare": clear_series,
                "PerYearLongestNoPrecipHours": dry_series,
                "PerYearLongestClearHours": clr_series,
                "QuadrumRainShare": [0.10, 0.12, 0.14, 0.12],
                "QuadrumSnowShare": [0.02, 0.00, 0.00, 0.02],
                "QuadrumMeanTempC": [5.0, 15.0, 20.0, 10.0],
                "WeatherTicks": {
                    "Clear": 300_000_000,
                    "Rain": 50_000_000,
                    "RainyThunderstorm": 10_000_000,
                },
                "WeatherStarts": {"Clear": 3000, "Rain": 500, "RainyThunderstorm": 100},
                "RainyThunderStarts": 100,
                "AfternoonRainyThunderStarts": 30,
                "DryThunderStarts": 10,
                "MeanWeatherWindFactor": 1.05,
                "ForcedOrInterruptedTicks": 0,
            }

            for arm in asf.ARMS:
                row = copy.deepcopy(base_row)
                row["Arm"] = arm
                arms[arm].append(row)

        meta = {
            "Profile": profile,
            "WorldSeed": asf.EXPECTED_WORLD_SEED,
            "Coverage": asf.EXPECTED_COVERAGE,
            "OdysseyActive": is_dlc,
            "AnomalyActive": is_dlc,
            "MaxReloadRainDrift": 0.0001,
            "MaxReloadSnowDrift": 0.00005,
            "Sites": meta_sites,
            "VisitedNpcSettlement": {
                "TileId": 923,
                "Faction": "Test Faction",
                "Biome": "BorealForest",
                "CurWeather": "Clear",
                "OtherUnloadedCount": 248,
            },
        }
        (root / f"meta-{profile}.json").write_text(json.dumps(meta))
        for arm in asf.ARMS:
            (root / f"{arm}-{profile}.json").write_text(json.dumps(arms[arm]))


class StormFixtureAnalyzerTests(unittest.TestCase):
    def _run_mutated(self, filename: str, mutator):
        with tempfile.TemporaryDirectory() as tmp:
            root = pathlib.Path(tmp)
            make_valid_bundle(root)
            path = root / filename
            data = json.loads(path.read_text())
            mutator(data)
            path.write_text(json.dumps(data))
            return asf.analyze(root, write_summary=False)

    def test_valid_synthetic_bundle_passes(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = pathlib.Path(tmp)
            make_valid_bundle(root)
            code, _, errors = asf.analyze(root, write_summary=False)
            self.assertEqual(code, 0, f"Unexpected errors: {errors}")
            self.assertEqual(errors, [])

    def test_real_local_bundle_passes_when_present(self):
        if not (asf.DEFAULT_FIXTURES_DIR / "meta-core.json").is_file():
            self.skipTest("No local .local/11a/fixtures bundle present")
        code, _, errors = asf.analyze(asf.DEFAULT_FIXTURES_DIR, write_summary=False)
        self.assertEqual(code, 0, f"Unexpected errors: {errors}")

    def test_rejects_mutated_meta_tile_id(self):
        code, _, errors = self._run_mutated(
            "meta-core.json", lambda d: d["Sites"][0].__setitem__("TileId", 999)
        )
        self.assertNotEqual(code, 0)
        self.assertTrue(any("TileId" in e or "999" in e for e in errors), errors)

    def test_rejects_missing_last_site_in_meta(self):
        code, _, errors = self._run_mutated("meta-core.json", lambda d: d["Sites"].pop())
        self.assertNotEqual(code, 0)
        self.assertTrue(any("missing locked site codes" in e for e in errors), errors)

    def test_rejects_duplicate_site_in_meta(self):
        def dup(d):
            d["Sites"][-1] = copy.deepcopy(d["Sites"][0])

        code, _, errors = self._run_mutated("meta-core.json", dup)
        self.assertNotEqual(code, 0)
        self.assertTrue(any("duplicate Code" in e for e in errors), errors)

    def test_rejects_missing_site_in_arm(self):
        code, _, errors = self._run_mutated("api_only-core.json", lambda d: d.pop())
        self.assertNotEqual(code, 0)
        self.assertTrue(any("missing locked site codes" in e for e in errors), errors)

    def test_rejects_reversed_per_year_rain_share_in_api_only(self):
        code, _, errors = self._run_mutated(
            "api_only-core.json", lambda d: d[0]["PerYearRainShare"].reverse()
        )
        self.assertNotEqual(code, 0)
        self.assertTrue(any("PerYearRainShare" in e for e in errors), errors)

    def test_rejects_reversed_per_year_snow_share_in_api_only(self):
        code, _, errors = self._run_mutated(
            "api_only-core.json", lambda d: d[0]["PerYearSnowShare"].reverse()
        )
        self.assertNotEqual(code, 0)
        self.assertTrue(any("PerYearSnowShare" in e for e in errors), errors)

    def test_rejects_modified_longest_dry_spell_in_api_only(self):
        code, _, errors = self._run_mutated(
            "api_only-core.json",
            lambda d: d[0]["PerYearLongestNoPrecipHours"].__setitem__(5, 999.0),
        )
        self.assertNotEqual(code, 0)
        self.assertTrue(any("PerYearLongestNoPrecipHours" in e for e in errors), errors)

    def test_rejects_quadrum_or_wind_or_thunder_mismatch_in_api_only(self):
        for field, mut in [
            ("QuadrumRainShare", lambda r: r["QuadrumRainShare"].__setitem__(0, 0.99)),
            ("MeanWeatherWindFactor", lambda r: r.__setitem__("MeanWeatherWindFactor", 1.99)),
            ("AfternoonRainyThunderStarts", lambda r: r.__setitem__("AfternoonRainyThunderStarts", 99)),
            ("WeatherTicks", lambda r: r["WeatherTicks"].__setitem__("Clear", 299_999_750) or r["WeatherTicks"].__setitem__("Rain", 50_000_250)),
            ("WeatherStarts", lambda r: r["WeatherStarts"].__setitem__("Rain", 501)),
        ]:
            with self.subTest(field=field):
                code, _, errors = self._run_mutated("api_only-core.json", lambda d, m=mut: m(d[0]))
                self.assertNotEqual(code, 0)
                self.assertTrue(any(field in e for e in errors), errors)

    def test_rejects_mismatched_settings_and_dlc_flags(self):
        cases = [
            ("meta-core.json", lambda d: d.__setitem__("WorldSeed", "wrong-seed")),
            ("meta-core.json", lambda d: d.__setitem__("Coverage", 0.3)),
            ("meta-core.json", lambda d: d.__setitem__("Profile", "all-dlcs")),
            ("meta-core.json", lambda d: d.__setitem__("OdysseyActive", True)),
            ("api_only-core.json", lambda d: d[0].__setitem__("Arm", "absent")),
            ("api_only-all-dlcs.json", lambda d: d[0].__setitem__("AnomalyLevel", 1)),
            ("api_only-all-dlcs.json", lambda d: d[0].__setitem__("AmbientHorror", True)),
        ]
        for fname, mut in cases:
            with self.subTest(fname=fname):
                code, _, _ = self._run_mutated(fname, mut)
                self.assertNotEqual(code, 0)

    def test_rejects_incomplete_years_or_ticks_or_forced_ticks(self):
        cases = [
            lambda d: d[0]["PerYearRainShare"].pop(),
            lambda d: d[0].__setitem__("YearCount", 99),
            lambda d: d[0]["WeatherTicks"].__setitem__("Clear", 299_000_000),
            lambda d: d[0].__setitem__("ForcedOrInterruptedTicks", 250),
        ]
        for idx, mut in enumerate(cases):
            with self.subTest(case=idx):
                code, _, _ = self._run_mutated("balanced_10g-core.json", mut)
                self.assertNotEqual(code, 0)

    def test_rejects_meta_arm_biome_or_river_or_rain_summary_or_start_tick_mismatch(self):
        for fname, mut in [
            ("balanced_10g-core.json", lambda d: d[0].__setitem__("Biome", "Desert")),
            ("balanced_10g-core.json", lambda d: d[0].__setitem__("HasRiver", True)),
            ("meta-core.json", lambda d: d["Sites"][0].__setitem__("TileRainSummary", None)),
            ("balanced_10g-core.json", lambda d: d[0].__setitem__("StartAbsTick", 3_500_000)),
        ]:
            with self.subTest(fname=fname):
                code, _, _ = self._run_mutated(fname, mut)
                self.assertNotEqual(code, 0)


if __name__ == "__main__":
    unittest.main()
