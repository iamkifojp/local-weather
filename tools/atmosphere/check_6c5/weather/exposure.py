# SPDX-License-Identifier: GPL-3.0-or-later
"""Attribute local speed, then compare track proximity on the two calendars."""
import csv
import json
from collections import defaultdict
from datetime import datetime
import numpy as np

from .score import OUT, ROOT, read

DEST = OUT / "exposure"
CITIES = ("Numazu", "Miami", "Darwin")
SOURCE = ROOT.parent / "6c1"
YEAR = 1440


def tracks():
    game, observed = defaultdict(list), defaultdict(list)
    for r in read(OUT / "bands/27-0.csv"):
        h = int(r["tick"]) / 2500
        if h < 10 * YEAR + 6:
            game[r["id"]].append((h, float(r["lat"]), float(r["lon"])))
    with next((ROOT.parent / "reference/ibtracs").glob("*.csv")).open() as f:
        reader = csv.reader(f)
        next(reader)
        next(reader)
        for r in reader:
            if not "2009" <= r[6][:4] <= "2020" or r[13].strip() != "main" or r[6][11:] not in ("00:00:00","06:00:00","12:00:00","18:00:00"):
                continue
            if r[7].strip() != "TS" and r[0] not in observed:
                continue
            h = (datetime.fromisoformat(r[6]) - datetime(2010,1,1)).total_seconds() / 3600
            observed[r[0]].append((h, float(r[8]), float(r[9])))
    return game, observed


def proximity(paths, lat, lon, n):
    # Same six-hour sampling for both sources. Interpolate only across intact steps.
    closest = np.full(n, np.inf)
    minima = []
    y = np.radians(lat)
    for fixes in paths.values():
        t, a, b = np.array(fixes).T
        if t[-1] < 0 or t[0] >= n or a.min() > lat + 10 or a.max() < lat - 10:
            continue
        h = np.arange(max(0, int(np.ceil(t[0]))), min(n, int(np.floor(t[-1]))+1))
        right = np.searchsorted(t, h)
        h = h[(t[right] == h) | (t[right] - t[np.maximum(0, right-1)] <= 6.00001)]
        if not len(h):
            continue
        p = np.interp(h, t, np.radians(a))
        q = np.interp(h, t, np.unwrap(np.radians(b)))
        d = 2 * 6371 * np.arcsin(np.sqrt(np.clip(np.sin((p-y)/2)**2 +
            np.cos(p)*np.cos(y)*np.sin((q-np.radians(lon))/2)**2, 0, 1)))
        closest[h] = np.minimum(closest[h], d)
        minima.append(d.min())
    return closest, np.array(minima)


def p95(x):
    return np.sort(x)[int(.95 * len(x))] if len(x) else None


def save(name, rows):
    with (DEST / name).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0].keys(), lineterminator="\n")
        writer.writeheader()
        for row in rows:
            writer.writerow({k: round(float(v), 4) if isinstance(v, (float, np.floating)) else v for k,v in row.items()})


def matched_hours(city, model, reference):
    # Give each model distance band its observed fraction of hours. This is a
    # descriptive sensitivity calculation, not an adjustment to storm strength.
    obs_distance, obs = reference
    sim_distance, sim = model
    obs_band = np.digitize(obs_distance, [250, 500, 1000], right=True)
    sim_band = np.digitize(sim_distance, [250, 500, 1000], right=True)
    weights = np.zeros(len(sim))
    for band in range(4):
        ix = sim_band == band
        if not ix.any():
            raise ValueError(f"{city} lacks a comparable distance band")
        weights[ix] = np.mean(obs_band == band) / ix.sum()
    ordered = np.argsort(sim)
    p = sim[ordered[np.searchsorted(np.cumsum(weights[ordered]), .95)]]
    return dict(city=city, model_p95=p95(sim), matched_p95=p, reference_p95=p95(obs),
                model_mean=sim.mean(), matched_mean=weights @ sim, reference_mean=obs.mean())


def main():
    refs = {r["city"]: r for r in read(SOURCE / "cities_summary.csv")}
    baseline = {r["tile"]: r for r in read(OUT / "bands/cities.csv") if r["arm"] == "27-shared"}
    replay = {r["tile"]: r for r in read(DEST / "replay.csv")}
    game, observed = tracks()
    layers, events, summary, nearby, seasons = [], [], [], [], []
    matched = []
    for city in CITIES:
        ref = refs[city]
        tile = ref["tile"]
        if baseline[tile] != replay[tile]:
            raise ValueError(f"Changed input or baseline at {city}")
        rows = list(read(DEST / f"{tile}.csv"))
        def column(k):
            return np.array([float(r[k]) for r in rows])
        if not np.array_equal(column("hour"), np.arange(10 * YEAR)):
            raise ValueError("Incomplete time axis")
        final, storm, under = map(column, ("final","storm","under_cloud"))
        inside = column("in_typhoon") > 0
        wins = storm > under
        strong = (storm >= 5) & (under < 5)
        top = final >= p95(final)
        ids = np.array([r["id"] for r in rows])
        actual = json.loads((SOURCE / f"cities/{city.lower()}.json").read_text())["hourly"]
        era = np.array(actual["wind_speed_10m"], float)
        if not np.array_equal(np.array(actual["time"], dtype="datetime64[h]"),
                              np.arange("2010-01-01", "2020-01-01", dtype="datetime64[h]")) or not np.isfinite(era).all():
            raise ValueError("Incomplete ERA5 record")
        for name, values in [("ERA5",era), *[(k,column(k)) for k in
            ("seasonal","systems","regional","everyday","under_cloud","final","resolved")],
            ("outside",final[~inside]), ("inside",final[inside]), ("winning",storm[wins])]:
            layers.append(dict(city=city, layer=name, hours=len(values), mean_ms=values.mean(),
                p95_ms=p95(values), max_ms=values.max(), strong_pct=100*np.mean(values>=5),
                gale_hours=int(sum(values>=17.5))))
        city_events = []
        for sid in np.unique(ids[inside]):
            take = ids == sid
            indices = np.flatnonzero(take)
            city_events.append(dict(city=city, id=sid, first_hour=indices[0], last_hour=indices[-1],
                contact_h=take.sum(), wind_h=(take & (storm>0)).sum(), dominant_h=(take & wins).sum(),
                gale_h=(take & (storm>=17.5)).sum(), peak_storm_ms=storm[take].max(),
                closest_contact_km=111.2*min(float(rows[i]["distance_deg"]) for i in indices)))
        events.extend(city_events)
        summary.append(dict(city=city, contacts=len(city_events), wind_events=sum(e["wind_h"]>0 for e in city_events),
            gale_events=sum(e["gale_h"]>0 for e in city_events), contact_h=inside.sum(),
            median_contact_h=np.median([e["contact_h"] for e in city_events]), storm_wind_h=(storm>0).sum(),
            dominant_h=wins.sum(), gale_h=(storm>=17.5).sum(), peak_storm_ms=storm.max(),
            strong_h=(final>=5).sum(), added_strong_h=strong.sum(), top_h=top.sum(), top_storm_h=(top & wins).sum(),
            mean_lift_ms=np.maximum(0, storm-under).mean(), eye_changes=(column("resolved")!=final).sum()))
        samples = {}
        for source, paths, speed in (("model",game,final),("ERA5",observed,era)):
            distance, minima = proximity(paths, float(ref["tile_lat"]), float(ref["tile_lon"]), len(speed))
            samples[source] = distance, speed
            for radius in (250,500,1000):
                near = distance <= radius
                nearby.append(dict(city=city,source=source,radius_km=radius,tracks=int(sum(minima<=radius)),
                    hours=near.sum(),time_pct=100*near.mean(),inside_p95=p95(speed[near]),
                    outside_p95=p95(speed[~near]),outside_mean=speed[~near].mean()))
        matched.append(matched_hours(city, samples["model"], samples["ERA5"]))
        month = np.array(actual["time"],dtype="datetime64[M]").astype(int)%12
        season = ((np.arange(len(final))/24 + 2.5) % 60)//15
        for k, label in enumerate(("MAM","JJA","SON","DJF")):
            ix = season == k
            seasons.append(dict(city=city, season=label, era_mean=era[((month-2)%12)//3==k].mean(),
                seasonal=column("seasonal")[ix].mean(), everyday=column("everyday")[ix].mean(),
                final=final[ix].mean(),dominant_h=wins[ix].sum()))
    for name, data in (("layers", layers),("events",events),("summary",summary),("nearby",nearby),("seasons",seasons),("matched",matched)):
        save(name + ".csv", data)


if __name__ == "__main__":
    main()
