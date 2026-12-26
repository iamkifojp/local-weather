# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline attribution for 1T's unchanged O3 control. No model parameter changes."""
from collections import defaultdict
import csv
import json
from pathlib import Path
import subprocess

import numpy as np

from . import run_1t as t
from .model import spherical_gradient, smooth_spherical
from .run_1m import _write_csv

p = t.p
OUT = t.OUT.parent / "1t2"
BOXES = {**t.RIDGES, "Alps": (5, 16, 44, 48), "Andes": (-76, -65, -40, -20),
         "Himalaya": (75, 95, 26, 34), "Central Japan": (136, 140, 35, 38)}


def wrap(angle):
    return (angle + 180) % 360 - 180


def bearing(u, v):
    return np.degrees(np.arctan2(-u, -v)) % 360


def terrain(world, g):
    """Use the original tile bins, before spatial smoothing."""
    step = g.config.grid_deg
    iy = np.floor((world.lat_deg + 90) / step).astype(int)
    ix = np.floor((world.lon_deg + 180) % 360 / step).astype(int)
    tiles = defaultdict(list)
    for i, j, z in zip(iy, ix, world.elevation_m, strict=True):
        tiles[i, j].append(max(0., z))
    z = g.land_elev_m * g.land_frac
    smooth = smooth_spherical(z, 1.5, g.lat_centers, step)
    nx, ny, strength, _ = t.slope(g)
    lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
    sites = {k: set(zip(*np.where(p.region_mask(lat, lon, box) & (strength >= 10))))
             for k, box in BOXES.items()}
    sections = {}
    for i in np.where((g.lat_centers >= 38) & (g.lat_centers <= 52))[0]:
        ids = np.where((lon[i] >= -120) & (lon[i] <= -104))[0]
        crest = ids[z[i, ids].argmax()]
        for j, x in enumerate(g.lon_centers):
            offset = j - crest
            if abs(offset) <= 4:
                zone = "crest" if abs(offset) <= 1 else "west" if offset < 0 else "east"
            elif -140 <= x <= -130 or -100 <= x <= -90:
                zone = "Pacific" if x <= -130 else "plains"
            else:
                continue
            sections[i, j] = (zone, crest, offset)
    meta = {}
    for ij in sorted(set(sections).union(*sites.values())):
        land = tiles[ij]
        zone, crest, offset = sections.get(ij, ("", None, None))
        meta[ij] = dict(region=next((k for k, v in sites.items() if ij in v), ""),
                        zone=zone, offset=offset, lat=lat[ij], lon=lon[ij],
                        elevation=z[ij], high=z[ij] > t.c.HIGH_GROUND_M,
                        tiles=len(land), p95=np.percentile(land, 95) if land else None,
                        smooth=smooth[ij], slope=strength[ij], nx=nx[ij], ny=ny[ij])
    return meta, sections


def measure(g, states, air, obs, scales, meta, sections):
    for day, reference in obs.items():
        base = states["off"][day]
        def gradient(field):
            return spherical_gradient(field, g.lat_centers, g.config.grid_deg)
        gx, gy = gradient(base.p_sfc_rel_hpa)
        rx, ry = gradient(reference["msl"])
        for ij, info in meta.items():
            r = dict(info, day=day)
            if ij in sections:
                r["eastward"] = reference["u250"][ij[0], sections[ij][1]] > 0
            else:
                r["eastward"] = None
            for height, (code, calm) in t.c.HEIGHTS.items():
                wind = getattr(base, height)
                a, b = reference["u"+code][ij], reference["v"+code][ij]
                x, y = wind.u[ij]*scales[height], wind.v[ij]*scales[height]
                moving = np.hypot(a, b) >= calm and np.isfinite(wind.source_bearing_deg[ij])
                valid = moving and not (height == "lower" and r["high"])
                r[height] = wrap(bearing(x, y) - bearing(a, b)) if valid else None
                r[height+"_vector"] = np.hypot(x-a, y-b) if height != "lower" or not r["high"] else None
                if height != "surface":
                    continue
                r.update(ref_ms=np.hypot(a, b), model_ms=np.hypot(x, y),
                         ref_from=bearing(a, b), model_from=bearing(x, y),
                         model_calm=not np.isfinite(wind.source_bearing_deg[ij]),
                         side="windward" if x*r["nx"] + y*r["ny"] > 0 else "lee",
                         ref_side="windward" if a*r["nx"] + b*r["ny"] > 0 else "lee")
                for name, control in (("p0", states[t.P0][day]), ("p3", states[t.P3][day]), ("air", air[day])):
                    angle = control.surface.source_bearing_deg[ij]
                    r[name] = wrap(angle-r["ref_from"]) if np.isfinite(angle) and r["ref_ms"] >= calm else None
            r.update(model_grad=np.hypot(gx[ij], gy[ij]), ref_grad=np.hypot(rx[ij], ry[ij]))
            grad = wrap(bearing(gx[ij], gy[ij])-bearing(rx[ij], ry[ij]))
            r["grad"] = grad if min(r["model_grad"], r["ref_grad"]) > 1e-10 else None
            for key in ("grad", "lower", "upper"):
                r[key+"_residual"] = (wrap(r["surface"]-r[key])
                                      if None not in (r["surface"], r[key]) else None)
            yield r


def verify(rows):
    with (t.OUT / "ridges.csv").open() as stream:
        saved = {(r["region"], int(r["day"]), float(r["lat"]), float(r["lon"])): r
                 for r in csv.DictReader(stream) if r["arm"] == "off"}
    for r in rows:
        if r["region"] not in t.RIDGES:
            continue
        key = tuple(r[k] for k in ("region", "day", "lat", "lon"))
        old = saved.pop(key)
        if old["side"] != r["side"] or (old["matched"] == "True") != (r["surface"] is not None):
            raise ValueError(key)
        for name, value in (("ref_ms", r["ref_ms"]), ("before_ms", r["model_ms"]),
                            ("before_deg", abs(r["surface"]) if r["surface"] is not None else None)):
            if value is not None and abs(float(old[name])-value) > 1e-9:
                raise ValueError((key, name))
    if saved:
        raise ValueError("Missing 1T rows")


def median(values):
    return float(np.median(values)) if values else None


def groups(rows):
    samples = defaultdict(list)
    for r in rows:
        speed = r["ref_ms"]
        band = "<1" if speed < 1 else "1-1.5" if speed < 1.5 else "1.5-2" if speed < 2 else "2+"
        if r["region"]:
            samples["range", r["region"]].append(r)
            samples[r["region"]+" speed", band].append(r)
        if r["region"] == "Rockies":
            for key in ("day", "side", "ref_side", "high", "lon", "lat"):
                samples[key, r[key]].append(r)
            samples["Rockies side agreement", r["side"] == r["ref_side"]].append(r)
        if r["zone"] and r["eastward"]:
            samples["section", r["zone"]].append(r)
            samples["offset", r["offset"]].append(r)
    for (kind, name), subset in samples.items():
        m = [r for r in subset if r["surface"] is not None]
        errors = [abs(r["surface"]) for r in m]
        out = dict(group=kind, sample=name, total=len(subset), matched=len(m),
                   ref_calm=sum(r["ref_ms"] < 1 for r in subset),
                   model_calm=sum(r["model_calm"] for r in subset),
                   surface=median(errors), over45=sum(e > 45 for e in errors),
                   over90=sum(e > 90 for e in errors),
                   ref_ms=median([r["ref_ms"] for r in m]),
                   model_ms=median([r["model_ms"] for r in m]),
                   speed_mae=np.mean([abs(r["model_ms"]-r["ref_ms"]) for r in subset]),
                   vector=median([r["surface_vector"] for r in subset]),
                   matched_vector=median([r["surface_vector"] for r in m]))
        for k in ("lower", "upper", "grad", "p0", "p3", "air"):
            common = [r for r in m if r[k] is not None]
            out[k+"_n"] = len(common)
            out[k] = median([abs(r[k]) for r in common])
            out[k+"_paired_surface"] = median([abs(r["surface"]) for r in common])
            if k in ("lower", "upper", "grad"):
                out[k+"_residual"] = median([abs(r[k+"_residual"]) for r in common])
                out[k+"_all"] = median([abs(r[k]) for r in subset if r[k] is not None])
        yield out


def pairs(rows):
    lookup = {(r["day"], r["lat"], r["offset"]): r for r in rows if r["eastward"]}
    for (d, y, dx), east in lookup.items():
        if dx not in (2, 3, 4):
            continue
        west = lookup[d, y, -dx]
        for layer in t.c.HEIGHTS:
            if None not in (west[layer], east[layer]):
                yield dict(day=d, lat=y, offset=dx, height=layer,
                           west=abs(west[layer]), east=abs(east[layer]),
                           delta=abs(east[layer])-abs(west[layer]))


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    prior = json.loads((t.OUT / "manifest.json").read_text())
    here = Path(__file__).parent
    for root, key in ((here, "code"), (t.OUT, "outputs")):
        for path, digest in prior[key].items():
            if p.compute_sha256(root/path) != digest:
                raise ValueError(path)
    world, cache, hashes = p.load_verified_1b_cache()
    if any(prior["inputs"][k] != v for k, v in hashes.items()):
        raise ValueError("1T input mismatch")
    ref = p.load_reference()
    g, inputs, _ = p.build_earth_inputs(world, cache, ref)
    obs = p.reference_fields(ref, g)
    p0, p3, u2 = t.o._base_fields(inputs[t.PRIMARY])
    off, _, _ = t.o.o1o.evaluate_ocean_coupled(inputs[t.PRIMARY], u2, t.O3, p.CFG)
    states = {t.P0: p0, t.P3: p3, "off": off}
    # As in 1O, observed ocean air bypasses simulated SST increments.
    _, _, air = t.o._base_fields(inputs["observed_temperature"])
    scales = json.loads((t.OUT / "results.json").read_text())["common_scales"]
    meta, sections = terrain(world, g)
    rows = list(measure(g, states, air, obs, scales, meta, sections))
    verify(rows)
    tables = dict(cells=rows, summary=list(groups(rows)), paired=list(pairs(rows)))
    OUT.mkdir()
    for key, records in tables.items():
        _write_csv(OUT / (key+".csv"), records)
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t2",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        parent=p.compute_sha256(t.OUT/"manifest.json"), inputs=hashes, boxes=BOXES,
        scales=scales, runner=p.compute_sha256(Path(__file__)), numpy=np.__version__,
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.glob("*.csv"))}))
    print("Verified 1T off sample. Wrote", {k: len(v) for k, v in tables.items()})


if __name__ == "__main__":
    main()
