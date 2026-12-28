# SPDX-License-Identifier: GPL-3.0-or-later
"""Trial C2a: storm winds as wide as recorded ones, each storm with its own size. Tracks and strengths do not move. See docs/atmosphere/c2-storm-width.md.

test     made-up storms only
look     what was seen before registering: real storms through the rain rule, and the pressure fit
run      saved storms and odd recorded years, once
"""
import csv
from functools import lru_cache
import hashlib
import pickle
from statistics import NormalDist
import sys

import numpy as np

from . import births_3e as b, forecast_3d1 as fc, passage_3d2 as p, rain_c1 as c1, run_3a as a, structure_3b as s, tracks_3a2 as t

DOC = a.Path("docs/atmosphere/c2")
OUT = a.Path(".local/atmosphere/c2")
KM = 111.2
# ln(radius of wind T) = A + B V + C L + (P + Q V) ln(v/T), with V=(v-40)/20 and L=(|lat|-20)/10. IBTrACS, even years 2004-2018.
A, B, C, P, Q = -1.25, -.672, .216, 2.178, .078
VARY = .395            # Lasting difference between storms in ln(size), from the same fit.
EDGE = 12.             # Winds fade to nothing around where the curve falls to this speed.
SCALE = .77            # Set so that recorded storms give Taiwan and Puerto Rico their measured share of yearly rain.
PLACES = dict(Taiwan=(121.2, 23.8, 2500, 20, 35), Luzon=(121.5, 17.5, 2000, 30, 45), Hainan=(109.8, 19.2, 1700, 30, 40), HongKong=(114.2, 22.3, 2400, 20, 30),
              EastKyushu=(131.4, 31.9, 2600, 12, 20), PuertoRico=(-66.4, 18.2, 1700, 9, 25), PortHedland=(118.6, -20.3, 315, 35, 50),
              BajaSur=(-110., 23.2, 250, 35, 50), GulfCoast=(-90., 30., 1600, 6, 10))   # lon, lat, yearly mm, measured share % low and high


def own(sid):
    """This storm's lasting size against a middle one."""
    h = int.from_bytes(hashlib.blake2b(f"{sid}|width".encode(), digest_size=8).digest(), "big")
    return float(np.exp(VARY*NormalDist().inv_cdf((h+.5)/2**64)))


def width(sid, r_outer, lat):
    """Own size, times growth toward the poles, times how the 3B size has grown against its usual value there."""
    lat = np.abs(lat)
    return own(sid)*np.exp(C*(lat-20)/10)*r_outer/(4.72+.018*np.maximum(0, lat-12))


def reach(v, w, speed):
    """Distance in degrees at which the wind has fallen to this speed. Zero where it never gets that strong."""
    v = np.asarray(v, float)
    V = (np.clip(v, 15, 85)-40)/20
    out = np.exp(A+B*V+(P+Q*V)*np.log(np.maximum(v, 1e-6)/speed))*w
    return np.where(v >= speed, out, 0.)


def shape(v, w):
    """Radius of strongest wind and outer edge."""
    v = np.asarray(v, float)
    V = (np.clip(v, 15, 85)-40)/20
    peak = np.maximum(.10, np.exp(A+B*V)*w)
    return peak, np.maximum(reach(v, w, EDGE), 1.5*np.maximum(peak, w))


def wind(d, v, w):
    d, v = np.asarray(d, float), np.asarray(v, float)
    V = (np.clip(v, 15, 85)-40)/20
    peak, edge = shape(v, w)
    d = np.maximum(d, 1e-9)
    out = np.where(d < peak, v*d/peak, v*(peak/d)**(1/(P+Q*V)))
    return out*np.where(d <= .75*edge, 1, np.where(d >= edge, 0, .5*(1+np.cos(np.pi*(d-.75*edge)/(.25*edge)))))


def drop(v, w, lat, air=None):
    """Central pressure drop in hPa from the balance of wind and pressure. The surface-to-aloft wind ratio is fitted on even years."""
    air = air or min(1., max(.8, .87+.0035*(v-38)))
    edge = shape(v, w)[1]
    r = (s._GL_X+1)/2*edge
    q = wind(r, v, w)/air
    f = 2*s.OMEGA*abs(np.sin(np.radians(lat)))
    return float(((s.RHO_AIR*(q*q/(r*KM*1000)+f*q))*s._GL_W).sum()*edge/2*KM*1000/100)


@lru_cache(None)
def _table():
    v = np.linspace(0, 100, 201)
    return np.array([drop(q, 1., 20.) for q in v]), v


def rain(d, v, w, lat, q, own_size, fast=False):
    """Mean rain in real mm/h. As C1, with the pattern stretched by the new width."""
    if v < 7.5 or (q < .28 and v < 15):
        return 0.
    dp, vs = _table()
    felt = np.interp(drop(v, w, lat), dp, vs)
    u = 1+(felt/.514444-35)/33
    mid, top = max(0., -1.1+3.96*u), max(0., -1.6+4.8*u)
    peak, fade = max(10., 64-13*u), max(40., 150-16*u)
    far = own_size/np.exp(VARY**2)        # Averages over all storms already hold wide and narrow ones.
    if d >= 4.5*far:
        return 0.
    km = d*KM/far
    r = mid+(top-mid)*km/peak if km <= peak else top*np.exp(-(km-peak)/fade)
    return float(r*25.4/24*min(1., (1-d/(4.5*far))/.25)*(.4+.75*q))


def hourly(rows, sid, lon, lat, clock=c1.CLOCK):
    """Hours, distance, wind, core reach, gale reach and game rain at a place."""
    track = p.Track(rows)
    hours = np.arange(-(-track.start//t.HOUR), (track.end-1)//t.HOUR+1)
    d, _ = track.zones(hours*t.HOUR, lon, lat)
    i, left = np.divmod(hours*t.HOUR-track.start, p.FIX)
    k = np.minimum(i+1, len(track.x)-1)
    st = track.state[i]+(left/p.FIX)[:, None]*(track.state[k]-track.state[i])
    w = width(sid, st[:, 1], lat)
    mm = np.zeros(len(hours))
    for n in np.flatnonzero(d < 12):
        mm[n] = rain(float(d[n]), float(st[n, 0]), float(w[n]), lat, float(st[n, 4]), own(sid))
    return dict(hours=hours, d=d, wind=wind(d, st[:, 0], w), v=st[:, 0], core=reach(st[:, 0], w, 25.72), gale=reach(st[:, 0], w, 17.49), mm=mm*clock*SCALE*c1.luck(sid), w=w)


def close(rows, lon, lat, limit=12):
    return p.away(np.array([r["lon"] for r in rows]), np.array([r["lat"] for r in rows]), lon, lat).min() < limit


def real_paths():
    """Recorded storms 1990-2019 in the same form. Size grows as in the model, air is taken as moist."""
    out = {}
    for sid, rows in b.old.observed().items():
        good = [r for r in rows if r["kt"]]
        if len(good) < 2:
            continue
        x = []
        for r in rows:
            kt = float(r["kt"]) if r["kt"] else (x[-1]["v_max"]/.514444 if x else 25.)
            x.append(dict(tick=rows[0]["tick"]+len(x)*p.FIX, lon=r["lon"], lat=r["lat"], v_max=kt*.514444, r_outer=4.72+.018*max(0, abs(r["lat"])-12), front_phase=0., land=0., q_env=.8, year=r["year"]))
        for q, n in zip(x, x[1:]+[None]):
            arc, ang = (0., 0.) if n is None else (float(z[0]) for z in p.cal.a.displacement(*(np.array([z]) for z in (q["lon"], q["lat"], n["lon"], n["lat"]))))
            speed = np.degrees(arc)/(6*t.PHYSICAL)
            q.update(u=speed*np.cos(ang), v=speed*np.sin(ang))
        out[sid] = x
    return out


def shares(paths, years):
    out = {}
    for name, (lon, lat, mm, lo, hi) in PLACES.items():
        each = [hourly(r, k, lon, lat)["mm"].sum() for k, r in paths.items() if close(r, lon, lat)]
        z = sum(each)/years/mm
        out[name] = dict(storms_per_year=sum(q > 20 for q in each)/years, storm_mm_per_year=z*mm, share_pct=100*z/(1+z), measured_low=lo, measured_high=hi)
    return out


def observations():
    out = []
    with next((a.REF/"ibtracs").glob("*.csv")).open() as g:
        for r in list(csv.reader(g))[2:]:
            if r[13].strip() != "main" or r[7].strip() != "TS" or not "2004" <= r[6][:4] <= "2019" or r[6][11:13] not in ("00", "06", "12", "18") or not r[23].strip():
                continue
            got = []
            for i in (26, 30):
                q = [float(x) for x in r[i:i+4] if x.strip()]
                got.append(np.mean(q)*1.852/KM if len(q) == 4 and max(q) > 0 else np.nan)
            out.append((int(r[6][:4]), float(r[23])*.514444, abs(float(r[8])), *got, float(r[24]) if r[24].strip() else np.nan))
    return np.array(out)


def test():
    assert abs(float(reach(38., 1., 17.49))-1.65) < .02 and reach(15., 1., 17.49) == 0
    for v in (20., 40., 65.):
        e = shape(v, 1.)[1]
        assert wind(shape(v, 1.)[0], v, 1.) <= v+1e-9 and wind(e, v, 1.) == 0
        if v > 26:
            assert abs(wind(reach(v, 1., 25.72), v, 1.)-25.72) < .01
    d = [drop(v, 1., 20.) for v in (20, 40, 60)]
    assert d == sorted(d) and drop(40, 1.6, 20.) > drop(40, .7, 20.)
    z = np.log([own(i) for i in range(4000)])
    assert abs(z.mean()) < .03 and abs(z.std()-VARY) < .02
    print("tests passed", np.round(d))


def look():
    o = observations()
    even = o[(o[:, 0] % 2 == 0) & np.isfinite(o[:, 3]) & np.isfinite(o[:, 5]) & (o[:, 1] > 20)][::7]
    need = 1010-even[:, 5]
    for air in (None, .8, .85, .9):
        got = np.array([drop(v, r34/float(reach(v, 1., 17.49)), lat, air) for _, v, lat, r34, _, _ in even])
        print("air", air, "median error", np.median(got-need).round(1), [np.median((got-need)[(even[:, 1] >= lo) & (even[:, 1] < hi)]).round(1) for lo, hi in ((20, 33), (33, 50), (50, 90))])
    r = real_paths()
    print("real storms", len(r))
    for k, q in shares(r, 30).items():
        print(k, {x: round(y, 1) for x, y in q.items()})


CLASSES = (26, 33), (33, 43), (43, 55), (55, 90)
JAPAN = dict(Tokyo=(139.7, 35.7), Numazu=(138.9, 35.1), Kagoshima=(130.6, 31.6))


def run():
    assert not (DOC/"marks.csv").exists(), "scored once already"
    DOC.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        game = {k: v for k, v in pickle.load(g)["paths"].items() if len(v) > 1}
    real = real_paths()
    marks, widths, felt = [], [], []
    def mark(name, value, ok):
        marks.append(dict(mark=name, value=value, passed=bool(ok)))
    o = observations()
    o = o[o[:, 0] % 2 == 1]
    z = np.array([(r["v_max"], abs(r["lat"]), float(width(k, r["r_outer"], r["lat"]))) for k, v in game.items() for r in v if r["v_max"] >= 26])
    ours = np.c_[z[:, 0], reach(z[:, 0], z[:, 2], 17.49), reach(z[:, 0], z[:, 2], 25.72), [1010-drop(v, w, y) for v, y, w in z]]
    for lo, hi in CLASSES:
        g, r = ours[(ours[:, 0] >= lo) & (ours[:, 0] < hi)], o[(o[:, 1] >= lo) & (o[:, 1] < hi)]
        for name, i, j in (("gales", 1, 3), ("50 kt", 2, 4), ("centre hPa", 3, 5)):
            q, k = np.percentile(g[:, i], [10, 50, 90]), np.nanpercentile(r[:, j], [10, 50, 90])
            widths.append(dict(wind=f"{lo}-{hi}", what=name, game_low=q[0], game_middle=q[1], game_high=q[2], real_low=k[0], real_middle=k[1], real_high=k[2]))
            if i < 3:
                mark(f"{name} middle reach within 20%, {lo}-{hi} m/s", f"{q[1]:.2f} vs {k[1]:.2f}", abs(q[1]/k[1]-1) <= .2)
            else:
                mark(f"central pressure within 8 hPa, {lo}-{hi} m/s", f"{q[1]:.0f} vs {k[1]:.0f}", abs(q[1]-k[1]) <= 8)
            if (lo, i) == (33, 1):
                mark("gale reach varies as much as recorded, 33-43 m/s, within 30%", f"{q[2]/q[0]:.2f} vs {k[2]/k[0]:.2f}", abs(q[2]/q[0]/(k[2]/k[0])-1) <= .3)
    pool = dict(game=[], real=[])
    for name, (lon, lat) in (JAPAN | dict(Naha=(127.7, 26.2), Taiwan=(121.5, 24.))).items():
        for tag, paths, years in (("game", game, 20), ("real", real, 30)):
            hits, blown = [], 0
            for k, r in paths.items():
                if not close(r, lon, lat, 6):
                    continue
                h = hourly(r, k, lon, lat)
                blown += (h["wind"] >= 17.49).any()
                if (h["d"] < h["core"]).any():
                    hits.append([(h["wind"] >= 17.49).sum(), (h["d"] < h["core"]).sum(), (h["mm"] >= 1).sum(), (h["mm"] > 0).sum()])
            if name in JAPAN:
                pool[tag] += hits
            mid = np.median(hits, 0) if hits else [np.nan]*4
            felt.append(dict(place=name, storms=tag, direct_hits_per_year=len(hits)/years, gale_visits_per_year=blown/years, gale_h=mid[0], core_h=mid[1], rain_1mm_h=mid[2], any_rain_h=mid[3]))
    mid = np.median(pool["game"], 0) if pool["game"] else [np.nan]*4
    mark("a direct hit in Japan brings 8-18 h of gales", f"{mid[0]:.0f} h over {len(pool['game'])} hits (recorded storms {np.median(pool['real'], 0)[0]:.0f} h over {len(pool['real'])})", 8 <= mid[0] <= 18)
    table = []
    mine, theirs = shares(game, 20), shares(real, 30)
    for k in PLACES:
        table.append(dict(place=k, measured_low=PLACES[k][3], measured_high=PLACES[k][4], recorded_storms=theirs[k]["share_pct"], game_storms=mine[k]["share_pct"],
                          recorded_per_year=theirs[k]["storms_per_year"], game_per_year=mine[k]["storms_per_year"]))
    city = c1.city.EVERY
    keep = dict(PLACES)
    PLACES.clear()
    PLACES.update({k: (c["lon"], c["lat"], sum(c["rain"]), 0, 0) for k, c in city.items()})
    mine, theirs = shares(game, 20), shares(real, 30)
    PLACES.clear()
    PLACES.update(keep)
    towns = [dict(city=k, recorded_storms=theirs[k]["share_pct"], game_storms=mine[k]["share_pct"], gap=theirs[k]["share_pct"]-mine[k]["share_pct"]) for k in city]
    home, p.DOC = p.DOC, DOC
    for name, rows in (("widths", widths), ("felt", felt), ("benchmarks", table), ("cities-share", towns), ("marks", marks)):
        p.write(name, rows)
        print("==", name, (DOC/f"{name}.csv").read_text(), sep="\n")
    p.DOC = home
    # The C1 marks again, with the new width and scale.
    def storm_rain(rows, lon, lat, sid=None, clock=c1.CLOCK):
        h = hourly(rows, sid, lon, lat, clock)
        n = int(h["d"].argmin())
        return h["hours"], h["mm"], float(h["d"][n]), 1010-drop(float(h["v"][n]), float(h["w"][n]), lat)
    c1.storm_rain, c1.DOC = storm_rain, DOC/"rain"
    first = c1.old.OUT.parent/"c1/rain.pkl"
    first.rename(OUT/"c1-first.pkl")
    c1.run()
    first.rename(OUT/"rain.pkl")
    (OUT/"c1-first.pkl").rename(first)


if __name__ == "__main__":
    dict(test=test, look=look, run=run)[sys.argv[1]]()
