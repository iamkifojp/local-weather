# SPDX-License-Identifier: GPL-3.0-or-later
"""1T-6 diagnosis of equatorial wind and monsoon timing. Prints only, changes no model."""
import json

import numpy as np

from . import ice_1t5, monsoon, run_1t5 as r, run_1t as t
from .model import smooth_spherical, solve_damped_wind, spherical_gradient
from .run_1c import interpolate

p, D, SEASON = t.p, r.DAYS, ("MAM", "JJA", "SON", "DJF")


def main():
    scale = json.loads((t.OUT / "results.json").read_text())["common_scales"]["surface"]
    world, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    lats, deg = grid.lat_centers, grid.config.grid_deg
    lon, lat = np.meshgrid(grid.lon_centers, lats)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= 0.5
    dates = inputs[t.PRIMARY]
    obs = p.reference_fields(ref, grid)
    truth = np.array([[obs[d]["u10"], obs[d]["v10"]] for d in D])

    def box(*b):
        return p.region_mask(lat, lon, b)

    regions = {"Arabian Sea": sea & box(50, 75, 5, 25), "Bay of Bengal": sea & box(80, 98, 5, 22),
               "Equatorial sea 8S-8N": sea & (abs(lat) <= 8), "Equatorial Pacific": sea & box(160, -85, -8, 8),
               "Trades sea 10-25": sea & (abs(lat) >= 10) & (abs(lat) <= 25), "World": np.ones_like(sea)}

    def wind(u, v, m):
        u, v = (np.average(x[m], weights=area[m]) for x in (u, v))
        return f"{np.hypot(u, v):.1f}@{np.degrees(np.arctan2(-u, -v)) % 360:03.0f}"

    def show(name, w):
        print(f"\n## {name}")
        for region, m in regions.items():
            print(f"  {region:21}", *(f"{s} {wind(*w[k], m)} {r.score(w, truth, m, area, [k])['within45']:.2f} |"
                                      for k, s in enumerate(SEASON)), f"all {r.score(w, truth, m, area)['within45']:.2f}")

    ladder = t.fields(dates)
    final = {d: ice_1t5.apply(grid, s, ice_1t5.OPTIONS[3]) for d, s in ladder["off"].items()}
    m5 = {d: monsoon.evaluate_monsoon_date(g, d, p.CFG, monsoon.CANDIDATE_MAP["M5_heat"], annual=a)
          for d, (g, a) in dates.items()}
    show("ERA5", truth)
    for name, s in {"1A original": ladder[t.P0], "1M M5_heat": m5, "1P P3_belts": ladder[t.P3],
                    "1R-5b U2_broad": t.o._base_fields(dates)[2], "Final": final}.items():
        show(name, r.vectors(s, scale))

    # Same wind equation and drag, observed pressure instead of modelled pressure.
    real = []
    for d in D:
        q = obs[d]["msl"]  # already hPa
        w = solve_damped_wind(*spherical_gradient(q - q.mean(), lats, deg), lats, ladder["off"][d].r_sfc_eff, grid.config)
        real.append([w.u * scale, w.v * scale])
    show("Observed pressure in the current wind equation", np.array(real))

    # Probe only: share momentum between neighbouring latitudes near the equator.
    w = r.vectors(final, scale)
    mixed = np.array([[smooth_spherical(x, 8, lats, deg) for x in q] for q in w])
    near = np.exp(-(lat / 10) ** 2)
    show("Final with 8 degree sharing near the equator, probe", w * (1 - near) + mixed * near)

    print("\n## Months, U2_broad (5 days per month, day 20 = July)")
    g, annual = dates[5]
    data, la, lo, _ = ref
    for month in range(12):
        day = (20 + 5 * (month - 6)) % 60
        s = t.o.u_reg.apply(g, p.p1p.evaluate_1p_date(g, day, p.CFG, t.o.o1o.P3, annual=annual), annual, t.o.o1o.U2)
        u, v = (interpolate(data[c][month], la, lo, lat, lon) for c in ("u10", "v10"))
        print(f"  {month + 1:2}", *(f"{n} ERA5 {wind(u, v, regions[n])} model "
                                    f"{wind(s.surface.u * scale, s.surface.v * scale, regions[n])} |"
                                    for n in ("Arabian Sea", "Bay of Bengal")))


if __name__ == "__main__":
    main()
