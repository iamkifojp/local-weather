# SPDX-License-Identifier: GPL-3.0-or-later
"""Read saved tracks for crossing and pressure-context exhibits. No reintegration."""
import csv
import json
import numpy as np
from PIL import Image, ImageDraw
from .run_3c import ARMS, DOC, OUT, a, b, load, t, s
from .maps_3c import NAMES, panel, plate, _font


def crossings(data,mask):
    with (DOC/"flags.csv").open() as f:
        ids=sorted({r["id"] for r in csv.DictReader(f) if r["kind"]=="live_cross"})
    if not ids:
        return
    points=[]
    plots=[]
    for sid in ids:
        obs=data["obs"][sid]
        start=obs[0]
        for name in ("none","both"):
            rows=data["tracks"][name][sid]
            cross=next(r for r in rows if r["lat"]*start["lat"]<0)
            points.append(dict(id=sid,arm=name,start=start["date"],lon=start["lon"],lat=start["lat"],
                age_h=(cross["tick"]-start["tick"])/t.HOUR,wind=cross["v_max"],lat_at_cross=cross["lat"],
                observed_cross=any(r["lat"]*start["lat"]<0 for r in obs)))
        x=start["lon"]
        panels=[panel(mask,[track],(x-30,x+30,-9,11),(432,108)) for track in
                (obs,data["tracks"]["none"][sid],data["tracks"]["both"][sid])]
        plots.append((sid,panels))
    b._save_csv("crossings",points,DOC)
    plate("Live equator crossings   /   horizontal line at zero",plots,["Observed","none","both"],"crossings.png",(432,108))


def pressure(data):
    raw,cache,_=a.p.load_verified_1b_cache()
    g=a.p.build_earth_inputs(raw,cache,a.p.load_reference())[0]
    bg,_=s.ocean.trace.prepare(g,b.OWN)
    plots=[]
    tracks=data["tracks"]["both"]
    for sign in (1,-1):
        candidates=[]
        for sid,rows in tracks.items():
            if rows[0]["lat"]*sign<=0:
                continue
            i=next((i for i in range(1,len(rows)-1) if rows[i-1]["u"]<0<=rows[i]["u"]),None)
            if i is not None and i>=4 and len(rows)-i>=5:
                candidates.append((len(rows),sid,i))
        _,sid,i=max(candidates)
        r=tracks[sid][i]
        x,y=r["lon"],r["lat"]
        box=(x-50,x+50,y-30,y+30)
        lo,hi,f=s.ocean.w.fronts._cyclic_bracket(r["tick"]%t.YEAR/t.DAY)
        field=(1-f)*bg._p_sfc[lo]+f*bg._p_sfc[hi]
        w,h=432,246
        j=((np.arange(w)*100/w+x-50+180)%360/g.config.grid_deg).astype(int)
        k=((y+30-np.arange(h)*60/h+90)/g.config.grid_deg).astype(int).clip(0,len(field)-1)
        pressure=field[k[:,None],j[None,:]]
        rgb=np.clip(244+np.clip(pressure[:,:,None]/10,-1,1)*np.array([25,-40,-90]),0,255)
        rgb[:,:,0]-=np.maximum(-pressure*9,0)
        images=[]
        for arm in ARMS:
            im=Image.fromarray(rgb.astype("uint8"))
            d=ImageDraw.Draw(im)
            rows=data["tracks"][arm][sid]
            xy=[(int(w*(.5+((z["lon"]-x+180)%360-180)/100)),int(h*(.5+(y-z["lat"])/60))) for z in rows]
            d.line(xy,fill="#213d56",width=3)
            for n,(u,v) in enumerate(xy):
                if n%4==0 or n==i:
                    d.ellipse((u-3,v-3,u+3,v+3),fill="#c42f40" if n==i else "#263d50")
            images.append(im)
        plots.append((f"{sid}    /    hour {i*6}    /    {y:.1f} degrees latitude",images))
    plate("Seasonal pressure at the both turn   /   warm high, cool low, red matched time",plots,ARMS,"turns.png",(432,246))


def main():
    all_years=[]
    for name in NAMES:
        data=load(name)
        mask=np.load(OUT/(name+".npy"))
        all_years.append((name,[panel(mask,[v for v in data["tracks"][arm].values() if v[0]["tick"]>=0],
                                      (-180,180,-65,65),(540,206)) for arm in ARMS]))
        if name=="Earth":
            crossings(data,mask)
            pressure(data)
    plate("Complete cohorts   /   20 game years, 30 Earth years",all_years,ARMS,"all.png",(540,206))
    manifest=json.loads((OUT/"manifest.json").read_text())
    manifest["key"]=json.loads((OUT/"key.json").read_text())
    (DOC/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n")


if __name__=="__main__":
    main()
