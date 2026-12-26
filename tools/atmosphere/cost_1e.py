# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1E cost of the original and frozen models. See docs/atmosphere/1e-confirmation.md.

``--check`` times 11-dev only and writes nothing. Without it, times the reserved base world.
Timings, tracemalloc and peak memory come from separate runs.
"""
from __future__ import annotations

import json
from pathlib import Path
import platform
import resource
import subprocess
import sys
import time

COLD, WARM, QUERIES = 10, 30, 10000
TRACKS, STEPS, STEER_DATES = 1000, 48, 60
clock = time.perf_counter


def summary(values):
    import numpy as np
    a = np.array(values) * 1000
    return dict(n=len(a), median_ms=float(np.median(a)), p95_ms=float(np.percentile(a, 95)),
                p99_ms=float(np.percentile(a, 99)) if len(a) >= 100 else None, max_ms=float(a.max()))


def prepare(grid, e, lap=lambda name: None):
    """The frozen path with nothing extra: pressure and monsoon, ocean, then the surface terms."""
    raw = e.p.annual_mean(grid)
    dates = {k: (grid, raw) for k in e.DAYS}
    u2 = {k: e.o1o.u_reg.apply(grid, e.p.p1p.evaluate_1p_date(grid, k, e.CFG, e.o1o.P3, annual=raw), raw, e.o1o.U2)
          for k in e.DAYS}
    lap("pressure_monsoon")
    o3, anomalies, _ = e.o1o.evaluate_ocean_coupled(dates, u2, e.t.O3, e.CFG)
    lap("ocean")
    annual = e.six.adjusted_annual(grid, anomalies)
    states = {k: e.d.apply(grid, o3[k], annual, e.d.OPTIONS[e.FROZEN]) for k in e.DAYS}
    lap("surface_terms")
    return states, anomalies, annual


def cold(path):
    """One fresh process, from import to a first answer at one landing site."""
    start = last = clock()
    laps = {}

    def lap(name):
        nonlocal last
        now = clock()
        laps[name], last = now - last, now

    from . import run_1e as e
    lap("import")
    world, _ = e.p.read_planetsmith_tsv(path)
    lap("decode")
    grid = e.p.prepare_grid(world, e.CFG)
    lap("grid")
    states, _, _ = prepare(grid, e, lap)
    for k in e.DAYS:
        e.query_location(states[k], grid, world.lon_deg[1000], world.lat_deg[1000])
    lap("first_site")
    laps["model_total"] = sum(laps[k] for k in ("grid", "pressure_monsoon", "ocean", "surface_terms", "first_site"))
    laps["all"] = clock() - start
    return laps


def memory(path, model):
    import tracemalloc
    from . import run_1e as e
    world, grid, _ = e.load_world(path)
    before = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
    run = (lambda: prepare(grid, e)[0]) if model == "frozen" else (lambda: e.original(grid))
    run()
    after = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
    tracemalloc.start()
    states = run()
    held, peak = tracemalloc.get_traced_memory()
    first = tracemalloc.take_snapshot()
    base = tracemalloc.get_traced_memory()[0]
    tracemalloc.reset_peak()
    e.query_location(states[20], grid, 10., 10.)
    query_peak = tracemalloc.get_traced_memory()[1] - base
    tracemalloc.stop()
    unit = 1 if sys.platform == "darwin" else 1024
    wind = sum(getattr(getattr(s, h), q).nbytes for s in states.values() for h in e.HEIGHTS for q in "uv")
    return dict(process_peak_mb=after * unit / 1e6, process_peak_before_mb=before * unit / 1e6, kept_mb=held / 1e6,
                peak_mb=peak / 1e6, live_blocks=sum(x.count for x in first.statistics("filename")),
                query_peak_kb=query_peak / 1e3, wind_only_four_dates_mb=wind / 1e6)


def warm(path):
    import numpy as np
    from . import run_1e as e
    world, grid, _ = e.load_world(path)

    def repeat(fn, n=WARM):
        fn()
        out = []
        for _ in range(n):
            s = clock()
            fn()
            out.append(clock() - s)
        return summary(out)

    states, anomalies, annual = prepare(grid, e)
    stages = {}

    def staged():
        last = [clock()]

        def lap(name):
            now = clock()
            stages.setdefault(name, []).append(now - last[0])
            last[0] = now
        prepare(grid, e, lap)

    out = dict(grid=repeat(lambda: e.p.prepare_grid(world, e.CFG)), original_four_dates=repeat(lambda: e.original(grid)),
               frozen_four_dates=repeat(lambda: prepare(grid, e)),
               frozen_extra_date=repeat(lambda: e.any_day(grid, anomalies, annual, 27.)),
               original_extra_date=repeat(lambda: e.p.evaluate_date(grid, 27., e.CFG)))
    for _ in range(WARM):
        staged()
    out.update({f"stage_{k}": summary(v) for k, v in stages.items()})

    pick = np.random.default_rng(3).choice(world.tile_count, QUERIES)
    lon, lat = world.lon_deg[pick].tolist(), world.lat_deg[pick].tolist()
    one = []
    for x, y in zip(lon, lat):
        s = clock()
        for k in e.DAYS:
            e.query_location(states[k], grid, x, y)
        one.append(clock() - s)
    out["one_site_four_dates"] = summary(one)
    for n in (10, 100, 1000):
        out[f"batch_{n}_sites_four_dates"] = repeat(
            lambda: [e.query_location(states[k], grid, x, y) for x, y in zip(lon[:n], lat[:n]) for k in e.DAYS], 10)

    # Vectorised two-height steering lookup, all tracks stepped together.
    fields = np.array([[getattr(getattr(states[20], h), q) for h in ("lower", "upper")] for q in "uv"])
    x, y = np.array(lon[:TRACKS]), np.array(lat[:TRACKS])

    def steer():
        a, b = ((x + 178.75) % 360) / 2.5, np.clip((y + 88.75) / 2.5, 0, 71)
        j, i = np.floor(a).astype(int) % 144, np.minimum(np.floor(b).astype(int), 70)
        s, r, j1 = a - np.floor(a), b - i, (j + 1) % 144
        return ((fields[..., i, j] * (1 - s) + fields[..., i, j1] * s) * (1 - r)
                + (fields[..., i + 1, j] * (1 - s) + fields[..., i + 1, j1] * s) * r)

    out["steer_step_all_tracks"] = repeat(steer, 1000)
    layer = lambda: [e.steer_layer(states[20], h, lon[0], lat[0]) for h in ("lower", "upper")]
    out["steer_step_one_track_scalar"] = repeat(layer, 1000)
    out["render_one_panel"] = repeat(lambda: e._render_panel(states[20].surface.speed, grid.land_frac, 0, 3, e.CMAP_SPEED, "x", "x",
                                                             u=states[20].surface.u, v=states[20].surface.v), 10)
    ms = lambda k: out[k]["median_ms"]
    fields_ms = STEER_DATES * ms("frozen_extra_date")
    out["outlook_20_years"] = dict(
        tracks=TRACKS, steps_per_track=STEPS, heights=2, steering_dates=STEER_DATES,
        steering_fields_ms=fields_ms, stepping_vectorised_ms=STEPS * ms("steer_step_all_tracks"),
        stepping_scalar_ms=TRACKS * STEPS * ms("steer_step_one_track_scalar"),
        first_time_ms=ms("grid") + ms("frozen_four_dates") + fields_ms + STEPS * ms("steer_step_all_tracks"))
    return out


def child(mode, path, *extra):
    cmd = [sys.executable, "-B", "-m", "tools.atmosphere.cost_1e", mode, str(path), *extra]
    return json.loads(subprocess.run(cmd, check=True, capture_output=True, text=True).stdout)


def main(check):
    from . import run_1e as e
    path = Path(e.p.DEV_WORLDS[0]) if check else e.RESERVED[0]
    runs = [child("cold", path) for _ in range(3 if check else COLD)]
    result = dict(world=path.stem, cold={k: summary([r[k] for r in runs]) for k in runs[0]}, warm=child("warm", path),
                  memory={m: child("memory", path, m) for m in ("original", "frozen")},
                  machine=dict(cpu=subprocess.check_output(["sysctl", "-n", "machdep.cpu.brand_string"], text=True).strip(),
                               platform=platform.platform(), python=sys.version))
    if check:
        print(json.dumps(result, indent=1))
    else:
        if (e.OUT / "cost.json").exists():
            raise FileExistsError(e.OUT / "cost.json")
        e.t.write_json(e.OUT / "cost.json", result)


if __name__ == "__main__":
    a = sys.argv[1:]
    if a and a[0] in ("cold", "warm", "memory"):
        print(json.dumps({"cold": cold, "warm": warm, "memory": memory}[a[0]](Path(a[1]), *a[2:])))
    else:
        main("--check" in a)
