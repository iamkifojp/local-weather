# SPDX-License-Identifier: GPL-3.0-or-later
"""Why average speed missed in 4B-1. Made after scoring. Explains the result and selects nothing."""
import numpy as np

from . import run_4b as R
from .local_4b import Option
d=R.load(); tr,r,g=d['truth'],d['region'],d['groups']
real=tr['speed'].mean(1)/np.maximum(r['speed'],.1)
for nm,o in (('s.62 b2.5',Option('a',.62,.6,2.5)),('s.70 b3.5',Option('b',.70,.6,3.5))):
    new,_=R.predict(d,o); mine=new['speed']/np.maximum(r['speed'],.1)
    for half,hm in (('west',d['west']),('east',~d['west'])):
        for name,m in (('edge inland',g['edge']&d['inland']),('edge coastal',g['edge']&~d['inland'])):
            m=m&hm; x,y=mine[:,m].ravel(),real[:,m].ravel()
            print(nm,half,name,m.sum(),'ratio mean mine %.2f real %.2f | spread(10-90) mine %.2f-%.2f real %.2f-%.2f | corr %.2f slope %.2f'%(x.mean(),y.mean(),*np.percentile(x,[10,90]),*np.percentile(y,[10,90]),np.corrcoef(x,y)[0,1],np.polyfit(x,y,1)[0]))
    # what drives it: exposed vs walled
    m=g['edge']&d['inland']; f=R.factors(d,o).mean(0)[m]; q=np.argsort(f)
    for lab,s in (('most sheltered fifth',q[:len(q)//5]),('middle',q[2*len(q)//5:3*len(q)//5]),('most exposed fifth',q[-len(q)//5:])):
        print('  ',lab,'mine %.2f real %.2f, own height median %.0f'%(mine[:,m][:,s].mean(),real[:,m][:,s].mean(),np.median(d['height'][m][s])))
