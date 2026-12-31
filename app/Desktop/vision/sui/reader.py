from pathlib import Path
import numpy as np,cv2 as cv
D=Path(__file__).resolve().parent
from geometry import GridLines
NAMES=['待确认','作战','紧急作战','不期而遇','失与得','诡意行商','先行一步','指点迷津','狭路相逢','安全的角落','得偿所愿','兴致盎然','去伪存真','命运所指','险路恶敌','迷雾重重','误入奇境']
ZONES=['未确认','洪陆楼','山水阁','云瓦亭','汝吾门','见字祠','始末陵','明灭顶','来去处','是非境','今昔境']
SKY=['未定','祸乱','杂疑','传说','拾遗','易与','筹谋','常乐','故肆','抉择','未明','起点']
from sarkaz import Reader,score,half,levels,number,load,model_inputs
from selection import Selector
X=np.rint(427+89.25*np.arange(-3,4)).astype(int).tolist()
Y=[90,161,233,304,376]
def dotbank(rows):
 a=rows.astype(np.float32).reshape(len(rows),-1);a-=a.mean(1,keepdims=True)
 return a/np.maximum(np.linalg.norm(a,axis=1)[:,None],1e-5)
def hues(im,links):
 # On the selected branch, saturation may be the only local ridge.
 # Compare the same hue at the bend and both shoulders, in each channel.
 a=np.array(links,dtype=np.float32)
 x,y,u,v=[a[:,k,None,None]for k in range(2,6)]
 dx=np.arange(-26,27,4,np.float32)
 ix=((u+x)/2+dx).round().astype(int)
 dy=np.arange(-10,11,dtype=np.float32)[None,:,None]
 values=[]
 for s in (7.,9.,11.,13.):
  iy=(.8+y+(v-y)/(1+np.exp(-dx*s/(u-x-132)))+dy).round().astype(int)
  def chroma(offset):
   px=im[iy+offset,ix].astype(np.int16);b,g,r=np.moveaxis(px,-1,0)
   return np.stack([b-g,g-r,r-g],axis=1)
  center=np.maximum.reduce([chroma(q)for q in range(-2,3)])
  base=np.maximum(chroma(-8),chroma(8))
  values.append(((center>=42)&(center-base>=26)).mean(axis=3).max((1,2)))
 return np.maximum.reduce(values)
def crossing(im,links):
 # A real fork has a bright crest in the middle (where independent arms
 # can no longer be mistaken for a continuous diagonal).
 a=np.array(links,dtype=np.float32)
 x,y,u,v=[a[:,k,None,None]for k in range(2,6)]
 dx=np.arange(-16,17,4,np.float32)
 ix=((u+x)/2+dx).round().astype(int)
 dy=np.arange(-11,12,dtype=np.float32)[None,:,None]
 peaks=[]
 for s in (6.,8.5,11.,14.):
  iy=(.8+y+(v-y)/(1+np.exp(-dx*s/(u-x-132)))+dy).round().astype(int)
  mid=np.maximum.reduce([im[iy+k,ix]for k in (-2,-1,0,1,2)]).astype(np.int16)
  hi=np.maximum(im[iy-8,ix],im[iy+8,ix])
  lo=np.minimum(im[iy-8,ix],im[iy+8,ix])
  rise=(mid-hi>10)&(mid>80)
  light=(mid-lo>18)&(mid>110)
  white=(mid>182)
  peaks.append((.50*rise.mean(2)+.25*light.mean(2)+.25*white.mean(2)).max(1))
 return np.maximum.reduce(peaks)
def core_score(m,links):
 rows=np.asarray(links,np.float32)
 x,y,z,w=(rows[:,k,None,None]for k in range(2,6))
 pos=np.linspace(.08,.92,17,dtype=np.float32)
 span=pos*(z-x-133)+x+66.5
 u,v=np.meshgrid(np.array([-6,-3,0,3,6],np.float32),np.array([-8,-4,0,4,8],np.float32))
 best=[]
 for slope in (8.5,10.6,13.):
  warp=1/(1+np.exp(-slope*(pos-.5)))
  guess=(y+u.reshape(1,-1,1))*(1-warp)+(w+v.reshape(1,-1,1))*warp+.6
  iy=guess.round().astype('int32');ix=span.round().astype('int32')
  center=m[iy,ix].astype(np.int16)
  top=np.maximum.reduce([m[iy+i,ix]for i in (-2,-1,0,1,2)]).astype(np.int16)
  hi=np.maximum(m[iy-7,ix],m[iy+7,ix])
  lo=np.minimum(m[iy-7,ix],m[iy+7,ix])
  evidence=(top>50)&(top-lo>22)
  peak=(top>64)&(top-hi>15)
  dim=(center>46)&(center-lo>20)
  def rate(a):return (a.mean(-1)*.42+a[:,:,4:-4].mean(-1)*.58)
  score=.40*rate(evidence)+.35*rate(peak)+.25*rate(dim)
  best.append(score.max(1))
 return np.maximum.reduce(best)

class Sui(Reader):
 def __init__(self):
  self.bank=load(D/'bank.npz')
  for extra in (D/'extra.npz',D/'extra2.npz',D/'north.npz',D/'cloud.npz'):
   if model_inputs.available(extra):
    for key,v in load(extra).items():self.bank[key]=np.vstack([self.bank[key],v])if key in self.bank else v
  self.base={}
  self.selector=Selector()
  self.tokens=[(int(k[5:]),v) for k,a in self.bank.items()if k.startswith('node_')for v in a]
  self.tags={int(k[4:]):v for k,v in self.bank.items()if k.startswith('tag_')}
  self.zones={int(k[6:]):v for k,v in self.bank.items()if k.startswith('floor_')}
  self.ap={int(k[3:]):v[0]for k,v in self.bank.items()if k.startswith('ap_')}
  self.skycats=np.array([int(n[4:])for n,a in self.bank.items()if n.startswith('sky_')for _ in a])
  sky=[b for n,a in self.bank.items()if n.startswith('sky_')for b in a]
  self.skypix=dotbank(np.stack(sky)).T.copy()
  self.grid=np.array([(x,y)for y in Y for x in X])
  # Three horizontal offsets and three vertical offsets. Read no pixels outside a cell.
  self.indices={};self.alt={};self.geometry=GridLines(self.grid)
  for name,lx,ly,dx,dy in [('icons',15,15,0,0),('labels',12,5,0,28)]:
   u,v=np.meshgrid(np.arange(-lx,lx),np.arange(-ly,ly));d,e=np.meshgrid([-1,0,1],[-1,0,1])
   xs=self.grid[:,0,None,None]+u.ravel()+d.reshape(1,-1,1)+dx
   ys=self.grid[:,1,None,None]+v.ravel()+e.reshape(1,-1,1)+dy
   self.indices[name]=(xs+ys*854).astype(np.intp).ravel()
  self.tagcats=np.array([int(n[8:])for n,a in self.bank.items()if n.startswith('caption_')for _ in a])
  self.tagpix=dotbank(np.stack([b[:10] for n,a in self.bank.items()if n.startswith('caption_')for b in a])).T.copy()
  self.skyedge=[]
  for j,(x,y) in enumerate(self.grid):
   for k in ([j+1]if j%7<6 else [])+([j+7]if j<28 else []):
    x2,y2=self.grid[k];a=np.linspace(.31,.69,15) if y==y2 else np.linspace(.555,.68,6)
    xs=np.rint(x+(x2-x)*a).astype(int);ys=np.rint(y+(y2-y)*a).astype(int)
    self.skyedge.append((j,k,ys,xs,y==y2))
 def sc(self,m,k):
  return max(score(m,p)for p in (self.bank.get(k) if k in self.bank else self.base[k]))
 def zone(self,m):
  roi=m[6:33,414:469]
  q=sorted(((max(score(roi,u) for u in v),k)for k,v in self.zones.items()),reverse=True)
  return q[0][1]if q[0][0]>.64 and q[0][0]-q[1][0]>.049 else 0,number(q[0][0])
 def field(self,m):
  if self.sc(m[427:479,694:777],'team')<.62:return False
  if self.sc(m[:43,:78],'back')<.59:return False
  return self.sc(m[429:479,222:648],'cash')>.62
 def candle(self,m):
  # The original 25px search can match just the left glyph of 11 as a
  # high-confidence 1. Check the *entire* 51px counter before accepting a
  # narrow template. Two thresholds must agree on a centered string.
  zone=m[69:97,777:828]
  hi=float(zone.max());lo=float(np.partition(zone.ravel(),155)[155])
  if hi<168 or hi-lo<60:return None,0,0
  old=sorted([(score(m[70:100,789:814],p),k)for k,p in self.ap.items()],reverse=True)
  def glyph(left,right):
   if not 5<=right-left<=21:return []
   # Fixed-pitch local correlation on each separate numeral.
   crop=m[68:100,left-6:min(left+20,right+5)].copy()
   if crop.shape[1]<16:return []
   crop[:,:4]=crop[:,4:5]
   return sorted([(score(crop,p),k)for k,p in self.ap.items()if k<10],reverse=True)
  def assess(ratio):
   col=np.sum(zone>lo+(hi-lo)*ratio,axis=0)>=2
   pos=np.flatnonzero(np.diff(np.r_[0,col,0]))+777
   spans=[(l,h)for l,h in zip(pos[::2],pos[1::2]) if h-l>=3]
   if not spans or len(spans)>2:return
   first,end=spans[0][0],spans[-1][-1]
   if abs((first+end)*.5-804.5)>3.5:return
   if len(spans)==1:
    if not 5<=end-first<=20 or old[0][1]==10 or (old[0][1]==1 and abs((first+end)*.5-804.5)>3):return
    if old[0][0]>.88 and old[0][0]-old[1][0]>.063:return old[0][1],old[0][0],old[0][0]-old[1][0]
    return
   if end-first<20 or end-first>33:return
   a,b=spans
   if not 2<=b[0]-a[1]<=8 or not 5<=a[1]-a[0]<=11:return
   tens=glyph(*a);ones=glyph(*b)
   if not tens or not ones or tens[0][1]!=1 or tens[0][0]<.77 or tens[0][0]-tens[1][0]<.12:return
   if old[0][1]==10 and old[0][0]>.88 and old[0][0]-old[1][0]>.063 and ones[0][0]<.79:return 10,old[0][0],old[0][0]-old[1][0]
   if ones[0][0]<.79 or ones[0][0]-ones[1][0]<.092:return
   if (ones[0][1]==1)!=(b[1]-b[0]<=11):return
   return 10+ones[0][1],min(tens[0][0],ones[0][0]),min(tens[0][0]-tens[1][0],ones[0][0]-ones[1][0])
  a,b=assess(.60),assess(.73)
  if not a or not b or a[0]!=b[0]:return None,0,0
  return a[0],number(min(a[1],b[1])),number(min(a[2],b[2]))
 def vote(self,m,name,bank,cats):
  v=m.ravel()[self.indices[name]].reshape(35*9,-1)
  scores=(dotbank(v)@bank).reshape(35,9,-1).max(1)
  out=np.full((35,12),-1,np.float32)
  for k in set(cats):out[:,k]=scores[:,cats==k].max(1)
  return out
 def readsky(self,m,a,z):
  fire=number(self.sc(m[94:118,767:837],'fire'))
  if fire<58:return {}
  b=self.vote(m,'icons',self.skypix,self.skycats)
  # Reject dialogs and horizontal camera movement. The origin, hidden plate
  # or several separately aligned glyphs must be present at the fixed centers.
  if (b.max(1)>.65).sum()<5:return {}
  tag=self.vote(m,'labels',self.tagpix,self.tagcats)
  label=tag.argmax(1);fd=b.argmax(1);fc=b.max(1)
  order=np.sort(b,axis=1);gap=order[:,-1]-order[:,-2]
  data=[];active=set()
  for i,(x,y)in enumerate(self.grid):
   k=int(fd[i]);f=fc[i];l=int(label[i]);c=tag[i,l]
   if k==11 and i not in ((17,) if z==9 else (15,17,19)):continue
   if z==9 and i==17 and k!=11:continue
   if k==10:
    if f<.66 or gap[i]<.11:continue
   elif k==11:
    if f<.54:continue
   elif f<.6 or gap[i]<.1 or (k!=l and c>.66)or(f<.71 and (l!=k or c<.53)):continue
   if k!=10:active.add(i)
   # Distinct label and icon channels for post-scan disagreement checks.
   ink=a[y+23:y+34,x-25:x+25].astype('int16')
   color=int(np.median(ink.max(axis=2)-ink.min(axis=2)))
   data.append([i,k,number(f),number(gap[i]),l,number(c),color])
  if len(data)<6 or len(active)<2:return {}
  edges=[]
  for i,j,ys,xs,hori in self.skyedge:
   if i not in active or j not in active:continue
   # The upper purple sky can have R-G > 48 in the absence of a
   # connector. A lit line needs a localized chroma ridge on both sides.
   s=np.arange(-8,9,dtype=int)[:,None]
   q=a[ys+s if hori else ys,xs if hori else xs+s].astype('int16')
   strength=q[:,:,2]-q[:,:,1]
   v=strength[6:11].max(0)
   base=np.maximum(np.median(strength[:4],axis=0),np.median(strength[-4:],axis=0))
   pct=int(100*((v>48)&(v-base>28)).mean())
   if pct>=68:edges.append([i,j,pct])
  ap=self.candle(m)
  return dict(z=z,sky=data,edges=edges,ink=self.geometry.read(m,data),ap=ap[0],candle=ap[1:],fire=fire)
 def vertical(self,m,x,y):
  # Three independent dots, 8 pixels apart. The snow / paper background
  # can be only 20 levels below white. Check the trough on both sides.
  region=m[y+38:y+65,x-12:x+13].astype(np.float32)
  if region.shape!=(27,25):return 0
  center=region[:,9:16].max(1)
  base=.5*(region[:,:5].mean(1)+region[:,-5:].mean(1))
  for s in (4,5,6):
   peaks=[slice(s+i,s+i+2)for i in range(0,24,8)]
   diff=[center[t].mean()-max(center[t.start-3],center[t.start+4])for t in peaks]
   side=[(center[t]-base[t]).mean()for t in peaks]
   if min(diff)>13 and min(side)>14 and min(center[t].max()for t in peaks)>132:return 1
  return 0
 @staticmethod
 def covered_dots(m,x,y,below):
  # A raised sign can cover dot 3. Demand two complete, aligned bright
  # dots plus the wide cap over the third position. No sign-only joins.
  if below[2]!=NAMES.index('指点迷津') or below[3]<85 or below[4]<72:return False
  tile=m[y+38:y+65,x-12:x+13]
  if tile.shape!=(27,25):return False
  cap=tile[18:21].max(axis=0)
  if (cap[3:22]>165).sum()<12 or (cap[:2]>155).any() or (cap[-2:]>155).any():return False
  if (tile[20:24,8:17].mean()>180 or (tile[24:27,5:20].max(axis=0)>170).sum()<10):return False
  peaks=[]
  for t in (5,13):
   dot=tile[t-2:t+3]
   cols=np.flatnonzero(dot.max(axis=0)>165)
   if not 2<=len(cols)<=5 or cols[0]<8 or cols[-1]>16 or np.any(np.diff(cols)!=1):return False
   dy,dx=np.unravel_index(dot.argmax(),dot.shape)
   if not 1<=dy<=3 or dot[dy,dx]<195 or (dot>165).sum()<5:return False
   if max(tile[t-3,8:17].max(),tile[t+3,8:17].max())>126:return False
   peaks.append((int(dy),float(cols.mean())))
  return abs(peaks[0][0]-peaks[1][0])<=1 and abs(peaks[0][1]-peaks[1][1])<=1
 def graph(self,im,m,nodes):
  at=self.start(im,nodes)
  prices=[i for i,(x,y,*_)in enumerate(nodes) if x<805 and self.sc(m[y-30:y-1,x+11:x+69],'three')>.72]
  vert=[];links=[];edges=[]
  for i,(x,y,*_)in enumerate(nodes):
   for j,(u,v,*_)in enumerate(nodes):
    if x==u and v-y==80:
     state=self.vertical(m,x,y)
     if not state and at<0 and not prices and self.covered_dots(m,x,y,nodes[j]):state=1
     if (at==i and j in prices) or (at==j and i in prices):state=3
     if state:vert.append([i,j,state])
    elif abs(u-x-287)<8:links.append((i,j,x,y,u,v))
  if links:
   image=cv.max(cv.max(im[:,:,0],im[:,:,1]),im[:,:,2])
   scores=self.horizontal(image,links)
   # Ambiguous forks can share both end segments, especially on pale backdrops.
   # Recheck only borderline links, emphasizing the bend between the columns.
   uncertain=np.where((scores>=.55)&(scores<.73))[0]
   if len(uncertain):
    scores=scores.copy()
    scores[uncertain]=np.where(core_score(image,[links[i]for i in uncertain])>=.57,np.maximum(.63,scores[uncertain]),0)
    # Keep the existing non-crossing and bend checks. A narrow red path
    # to the emergency may not form a white peak in the max-RGB image.
    if at>=0:
     from view_fit import red_arm
     for idx in uncertain:
      if scores[idx]==0 and red_arm(im,links[idx],nodes,at):scores[idx]=.63
   # Background branches, clocks and cursor tips can join the ends of
   # two legitimate straight links. Require a continuous ridge at the bend.
   forks=[k for k,(i,j,x,y,u,v)in enumerate(links) if y!=v and .62<=scores[k]<.87]
   if forks:
    scores=scores.copy()
    curve=crossing(image,[links[i] for i in forks])
    # A dim green or violet selected path need not be white. Preserve
    # a strong, isolated match only if both ends have no competing arm.
    def distinct(q):
     i,j=links[q][:2]
     return scores[q]>=.8 and not any(scores[t]>=.6 and (x==i or y==j)
           for t,(x,y,*_)in enumerate(links) if t!=q)
    alone=np.array([distinct(q)for q in forks])
    accepted=(curve>=.80)|alone
    doubtful=np.flatnonzero(~accepted)
    if len(doubtful):accepted[doubtful]=hues(im,[links[forks[j]] for j in doubtful])>=.78
    scores[forks]=np.where(accepted,scores[forks],0)
   for (i,j,x,y,u,v),p in sorted(zip(links,scores),key=lambda t:-t[1]):
    if p<.62:continue
    if any(nodes[z][0]==x and nodes[w][0]==u and (nodes[z][1]-y)*(nodes[w][1]-v)<0 for z,w,_ in edges):continue
    edges.append([i,j,number(p)])
  return dict(edges=edges,vert=vert,at=at,cost=prices)
 def ordinary(self,m,a,z):
  v=self.places(m,self.peeks(m))
  if len(v)<2 or max(s[3]for s in v)<72:return {}
  # Do not silently turn an uncertain combat marker into a named stage.
  g=self.graph(a,m,v)
  if not g['edges'] and not g['vert'] and len(v)<3:return {}
  selected=self.selector.outline(m,dict(nodes=v))
  return dict(z=z,nodes=v,focus=selected,refresh=number(self.sc(m[50:98,667:852],'refresh')),**g)
 def probe(self,a):
  m=levels(a);z,qual=self.zone(m)
  if not self.field(m):return 'other',dict(z=z,zs=qual)
  if z in (9,10):
   v=self.readsky(m,a,z)
   if v:return 'sky',v
  elif z:
   v=self.ordinary(m,a,z)
   if v:return 'map',v
  return 'hud',dict(z=z,zs=qual)
