"""Read-only opening-grid inference. Only observed positions and grey joins are inputs."""
from collections import Counter,deque
import numpy as np
LABELS=('祸乱','杂疑','传说','拾遗','易与','筹谋','常乐','故肆','抉择')
def coord(i):return divmod(i,7)
def manhattan(i,j):
 a,b=coord(i);x,y=coord(j)
 return abs(a-x)+abs(b-y)
class Opening:
 def __init__(self,cut):
  self.hidden=sorted(cut['hidden']);self.seen=dict(cut['visible']);self.home=cut['o']
  self.graph={i:set()for i in self.hidden+list(self.seen)}
  if not self.seen.get(self.home)==11 or len(self.graph)!=len(self.hidden)+len(self.seen)or not all(type(i)==int and 0<=i<35 for i in self.graph):raise ValueError('cells')
  for i,j in cut['joins']:
   if manhattan(i,j)!=1:raise ValueError('edge')
   self.graph[i].add(j);self.graph[j].add(i)
  self.count=Counter(self.seen.values())
  self.from_start=self.walk(self.home)
  self.geometry=set(35*min(i,j)+max(i,j)for i,j in cut['joins'])
 def walk(self,i,avoid=-1):
  q=deque([i]);d={i:0}
  while q:
   u=q.popleft()
   for v in sorted(self.graph[u]):
    if v not in d and v!=avoid:d[v]=1+d[u];q.append(v)
  return d
 def features(self,i,mode):
  y,x=coord(i);oy,ox=coord(self.home)
  if mode=='flat':return [1.]
  pos=[(x-3)/3,(y-2)/2,abs(x-ox)/3,abs(y-oy)/2,x==ox,y==oy,x in(0,6),y in(0,4)]
  pos.extend(x==u for u in range(7));pos.extend(y==u for u in range(5))
  if mode=='place':return pos
  d=manhattan(i,self.home);ds=self.from_start.get(i);around=self.graph[i];degree=len(around)
  leave=self.walk(self.home,i)
  beyond=max(0,len(self.from_start)-len(leave)-1) if ds is not None else 0
  horiz=sum(coord(n)[0]==y for n in around)
  span=self.walk(i)
  seen=Counter(self.seen[n]for n in around if n in self.seen)
  f=[d/5,min(d,3)==3,ds is None,(ds or 0)/8,((ds or d)-d)/6,degree/4,
     degree==1,degree==2,degree==3,degree==4,horiz==0,horiz==degree,
     degree==2 and horiz==1,len(span)/30, max(span.values())/9,beyond>0,min(6,beyond)/6,
     sum(self.from_start.get(n,0)<(ds or 0) for n in around)/3,
     sum(self.from_start.get(n,0)>(ds or 0) for n in around)/3,
     sum(len(self.graph[n])==1 for n in around)/2,
     sum(len(self.graph[n])for n in around)/(max(1,degree)*3),sum(seen.values())/3,
     sum(1 for n in self.seen if manhattan(i,n)<=2)/6,
     (len(self.graph)-24)/10,(len(self.geometry)-27)/12]
  for k in range(1,10):
   f.extend([min(self.count[k],2)/2,seen[k]>0])
  if mode=='terrain':
   # Tile, grey graph, path distance, depth behind this tile. No lighting,
   # appearance, gold, destination, run outcome, future cells or clock.
   center=ox==3
   u=abs(x-ox);v=abs(y-oy);outside=x in (0,6)
   line=sorted((u,v)) if center else [(x-ox)*(1 if ox==1 else -1),v]
   ring=max(abs(x-3),v)
   square=(x in (1,5) and y in (0,4))
   overflow=sum(1 for n in self.graph if n%7 in(0,6))
   prev=[n for n in around if ds is not None and self.from_start.get(n)==ds-1]
   beyond=[n for n in around if ds is not None and self.from_start.get(n)==ds+1]
   far=[n for n in span if n not in leave and n!=i and n not in self.seen]
   g=[outside,not outside,ring==1,ring==2,square,
      any(n%7 in (0,6) for n in around),overflow/10,
      (x-ox)*(1 if ox==1 else -1)/4 if not center else 0,
      (y-oy)/2,ds is None,(ds or 0)/10,d/5,(ds or 0)>d,(ds or 0)-d>=4,
      degree==0,degree==1,degree==2,degree>=3,degree==4,degree==2 and horiz==1,
      bool(prev),len(prev)>1,not beyond,len(beyond)==1,len(beyond)>1,
      len(far)==1,not far,len(far)>=2,sum(len(self.graph[n])==1 for n in around)/2,
      sum(n%7 in (0,6) for n in far)/6, min(len(far),8)/8.0, sum(n in self.seen for n in around)/3]
   for j in range(1,9):
    g.extend([d==j,ds==j,ds is not None and ds>=j])
   for dx in range(5):
    for dy in range(3):
     if center and dx>dy and dx<3:continue
     g.append(line==([min(dx,dy),max(dx,dy)] if center else [dx,dy]))
   for j in range(1,10):
    clues=[n for n in self.seen if self.seen[n]==j]
    g.extend([len(clues)/3,any(n in around for n in clues)])
   return g
  if mode in ('ring','corridor'):
   # The same grid can be viewed from the centre or a side. Pool rotations
   # for centre starts, only mirror the transverse axis on left/right starts.
   u=abs(x-ox);v=abs(y-oy)
   line=sorted([u,v]) if ox==3 else [u,v]
   radius=max(u,v)
   prev=[j for j in around if ds is not None and self.from_start.get(j)==ds-1]
   deep=[j for j in around if ds is not None and self.from_start.get(j)==ds+1]
   pocket=[n for n in span if n not in leave and n!=i and n not in self.seen]
   g=[d/5,u/4,v/2,radius/4,x in(0,6),x in(1,5),y in(0,4),
      x in (1,5)and y in(0,4),x in(0,6)and y in(0,4),
      ds is None,degree/4,degree==0,degree==1,degree==2,degree>=3,
      len(deep)/3,len(prev)/3,len(deep)==0,not pocket,len(pocket)==1,len(pocket)>=2]
   for j in range(2,9):
    g.extend([d==j,ds==j,len(line)>0 and line[0]+line[1]==j and min(line)==0])
   g.extend([ds is not None and ds>=9,ds is not None and ds==d,ds is not None and ds>=d+4])
   for vx in range(5):
    for vy in range(3):
     g.append(line==([min(vx,vy),max(vx,vy)]if ox==3 else [vx,vy]))
   # Degree and bottleneck information from visible grey lines only.
   if mode=='corridor':
    leaves=[j for j in around if len(self.graph[j])==1]
    g.extend([bool(leaves),len(leaves)>1,len(around)==2 and horiz==1,
      min(9,len(pocket))/9,sum(n%7 in(0,6)for n in pocket)/5,
      sum(manhattan(i,n)==2 for n in self.graph)/8,
      len(self.from_start)/35,len(self.geometry)/36,len(self.hidden)/29])
    for j in range(1,10):
     clues=[n for n in self.seen if self.seen[n]==j]
     g.extend([len(clues)/3,any(n in around for n in clues),
       any(span.get(n,38)==2 for n in clues),any(manhattan(n,i)==2 for n in clues)])
   return g
  return pos+f if mode=='joint' else f
 def rows(self,mode):
  return np.array([self.features(i,mode) for i in self.hidden],float)
def lattice(g,i):
 y,x=coord(i);oy,ox=coord(g.home)
 u=abs(x-ox);v=abs(y-oy)
 # A side appendage is not a branch on the 5x5 interior. Do not let
 # it convert an interior dead-end into a high-degree junction.
 plain=ox==3
 rim=x in (0,6)
 around=g.graph[i]
 adj=[j for j in around if j%7 in (0,6)]
 core=around-set(adj)
 depth=g.from_start.get(i)
 d=manhattan(i,g.home)
 h=sum(j//7==y for j in core);degree=len(core)
 straight=degree==2 and h!=1
 ds=[g.from_start.get(j) for j in core]
 to=sum(j is not None and depth is not None and j>depth for j in ds)
 upstream=degree-to
 leave=g.walk(g.home,i)
 span=g.walk(i)
 downstream=[j for j in span if j not in leave and j%7 not in(0,6) and j!=i and j not in g.seen]
 peers=[len(k) for j,k in g.graph.items()if j%7 not in(0,6) and g.from_start.get(j)==depth]
 n=len(downstream)
 center=abs(x-3)+v
 corners=(v==2 and x in(1,5))
 out=[rim,d/5,(depth or d)/8,abs(x-3)/2,v/2,u/4,center/4,corners,x in (1,5),v==2,
     len(core)/4,degree<=1,degree==2,degree>=3,straight,degree==2 and h==1,
     to/3,to==0,to==1,to>=2,upstream>1,bool(adj),len(around)>=3,depth is None,
     depth is not None and d==depth,n>0,n==1,n>1,min(n,7)/7,
     len(peers)/5,sum(ph>=3 for ph in peers)/3,
     sum(g.from_start.get(j,999)<(depth or d)for j in g.graph)/24,
     sum(g.from_start.get(j,0)>(depth or d)for j in g.graph)/24,
     sum(len(g.graph[j])==1 for j in core)/2]
 for j in range(2,8):out.extend([d==j,depth==j,depth is not None and depth>=j])
 for j in range(1,5):
  out.append(u==j)
  if plain:out.extend([center==j and degree>=3,center==j and degree<=1])
  else:out.extend([u==j and degree>=3,u==j and degree<=1])
 close=(depth or d)<=3
 out.extend([close and degree>=3,close and degree==2,close and degree==1,close and to>1,not close and to==0,not close and to==1,not close and to>1,
    corners and degree==1,corners and degree==2,straight and close])
 return out
def softmax(logits):
 v=np.exp(logits-logits.max(axis=1,keepdims=True))
 return v/v.sum(1,keepdims=True)
# Public class inventory for the 25-cell 今昔境 only, not 是非境.
# https://prts.wiki/w/岁的界园志异  ·  岁兽残识（今昔境）
DEEP=(7,12,2,0,1,1,0,1,0)
def inventory(board):
 if len(board.graph)>25 or board.count[11]!=1:return
 n=np.array([total-board.count[j+1] for j,total in enumerate(DEEP)],dtype=int)
 if (n<0).any()or n.sum()!=25-len(board.seen):return
 return n
def balanced(board,prob,prior):
 # Condition independent soft predictions on the exact inventory by a
 # forward/backward pass over partial count vectors. Unobserved slots get
 # the prior. They are marginalized out, never recorded as new targets.
 n=inventory(board)
 if n is None or len(prob)==0:return prob
 active=np.where(n>0)[0]
 if not len(active):return prob
 remain=n[active];size=int(remain.sum());limits=remain+1
 w=np.tile(prior[active],(size,1))
 w[:len(prob)]=prob[:,active]
 w=w/w.sum(1,keepdims=True)
 states=np.indices(limits,dtype=np.int16).reshape(len(active),-1).T
 totals=states.sum(1);stride=np.cumprod(np.r_[1,limits[::-1][:-1]])[::-1]
 ids=np.arange(len(states));forward=np.zeros(len(states));forward[0]=1.
 layers=[]
 for t in range(size):
  src=ids[totals==t];row,k=np.where(states[src]<remain)
  i=src[row];j=i+stride[k];v=w[t,k]
  forward+=np.bincount(j,weights=forward[i]*v,minlength=len(states))
  layers.append((i,k,j,v))
 if not forward[-1]>1.e-180:return prob
 out=np.zeros_like(prob);back=np.zeros(len(states));back[-1]=1.
 for t in range(size-1,-1,-1):
  i,k,j,v=layers[t];v=v*back[j]
  back+=np.bincount(i,weights=v,minlength=len(states))
  if t<len(prob):out[t,active]=np.bincount(k,weights=v*forward[i],minlength=len(active))/forward[-1]
 # Leave a small margin for UI or catalogue drift. Never show this
 # posterior as an observation, even when only one feasible class remains.
 return .975*out+.025*prob
def singletons(board,prob,kinds):
 # Empirical near-singletons on 是非境. A missing class is allowed.
 # Marginalize one optional slot per type and all unrecovered positions.
 # This is a soft regularizer, never a hard rule or a map label.
 if not kinds or not len(prob):return prob
 use=[i-1 for i in kinds if not board.count[i]]
 if any(board.count[i]>1 for i in kinds):return prob
 other=sorted(set(range(9))-set(i-1 for i in kinds))
 n=len(prob)
 p=np.c_[prob[:,other].sum(1),prob[:,use]]
 # Subset DP over learned singleton classes. The uniform residual
 # allows maps without the type and unrecognized/occluded cells.
 size=1<<len(use);src=np.arange(size)
 graph=[(src,src)]
 for j in range(len(use)):
  ok=src[(src&(1<<j))==0];graph.append((ok,ok+(1<<j)))
 def go(prev,w,backward=False):
  t=np.zeros(size)
  for q,(a,b)in enumerate(graph):
   if backward:t[a]+=prev[b]*w[q]
   else:t[b]+=prev[a]*w[q]
  return t
 a=np.zeros((n+1,size));a[0,0]=1
 for i in range(n):a[i+1]=go(a[i],p[i])
 missed=max(0,29-len(board.graph))
 penalty=min(.8,(1+missed)/max(4,n))
 b=np.array([penalty**(len(use)-bin(q).count('1'))for q in src])
 norm=a[-1]@b
 if not norm>1e-120:return prob
 q=np.zeros_like(prob)
 for i in range(n-1,-1,-1):
  for t,(j,k)in enumerate(graph):
   ratio=(a[i,j]@b[k])/norm
   if t:q[i,use[t-1]]=prob[i,use[t-1]]*ratio
   else:q[i,other]=prob[i,other]*ratio
  b=go(b,p[i],True)
 return .85*q+.15*prob
def decode(spec,board):
 if 'singles'in spec:return singletons(board,decode(spec['base'],board),spec['singles'])
 if 'quota'in spec:
  raw=decode(spec['quota'],board)
  return balanced(board,raw,np.array(spec['quota']['prior']))
 prior=np.array(spec['prior'],float)
 rule=spec['name'];n=len(board.hidden)
 if n==0:return np.zeros((0,9),float)
 if rule=='base': return np.tile(prior,(n,1))
 if rule=='cell':
  count=np.asarray(spec['count'],float)[board.hidden]+spec['smoothing']*prior
  return count/count.sum(1,keepdims=True)
 if rule=='shell':
  pos=np.array([lattice(board,i)for i in board.hidden],float)
  v=softmax(np.log(prior)+(pos-spec['center'])@np.asarray(spec['beta']))
  for j,i in enumerate(board.hidden):
   if i%7 in(0,6):v[j]=spec['edge']
  return v
 scores=np.log(prior)+(board.rows(spec['mode'])-spec['center'])@np.array(spec['beta'])
 return softmax(scores)
def forecast(spec,cut):
 board=Opening(cut)
 if spec['name']=='blend':
  prob=sum(float(w)*decode(sp,board) for w,sp in spec['terms'])
 else:prob=decode(spec,board)
 return {i:p for i,p in zip(board.hidden,prob)}
def eligible(zone,cut):
 n=len(cut['visible'])+len(cut['hidden'])
 if zone not in (9,10) or not 4<=len(cut['visible'])<=10 or n<18 or len(cut['joins'])<.58*n:return False
 if zone==9 and cut['o']!=17 or zone==10 and cut['o']not in(15,17,19):return False
 return zone==9 or inventory(Opening(cut)) is not None
def conditional(model,zone,cut):
 # Suppressed on unverified domains. Never silently paint a guess as a node.
 q=model.get('zones',{}).get(str(zone),{})
 if not q.get('publish') or not eligible(zone,cut) or cut['o'] not in q.get('origins',[]):return {}
 p=forecast(q['fit'],cut)
 out={}
 for i,v in p.items():
  k=int(np.argmax(v));score=float(v[k])
  if score>=q['cutoff'] and k+1 in q['classes']:
   out[i]=[k+1,min(99,round(score*100))]
 return out
