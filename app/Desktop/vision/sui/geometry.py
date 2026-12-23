"""Visible grey line versus active magenta path in a residual map.
No future frame is needed. No line means unknown, not blocked.
"""
import numpy as np
class GridLines:
 def __init__(self,grid):
  self.data=[]
  for hori in [True,False]:
   pairs=[(i,i+(1 if hori else 7)) for i in range(35)if (i%7!=6 if hori else i<28)]
   indices=[]
   for i,j in pairs:
    x,y=grid[i];x2,y2=grid[j]
    s=np.linspace(.31,.69,19)if hori else np.linspace(.553,.682,10)
    d=np.arange(-7,8)[:,None]
    ix=np.rint(x+s*(x2-x)).astype(int)
    iy=np.rint(y+s*(y2-y)).astype(int)
    indices.append(854*(iy+d if hori else iy)+(ix if hori else ix+d))
   self.data.append((pairs,np.stack(indices)))
 def read(self,m,cells):
  alive={v[0]for v in cells};out=[]
  for pairs,f in self.data:
   p=m.ravel()[f].astype(np.float32)
   mid=p[:,5:10].min(1)
   shade=(p[:,:3].mean(1)+p[:,-3:].mean(1))*.5-mid
   cov=(shade>=8).mean(1)
   power=np.median(shade,axis=1)
   if pairs[0]==(0,1):
    # A steep colour gradient at the very top can obscure a faint line
    # after resampling. Re-test the ridge against two narrower shoulders.
    tight=.5*(p[:6,4]+p[:6,10])-p[:6,6:8].min(1)
    retry=(power[:6]>=9)&(cov[:6]>=.89)&(np.median(tight,1)>=5)&((tight>=3).mean(1)>=.79)
    power[:6]=np.where(retry,np.maximum(power[:6],10),power[:6])
   for k,(i,j)in enumerate(pairs):
    if i in alive and j in alive and cov[k]>=.78 and power[k]>=10:
     out.append([i,j,round(cov[k]*100),round(float(power[k]))])
  return out
