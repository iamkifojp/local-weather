# SPDX-License-Identifier: GPL-3.0-or-later
"""Post hoc trace through existing stages on the verified 1T-2 grid."""
import csv
import json
import subprocess

import numpy as np

from .run_1t2 import Path, OUT, bearing, p, t, wrap
from .model import spherical_gradient
from .planetary_1p import LADDER, evaluate_1p_date
from .run_1m import _write_csv


def main():
    dest = OUT / "trace"
    if dest.exists():
        raise FileExistsError(dest)
    manifest = json.loads((OUT/"manifest.json").read_text())
    if p.compute_sha256(OUT/"cells.csv") != manifest["outputs"]["cells.csv"]:
        raise ValueError("Source cells changed")
    with (OUT/"cells.csv").open() as stream:
        cells = [r for r in csv.DictReader(stream) if r["region"] == "Rockies"]
    world, fields, hashes = p.load_verified_1b_cache()
    if hashes != manifest["inputs"]:
        raise ValueError("Input mismatch")
    g, inputs, _ = p.build_earth_inputs(world, fields, p.load_reference())
    dates = inputs[t.PRIMARY]
    p0, p3, u2 = t.o._base_fields(dates)
    off, _, _ = t.o.o1o.evaluate_ocean_coupled(dates, u2, t.O3, p.CFG)
    rows = []
    for d, (_, annual) in dates.items():
        stages = dict(p0=p0[d], p1=evaluate_1p_date(g, d, p.CFG, LADDER[1], annual=annual),
                      p2=evaluate_1p_date(g, d, p.CFG, LADDER[2], annual=annual),
                      p3=p3[d], u2=u2[d], o3=off[d])
        for name, state in stages.items():
            gx, gy = spherical_gradient(state.p_sfc_rel_hpa, g.lat_centers, g.config.grid_deg)
            for r in cells:
                if int(r["day"]) != d:
                    continue
                ij = (np.searchsorted(g.lat_centers, float(r["lat"])),
                      np.searchsorted(g.lon_centers, float(r["lon"])))
                w = state.surface
                angle = bearing(w.u[ij], w.v[ij])
                valid = np.isfinite(w.source_bearing_deg[ij])
                error = wrap(angle-float(r["ref_from"])) if valid and float(r["ref_ms"]) >= 1 else None
                if name == "o3" and r["surface"] and (error is None or abs(error-float(r["surface"])) > 1e-9):
                    raise ValueError("O3 mismatch")
                rows.append(dict(day=d, lat=r["lat"], lon=r["lon"], stage=name,
                                 obs_from=r["ref_from"], obs_ms=r["ref_ms"], model_from=angle,
                                 speed_rel=w.speed[ij], valid=valid, signed_error=error,
                                 pressure=state.p_sfc_rel_hpa[ij], gx=gx[ij], gy=gy[ij]))
    dest.mkdir()
    _write_csv(dest/"stages.csv", rows)
    t.write_json(dest/"manifest.json", dict(
        command="python3 -B -m tools.atmosphere.trace_1t2",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        runner=p.compute_sha256(Path(__file__)), source=p.compute_sha256(OUT/"manifest.json"),
        stages=p.compute_sha256(dest/"stages.csv")))


if __name__ == "__main__":
    main()
