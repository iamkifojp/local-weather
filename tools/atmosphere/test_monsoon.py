# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic unit tests for Stage 1M monsoon equations (no ERA5 reads)."""

from __future__ import annotations

from dataclasses import replace
import unittest

import numpy as np

from .contract import WorldInput
from .model import ModelConfig, evaluate_date, prepare_grid
from .monsoon import (
    CANDIDATE_MAP,
    _seasonal_anomaly,
    evaluate_monsoon_date,
    planetsmith_land_storm_track,
)
from .run_1a import _seam_and_geometry_checks


def _make_synthetic_world(
    *,
    with_continent: bool = True,
) -> WorldInput:
    lats = np.linspace(-88.75, 88.75, 72)
    lons = np.linspace(-178.75, 178.75, 144)
    lon2, lat2 = np.meshgrid(lons, lats)
    lon = lon2.ravel()
    lat = lat2.ravel()
    n = lon.size

    if with_continent:
        is_land = (lat >= 15.0) & (lat <= 45.0) & (lon >= 40.0) & (lon <= 100.0)
        elev = np.where(is_land, 500.0, 0.0)
        base_t = 28.0 * np.cos(np.radians(lat)) - 2.0
        amp = np.where(is_land, 16.0, 4.0)
    else:
        is_land = np.zeros(n, dtype=bool)
        elev = np.zeros(n, dtype=np.float64)
        base_t = 28.0 * np.cos(np.radians(lat)) - 2.0
        amp = np.full(n, 4.0, dtype=np.float64)

    return WorldInput(
        source_name="synthetic",
        world_id="synth-1m",
        input_path="synthetic",
        input_sha256="0" * 64,
        seed=None,
        average_tile_span_deg=None,
        tile_ids=np.arange(n, dtype=np.int64),
        lon_deg=lon,
        lat_deg=lat,
        is_land=is_land,
        is_ocean=~is_land,
        is_other_water=np.zeros(n, dtype=bool),
        elevation_m=elev,
        winter_temp_c=base_t - amp,
        summer_temp_c=base_t + amp,
        belt_lat_deg=lat.copy(),
        storm_track_north=np.zeros(360, dtype=np.float64),
        storm_track_south=np.zeros(360, dtype=np.float64),
    )


class TestMonsoon(unittest.TestCase):
    def test_m0_matches_frozen_baseline(self) -> None:
        cfg = ModelConfig()
        grid = prepare_grid(_make_synthetic_world(with_continent=True), cfg)
        m0 = CANDIDATE_MAP["M0_baseline"]
        for day in cfg.sample_days:
            ref = evaluate_date(grid, day, cfg)
            got = evaluate_monsoon_date(grid, day, cfg, m0)
            np.testing.assert_allclose(got.p_sfc_rel_hpa, ref.p_sfc_rel_hpa, atol=1e-12)
            np.testing.assert_allclose(got.p_low_rel_hpa, ref.p_low_rel_hpa, atol=1e-12)
            np.testing.assert_allclose(got.p_upp_rel_hpa, ref.p_upp_rel_hpa, atol=1e-12)
            for layer in ("surface", "lower", "upper"):
                np.testing.assert_allclose(getattr(got, layer).u, getattr(ref, layer).u, atol=1e-12)
                np.testing.assert_allclose(getattr(got, layer).v, getattr(ref, layer).v, atol=1e-12)

    def test_planetsmith_land_storm_track_flat_and_ridge(self) -> None:
        lons = np.linspace(-179.5, 179.5, 360)
        lats = np.full(360, 45.0)
        flat_n, flat_s = planetsmith_land_storm_track(lons, lats, np.zeros(360))
        np.testing.assert_array_equal(flat_n, 0.0)
        np.testing.assert_array_equal(flat_s, 0.0)

        elev = 3000.0 * np.exp(-0.5 * ((lons - 90.0) / 15.0) ** 2)
        ridge_n, ridge_s = planetsmith_land_storm_track(lons, lats, elev)
        ridge_n2, ridge_s2 = planetsmith_land_storm_track(lons, lats, elev)
        np.testing.assert_array_equal(ridge_n, ridge_n2)
        np.testing.assert_array_equal(ridge_s, 0.0)
        self.assertGreater(float(np.max(np.abs(ridge_n))), 0.5)
        self.assertLessEqual(float(np.max(np.abs(ridge_n))), 16.0)
        self.assertEqual(ridge_n.shape, (360,))

    def test_follow_up_thermal_limits(self) -> None:
        cfg = ModelConfig()
        ocean = prepare_grid(_make_synthetic_world(with_continent=False), cfg)
        land = replace(ocean, land_frac=np.ones_like(ocean.land_frac))
        temp = np.full_like(land.land_frac, 25.0)
        zonal = temp[:, :1]

        def pressure(name, grid, contrast, seasonal):
            c = CANDIDATE_MAP[name]
            anomaly = _seasonal_anomaly(grid, cfg, c, temp, zonal, zonal - contrast, temp - seasonal)
            return -c.thermal_pressure_coeff * anomaly

        for name in ("M5_heat", "M8_combo"):
            np.testing.assert_allclose(pressure(name, land, 10, 10), -9.5, atol=1e-12)
            np.testing.assert_allclose(pressure(name, land, 10, 0), 0, atol=1e-12)
        for name in ("M6_cool", "M8_combo"):
            np.testing.assert_allclose(pressure(name, land, -10, -10), 9.5, atol=1e-12)
        for name in ("M7_ref", "M8_combo"):
            np.testing.assert_allclose(pressure(name, ocean, 10, 10), 0, atol=1e-12)

    def test_coastal_water_reference(self) -> None:
        cfg = ModelConfig()
        grid = prepare_grid(_make_synthetic_world(with_continent=False), cfg)
        # Every cell mixes 30 C land with 10 C water. The water mean stays 10 C.
        water = np.full_like(grid.land_frac, 10.0)
        land = np.full_like(grid.land_frac, 30.0)
        half = np.full_like(grid.land_frac, 0.5)
        coast = replace(grid, land_frac=half, ocean_frac=half,
                        t_sl_land_winter=land, t_sl_land_summer=land,
                        t_sl_water_winter=water, t_sl_water_summer=water)
        for name in ("M3_heat", "M4_combo"):
            state = evaluate_monsoon_date(coast, 20, cfg, CANDIDATE_MAP[name])
            np.testing.assert_allclose(state.t_anom_c, 10.0, atol=1e-12)

    def test_aqua_planet_invariance(self) -> None:
        cfg = ModelConfig()
        grid = prepare_grid(_make_synthetic_world(with_continent=False), cfg)
        base = evaluate_monsoon_date(grid, 20.0, cfg, CANDIDATE_MAP["M0_baseline"])
        for name in ("M1_belt", "M3_heat", "M4_combo"):
            got = evaluate_monsoon_date(grid, 20.0, cfg, CANDIDATE_MAP[name])
            np.testing.assert_allclose(got.p_sfc_rel_hpa, base.p_sfc_rel_hpa, atol=1e-12)
            np.testing.assert_allclose(got.surface.u, base.surface.u, atol=1e-12)
            np.testing.assert_allclose(got.surface.v, base.surface.v, atol=1e-12)

    def test_subtropical_continent_summer_low_and_seams(self) -> None:
        cfg = ModelConfig()
        grid = prepare_grid(_make_synthetic_world(with_continent=True), cfg)
        lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
        subtrop = (lat2 >= 20.0) & (lat2 <= 35.0) & (lon2 >= 50.0) & (lon2 <= 90.0)
        base = evaluate_monsoon_date(grid, 20.0, cfg, CANDIDATE_MAP["M0_baseline"])
        p_base = float(base.p_sfc_rel_hpa[subtrop].mean())

        for name in ("M1_belt", "M3_heat", "M4_combo"):
            st = evaluate_monsoon_date(grid, 20.0, cfg, CANDIDATE_MAP[name])
            for layer in (st.surface, st.lower, st.upper):
                self.assertTrue(np.isfinite(layer.u).all())
                self.assertTrue(np.isfinite(layer.v).all())
                self.assertTrue(np.isfinite(layer.speed).all())
            self.assertLess(float(st.p_sfc_rel_hpa[subtrop].mean()), p_base)
            geom = _seam_and_geometry_checks(st, grid)
            self.assertEqual(geom["seam_flagged_rows"], 0, f"Seam flagged for {name}: {geom}")


if __name__ == "__main__":
    unittest.main()
