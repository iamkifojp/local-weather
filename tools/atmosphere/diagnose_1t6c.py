# SPDX-License-Identifier: GPL-3.0-or-later
"""1T-6c diagnosis of Arabian Sea winds. Rebuilds registered 1T-6b states and changes no model.

Stops before writing anything if a rebuilt value differs from the saved 1T-6b evidence.
"""
import csv
from dataclasses import replace
import json
from pathlib import Path
import subprocess

import numpy as np

from . import run_1t6 as six, run_1t6b as b
from .model import solve_damped_wind, spherical_gradient
from .run_1m import _write_csv

p, t, eq, c, r5, ice = six.p, six.t, six.eq, six.c, six.r5, six.ice_1t5
SRC, OUT = b.OUT, Path(".local/atmosphere/1t6c")
ARMS = ("Final", "E3+M2", "C+M2", "PC+M2", "PC+L")
WINTER = ("E3+M2", "P+M2", "C+M2", "PC+M2")
SEAS = ("Arabian Sea", "Bay of Bengal")
FIT = (*SEAS, "SE Asia / S China Sea", "North Pacific trades", "North Atlantic trades", "South Pacific trades", "South Atlantic trades")


def bearing(u, v):
    return float(np.degrees(np.arctan2(-u, -v)) % 360)


def verify(manifest, inputs):
    here = Path(__file__).parent
    bad = [k for k, v in manifest["code"].items() if p.compute_sha256(here / k) != v]
    bad += [k for k, v in manifest["outputs"].items() if p.compute_sha256(SRC / k) != v]
    if bad or inputs != manifest["inputs"]:
        raise ValueError(f"1T-6b evidence changed: {bad or 'inputs'}")


def build(grid, o3, annual, e, m):
    """Return the arm's final state, its pre-ice pressure state and a pressure-to-wind function."""
    if e is None and m is None:
        return ice.apply(grid, o3, ice.OPTIONS[3]), o3, lambda s: ice.apply(grid, s, ice.OPTIONS[3]).surface
    final = eq.apply(grid, o3, annual, e, m, ref_grid=grid)
    s = eq.apply_monsoon_timing(grid, o3, annual, m, ref_grid=grid) if m else o3
    x = eq.open_ocean_weight(grid) if e and (e.shelter_pressure or e.shelter_momentum) else 1.
    if e:
        s = eq.apply_equator_pressure(grid, s, annual, e, x)

    def closure(state):
        w = ice.apply(grid, state, ice.OPTIONS[3])
        return (eq._apply_equator_drag_and_momentum(grid, state, w, e, exposure=x) if e else w).surface
    return final, s, closure


def drag(grid, s, e):
    """Drag used over open water by an arm, before momentum."""
    lat = grid.lat_centers
    if e is None:
        return s.r_sfc_eff
    _, _, base = eq._high_ground_terms(grid, s)
    old = eq.R_EQ_SFC * np.exp(-((lat / grid.config.eq_damping_width_deg) ** 2))[:, None]
    new = np.sqrt(base ** 2 + (old * (1 - e.c_r * eq._eq_bump(lat, e.l_r)[:, None])) ** 2)
    return np.where((np.abs(lat) < eq.EQ_CUTOFF_DEG)[:, None], new, s.r_sfc_eff)


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    manifest = json.loads((SRC / "manifest.json").read_text())
    saved = json.loads((SRC / "results.json").read_text())
    world, cache, hashes = p.load_verified_1b_cache()
    hashes.update({str(q): p.compute_sha256(Path(q)) for q in (*p.DEV_WORLDS, p.Z850, t.o.SST_NPZ)})
    verify(manifest, hashes)
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    lats, cfg, scale = grid.lat_centers, grid.config, manifest["scales"]["surface"]
    lon, lat = np.meshgrid(grid.lon_centers, lats)
    area = np.cos(np.radians(lat))
    masks = lat, lon, grid.land_frac <= .5, grid.land_frac > .5
    regions = {**six._ranking_masks(*masks), **six._region_masks(*masks)}
    o3, anomalies = six._base_o3(inputs[t.PRIMARY])
    annual = six.adjusted_annual(grid, anomalies)

    def grad(x):
        return spherical_gradient(x, lats, cfg.grid_deg)

    def solve(x, r):
        w = solve_damped_wind(*grad(x), lats, r, cfg)
        return w.u * scale, w.v * scale

    def mean(x, m):
        return float(np.average(x[m], weights=area[m]))

    matched = {"monthly": 0, "seasonal": 0, "caps": 0}
    monthly_saved = {(r["candidate_name"], int(r["month"]), r["region"]): r
                     for r in csv.DictReader(open(SRC / "monthly.csv"))}

    # Annual cycle: same conventions as run_1t6._monthly_table.
    data, la, lo, _ = ref
    ocean = t.o.o1o.apply_ocean_grid(grid, anomalies[0], t.O3.alpha_air)
    cycle, balance, parts, transect, gradients, response, slope_error = [], [], [], [], [], [], []
    for month in range(12):
        day = (20 + 5 * (month - 6)) % 60
        base = p.p1p.evaluate_1p_date(ocean, day, p.CFG, t.o.o1o.P3, annual=annual)
        start = t.o.o1o.u_reg.apply(ocean, base, annual, t.o.o1o.U2)
        uo, vo, po = (c.interpolate(data[k][month], la, lo, lat, lon) for k in ("u10", "v10", "msl"))
        truth = np.array([[uo, vo]])
        sources = {"ERA5": po}
        # How far would drag or overall strength need to change for ERA5 pressure to give ERA5 wind?
        gx, gy = grad(po)
        bands = {f"{n}, {k} of 12": regions[n] & (lat < 12 if k == "south" else lat >= 12) for n in SEAS for k in ("south", "north")}
        for name, q in {**{n: regions[n] for n in FIT}, **bands}.items():
            w = area[q]

            def misfit(k, a=1.):
                x = solve_damped_wind(gx, gy, lats, k * start.r_sfc_eff, cfg)
                du, dv = a * x.u[q] * scale - uo[q], a * x.v[q] * scale - vo[q]
                return float(np.average(du ** 2 + dv ** 2, weights=w)) ** .5, float(np.average(x.u[q], weights=w)) * scale * a, \
                    float(np.average(x.v[q], weights=w)) * scale * a

            ks, amps = np.arange(.1, 2.01, .05), np.arange(.4, 2.51, .05)
            k, a = min(ks, key=lambda x: misfit(x)[0]), min(amps, key=lambda x: misfit(1., x)[0])
            k2 = min(ks, key=lambda x: misfit(x, 1.35)[0])
            for label, args in (("current", (1., 1.)), ("drag fitted", (k, 1.)), ("strength fitted", (1., a)),
                                ("drag fitted at strength 1.35", (k2, 1.35))):
                rms, x, y = misfit(*args)
                response.append(dict(region=name, month=month + 1, fit=label, drag_factor=float(args[0]), strength=float(args[1]),
                                     rms=rms, u=x, v=y, era5_u=mean(uo, q), era5_v=mean(vo, q), mean_drag=mean(start.r_sfc_eff, q)))
        for arm in ARMS:
            e, m = b.OPTIONS[arm]
            final, s, closure = build(grid, start, annual, e, m)
            u, v = final.surface.u * scale, final.surface.v * scale
            seen = closure(replace(s, p_sfc_rel_hpa=po, surface=solve_damped_wind(*grad(po), lats, s.r_sfc_eff, cfg)))
            su, sv = seen.u * scale, seen.v * scale
            r = drag(grid, s, e)
            # The balance is linear, so each slope's share of the pressure error is exact at this drag.
            px, py = (x - y for x, y in zip(grad(s.p_sfc_rel_hpa), grad(po)))
            for label, x, y in (("east-west", px, 0 * py), ("north-south", 0 * px, py)):
                w = solve_damped_wind(x, y, lats, r, cfg)
                slope_error += [dict(arm=arm, month=month + 1, region=n, slope=label, du=mean(w.u * scale, regions[n]),
                                     dv=mean(w.v * scale, regions[n])) for n in SEAS]
            timed = eq.apply_monsoon_timing(grid, start, annual, m, ref_grid=grid) if m else start
            fields = {"belts and heating": base.p_sfc_rel_hpa, "monsoon": timed.p_sfc_rel_hpa - base.p_sfc_rel_hpa,
                      "equator pressure": s.p_sfc_rel_hpa - timed.p_sfc_rel_hpa}
            pieces = {k: solve(x, r) for k, x in fields.items()}
            pieces["momentum and remainder"] = tuple(w - sum(q[i] for q in pieces.values()) for i, w in enumerate((u, v)))
            pieces["ERA5 pressure"] = solve(po, r)
            for name in SEAS:
                q = regions[name]
                z = r5.score(np.array([[u, v]]), truth, q, area, [0])
                key = monthly_saved["E3+M2" if arm == "Final" else arm, month + 1, name]
                col = "final" if arm == "Final" else "candidate"
                if six._wind_bearing_str(u, v, q, area) != key[col] or abs(z["within45"] - float(key[col + "_within45"])) > 1e-9:
                    raise ValueError(f"Monthly mismatch {arm} {month + 1} {name}")
                matched["monthly"] += 1
                w, real = area[q], np.hypot(uo, vo)[q]
                share = lambda x: float(w[x].sum() / w.sum())
                cycle.append(dict(arm=arm, month=month + 1, region=name, u=mean(u, q), v=mean(v, q), era5_u=mean(uo, q),
                                  era5_v=mean(vo, q), speed=z["speed"], era5_speed=z["ref_speed"],
                                  bearing=bearing(mean(u, q), mean(v, q)), era5_bearing=bearing(mean(uo, q), mean(vo, q)),
                                  within45=z["within45"], opposed=z["opposed"], excluded_era5_below_1=share(real < 1),
                                  weak_model_below_03=share((real >= 1) & (np.hypot(u, v)[q] < .3)),
                                  model_eastward_area=share(u[q] > 0), era5_eastward_area=share(uo[q] > 0),
                                  too_little_eastward_area=share((u - uo)[q] < 0)))
                balance.append(dict(arm=arm, month=month + 1, region=name,
                                    total_du=mean(u - uo, q), pressure_du=mean(u - su, q), closure_du=mean(su - uo, q),
                                    total_dv=mean(v - vo, q), pressure_dv=mean(v - sv, q), closure_dv=mean(sv - vo, q)))
                parts += [dict(arm=arm, month=month + 1, region=name, part=k, u=mean(x, q), v=mean(y, q))
                          for k, (x, y) in pieces.items()]
            sources[arm] = s.p_sfc_rel_hpa
            if arm in ("Final", "C+M2", "PC+L"):
                near = (lat > 0) & (lat < 36) & (lon > 40) & (lon < 100)
                for label, x in ((arm, s.p_sfc_rel_hpa), *((("ERA5", po),) if arm == "Final" else ())):
                    for i in np.flatnonzero((lats > 0) & (lats < 36)):
                        for j in np.flatnonzero((grid.lon_centers > 40) & (grid.lon_centers < 100)):
                            transect.append(dict(source=label, month=month + 1, lat=float(lats[i]), lon=float(grid.lon_centers[j]),
                                                 land=float(grid.land_frac[i, j]), hpa=float(x[i, j] - mean(x, near))))
        for label, x in sources.items():
            gx, gy = grad(x)
            gradients += [dict(source=label, month=month + 1, region=n, gx=mean(gx, regions[n]), gy=mean(gy, regions[n])) for n in SEAS]

    # Seasonal reproduction and winter steps, day 50.
    obs = p.reference_fields(ref, grid)
    truth = np.array([[obs[d]["u10"], obs[d]["v10"]] for d in six.DAYS])
    rows = {(r["candidate"], r["region"], r["season"]): r for r in csv.DictReader(open(SRC / "regions.csv"))}
    cap = p.region_mask(lat, lon, c.REGIONS["Arabian Sea"])
    boxes = {"Arabian Sea": regions["Arabian Sea"], "Arabian cap box": cap, "Bay of Bengal": regions["Bay of Bengal"],
             "Equatorial Indian": regions["Equatorial Indian"]}
    steps, slopes = [], []
    uo, vo, po = obs[50]["u10"], obs[50]["v10"], obs[50]["msl"]

    def record(arm, step, u, v):
        for name, q in boxes.items():
            ang = np.degrees(np.abs(np.angle((u + 1j * v)[q] * np.conj((uo + 1j * vo)[q]))))
            a = bearing(mean(u, q), mean(v, q))
            d = abs((a - bearing(mean(uo, q), mean(vo, q)) + 180) % 360 - 180)
            steps.append(dict(arm=arm, step=step, region=name, u=mean(u, q), v=mean(v, q), speed=mean(np.hypot(u, v), q),
                              bearing=a, regional_error=d, cell_error=float(np.average(ang, weights=area[q]))))

    def slope(arm, term, x, y):
        for name, q in boxes.items():
            gx, gy = mean(x, q), mean(y, q)
            slopes.append(dict(arm=arm, term=term, region=name, gx=gx, gy=gy, size=float(np.hypot(gx, gy)),
                               toward_low=bearing(gx, gy), mean_cell_size=mean(np.hypot(x, y), q)))

    record("ERA5", "wind", uo, vo)
    slope("ERA5", "total", *grad(po))
    exposure = np.broadcast_to(eq.open_ocean_weight(grid), lat.shape)
    for arm in b.OPTIONS:
        e, m = b.OPTIONS[arm]
        winds = {d: eq.apply(grid, o3[d], annual, e, m).surface for d in six.DAYS}
        w4 = np.array([[winds[d].u * scale, winds[d].v * scale] for d in six.DAYS])
        for name, q in regions.items():
            for k, season in enumerate(six.SEASON):
                z = r5.score(w4, truth, q, area, [k])
                for f in ("within45", "opposed", "speed"):
                    if abs(z[f] - float(rows[arm, name, season][f])) > 1e-9:
                        raise ValueError(f"Seasonal mismatch {arm} {name} {season} {f}")
                matched["seasonal"] += 1
        got = c.score(winds[50].u, winds[50].v, uo, vo, cap, area, 1., cfg.calm_threshold)["regional_error"]
        if abs(got - saved["caps"][arm]["Arabian Sea DJF sfc"]) > 1e-6:
            raise ValueError(f"Cap mismatch {arm}: {got}")
        matched["caps"] += 1
        if arm not in ("Final", *WINTER):
            continue
        record(arm, "full", winds[50].u * scale, winds[50].v * scale)
        final, s, _ = build(grid, o3[50], annual, e, m)
        slope(arm, "total", *grad(s.p_sfc_rel_hpa))
        if e is None:
            continue
        for label, part in (("pressure", replace(e, c_r=0., lam0=0.)), ("pressure+drag", replace(e, lam0=0.))):
            w = eq.apply(grid, o3[50], annual, part, m).surface
            record(arm, label, w.u * scale, w.v * scale)
        timed = eq.apply_monsoon_timing(grid, o3[50], annual, m)
        raw = eq.apply_equator_pressure(grid, timed, annual, b.E3).p_sfc_rel_hpa - timed.p_sfc_rel_hpa
        if e.shelter_pressure:
            (dx, dy), (ex, ey) = grad(raw), grad(exposure.copy())
            slope(arm, "added, scaled slope", exposure * dx, exposure * dy)
            slope(arm, "added, slope of multiplier", raw * ex, raw * ey)
            gx, gy = grad(timed.p_sfc_rel_hpa)
            w = solve_damped_wind(gx + exposure * dx + raw * ex, gy + exposure * dy + raw * ey, lats, timed.r_sfc_eff, cfg)
            record(arm, "pressure, rebuilt from its terms", w.u * scale, w.v * scale)
            w = solve_damped_wind(gx + exposure * dx, gy + exposure * dy, lats, timed.r_sfc_eff, cfg)
            record(arm, "pressure, no multiplier slope (not a real field)", w.u * scale, w.v * scale)
        else:
            slope(arm, "added, scaled slope", *grad(raw))
    reversed_rows = [dict(region=n, season=s, **{a: float(rows[a, n, s]["opposed"]) for a in b.OPTIONS},
                          moving=int(rows["Final", n, s]["moving"]), cells=int(rows["Final", n, s]["cells"]))
                     for n in regions for s in six.SEASON]

    OUT.mkdir()
    for name, x in dict(cycle=cycle, balance=balance, parts=parts, pressure_map=transect, gradients=gradients, response=response, slope_error=slope_error, winter_steps=steps,
                        winter_slopes=slopes, reversed=reversed_rows).items():
        _write_csv(OUT / f"{name}.csv", x)
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.diagnose_1t6c", numpy=np.__version__,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        source_manifest=p.compute_sha256(SRC / "manifest.json"), code=p.compute_sha256(Path(__file__)),
        inputs=hashes, matched=matched, outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir())}))
    print("Matched saved rows", matched)


if __name__ == "__main__":
    main()
