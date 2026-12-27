# SPDX-License-Identifier: GPL-3.0-or-later
"""Aggregate structure, observational coverage and matched effects from saved scores."""
import csv
from collections import defaultdict
from PIL import Image, ImageDraw
from .render_2a import _font
from .score_3c import DOC, OUT, med, mean, b, NAMES, np


def read(name):
    with (OUT/(name+".csv")).open() as f:
        yield from csv.DictReader(f)


def groups(name,keys):
    buckets=defaultdict(list)
    for row in read(name):
        buckets[tuple(row[k] for k in keys)].append(row)
    for k,v in sorted(buckets.items()):
        yield dict(zip(keys,k)),v


def report():
    structure=[]
    for key,rows in groups("stages",("world","arm","basin","stage")):
        structure.append(dict(**key,n=len(rows),**{k:med([float(r[k]) for r in rows]) for k in
                         ("age","v_max","dp","eye","rmw","gale","destructive","r_outer","rain","p")}))
    b._save_csv("structure",structure,DOC)
    cover=[]
    for key,rows in groups("coverage",("basin",)):
        counts={k:sum(int(r[k]) for r in rows) for k in ("fixes","wind","pressure","radii")}
        cover.append(dict(**key,storms=len(rows),**counts,possible_radii=12*counts["fixes"],
                          median_peak_ms=med([float(r["peak_ms"]) for r in rows if r["peak_ms"]])))
    b._save_csv("coverage",cover,DOC)
    effects=[]
    for key,rows in groups("effects",("world",)):
        effects.append(dict(**key,n=len(rows),removed=sum(r["kept"]=="False" for r in rows),
                       **{k:mean([float(r[k]) for r in rows if r[k]]) for k in
                          ("seasonal_h","water_h","coupled_h","age_h","steering_gap","matched_dv")}))
    b._save_csv("effects",effects,DOC)
    cases=[]
    for world in NAMES:
        groups_by_area=defaultdict(list)
        for r in read("storms"):
            if r["world"]==world and r["arm"]!="1.1":
                groups_by_area[r["basin"]].append(r)
        img=Image.new("RGB",(1200,76+230*((len(groups_by_area)+2)//3)),"white")
        d=ImageDraw.Draw(img,"RGBA")
        d.text((24,10),world+"    /    Peak outer radius (degrees) vs peak wind (m/s)",font=_font(20),fill="#193749")
        d.text((24,41),"Teal  none     Orange  both     Rules at 4.8 degrees and 38 m/s     Peaks may occur at different times",font=_font(15),fill="#30495c")
        for i,(name,rows) in enumerate(sorted(groups_by_area.items())):
            x,y=48+400*(i%3),260+230*(i//3)
            d.text((x,y-188),name,font=_font(16),fill="#16344b")
            for n in (0,4,8,12):
                d.text((x-25,y-13*n-6),str(n),font=_font(12),fill="#385669")
                d.line((x,y-n*13,x+320,y-n*13),fill="#dde5e8")
            for n in (0,20,40,60,80):
                d.text((x+n*4-6,y+5),str(n),font=_font(12),fill="#385669")
            d.line((x+152,y,x+152,y-156),fill="#748b99")
            d.line((x,y-62,x+320,y-62),fill="#748b99")
            for r in rows:
                u=x+float(r["peak"])*4
                v=y-float(r["radius"])*13
                d.ellipse((u-2,v-2,u+2,v+2),fill=(0,111,121,130) if r["arm"]=="none" else (211,94,28,120))
            for arm in ("none","both"):
                arm_rows=[r for r in rows if r["arm"]==arm]
                small=[r for r in arm_rows if float(r["radius"])<4.8]
                large=[r for r in arm_rows if float(r["radius"])>=4.8]
                if small and large:
                    l,r=min(((l,r) for l in small for r in large),
                            key=lambda pair:(round(abs(float(pair[0]["peak"])-float(pair[1]["peak"]))),
                                             -float(pair[0]["peak"])))
                    cases.append(dict(world=world,arm=arm,basin=name,compact=l["id"],broad=r["id"],
                                      wind1=l["peak"],wind2=r["peak"],radius1=l["radius"],radius2=r["radius"]))
        img.save(DOC/(world+"-size.png"))
    b._save_csv("pairs",cases,DOC)


if __name__=="__main__":
    report()
