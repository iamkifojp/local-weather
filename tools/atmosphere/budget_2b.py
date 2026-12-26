# SPDX-License-Identifier: GPL-3.0-or-later
"""Join the one-shot full-world calibration to its exact frozen input."""
from dataclasses import replace
import hashlib
import json
from pathlib import Path

import numpy as np

from .run_2a import DEV, OUT as BASE, PRE_DIR, e

OUT = Path(".local/atmosphere/2b")
LOCK = PRE_DIR / "locked_sites.json"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def join(world):
    name = world.world_id.removeprefix("full-local-weather-")
    path = OUT / f"{name}.tsv"
    frozen = json.loads((BASE / "pass2/manifest.json").read_text())["inputs"]
    source = next(p for p in DEV if p.stem == world.world_id)
    if frozen[str(source)] != world.input_sha256:
        raise ValueError("Wrong source configuration")
    data = np.loadtxt(path, skiprows=1, delimiter="\t")
    n = world.tile_count
    if (data.shape != (n, 10) or not np.array_equal(np.sort(data[:, 0]), np.arange(n))
            or not np.array_equal(np.sort(world.tile_ids), np.arange(n))):
        raise ValueError("Incomplete or duplicate tile IDs")
    _, lon, lat, water, elev, rain, hill, monsoon, coast, shadow = data[
        np.argsort(data[:, 0])[world.tile_ids]].T
    audit = dict(world=name, source=world.input_sha256, export=digest(path), rows=n,
                 coords=int(((lon != world.lon_deg) | (lat != world.lat_deg)).sum()),
                 mask=int((water != ~world.is_land).sum()),
                 elevation=int((elev != world.elevation_m).sum()),
                 missing=int((~np.isfinite(rain)).sum()), minimum=float(rain.min()),
                 maximum=float(rain.max()))
    print(audit, flush=True)
    if any(audit[k] for k in ('coords', 'mask', 'elevation', 'missing')) or rain.min() < 0:
        raise ValueError("Calibration mismatch")
    fields = dict(annual_rainfall_mm=rain, hilliness=hill, monsoon_strength=monsoon,
                  coastal_anomaly=coast, rain_shadow=shadow)
    provenance = dict(world.field_provenance)
    for key, values in fields.items():
        if not np.isfinite(values).all():
            raise ValueError(key)
        provenance[key] = dict(status="supplied", source=str(path), sha256=audit["export"])
    return replace(world, field_provenance=provenance, **fields), audit


if __name__ == "__main__":
    audits = [join(e.p.read_planetsmith_tsv(path)[0])[1] for path in DEV]
    (OUT / "join.json").write_text(json.dumps(dict(sites=digest(LOCK), worlds=audits), indent=2))
