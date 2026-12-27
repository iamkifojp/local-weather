# SPDX-License-Identifier: GPL-3.0-or-later
"""Frozen calendar_3a2.settle extended through year 19 plus adjoining rolls."""
from collections import defaultdict
from . import calendar_3a2 as cal, tracks_3a2 as t

YEARS = 20


def settle(paths, surface):
    """Bound history exactly as the reference does, including prior rejected rolls."""
    by_year = defaultdict(list)
    start = {k: p[0]['tick'] for k, p in paths.items()}
    end = {k: p[-1]['tick'] for k, p in paths.items()}
    def order(k):
        return start[k], int(k)
    for k in sorted(paths, key=order):
        by_year[start[k]//t.YEAR].append(k)
    kept, blocked = defaultdict(list), {}
    for year in range(-1, YEARS + 1):
        living = list(by_year[year-1])
        for k in by_year[year]:
            living = [s for s in living if end[s] > start[k]]
            blocker = next((s for s in living if cal.close(cal.point(paths[s], start[k], surface),
                                                       paths[k][0], 13.5)), None)
            if blocker:
                blocked[k] = blocker
            else:
                living.append(k)
                kept[year].append(k)

    # Collect first contacts once. Resolve independently for each three-year window.
    contacts = []
    ids = sorted(sum(kept.values(), []), key=order)
    for i, k in enumerate(ids):
        for s in ids[i+1:]:
            if start[s] >= end[k]:
                break
            first = (start[s]//t.HOUR+1)*t.HOUR
            for tick in range(first, min(end[k], end[s]), t.HOUR):
                r, q = cal.point(paths[k], tick, surface), cal.point(paths[s], tick, surface)
                if cal.close(r, q, 9):
                    loser, winner = (k, s) if (r['strength'], -int(k)) < (q['strength'], -int(s)) else (s, k)
                    contacts.append((tick, order(k), order(s), loser, winner))
                    break
    deaths = {}
    for year in range(-1, YEARS):
        ended = {}
        for tick, _, _, loser, winner in sorted(contacts):
            if any(abs(start[k]//t.YEAR-year) > 1 or k in ended for k in (loser, winner)):
                continue
            ended[loser] = tick, winner
        deaths.update((k, ended[k]) for k in kept[year] if k in ended)
    return blocked, deaths
