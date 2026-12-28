# SPDX-License-Identifier: GPL-3.0-or-later
"""3C-2 offline growth, decay and recovery. See docs/atmosphere/3c2-lifecycle.md."""
from dataclasses import dataclass, replace
import hashlib
from math import exp, isfinite, pi, sin, sqrt

import numpy as np

from . import calendar_3a2 as cal, run_3a as a, structure_3b as s, tracks_3a2 as t, trail_3b2 as tr
from .trades_3a2 import lower

clip = s._clip
REAL = 60/365.25


@dataclass(frozen=True)
class Rules:
    name: str
    sea: bool = False
    vent: bool = False
    land: bool = False
    post: bool = False
    warm: float = 20.  # Wind supported at 26 °C before moisture and shear, m/s.
    cool: float = 22.  # Sea temperature where support reaches zero, °C.
    width: float = 14.  # Shear scale, m/s. Larger is gentler.
    grow: float = 24.  # Hours to close most of the gap to the supported wind.
    cold: float = .0045  # Loss per hour per °C below 26 °C.
    tear: float = .008  # Loss per hour per 10 m/s of shear above 14 m/s.
    settle: float = 0.  # Loss per hour of wind above what the sea supports.
    top: float = 72.  # Wind supported at 32 °C, m/s.
    turn: float = 0.  # Daily rate of becoming a mid-latitude storm over cool sea poleward of 25°.
    north: float = 0.  # Wind a fully mid-latitude storm keeps over sea, m/s.
    spent: float = 0.  # Hours for mid-latitude support to fade once a storm has changed. 0 never fades.
    span: float = 0.  # Typical age in hours at which a storm has lost half its support. 0 never tires.
    vary: float = 0.  # Spread of that age between storms, in natural-log units.
    wane: float = 0.  # Extra loss per hour once fully tired.
    gust: float = 0.  # Daily weather added to seasonal shear, m/s.
    spin: float = 0.  # Latitude below which support fades toward the equator, degrees. 0 ignores latitude.
    curl: float = 1.  # Shape of that fade. Larger is weaker near the equator.
    peak: float = 0.  # Support bends over from 30 m/s below this and never passes it. 0 has no ceiling.
    carry: float = 0.  # How much longer-lived storms also last longer after the mid-latitude change.
    pole: float = 0.  # Extra poleward motion per degree beyond 17°, up to 3 m/s.
    spread: float = 1.  # Widens the difference between storms around the average.


CONTROL = Rules("control")
SINGLES = tuple(Rules(k, **{k: True}) for k in ("sea", "vent", "land", "post"))
FULL = Rules("full", True, True, True, True)


@dataclass(frozen=True)
class Clock:
    """Separate season, synoptic hours and elapsed wake time. Equal on generated worlds."""
    season0: int
    weather0: int
    wake0: int
    rate: float = 1.

    def at(self, h):
        return (self.season0+round(h*t.HOUR*self.rate), self.weather0+h*t.HOUR, self.wake0+h*t.HOUR)


def same(tick):
    return Clock(tick, tick, tick)


def environment(env, x, y, season, weather):
    e = env.sample(x, y, season)
    if season == weather:
        return e
    dp, fi, radius = env._low_context(x, y, weather)
    return replace(e, p_env_hpa=s.P_STD_HPA+e.p_sfc_rel_hpa+dp, front_interact=fi, disturb_radius_deg=radius)


def spell(seed, sid, h):
    """Passing weather a storm meets, about -2.4 to 2.4 with unit spread. Calm at birth, full after two days."""
    d = hashlib.blake2b(f"{int(seed)}|{sid}|spell".encode(), digest_size=12).digest()
    parts = (int.from_bytes(d[4*i:4*i+4], "big")/2**32 for i in range(3))
    return min(1., h/48)*sqrt(2/3)*sum(sin(2*pi*(h/p+x)) for p, x in zip((120, 192, 312), parts))


def lifespan(seed, sid, rules):
    """Age at which this storm has lost half its support."""
    d = hashlib.blake2b(f"{int(seed)}|{sid}|span".encode(), digest_size=8).digest()
    one, two = (int.from_bytes(d[4*i:4*i+4], "big")/2**32 for i in range(2))
    return rules.span*exp(rules.vary*sqrt(6)*(one+two-1))


def moist(q):
    return clip((q-.28)/.30, 0, 1)


def step(state, dry_h, e, lat, vigour, rules, dt=6, late=0., life=0.):
    """Return state, hours of land exposure and separate loss exponents."""
    land, sst, q, shear, v = e.land, e.sst_c, e.q_env, e.shear_ms, state.v_max
    wet = land < 1 and isfinite(sst)
    dry = clip((.70-q)/.45, 0, 1)
    phase = state.front_phase
    relief = .60 if e.front_interact > .25 and abs(lat) > 24 and wet and sst < 26 else 1.
    if rules.post:
        relief = min(relief, 1-.65*phase*moist(q))
    loss = dict(cold=0., shear=0., dry=0., age=0., land=0.)
    nxt = v
    if wet:
        k = .7+.6*dry if rules.vent else 1.
        potential = (rules.warm+(rules.top-rules.warm)*clip((sst-26)/6, 0, 1) if sst >= 26 else
                     rules.warm*clip((sst-rules.cool)/(26-rules.cool), 0, 1) if rules.sea else 0.)
        target = ((1+(vigour-1)*rules.spread)*potential*(.45+.55*clip((q-.15)/.70, 0, 1)**.7) /
                  (1+(max(0., shear-6)*k/rules.width)**2))
        if rules.peak and target > rules.peak-30:
            target = rules.peak-30*exp(-(target-rules.peak+30)/30)
        if rules.spin:
            target *= min(1., abs(lat)/rules.spin)**rules.curl
        hold = rules.spent*(life/rules.span)**(rules.carry/rules.vary) if rules.carry and life else rules.spent
        target = max(target, rules.north*phase*(exp(-late/hold) if hold else 1.))
        fresh = 1/(1+(state.age_h/life)**4) if life else 1.
        target *= fresh
        if target > v:
            nxt = v+(target-v)*(1-exp(-dt/rules.grow))*(1-land)
        else:
            loss["cold"] = rules.settle+rules.cold*max(0., 26-sst)*(relief if rules.post or sst < 26 else 1.)
            loss["shear"] = rules.tear*max(0., (shear-14)/10)*(.5+dry if rules.vent else 1.)*(relief if rules.post else 1.)
            if rules.north:
                loss["shear"] *= 1-phase
            loss["dry"] = .010*max(0., .55-q) if rules.vent else .006*max(0., .40-q)
            loss["age"] = rules.wane*(1-fresh)
            floor = target if rules.sea else 0.
            loss = {n: r*dt*(1-land) for n, r in loss.items()}
            nxt = floor+(v-floor)*exp(-sum(loss.values()))
    if land > 0:
        if rules.land:
            base = 13*moist(q)*exp(-dry_h/48)
            loss["land"] = (.095 if nxt > base else .02)*land*dt
            nxt = base+(nxt-base)*exp(-loss["land"]) if nxt > base else nxt*exp(-loss["land"])
        else:
            loss["land"] = .075*land*dt
            nxt *= exp(-loss["land"])
    nxt = max(0., v+clip(nxt-v, -2.*dt, 1.5*dt))
    dry_h = max(0., dry_h+dt*land-.5*dt*(1-land))
    old = s.step_state(state, e, lat, vigour, dt_h=dt)
    if rules.post:
        push = (.5*clip((shear-12)/15, 0, 1)*clip((abs(lat)-18)/10, 0, 1)*moist(q)
                if not isfinite(sst) or sst < 26 else 0.)
        if wet and sst < 26:
            push += rules.turn*clip((26-sst)/6, 0, 1)*clip((abs(lat)-25)/10, 0, 1)
        phase = clip(old.front_phase+dt/24*push, 0, 1)
    else:
        phase = old.front_phase
    fade = min(1., max(0., (336-old.age_h)/24))
    wind = nxt*fade
    cut = q < .28 and wind < 15 and phase < .25
    return replace(old, v_max=nxt, front_phase=phase, core_active=wind >= 10 and old.age_h < 336,
                   rain_active=not cut and wind >= 7.5 and old.age_h < 336), dry_h, loss


class Ledger:
    """Vector form of the frozen 576 h wake query."""
    def __init__(self):
        self.ids, self.index = [], {}
        self.rows = np.empty((0, 8))

    def add(self, sid, rows):
        out = []
        for r in rows:
            seg = tr.make_segment(sid, r["tick"], r["lon"], r["lat"], r["v_max"], r["r_outer"],
                                  r["land"], r["u"], r["v"])
            if seg:
                n = self.index.setdefault(sid, len(self.index))
                out.append((n, seg.tick, seg.lon, seg.lat, seg.dt0_c, seg.dq0, seg.w_sea_deg, seg.w_moist_deg))
        if out:
            self.rows = np.vstack([self.rows, np.array(out)])

    def prune(self, tick):
        if len(self.rows):
            self.rows = self.rows[self.rows[:, 1] >= tick-tr.LOOKBACK_H*t.HOUR]

    def wake(self, x, y, tick, sid):
        r = self.rows
        if not len(r):
            return 0., 0.
        age = (tick-r[:, 1])/t.HOUR
        r, age = (z[(age > 0) & (age <= tr.LOOKBACK_H) & (r[:, 0] != self.index.get(sid, -1)) &
                    (abs(y-r[:, 3]) <= 2.5*r[:, 7])] for z in (r, age))
        if not len(r):
            return 0., 0.
        d = np.degrees(a.displacement(x, np.full(len(r), y), r[:, 2], r[:, 3])[0])
        ids, where = np.unique(r[:, 0], return_inverse=True)
        out = []
        for amp, width, life, cap in ((4, 6, tr.TAU_SEA_H, tr.CAP_DT_C), (5, 7, tr.TAU_MOIST_H, tr.CAP_DQ)):
            val = np.where(d <= 2.5*r[:, width], r[:, amp]*np.exp(-.5*(d/r[:, width])**2)*np.exp(-age/life), 0)
            best = np.zeros(len(ids))
            np.maximum.at(best, where, val)
            out.append(min(float(best.sum()), cap))
        return tuple(out)


def integrate(env, sid, x, y, clock, band, rules, ledger=None):
    """Coupled path through hour 336, retaining rows after the active end."""
    cfg = tr.ARMS[3 if ledger is not None else 0]
    vig, old, dry_h, rows = s.storm_vigour(env.world_seed, sid), None, 0., []
    state, late, life = None, 0., lifespan(env.world_seed, sid, rules) if rules.span else 0.
    for h in range(0, 337, 6):
        season, weather, tick = clock.at(h)
        e = environment(env, x, y, season, weather)
        dt, dq = ledger.wake(x, y, tick, sid) if ledger is not None else (0., 0.)
        if state is None:
            state = s.StormState(14., s.initial_r_outer(env.world_seed, sid, e.disturb_radius_deg), 0., 0., True, True)
        e = tr.apply_trail_env(e, dt, dq, cfg)
        if rules.gust:
            e = replace(e, shear_ms=max(0., e.shear_ms+rules.gust*spell(env.world_seed, sid, h)))
        wind = state.v_max*min(1., max(0., (336-h)/24))
        flow = band.winds(x, y, season)
        we, wn = s.coupled_weights(y, wind)
        east, north = band.blend(lower("UV", y, *flow[:2]), flow[2:], we, wn)
        pu, pv = band.perturb(x, y, weather)
        du, dv = t.drift(y, s.coupled_drift_scale(state.r_outer))
        dv += np.sign(y)*min(3., rules.pole*max(0., abs(y)-17))
        u, v = t.relax(old, (east+pu+du, north+pv+dv), 6)
        reason = "limit" if h == 336 else "weak" if wind < 10 and h <= 312 else ""
        nxt, dry_h, loss = step(state, dry_h, e, y, vig, rules, late=late, life=life)
        late += 6*state.front_phase
        rows.append(dict(tick=tick, age=h, lon=x, lat=y, belt=env.surface.at(x, y, 0.)[0], u=u, v=v,
                         strength=wind/50, v_max=wind, r_outer=state.r_outer, front_phase=state.front_phase,
                         p_env=e.p_env_hpa, land=e.land, sea=e.sst_c, q_env=e.q_env, shear=e.shear_ms,
                         dt_wake=dt, dq_wake=dq, reason=reason, **{"loss_"+k: z for k, z in loss.items()}))
        state = nxt
        x, y, *old = t.move(x, y, u, v, 6*t.PHYSICAL)
    return rows


def matched(env, sid, path, rules):
    """Evolve wind on the shared control path without wakes."""
    vig, dry_h, out = s.storm_vigour(env.world_seed, sid), 0., []
    state = None
    for r in path:
        e = env.sample(r["lon"], r["lat"], r["tick"])
        if state is None:
            state = s.StormState(14., s.initial_r_outer(env.world_seed, sid, e.disturb_radius_deg), 0., 0., True, True)
        wind = state.v_max*min(1., max(0., (336-r["age"])/24))
        nxt, dry_h, loss = step(state, dry_h, e, r["lat"], vig, rules)
        out.append(dict(r, v_max=wind, strength=wind/50, r_outer=state.r_outer, front_phase=state.front_phase,
                        reason="limit" if r["age"] == 336 else "weak" if wind < 10 and r["age"] <= 312 else "",
                        **{"loss_"+k: z for k, z in loss.items()}))
        state = nxt
    return out


def meetings(paths, surface):
    """Frozen meeting rule for a birth cohort held fixed. Spacing never removes a birth."""
    start = {k: p[0]["tick"] for k, p in paths.items()}
    end = {k: p[-1]["tick"] for k, p in paths.items()}
    order = lambda k: (start[k], int(k))
    ids, contacts = sorted(paths, key=order), []
    for i, k in enumerate(ids):
        for q in ids[i+1:]:
            if start[q] >= end[k]:
                break
            first = (start[q]//t.HOUR+1)*t.HOUR
            for tick in range(first, min(end[k], end[q]), t.HOUR):
                one, two = cal.point(paths[k], tick, surface), cal.point(paths[q], tick, surface)
                if cal.close(one, two, 9):
                    loser, winner = (k, q) if (one["strength"], -int(k)) < (two["strength"], -int(q)) else (q, k)
                    contacts.append((tick, order(k), order(q), loser, winner))
                    break
    deaths = {}
    for year in range(-1, 3):
        ended = {}
        for tick, _, _, loser, winner in sorted(contacts):
            if any(abs(start[k]//t.YEAR-year) > 1 or k in ended for k in (loser, winner)):
                continue
            ended[loser] = tick, winner
        deaths.update((k, z) for k, z in ended.items() if start[k]//t.YEAR == year)
    return deaths


def cohort(env, births, band, rules, trail):
    """Fixed births {id: (lon, lat, tick)}. Iterate only meeting deaths and their wakes."""
    ids, deaths = sorted(births, key=lambda k: (births[k][2], int(k))), {}
    for n in range(1, 17):
        ledger, full = Ledger() if trail else None, {}
        for sid in ids:
            x, y, tick = births[sid]
            if trail:
                ledger.prune(tick)
            full[sid] = integrate(env, sid, x, y, same(tick), band, rules, ledger)
            if trail:
                act = cal.active(full[sid])
                stop = deaths.get(sid, (act[-1]["tick"],))[0]
                ledger.add(sid, [r for r in act if r["tick"] <= stop])
        new = meetings({k: cal.active(p) for k, p in full.items()}, env.surface)
        if not trail or new == deaths:
            return full, {k: cal.clipped(cal.active(p), new.get(k), env.surface) for k, p in full.items()}, n
        deaths = new
    raise RuntimeError("Meeting deaths did not settle")
