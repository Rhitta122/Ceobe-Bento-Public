"""Sarkaz 16:9 route reader. Pixel-local evidence, never a forecast."""
from pathlib import Path
import math,sys,json
import cv2 as cv
import numpy as np
cv.setNumThreads(1)
NAMES=['待确认','作战','紧急作战','不期而遇','失与得','诡意行商','先行一步','思维边界','狭路相逢','安全的角落','得偿所愿','兴致盎然','去伪存真','命运所指','险路恶敌','迷雾重重']
ZONES=['未确认','熔魂之始','锻铁根须','灰铸迷城','或然歧域','虚实疆界','辉光天顶','逍遥兰若','无终安息','诡谲断章']
HERE=Path(__file__).resolve().parent
def load(path):
    with np.load(path,allow_pickle=False)as z:
        return {k:np.ascontiguousarray((z[k].astype('int16')+8)*15,dtype='uint8')for k in z.files}
def half(a):
    return cv.resize(a,((a.shape[1]+1)//2,(a.shape[0]+1)//2),interpolation=cv.INTER_AREA)
def score(a,b):
    if a.shape[0]<b.shape[0]or a.shape[1]<b.shape[1]:return 0.
    return float(cv.minMaxLoc(cv.matchTemplate(a,b,cv.TM_CCOEFF_NORMED))[1])
def number(s):return int(round(100*s))
def levels(bgr):
    return cv.cvtColor(bgr,cv.COLOR_BGR2GRAY) if bgr.ndim==3 else bgr
class Reader:
    def __init__(self,file=None):
        from digits import model
        self.digits=model(Path(file or HERE/'bank.npz').with_name('meter.npz'))
        self.bank=load(file or HERE/'bank.npz')
        self.tokens=[(int(k[5:]),v)for k,a in self.bank.items()if k.startswith('node_')for v in a]
        self.tags={int(k[4:]):v for k,v in self.bank.items()if k.startswith('tag_')}
        self.zones={int(k[6:]):v[0]for k,v in self.bank.items()if k.startswith('floor_')}
    def test(self,a,k):
        whole=max(score(a,t)for t in self.bank[k])
        if k=='hud' and .29<=whole<.60:
            # The squad cells on the right wrap as soon as slot 13 opens.
            # Rescore ONLY the left, fixed control at the original anchor.
            # The idea key, back button and map/zone tests still apply.
            anchor=max(score(a[:,:39],t[:,:32])for t in self.bank[k])
            if anchor>=.76:return anchor
        return whole
    def zone(self,m):
        g=m[5:36,362:501]
        row=sorted(((score(g,v),k)for k,v in self.zones.items()),reverse=True)
        return (row[0][1]if row[0][0]>.5 and row[0][0]-row[1][0]>.04 else 0,number(row[0][0]))
    def fields(self,m):
        # The bottom HUD identifies a map candidate and variables. It is
        # also present in the store. Never assert map status on the HUD alone.
        team=self.test(half(m[428:478,704:854]),'hud')
        back=self.test(half(m[1:45,7:87]),'back')
        idea=self.test(m[427:461,570:611],'idea')
        return [number(v)for v in(team,back,idea)]
    def pop(self,m):
        z=m[176:242,391:461]
        if self.test(half(z),'key')<.58:return ''
        b=half(m[140:186,235:630])
        if self.test(b,'vertical')>.58:return 'open'
        if self.test(b,'roll')>.61:return 'free'
        return 'key'
    def changed(self,m):
        return number(self.test(m[58:112,678:852],'change'))
    def peeks(self,m):
        small=half(m)
        # Search only the seven possible lane heights. Adjacent columns
        # can have different numbers of lanes.
        raw=[]
        for y in (95,135,175,215,255,295,335):
            z=small[y//2-9:y//2+10]
            votes=[]
            for k,mat in self.tokens:
                corr=cv.matchTemplate(z,mat,cv.TM_CCOEFF_NORMED)
                u=np.max(corr,axis=0)
                peaks=np.flatnonzero((u>.55)&(u>=cv.dilate(u[None,:],np.ones((1,17),np.uint8))[0]-.0001))
                for x in peaks:
                    votes.append((float(u[x]),k,int(x)*2+19))
            winners=[]
            for conf,k,x in sorted(votes,reverse=True):
                if x<20 or x>834 or any(abs(x-i)<56 for i in winners):continue
                winners.append(x)
                if x>=69:
                    tag=m[y+19:y+39,x-71:x-15]
                    # First two types have the same central symbol.
                    opts=(1,2)if k in (1,2)else(k,)
                    tc,key=max((max(score(tag,p)for p in self.tags[o]),o)for o in opts)
                else:tc,key=0,k
                if conf>=.758 or tc>.72:raw.append([x,y,key,number(conf),number(tc)])
        return raw
    def places(self,m,raw):
        if not raw:return []
        # Use the strongest first, then enforce the lattice, allowing
        # minor subpixel residuals around the 287.5-column pitch.
        def val(t):return 1. if t[3]>=72 and t[4]>=51 else .6 if t[3]>=74 else .38
        def dist(a,b):return abs((a-b+143.75)%287.5-143.75)
        base=max(raw,key=lambda a:sum(val(b)for b in raw if dist(a[0],b[0])<7))
        cols={}
        for row in raw:
            if dist(row[0],base[0])<7:cols.setdefault(round((row[0]-base[0])/287.5),[]).append(row)
        nodes=[]
        for i,g in sorted(cols.items()):
            sw=sum(val(r) for r in g)
            x=round(sum(r[0]*val(r) for r in g)/sw)
            if x<21 or x>832:continue
            quality=[sum(val(r)for r in g if r[1]//40%2==u)for u in (0,1)]
            for t in sorted(g,key=lambda x:x[1]):
                if quality[t[1]//40%2]<max(quality):continue
                node=list(t);node[0]=x
                if t[2] in (1,2) and t[4]<41:node[2]=1
                nodes.append(node)
        return nodes
    @staticmethod
    def start(im,nodes):
        if im.ndim!=3:return -1
        scores=[]
        for j,(x,y,*_) in enumerate(nodes):
            if x<27 or x>=828:continue
            q=im[y-32:y-23,x-24:x+24].astype(np.int16)
            b,g,r=cv.split(q)
            votes=((b-r>28)&(g-r>22)&(b>80)&(g>70)&(b>=g-6))
            n=int(votes[1:6].sum(1).max()-votes[[0,7,8]].sum(1).mean())
            if n>=24:scores.append(j)
        return scores[0]if len(scores)==1 else -1
    def vertical(self,m,x,y,lower=0):
        # Three regularly spaced bright dots mark an unopened vertical link.
        region=m[y+39:y+64,x-6:x+7].astype(np.int16)
        bright=region[2:25,0:13].max(axis=1)
        hi=min(int(bright[k:k+6].max())for k in (0,8,16))
        lo=max(int(bright[k:k+2].mean())for k in (5,13))
        if hi>129 and hi-lo>68:return 1
        # A rebuildable store or safe house can hide the third dot.
        # Demand TWO separate, horizontally local peaks at the right pitch.
        if lower in (5,9):
            def pip(k):
                patch=m[y+k-1:y+k+2,x-8:x+9].astype(np.int16)
                mid=patch[:,5:12].max(axis=1)
                side=np.maximum(patch[:,:4].max(axis=1),patch[:,13:].max(axis=1))
                return ((mid>144)&(mid-side>50)).sum()>=2
            if pip(43) and pip(51) and m[y+46:y+48,x-3:x+4].max()<110:return 1
        # Constant dark textures can produce a high normalized correlation.
        if bright.max()>=100 and self.test(m[y+38:y+66,x-10:x+11],'opened')>.54:return 2
        return 0
    def graph(self,im,m,v):
        start=self.start(im,v)
        prices=[j for j,(x,y,*_)in enumerate(v)if x<787 and self.test(m[y-12:y+16,x+17:x+72],'price')>=.66]
        edges=[];vertical=[];links=[]
        for j,(x,y,*_)in enumerate(v):
            for k,(nx,ny,*_)in enumerate(v):
                if x==nx and ny-y==80:
                    src=self.vertical(m,x,y,v[k][2])
                    # A piece of the old link may still show up under the
                    # cursor/animation. A price label only applies to an adjacent target.
                    if (j==start and k in prices)or(k==start and j in prices):src=3
                    if src:
                        vertical.append([j,k,src])
                        edges.append([j,k])
                elif abs(nx-x-288)<7:
                    links.append((j,k,x,y,nx,ny))
        if links:
            g=cv.max(cv.max(im[:,:,0],im[:,:,1]),im[:,:,2]) if im.ndim==3 else m
            values=self.horizontal(g,links)
            for (j,k,x,y,nx,ny),s in sorted(zip(links,values),key=lambda a:-a[1]):
                if s<.605:continue
                if any(v[u][0]==x and v[t][0]==nx and (v[u][1]-y)*(v[t][1]-ny)<0 for u,t in edges):continue
                edges.append([j,k])
        return edges,vertical,start,prices
    @staticmethod
    def horizontal(m,links):
        # Follow the visible S curves. With multiple paths entering a
        # plate the endpoints fan out. Search only inside the gap.
        rows=np.asarray(links,np.float32)
        x,y,z,w=(rows[:,k,None,None]for k in range(2,6))
        pos=np.linspace(.08,.92,17,dtype=np.float32)
        warp=1/(1+np.exp(-10.6*(pos-.5)))
        span=pos*(z-x-133)+x+66.5
        u,v=np.meshgrid(np.array([-10,-6,-3,0,3,6,10],np.float32),np.array([-10,-6,-3,0,3,6,10],np.float32))
        guess=(y+u.reshape(1,-1,1))*(1-warp)+(w+v.reshape(1,-1,1))*warp+.6
        iy=guess.round().astype('int32');ix=span.round().astype('int32')
        center=m[iy,ix].astype(np.int16)
        top=np.maximum(np.maximum(center,m[iy-1,ix]),m[iy+1,ix])
        top=np.maximum(top,np.maximum(m[iy-2,ix],m[iy+2,ix]))
        shade=np.minimum(m[iy-6,ix],m[iy+6,ix])
        evidence=(top>44)&(top-shade>22)
        rank=(evidence.sum(axis=2)+.7*((center>47)&(center-shade>21)).sum(axis=2))/(1.7*pos.size)
        # Avoid switching between two real edges through the cursor.
        # Both ends alone do not make a continuous path.
        contiguous=~((~evidence[:,:,5:10])&(~evidence[:,:,6:11])&(~evidence[:,:,7:12])).any(axis=2)
        return (rank*contiguous).max(axis=1)
    def analyze(self,im,detail=False):
        m=levels(im);f,acc=self.zone(m);a,b,c=self.fields(m)
        out={'zone':f,'zs':acc,'hud':[a,b,c]}
        if not detail and (b<43 or a<50 or c<38):return out
        q=self.peeks(m);v=self.places(m,q)
        if detail:out['peaks']=q
        out['nodes']=v
        if len(v)>=2:
            from digits import read_meter
            out['meter']=read_meter(im,self.digits)
            out['edges'],out['vert'],out['at'],out['cost']=self.graph(im,m,v)
        return out

