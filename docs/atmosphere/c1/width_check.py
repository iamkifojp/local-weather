import csv, numpy as np, pickle
from tools.atmosphere import run_3a as a, gate_c as g, structure_3b as s, passage_3d2 as p, rain_c1 as c, tracks_3a2 as t
real=[]
with next((a.REF/"ibtracs").glob("*.csv")).open() as f:
    R=csv.reader(f); H=next(R); next(R); print(H[23:38])
    for r in R:
        if r[13].strip()!='main' or not '2004'<=r[6][:4]<='2019' or r[6][11:13] not in('00','06','12','18') or not r[23].strip(): continue
        q=[[float(x) for x in r[i:i+4] if x.strip()] for i in(26,30)]
        q=[np.mean(x)*1.852/111.2 if len(x)==4 and max(x)>0 else np.nan for x in q]
        real.append((float(r[23])*.5144,*q,abs(float(r[8]))))
real=np.array(real)
game=[]
for v in g.new().values():
    for q in v[::2]:
        z=s.build_profile(q['v_max'],q['r_outer'],q['lat'],q['front_phase'],q['land'],q['q_env']); game.append((q['v_max'],z.r_gale,z.r_destructive,abs(q['lat']),z.r_outer,z.r_rain))
game=np.array(game)
for lo,hi in((18,26),(26,33),(33,43),(43,55),(55,90)):
    m=lambda q:(q[:,0]>=lo)&(q[:,0]<hi)
    o=[]
    for q in(game,real):
        for k in(1,2):
            z=q[m(q),k]; z=z[np.isfinite(z)&(z>0)]; o.append((len(z),*np.percentile(z,[10,50,90]).round(1)) if len(z)>20 else None)
    print(lo,hi,'gale game',o[0],'real',o[2],'| 50kt game',o[1],'real',o[3])
print('game outer, rain reach median',np.median(game[game[:,0]>18][:,4:],0).round(1))
N={k:v for k,v in g.new().items() if len(v)>1}
def felt(x,y,name,scale=None):
    o=[]
    for sid,rows in N.items():
        X=np.array([q['lon'] for q in rows]);Y=np.array([q['lat'] for q in rows])
        if p.away(X,Y,x,y).min()>4.5: continue
        tr=p.Track(rows); h=np.arange(-(-tr.start//t.HOUR),(tr.end-1)//t.HOUR+1)*t.HOUR; d,r=tr.zones(h,x,y)
        if not (d<r['core']).any(): continue
        i=np.minimum((h-tr.start)//p.FIX,len(tr.x)-1); W=[]
        for n in range(len(h)):
            q=tr.state[i[n]]; z=s.build_profile(q[0],q[1],y,*q[2:]); W.append(s.tangential_wind(float(d[n]),z.v_max,z.r_max,z.r_outer,z.holland_b))
        W=np.array(W); _,mm,_,_=c.storm_rain(rows,x,y,sid)
        o.append(((d<r['rain']).sum(),(mm>=1).sum(),(mm>=5).sum(),(mm>=.25*mm.max()).sum(),(W>=17.2).sum(),(d<r['core']).sum()))
    if o: print(name,len(o),'hits; median h: any rain, >=1mm/h, >=5mm/h, >=quarter of peak, gale, core',np.median(o,0))
for nm,x,y in(('Tokyo',139.7,35.7),('Numazu',138.9,35.1),('Kagoshima',130.6,31.6),('Naha',127.7,26.2),('Taiwan',121.5,24.)): felt(x,y,nm)
P=pickle.load(open('.local/atmosphere/c1/rain.pkl','rb'))['passes']
for q in sorted(P,key=lambda q:q['centre_hpa']):
    if q['closest_deg']<3 and q['centre_hpa']<990 and q['city']!='Karachi': print({k:(round(v,1) if isinstance(v,float) else v) for k,v in q.items() if k!='storm'})
