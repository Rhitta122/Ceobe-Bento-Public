from pathlib import Path
import numpy as np,cv2 as cv
D=Path(__file__).resolve().parent
import sys
if str(D.parent) not in sys.path:sys.path.insert(0,str(D.parent))
import model_inputs
def glimpse(a):
 r=a[16:30,582:651,2].mean(0)
 off=np.flatnonzero(r<182)
 x=582+min(int(off[0]),46)if len(off)else 628
 life=a[23:38,113:132].astype(np.float32)
 # Truncate the slash and denominator for a one digit reading.
 if int((life[:,11:,0]-life[:,11:,2]>100).sum())<5:life[:,10:]=np.median(life[:,:10],axis=(0,1))
 hope=a[15:31,x+7:x+28].astype(np.float32)
 def channels(q,i,j):
  # Main ink and chromatic edge. Require color support for a second digit.
  d=q[:,:,i]-q[:,:,j]
  y=cv.cvtColor(np.ascontiguousarray(q),cv.COLOR_BGR2GRAY)
  return np.concatenate([y-y.mean(),d-d.mean()],1)
 return [channels(life,0,2),channels(hope,2,0)]
def norm(v):
 f=v.reshape(len(v),-1).astype(np.float32);f-=f.mean(axis=1,keepdims=True)
 return f/np.maximum(np.linalg.norm(f,axis=1)[:,None],.001)
class Meter:
 def __init__(self):
  with model_inputs.bank(D/'resource.npz')as d:
   self.labels=d['labels'];self.banks=[norm(d[k])for k in ['life','hope']]
  if model_inputs.available(D/'resource2.npz'):
   with model_inputs.bank(D/'resource2.npz')as d:
    self.labels=np.vstack([self.labels,d['labels']])
    self.banks=[np.vstack([self.banks[j],norm(d[k])])for j,k in enumerate(['life','hope'])]
 def read(self,a):
  v=[]
  for j,p in enumerate(glimpse(a)):
   scores=self.banks[j]@norm(p[None,:])[0];idx=int(np.argmax(scores))
   conf=float(scores[idx]);tag=int(self.labels[idx,j]);gap=conf-float(scores[self.labels[:,j]!=tag].max())
   v.append([tag if conf>=.906 and gap>=.055 else None,int(100*conf),int(100*gap)])
  return v
