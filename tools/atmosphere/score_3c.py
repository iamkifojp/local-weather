# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the frozen comparison only after the anonymous verdict has been written."""
from collections import defaultdict
from itertools import combinations, pairwise
from math import degrees
import json
import numpy as np

from .run_3c import ARMS, DOC, OUT, YEARS, OWN, a, b, load, t
from .maps_3c import basin, NAMES, panel, plate

tables = defaultdict(list)
mean = lambda v: float(np.mean(v)) if len(v) else None
med = lambda v: float(np.median(v)) if len(v) else None


def delta(p,q):
    return a.displacement(p["lon"],p["lat"],q["lon"],q["lat"])


def diff(x,y):
    return abs((degrees(x-y)+180)%360-180)


def hits(rows):
    return [(i,q) for i,(p,q) in enumerate(pairwise(rows),1)
            if p.get("land",0)<.5<=q.get("land",0)]


def metrics(sid, rows):
    start,end = rows[0],rows[-1]
    steps = [delta(p,q) for p,q in pairwise(rows)]
    travel = sum(degrees(d) for d,_ in steps)
    speed = [degrees(d)*t.HOUR/(q["tick"]-p["tick"])/t.PHYSICAL for (d,_),(p,q) in zip(steps,pairwise(rows))]
    stalls = [p["tick"] for p,q in zip(rows,rows[4:]) if q["tick"]-p["tick"]==t.DAY and t.distance(p,q)<2.5]
    episodes = []
    for tick in stalls:
        if episodes and tick <= episodes[-1][1]:
            episodes[-1][1]=tick+t.DAY
        else:
            episodes.append([tick,tick+t.DAY])
    falls = hits(rows)
    u = [np.cos(h) for _,h in steps]
    turns = [i for i,(x,y) in enumerate(pairwise(u),1) if x<0<=y]
    active = [r for r in rows if "dp" in r]
    peak = max(active,key=lambda r:r["v_max"]) if active else None
    time = (end["tick"]-start["tick"])/t.HOUR
    return dict(id=sid,life_h=time,lat_end=end["lat"],landfall=int(bool(falls)),repeat=max(len(falls)-1,0),
                temperate=int(any(abs(r["lat"])>=30 for _,r in falls)),stall=int(bool(stalls)),
                stall_h=sum((z-x)/t.HOUR for x,z in episodes),loop=int(travel>0 and t.distance(start,end)<=.1*travel),
                turns=len(turns),recurve=int(bool(turns)),turn_lat=abs(rows[turns[0]]["lat"]) if turns else None,
                speed=mean(speed),fast=max(speed,default=0),change=mean([abs(x-y) for x,y in pairwise(speed)]),
                strength=max(r["strength"] for r in rows),peak=peak["v_max"] if peak else None,
                radius=max((r["r_outer"] for r in active),default=None),
                deficit=max((r["dp"] for r in active),default=None),
                broadening=int(any(q["v_max"]<p["v_max"] and q["r_outer"]>p["r_outer"]
                                   for p,q in pairwise(active))) if peak else None,
                west48=int((rows[8]["lon"]-start["lon"]+180)%360<180) if time>=48 else None)


def summary(group):
    return dict(n=len(group),**{k:mean([r[k] for r in group if r[k] is not None]) for k in
                ("life_h","lat_end","landfall","repeat","temperate","stall","stall_h","loop","turns","recurve",
                 "turn_lat","speed","fast","change","strength","peak","radius","deficit","broadening","west48")})


def natural_pairs(label,natural):
    for lo,hi in [(0,2),(2,5),(5,31)]:
        vals=[]
        for pts in natural.values():
            for p,q in combinations(pts,2):
                gap=abs(p[0]-q[0])/t.DAY
                if lo<=min(gap,60-gap)<hi:
                    vals.append(b.gap(p[1:],q[1:]))
        tables["natural"].append(dict(**label,days_from=lo,days_to=hi,n=len(vals),median=med(vals)))


def movement(data,arm,paths):
    world=data["world"]
    label=dict(world=world,arm=arm)
    earth=world=="Earth"
    audited, fixed, natural = defaultdict(list),defaultdict(list),defaultdict(list)
    flags=list(data["flags"][arm])
    for sid,rows in paths.items():
        if not earth and rows[-1]["tick"]<=0:
            continue
        r=b._inspect_coupled(world,OWN,sid,rows,{})
        for k in ("live_cross","osc","invalid","land_gain","jump"):
            if r[k]:
                flags.append((sid,k))
        if r["peak_speed"]>=30:
            flags.append((sid,"speed"))
        audited["all"].append(r)
        if earth or rows[0]["tick"]<0:
            continue
        src=data["sources"][sid]
        audited[src].append(r)
        if r["alive120"]:
            natural[src].append((rows[0]["tick"]%t.YEAR,rows[20]["lon"],rows[20]["lat"]))
    for sid,kind in flags:
        tables["flags"].append(dict(**label,id=sid,kind=kind))
    for src,pts in data["repeats"].get(arm,{}).items():
        fixed[src]=[b.gap(p[1:],q[1:]) for p,q in combinations(pts,2)]
        fixed["all"].extend(fixed[src])
    for src,group in audited.items():
        v=b._turn_summary(group,OWN)[0]
        sep=med(fixed[src])
        busy=not v["too_small"]
        row=dict(**label,source=src,n=len(group),five_days=v["five_days"],fraction=v["fraction"],
                 spread=v["spread"],pairs=len(fixed[src]),sep=sep,busy=busy,
                 passed=v["variety"] and (earth or (sep is not None and sep>=4)),
                 peak=max(r["peak_speed"] for r in group))
        tables["sources"].append(row)
        if src=="all":
            for h in b._turn_summary(group,OWN)[1:]:
                tables["hemispheres"].append(dict(arm=arm,**h))
            if not earth:
                natural_pairs(label,natural)
    misses=sum(r["busy"] and not r["passed"] and r["source"]!="all" for r in tables["sources"]
               if r["world"]==world and r["arm"]==arm)
    whole=next(r for r in tables["sources"] if r["world"]==world and r["arm"]==arm)
    tables["gates"].append(dict(**whole,flags=len(flags),flagged_storms=len({k for k,_ in flags}),busy_misses=misses,
                                eligible=whole["passed"] and not flags and not misses))


def score_world(data):
    world=data["world"]
    earth=world=="Earth"
    for arm,paths in data["tracks"].items():
        label=dict(world=world,arm=arm)
        if arm!="1.1":
            movement(data,arm,paths)
        elif not earth:
            sources=defaultdict(list)
            for sid,rows in paths.items():
                if len(rows)>20 and rows[0]["tick"]>=0:
                    sources[data["sources"][sid]].append((rows[0]["tick"]%t.YEAR,rows[20]["lon"],rows[20]["lat"]))
            natural_pairs(label,sources)
        regional = defaultdict(list)
        group,coast,impacts=defaultdict(list),defaultdict(list),defaultdict(int)
        for sid,rows in paths.items():
            first=rows[0]
            year=data["obs"][sid][0]["year"] if earth else first["tick"]//t.YEAR
            for i,q in hits(rows):
                yr=year if earth else q["tick"]//t.YEAR
                if yr<0 or (not earth and yr>=YEARS):
                    continue
                impacts[yr]+=1
                cell=(int((q["lon"]+180)%360//10),int((q["lat"]+90)//10))
                coast[cell].append((q["tick"],sid,delta(rows[i-1],q)[1]))
            if year<0:
                continue
            m=metrics(sid,rows)
            area=basin(first["lon"],first["lat"]) if earth else ("N" if first["lat"]>=0 else "S")+str(int(first["lon"]%360//60))
            regional[area].append(m)
            group[year].append(m)
            group["all"].append(m)
            window = ("odd" if year%2 else "even") if earth else ("0-2" if year<3 else "3-19")
            group[window].append(m)
            tables["storms"].append(dict(**label,year=year,basin=area,source=data["sources"][sid],**m))
            if arm=="1.1":
                continue
            active=[r for r in rows if "dp" in r]
            for stage,r in zip(("birth","peak","end"),(active[0],max(active,key=lambda z:z["v_max"]),active[-1])):
                tables["stages"].append(dict(**label,id=sid,basin=area,stage=stage,age=(r["tick"]-first["tick"])/t.HOUR,
                    **{k:r[k] for k in ("v_max","dp","eye","rmw","gale","destructive","r_outer","rain","p")}))
        areas = (["NW Pacific","NE Pacific","N Atlantic","N Indian","SW Indian","Australia","SW Pacific","Equatorial","Other"]
                 if earth else [h+str(i) for h in "NS" for i in range(6)])
        for area in areas:
            tables["regional"].append(dict(**label,basin=area,**summary(regional[area])))
        for year in (range(1990,2020) if earth else range(YEARS)):
            tables["years"].append(dict(**label,year=year,impacts=impacts[year],**summary(group[year])))
        for window in ("all","odd","even") if earth else ("all","0-2","3-19"):
            tables["periods"].append(dict(**label,window=window,**summary(group[window])))
        angles=[]
        for cell,events in coast.items():
            angles.extend(diff(p[2],q[2]) for p,q in pairwise(sorted(events)) if p[1]!=q[1])
        tables["arrivals"].append(dict(**label,pairs=len(angles),similar=mean([v<=30 for v in angles])))


def compare(data):
    events,headings=defaultdict(list),defaultdict(list)
    obs=data["obs"]
    boxes=["NW Pacific","NE Pacific","N Atlantic","N Indian","SW Indian","Australia","SW Pacific"]
    for sid,track in obs.items():
        start=track[0]
        area=basin(start["lon"],start["lat"])
        year=start["year"]
        land=hits(track)
        observed=bool(land)
        true={r["tick"]:r for r in track}
        tables["coverage"].append(dict(basin=area,id=sid,year=year,fixes=len(track),
            wind=sum(bool(r["kt"]) for r in track),pressure=sum(bool(r["pressure"]) for r in track),
            radii=sum(r["radii"] for r in track),peak_ms=max((float(r["kt"])*.514444 for r in track if r["kt"]),default=None)))
        for arm in ARMS:
            rows=data["tracks"][arm][sid]
            predicted=bool(hits(rows))
            early=observed and not predicted and rows[-1]["tick"]<land[0][1]["tick"]
            errors=[]
            for p,q in pairwise(rows):
                if p["tick"] not in true or q["tick"] not in true:
                    continue
                f,g=true[p["tick"]],true[q["tick"]]
                d1,h1=delta(p,q)
                d2,h2=delta(f,g)
                if min(d1,d2)<1e-9:
                    continue
                err=diff(h1,h2)
                lat=abs(f["lat"])
                errors.append(err)
                band=0 if lat<15 else 15 if lat<30 else 30
                headings[arm,area,band].append(err)
                if area in boxes:
                    headings[arm,"All seven",band].append(err)
            end=max((r for r in rows if r["tick"] in true),key=lambda r:r["tick"])
            final=t.distance(end,true[end["tick"]])
            tables["errors"].append(dict(arm=arm,id=sid,basin=area,year=year,hemisphere="N" if start["lat"]>=0 else "S",
                observed=observed,predicted=predicted,early=early,heading=med(errors),pairs=len(errors),end_gap=final))
            events[arm,area].append((year,int(observed),int(predicted),int(early)))
    for (arm,area,lat),vals in headings.items():
        tables["heading"].append(dict(arm=arm,basin=area,lower_lat=lat,n=len(vals),median=med(vals)))
    for split in ("all","even","odd"):
        years=[y for y in range(1990,2020) if split=="all" or y%2==int(split=="odd")]
        rng=np.random.default_rng(310)
        draws=rng.integers(len(years),size=(1000,len(years)))
        baseline={}
        for arm in ARMS:
            biases,bootstrap=[],[]
            for area in boxes+["Equatorial","Other"]:
                vals=[v for v in events[arm,area] if v[0] in years]
                if not vals:
                    tables["basins"].append(dict(split=split,arm=arm,basin=area,n=0,observed=None,predicted=None,
                                                  bias_pp=None,early=None,other_miss=None,false_land=None,worse_5pp=None))
                    continue
                yr,obs1,pred,early=np.array(vals).T
                bias=100*(pred-obs1).mean()
                if arm=="1.1":
                    baseline[area]=abs(bias)
                tables["basins"].append(dict(split=split,arm=arm,basin=area,n=len(vals),observed=obs1.mean(),
                    predicted=pred.mean(),bias_pp=bias,early=sum(early),other_miss=sum((obs1>pred))-sum(early),
                    false_land=sum(pred>obs1),worse_5pp=abs(bias)>baseline[area]+5))
                if area in boxes:
                    biases.append(abs(bias))
                    sums=np.array([[(yr==y).sum(),(pred-obs1)[yr==y].sum()] for y in years])
                    count,err=sums[draws].sum(axis=1).T
                    bootstrap.append(100*abs(err)/np.where(count,count,np.nan))
            scores=np.nanmean(bootstrap,axis=0)
            if arm=="1.1":
                ref=scores
            lo,hi=np.percentile(scores,[2.5,97.5])
            dl,dh=np.percentile(scores-ref,[2.5,97.5])
            tables["rank"].append(dict(split=split,arm=arm,mae_pp=mean(biases),lo=lo,hi=hi,delta_lo=dl,delta_hi=dh))
    mask=np.load(OUT/"Earth.npy")
    pictures=[]
    for hemi in "NS":
        for arm in ARMS:
            worst=max((r for r in tables["errors"] if r["hemisphere"]==hemi and r["arm"]==arm and r["basin"] in boxes),
                      key=lambda r:r["end_gap"])
            sid=worst["id"]
            x=data["obs"][sid][0]["lon"]
            box=(x-100,x+100,-20,80) if hemi=="N" else (x-100,x+100,-80,20)
            pictures.append((f"{hemi}  {arm}  {sid}   /   {worst['end_gap']:.1f} degrees at last shared fix",
                             [panel(mask,[data["obs"][sid],data["tracks"][k][sid]],box,(432,172)) for k in ARMS]))
    plate("Largest endpoint errors   /   blue observed, rust model",pictures,ARMS,"worst.png")


def main():
    assert (DOC/"blind.md").stat().st_size>100
    manifest={}
    for world in NAMES:
        data=load(world)
        manifest[world]=dict(seconds=data["seconds"],passes=data["iterations"])
        score_world(data)
        if world=="Earth":
            compare(data)
        else:
            for r in data["effects"]:
                tables["effects"].append(dict(world=world,**r))
    for name,rows in tables.items():
        b._save_csv(name,rows,OUT if name in ("errors","storms","stages","effects","coverage") else DOC)
    (OUT/"manifest.json").write_text(json.dumps(manifest,indent=2))


if __name__=="__main__":
    main()
