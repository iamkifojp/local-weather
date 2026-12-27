# SPDX-License-Identifier: GPL-3.0-or-later
"""Identical anonymous projections. Do not open key.json before recording the verdict."""
import json
import secrets
from collections import Counter
import numpy as np
from PIL import Image, ImageDraw

from .run_3c import ARMS, OUT, DOC, WORLDS, load, a, t
from .render_2a import _font

INK = "#16344b"
NAMES = [*WORLDS,"Earth"]


def basin(x,y):
    for name,(l,r,b,h,_) in a.BASINS.items():
        if b<=y<=h and (x-l)%360<=r-l:
            return name if "/" not in name else ("Australia" if x%360<155 else "SW Pacific")
    return "Equatorial" if abs(y)<5 else "Other"


def panel(mask, paths, box, size):
    left,right,lo,hi = box
    w,h = size
    xi = (((left+np.arange(w)*(right-left)/w+180)%360)/360*mask.shape[1]).astype(int)
    yi = ((hi-np.arange(h)*(hi-lo)/h+90)/180*mask.shape[0]).astype(int)
    land = mask[yi[:,None],xi[None,:]] >= .5
    im = Image.fromarray(np.where(land[:,:,None],[207,218,207],[237,245,249]).astype('uint8'))
    draw = ImageDraw.Draw(im,'RGBA')
    def pos(r):
        x = (r['lon']-(left+right)/2+180)%360-180
        return round(w*(.5+x/(right-left))),round(h*(hi-r['lat'])/(hi-lo))
    if lo<0<hi:
        draw.line((0,h*hi/(hi-lo),w,h*hi/(hi-lo)),fill=(117,143,160,140))
    for n,rows in enumerate(paths):
        xy = list(map(pos,rows))
        color = [(20,100,140),(157,67,46),(3,124,100),(112,64,138)][n%4]
        for p,q in zip(xy,xy[1:]):
            if abs(p[0]-q[0]) < w/2:
                draw.line((p,q),fill=(*color,160),width=2)
        x,y = xy[0]
        draw.ellipse((x-2,y-2,x+2,y+2),fill=INK)
    return im


def plate(title,rows,labels,filename,size=(432,172)):
    w,h = size
    img = Image.new('RGB',(3*(w+12)+12,74+len(rows)*(h+34)),'white')
    d = ImageDraw.Draw(img)
    d.text((12,7),title,fill=INK,font=_font(19))
    for i,label in enumerate(labels):
        d.text((12+i*(w+12),38),label,font=_font(16),fill=INK)
    for j,(label,images) in enumerate(rows):
        top=64+j*(h+34)
        d.text((12,top),label,font=_font(14),fill=INK)
        for i,im in enumerate(images):
            img.paste(im,(12+i*(w+12),top+22))
    img.save(DOC/filename)


def blind():
    key=OUT/"key.json"
    if key.exists():
        raise RuntimeError("Blind key already exists")
    arms=list(ARMS)
    secrets.SystemRandom().shuffle(arms)
    labels=['A','B','C']
    main, zoom, basins=[],[],[]
    for world in NAMES:
        data=load(world)
        mask=np.load(OUT/(world+".npy"))
        tracks=data['tracks']
        if world!='Earth':
            counts=Counter(data['sources'][k] for k,r in tracks['1.1'].items() if r[0]['tick']>=0)
            source=min(counts,key=lambda k:(-counts[k],int(k)))
            same=[[v for k,v in tracks[arm].items() if data['sources'][k]==source and v[0]['tick']>=0][:20] for arm in arms]
            r=same[arms.index("1.1")][0][0]
            x,y=r['lon'],r['lat']
            box=(x-42,x+58,min(-5,y-32),max(5,y+32))
            zoom.append((world+"   /   common birthplace", [panel(mask,p,box,(432,172)) for p in same]))
        sample=[]
        for arm in arms:
            sample.append([v for k,v in tracks[arm].items() if
                           (1990<=data['obs'][k][0]['year']<=1991 if world=='Earth' else 0<=v[0]['tick']<2*t.YEAR)])
        main.append((world,[panel(mask,p,(-180,180,-65,65),(432,172)) for p in sample]))
        if world=='Earth':
            for name,x,y in [('NW Pacific',135,22),('NE Pacific',-115,22),('N Atlantic',-55,22),
                             ('N Indian',75,20),('SW Indian',65,-22),('Australia',135,-22),
                             ('SW Pacific',170,-22),('Equatorial',0,0)]:
                ids=[k for k,v in data['obs'].items() if basin(v[0]['lon'],v[0]['lat'])==name and
                     (name!='Australia' or v[0]['date'][5:7] in ('12','01','02'))][:30]
                box=(x-55,x+55,y-27,y+27) if name!='Equatorial' else (-180,180,-40,40)
                basins.append((name+(' DJF' if name=='Australia' else ''),
                               [panel(mask,[tracks[arm][k] for k in ids],box,(432,142)) for arm in arms]))
    plate('Opening two years   /   dots show formation',main,labels,'blind.png')
    plate('First twenty births at the busiest reference source',zoom,labels,'sources.png')
    plate('Earth   /   first thirty observed starts per group',basins,labels,'basins.png',(432,142))
    key.write_text(json.dumps(dict(zip(labels,arms))))
