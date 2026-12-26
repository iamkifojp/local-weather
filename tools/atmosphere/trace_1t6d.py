# SPDX-License-Identifier: GPL-3.0-or-later
"""1T-6d planning check. Prints where the east-west pressure slope is lost. Changes no model."""
import numpy as np

from . import run_1t6 as six
from .model import smooth_spherical, spherical_gradient

p, t = six.p, six.t


def main():
    world, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    _, anomalies = six._base_o3(inputs[t.PRIMARY])
    annual = six.adjusted_annual(grid, anomalies)
    lats, cfg = grid.lat_centers, grid.config
    lon, lat = np.meshgrid(grid.lon_centers, lats)
    area = np.cos(np.radians(lat))
    regions = six._ranking_masks(lat, lon, grid.land_frac <= .5, grid.land_frac > .5)
    obs = p.reference_fields(ref, grid)

    def slope(x, name):
        q = regions[name]
        return float(np.average(spherical_gradient(x, lats, cfg.grid_deg)[0][q], weights=area[q]))

    def heating(temp):
        """The model's own temperature-to-pressure step."""
        x = smooth_spherical(temp - temp.mean(1, keepdims=True), cfg.thermal_sigma_deg, lats, cfg.grid_deg)
        return smooth_spherical(-cfg.thermal_pressure_coeff * x, cfg.p_sfc_sigma_deg, lats, cfg.grid_deg)

    print("East-west pressure slope from the heating term. Columns: ERA5 pressure | model temperature | "
          "ERA5 temperature | ERA5 over land only | ERA5 over water only")
    for name in six.SEASONS_KEYS:
        for day, season in zip(six.DAYS, six.SEASON):
            ocean = t.o.o1o.apply_ocean_grid(grid, anomalies[day], t.O3.alpha_air)
            model = p.p1p.evaluate_1p_date(ocean, day, p.CFG, t.o.o1o.P3, annual=annual).t_sl_c
            g = inputs["observed_temperature"][day][0]
            seen = p.p1p.evaluate_1p_date(g, day, p.CFG, t.o.o1o.P3, annual=inputs["observed_temperature"][day][1]).t_sl_c
            land = grid.land_frac
            fields = (model, seen, land * seen + (1 - land) * model, land * model + (1 - land) * seen)
            print(f"  {name:14} {season} {slope(obs[day]['msl'], name):6.3f} |", " | ".join(f"{slope(heating(x), name):6.3f}" for x in fields))
    print("\nZonal-mean-removed temperature, C: model / ERA5")
    boxes = {"Arabia": (42, 56, 15, 30), "Arabian Sea": (56, 70, 10, 22), "India": (73, 85, 12, 28), "Horn of Africa": (40, 50, 0, 12)}
    for name, box in boxes.items():
        q = p.region_mask(lat, lon, box)
        out = []
        for day in six.DAYS:
            ocean = t.o.o1o.apply_ocean_grid(grid, anomalies[day], t.O3.alpha_air)
            for x in (p.p1p.evaluate_1p_date(ocean, day, p.CFG, t.o.o1o.P3, annual=annual).t_sl_c,
                      p.p1p.evaluate_1p_date(inputs["observed_temperature"][day][0], day, p.CFG, t.o.o1o.P3, annual=annual).t_sl_c):
                out.append(np.average((x - x.mean(1, keepdims=True))[q], weights=area[q]))
        print(f"  {name:15}", " ".join(f"{s} {out[2 * k]:5.1f}/{out[2 * k + 1]:5.1f}" for k, s in enumerate(six.SEASON)))


if __name__ == "__main__":
    main()
