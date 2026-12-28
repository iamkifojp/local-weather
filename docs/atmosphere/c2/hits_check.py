"""Look only, no marks. Why direct hits in Japan last so long, with many made-up colonies along the coast instead of three."""
import pickle, sys
import numpy as np
from tools.atmosphere import width_c2 as w
game = {k: v for k, v in pickle.load(open(w.fc.OUT/"actual_y0_19.pkl", "rb"))["paths"].items() if len(v) > 1}
real = w.real_paths()
coast = [(130.6, 31.6), (131.4, 31.9), (132.5, 33.), (133.5, 33.5), (134.7, 33.8), (135.8, 33.5), (136.9, 34.5), (137.7, 34.7), (138.9, 35.1), (139.7, 35.7), (140.8, 35.7), (141., 37.), (141.5, 39.), (130.4, 33.6), (132.4, 34.4), (135.5, 34.7)]
which = sys.argv[1]
if which == "coast":
    for tag, paths, years in (("game", game, 20), ("recorded", real, 30)):
        rows = []; storms = set()
        for k, r in paths.items():
            if not any(w.close(r, x, y, 6) for x, y in coast): continue
            for x, y in coast:
                h = w.hourly(r, k, x, y); n = int(h["d"].argmin())
                if (h["d"] < h["core"]).any():
                    m = min((int(h["hours"][n]*w.t.HOUR)-r[0]["tick"])//w.p.FIX, len(r)-1); q = r[m]
                    rows.append((int((h["wind"] >= 17.49).sum()), np.hypot(q["u"], q["v"]), h["w"][n], h["v"][n], w.own(k), n)); storms.add(k)
        z = np.array(rows)
        print(tag, "storms", len(storms), "per year", round(len(storms)/years, 2), "hits", len(z), "gale h 10/50/90", np.percentile(z[:, 0], [10, 50, 90]).round(), "speed", np.median(z[:, 1]).round(1), "width", np.median(z[:, 2]).round(2), "own", np.median(z[:, 4]).round(2), "wind", np.median(z[:, 3]).round())
        by = {}
        for q in rows: by.setdefault(round(q[4], 3), []).append(q[0])
        print("   one value per storm:", round(float(np.median([np.median(v) for v in by.values()])), 1), "h")
elif which == "six":
    for name, (x, y) in w.JAPAN.items():
        for k, r in game.items():
            if not w.close(r, x, y, 6): continue
            h = w.hourly(r, k, x, y); n = int(h["d"].argmin())
            if (h["d"] < h["core"]).any():
                m = min((int(h["hours"][n]*w.t.HOUR)-r[0]["tick"])//w.p.FIX, len(r)-1); q = r[m]
                print(name, k, "gale h", (h["wind"] >= 17.49).sum(), "speed", round(float(np.hypot(q["u"], q["v"])), 1), "wind", round(float(h["v"][n])), "own size", round(w.own(k), 2), "width", round(float(h["w"][n]), 2))
else:
    import csv
    city = w.c1.city.EVERY
    split = {r["city"]: r for r in csv.DictReader(open("docs/atmosphere/c1/split.csv"))}
    for r in csv.DictReader(open("docs/atmosphere/c2/cities-share.csv")):
        if float(r["gap"]) > 2:
            c = city[r["city"]]; mm = sum(c["rain"]); g = float(r["gap"])/100
            print(f"{r['city']:14s} lat {c['lat']:.0f} yearly {mm:.0f} mm, short by {100*g:.0f}% = {g*mm:.0f} mm; cold-half rain from fronts {100*float(split[r['city']]['front_share_cold_half']):.0f}%")
    for r in csv.DictReader(open("docs/atmosphere/c2/benchmarks.csv")):
        lat, mm = w.PLACES[r["place"]][1:3]; g = float(r["recorded_storms"])-float(r["game_storms"])
        if g > 2: print(f"{r['place']:14s} lat {lat} yearly {mm} mm, short by {g:.0f}% = {g/100*mm:.0f} mm")
