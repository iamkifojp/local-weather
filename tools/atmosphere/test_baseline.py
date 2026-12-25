# SPDX-License-Identifier: GPL-3.0-or-later
"""Unit tests for Stage 1A offline atmospheric baseline contracts and model."""

from __future__ import annotations

from dataclasses import replace
import math
import unittest

import numpy as np

from tools.atmosphere.contract import (
    WorldInput,
    angular_diff_deg,
    vec_to_bearing_from,
    vec_to_bearing_from_scalar,
)
from tools.atmosphere.model import (
    ModelConfig,
    evaluate_date,
    prepare_grid,
    query_location,
)
from tools.atmosphere.readers.planetsmith_tsv import (
    planetsmith_prevailing_wind,
    storm_track_belt_lat,
)
from tools.atmosphere.render import CMAP_ANGLE, _render_panel
from tools.atmosphere.run_1a import _seam_steps


def _make_synthetic_world(
    continent_in_nh: bool = False,
    straight_belts: bool = True,
) -> WorldInput:
    """Create a synthetic WorldInput without using Planetsmith reader (tests provider independence)."""
    lats = np.linspace(-88.0, 88.0, 72)
    lons = np.linspace(-178.0, 178.0, 144)
    lon2d, lat2d = np.meshgrid(lons, lats)
    lon = lon2d.ravel()
    lat = lat2d.ravel()
    n = lon.size

    if continent_in_nh:
        is_land = (lat >= 15.0) & (lat <= 55.0) & (lon >= -40.0) & (lon <= 40.0)
    else:
        is_land = np.zeros(n, dtype=bool)
    is_ocean = ~is_land
    is_other_water = np.zeros(n, dtype=bool)
    elev = np.where(is_land, 400.0, -200.0)

    # Idealized seasonal sea-level temperatures (local hemisphere winter/summer)
    base_mean = 28.0 - 0.65 * np.abs(lat)
    amp_ocean = 3.0 + 0.08 * np.abs(lat)
    amp_land = 8.0 + 0.35 * np.abs(lat)
    amp = np.where(is_land, amp_land, amp_ocean)
    winter = base_mean - 0.5 * amp
    summer = base_mean + 0.5 * amp

    north = np.zeros(360, dtype=np.float64)
    south = np.zeros(360, dtype=np.float64)
    if not straight_belts:
        x = np.linspace(0.0, 2.0 * np.pi, 360, endpoint=False)
        north = 8.0 * np.sin(3.0 * x)
        south = -6.0 * np.cos(4.0 * x)

    return WorldInput(
        source_name="dummy_synthetic",
        world_id="synth-test",
        input_path="<memory>",
        input_sha256="0" * 64,
        seed=42,
        average_tile_span_deg=2.5,
        tile_ids=np.arange(n, dtype=np.int64),
        lon_deg=lon,
        lat_deg=lat,
        is_land=is_land,
        is_ocean=is_ocean,
        is_other_water=is_other_water,
        elevation_m=elev,
        winter_temp_c=winter,
        summer_temp_c=summer,
        storm_track_north=north,
        storm_track_south=south,
    )


class TestStage1ABaseline(unittest.TestCase):
    def test_bearing_and_angular_diff_conventions(self) -> None:
        # Wind blowing toward east (+u=1, v=0) comes FROM west (270°)
        self.assertAlmostEqual(vec_to_bearing_from_scalar(1.0, 0.0, 0.08) or -1.0, 270.0, places=6)
        # Wind blowing toward north (u=0, +v=1) comes FROM south (180°)
        self.assertAlmostEqual(vec_to_bearing_from_scalar(0.0, 1.0, 0.08) or -1.0, 180.0, places=6)
        # Wind blowing toward south-west (-u, -v) comes FROM north-east (45°)
        self.assertAlmostEqual(vec_to_bearing_from_scalar(-1.0, -1.0, 0.08) or -1.0, 45.0, places=6)
        # Calm air returns None / NaN
        self.assertIsNone(vec_to_bearing_from_scalar(0.03, 0.04, 0.08))
        br_arr = vec_to_bearing_from(np.array([0.03, 1.0]), np.array([0.04, 0.0]), 0.08)
        self.assertTrue(np.isnan(br_arr[0]))
        self.assertAlmostEqual(float(br_arr[1]), 270.0, places=6)
        # Shortest angular distance wraps cleanly across 0°/360°
        self.assertAlmostEqual(float(angular_diff_deg(350.0, 10.0)), 20.0, places=6)
        self.assertAlmostEqual(float(angular_diff_deg(0.0, 180.0)), 180.0, places=6)

    def test_planetsmith_prevailing_wind_signs_and_seam(self) -> None:
        north = np.zeros(360, dtype=np.float64)
        south = np.zeros(360, dtype=np.float64)
        # Trades blow westward (-1), westerlies eastward (+1), polar easterlies westward (-1)
        for lat, exp_u in [(15.0, -1.0), (-15.0, -1.0), (45.0, 1.0), (-45.0, 1.0), (75.0, -1.0), (-75.0, -1.0)]:
            u, v = planetsmith_prevailing_wind(0.0, lat, north, south)
            self.assertAlmostEqual(float(u), exp_u, places=6)
            self.assertAlmostEqual(float(v), 0.0, places=6)
        # Seam wrap: -180° and +180° give identical belt lat and wind
        north_w = 10.0 * np.sin(np.linspace(0, 2 * np.pi, 360, endpoint=False))
        b_w = storm_track_belt_lat(-180.0, 40.0, north_w, south)
        b_e = storm_track_belt_lat(180.0, 40.0, north_w, south)
        self.assertAlmostEqual(float(b_w), float(b_e), places=10)
        # Pole returns zero vector
        up, vp = planetsmith_prevailing_wind(0.0, 90.0, north, south)
        self.assertEqual(float(up), 0.0)
        self.assertEqual(float(vp), 0.0)

    def test_aqua_planet_belt_signs_both_hemispheres(self) -> None:
        world = _make_synthetic_world(continent_in_nh=False, straight_belts=True)
        cfg = ModelConfig(thermal_enabled=False, belt_shift_amp_deg=0.0)
        grid = prepare_grid(world, cfg)
        st = evaluate_date(grid, 5.0, cfg)

        # NH Trades (15°N): blowing WSW (u < 0, v < 0)
        q_nh_tr = query_location(st, grid, 0.0, 15.0)
        self.assertLess(q_nh_tr.surface.u, 0.0)
        self.assertLess(q_nh_tr.surface.v, 0.0)
        # SH Trades (15°S): blowing WNW (u < 0, v > 0)
        q_sh_tr = query_location(st, grid, 0.0, -15.0)
        self.assertLess(q_sh_tr.surface.u, 0.0)
        self.assertGreater(q_sh_tr.surface.v, 0.0)
        # NH Westerlies (45°N): blowing ENE (u > 0, v > 0)
        q_nh_w = query_location(st, grid, 0.0, 45.0)
        self.assertGreater(q_nh_w.surface.u, 0.0)
        self.assertGreater(q_nh_w.surface.v, 0.0)
        # SH Westerlies (45°S): blowing ESE (u > 0, v < 0)
        q_sh_w = query_location(st, grid, 0.0, -45.0)
        self.assertGreater(q_sh_w.surface.u, 0.0)
        self.assertLess(q_sh_w.surface.v, 0.0)
        # Polar easterlies (75°N/S): blowing westward (u < 0)
        self.assertLess(query_location(st, grid, 0.0, 75.0).surface.u, 0.0)
        self.assertLess(query_location(st, grid, 0.0, -75.0).surface.u, 0.0)

    def test_seasonal_thermal_low_and_high_plus_seam_continuity(self) -> None:
        world = _make_synthetic_world(continent_in_nh=True, straight_belts=False)
        cfg = ModelConfig()
        grid = prepare_grid(world, cfg)
        st_sum = evaluate_date(grid, 20.0, cfg)  # NH summer
        st_win = evaluate_date(grid, 50.0, cfg)  # NH winter

        q_sum = query_location(st_sum, grid, 0.0, 35.0)
        q_win = query_location(st_win, grid, 0.0, 35.0)
        # Warm summer continent has lower surface pressure than cold winter continent
        self.assertLess(q_sum.pressure_sfc_rel_hpa, q_win.pressure_sfc_rel_hpa)
        # Upper-level hydrostatic reversal: summer continent warmer column -> higher P_upp than winter
        self.assertGreater(q_sum.pressure_upp_rel_hpa, q_win.pressure_upp_rel_hpa)

        # Seam continuity across ±180°
        for lat in (-75.0, -45.0, -15.0, 0.0, 15.0, 45.0, 75.0):
            a = query_location(st_sum, grid, -180.0, lat)
            b = query_location(st_sum, grid, 180.0, lat)
            self.assertAlmostEqual(a.pressure_sfc_rel_hpa, b.pressure_sfc_rel_hpa, places=10)
            self.assertAlmostEqual(a.surface.u, b.surface.u, places=10)
            self.assertAlmostEqual(a.surface.v, b.surface.v, places=10)
            self.assertAlmostEqual(a.upper.u, b.upper.u, places=10)
            self.assertAlmostEqual(a.upper.v, b.upper.v, places=10)

        # Shared-flow control has 0° turning between all heights where non-calm
        for q in (q_sum, q_win):
            if (
                q.shared_control_surface.source_bearing_deg is not None
                and q.shared_control_upper.source_bearing_deg is not None
            ):
                self.assertAlmostEqual(
                    float(
                        angular_diff_deg(
                            q.shared_control_surface.source_bearing_deg,
                            q.shared_control_upper.source_bearing_deg,
                        )
                    ),
                    0.0,
                    places=6,
                )

    def test_polar_cap_converges_to_one_sample_per_pole(self) -> None:
        grid = prepare_grid(_make_synthetic_world(True, False))
        state = evaluate_date(grid, 50)
        for sign in (-1, 1):
            pole = query_location(state, grid, 0, sign * 90)
            for lon in (-180, -66, 45, 117):
                sample = query_location(state, grid, lon, sign * 90)
                self.assertEqual(replace(sample, lon_deg=0), pole)
                self.assertEqual(sample.surface.speed, 0)
                self.assertIsNone(sample.surface.source_bearing_deg)
                edge = query_location(state, grid, lon, sign * 88.75)
                mid = query_location(state, grid, lon, sign * 89.375)
                self.assertAlmostEqual(mid.surface.speed, edge.surface.speed / 2)
                self.assertAlmostEqual(mid.pressure_sfc_rel_hpa,
                                       (edge.pressure_sfc_rel_hpa + pole.pressure_sfc_rel_hpa) / 2)

    def test_seam_detects_discontinuity_on_one_latitude(self) -> None:
        field = np.sin(np.radians(np.arange(0, 360, 2.5)))[None, :]
        self.assertEqual(_seam_steps(field)["flagged_rows"], 0)
        # A large gradient elsewhere must not conceal the ramp's wraparound jump.
        ramp = np.linspace(0, 1, field.size)
        self.assertEqual(_seam_steps(np.vstack([100 * field, ramp]))["flagged_rows"], 1)

    def test_calm_turning_has_distinct_color(self) -> None:
        angles = np.zeros((2, 2))
        angles[1, 0] = np.nan
        panel = _render_panel(angles, np.zeros_like(angles), 0, 45, CMAP_ANGLE, "", "")
        self.assertEqual(panel.getpixel((100, 60)), (180, 180, 180))
        self.assertEqual(panel.getpixel((400, 60)), CMAP_ANGLE[0][1])

    def test_equator_and_poles_finite(self) -> None:
        world = _make_synthetic_world(continent_in_nh=True, straight_belts=False)
        cfg = ModelConfig()
        grid = prepare_grid(world, cfg)
        for day in cfg.sample_days:
            st = evaluate_date(grid, day, cfg)
            for lyr in (st.surface, st.lower, st.upper):
                self.assertTrue(np.all(np.isfinite(lyr.u)))
                self.assertTrue(np.all(np.isfinite(lyr.v)))
                self.assertTrue(np.all(np.isfinite(lyr.speed)))
            for lat in (-90.0, -89.9, 0.0, 89.9, 90.0):
                q = query_location(st, grid, 0.0, lat)
                self.assertTrue(math.isfinite(q.pressure_sfc_rel_hpa))
                self.assertTrue(math.isfinite(q.surface.speed))
                self.assertTrue(math.isfinite(q.upper.speed))


if __name__ == "__main__":
    unittest.main()
