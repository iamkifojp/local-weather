"""Look only, no marks. How much rain fronts and lows already bring, and today's yearly split against setting a typhoon share aside."""
import csv, pickle
import numpy as np
from tools.atmosphere import rain_c1 as c
o, city, p, t = c.old, c.city, c.p, c.t
Y, H, MOST = 20, 1440, .6
paths = {k: v for k, v in pickle.load(open(c.fc.OUT/"actual_y0_19.pkl", "rb"))["paths"].items() if len(v) > 1}
rows_out = []
for name, q in city.EVERY.items():
    R = list(csv.DictReader(open(city.OUT/f"{name}.csv")))
    f = lambda k: np.array([float(r[k]) for r in R])
    mm, season = f("mm"), f("season")
    front = np.array([r["cause"] == "front" for r in R]); lows = f("belt_lows") >= np.maximum(f("frontal_lift"), f("combined_lift")*.5)
    cold = season < 0
    wind = np.hypot(f("pass_sfc_u"), f("pass_sfc_v")); low = f("pass_p_sfc")
    budgets = f("year_budget")[::H][np.arange(Y) % 3]
    base = mm.reshape(3, H)[np.arange(Y) % 3].ravel()
    raw = np.zeros(Y*H)
    for sid, tr in paths.items():
        x, y = (np.array([r[k] for r in tr]) for k in ("lon", "lat"))
        if p.away(x, y, q["lon"], q["lat"]).min() > 1.45*11.5+6*30*t.PHYSICAL: continue
        h, z, _, _ = c.storm_rain(tr, q["lon"], q["lat"], sid)
        ok = (h >= 0) & (h < Y*H); np.maximum.at(raw, h[ok], z[ok])
    storm_year = raw.reshape(Y, H).sum(1)
    _, now = o.add(base, budgets, [(np.arange(Y*H), raw, 0)])
    share = min(MOST, storm_year.mean()/budgets.mean())
    fit = share*budgets.mean()/max(storm_year.mean(), 1e-9) if storm_year.any() else 1
    aside = np.maximum(base*(1-share), raw*fit)
    a, b = now.reshape(Y, H).sum(1), aside.reshape(Y, H).sum(1)
    rows_out.append(dict(city=name, lat=q["lat"], front_share=mm[front].sum()/mm.sum(), front_share_cold_half=mm[front&cold].sum()/max(mm[cold].sum(), 1e-9), light_lows_share=mm[lows & ~front].sum()/mm.sum(),
        strongest_low_hpa=low.min(), strongest_low_wind=wind.max(), set_aside=share,
        now_mean=a.mean(), now_min=a.min(), now_max=a.max(), aside_mean=b.mean(), aside_min=b.min(), aside_max=b.max(),
        quiet_years=int((storm_year == 0).sum())))
with open(c.DOC/"split.csv", "w", newline="") as g:
    w = csv.DictWriter(g, rows_out[0], lineterminator="\n"); w.writeheader(); w.writerows({k: round(v, 3) if isinstance(v, float) else v for k, v in r.items()} for r in rows_out)
for r in rows_out: print(" ".join(f"{k}={v:.2f}" if isinstance(v, float) else f"{k}={v}" for k, v in r.items()))
