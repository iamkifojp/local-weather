import numpy as np
from tools.atmosphere import gate_c as g, births_3e as b, passage_3d2 as p, tracks_3a2 as t, forecast_3d1 as fc
N={k:v for k,v in g.new().items() if len(v)>8}
R={k:v for k,v in b.truth(25).items() if len(v)>8}
def sp(T):
    o=[]
    for v in T.values():
        for q,r in zip(v,v[1:]):
            o.append((q['lon']%360,q['lat'],fc.great_circle_deg(q['lon'],q['lat'],r['lon'],r['lat'])*111200/21600))
    return np.array(o)
n,r=sp(N),sp(R)
for name,(x0,x1,y0,y1) in dict(world=(0,360,-90,90),Japan=(128,146,30,42),SofJapan=(125,145,20,30),tropW=(120,160,8,20)).items():
    z=[q[(q[:,0]>=x0)&(q[:,0]<x1)&(q[:,1]>=y0)&(q[:,1]<y1),2] for q in(n,r)]
    print(name,'game n',len(z[0]),np.percentile(z[0],[10,50,90]).round(1),'real n',len(z[1]),np.percentile(z[1],[10,50,90]).round(1) if len(z[1]) else '')
for lo,hi in((8,15),(15,20),(20,25),(25,30),(30,35),(35,45)):
    z=[q[(abs(q[:,1])>=lo)&(abs(q[:,1])<hi),2] for q in(n,r)]; print('lat',lo,hi,[len(q) for q in z],[round(float(np.median(q)),1) for q in z])
# time inside felt zones at places
for nm,x,y in(('Tokyo',139.7,35.7),('Numazu',138.9,35.1),('Kagoshima',130.6,31.6),('Naha',127.7,26.2),('Taiwan',121.5,24.)):
    for tag,T in(('game',N),('real',R)):
        o=[]
        for v in T.values():
            X=np.array([q['lon'] for q in v]);Y=np.array([q['lat'] for q in v])
            if p.away(X,Y,x,y).min()>4: continue
            m=np.arange((len(X)-1)*6+1)/6; lo=np.unwrap(np.radians(X)); d=p.away(np.degrees(np.interp(m,np.arange(len(X)),lo)),np.interp(m,np.arange(len(X)),Y),x,y)
            if d.min()<1.5: o.append([(d<k).sum() for k in(1.5,2.5,4.8,6)])
        if o: print(nm,tag,'close passes',len(o),'median hours within 1.5/2.5/4.8/6 deg',np.median(o,0).round())
