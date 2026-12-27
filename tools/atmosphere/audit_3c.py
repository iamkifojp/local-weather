# SPDX-License-Identifier: GPL-3.0-or-later
"""Check saved development overlap, ID coverage and access order without rescoring."""
import csv
from .run_3c import a, b, DOC, load, t, OWN, ARMS, WORLDS


def audit():
    with (a.DOC/"3b2-review/coupled.csv").open() as f:
        base={r["world"]:r for r in csv.DictReader(f)}
    checks=[]
    for name in [*WORLDS,"Earth"]:
        data=load(name)
        paths=data["tracks"]
        if name=="Earth":
            for arm in ARMS:
                assert paths[arm].keys()==data["obs"].keys()
                for sid,rows in paths[arm].items():
                    start=data["obs"][sid][0]
                    assert rows[0]["tick"]==start["tick"] and t.distance(rows[0],start)<1e-6
            continue
        # Reassemble crossing-year survivors and exercise a reverse-order read.
        old=base[name]
        tracks={sid:rows for sid,rows in paths["both"].items()
                if rows[0]["tick"]<3*t.YEAR and rows[-1]["tick"]>0}
        items=[b._inspect_coupled(name,OWN,sid,rows,{}) for sid,rows in reversed(tracks.items())]
        pooled=b._turn_summary(items,OWN)[0]
        values=dict(settled_n=len(items),five_days=pooled["five_days"],fraction=pooled["fraction"],
                    spread=pooled["spread"],peak_speed=max(i["peak_speed"] for i in items))
        error=max(abs(float(old[k])-v) for k,v in values.items())
        checks.append(dict(world=name,**values,max_difference=error))
    b._save_csv("overlap",checks,DOC)
    assert all(c["max_difference"]<1e-8 for c in checks),checks


if __name__=="__main__":
    audit()
