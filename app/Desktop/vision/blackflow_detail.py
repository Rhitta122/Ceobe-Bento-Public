"""Optional replay-only image evidence. No UI actions, automatic routing or persistent state."""
import math
import cv2 as cv
import numpy as np
import blackflow_scale as v1
from line_evidence import cross_profile

def focus(gray,pitch,base):
    # Same pulsing halo profile as wide._focus_circle in grid coordinates.
    s=pitch/172
    side=round(85*s)
    y,x=np.mgrid[-side:side+1,-side:side+1]
    r=np.hypot(x,y)/s
    pat=(np.exp(-((r-71)/4.)**2)-.45*np.exp(-((r-58)/6.)**2)-.45*np.exp(-((r-81)/4.)**2)).astype(np.float32)
    cut=cv.min(gray[42:649,:round(gray.shape[1]*.69)].astype(np.float32),150)
    radius=round(14*s)
    high=cut-cv.GaussianBlur(cut,(2*radius+1,)*2,9*s)
    z,x,y=base.peak(high,pat)
    return z,x,y+42


def icon_pitch(gray,person,base,kernels):
    # Junctions can be obscured by animation. Measure pitch independently
    # from several distinct icon positions; never use them as node labels.
    _,x,y,approx=person
    h,w=gray.shape
    s=(71/.60)/approx
    view=cv.resize(gray,None,fx=s,fy=s,interpolation=cv.INTER_AREA)
    glyphs=[k for k in kernels.values() if k.shape==(40,50)]
    marks=[]
    for i in range(math.ceil((69-y)/approx),math.floor((623-y)/approx)+1):
        for j in range(math.ceil((34-x)/approx),math.floor((w-34-x)/approx)+1):
            if (i,j)==(0,0):continue
            cx,cy=(x+j*approx)*s,(y+i*approx)*s-6
            left,top=max(0,round(cx)-41),max(0,round(cy)-36)
            tile=view[top:round(cy)+36,left:round(cx)+41]
            if tile.shape[0]<40 or tile.shape[1]<50:continue
            hits=sorted([base.peak(tile,k) for k in glyphs],reverse=True)
            score,u,v=hits[0]
            if score>=.76 and score-hits[1][0]>=.09:
                marks.append((j,i,(left+u)/s,(top+v+6)/s))
    fit=v1._measure(marks,person)
    return fit if fit and fit[2]>=3 else None


def ring_models():
    y,x=np.mgrid[-16:17,-16:17]
    r=np.hypot(x,y)
    bright=130*np.exp(-((r-10)/2.2)**2)+165*np.exp(-(r/4.5)**2)
    dark=65*np.exp(-(r/4.)**2)-99*np.exp(-((r-7)/2.6)**2)+24*np.exp(-((r-11)/2.5)**2)+101
    return np.uint8(bright),np.uint8(dark)


def alternate(gray,xy,d,refs,wide,kernels,names):
    base=wide.base
    x,y=map(float,xy)
    if min(x,y,gray.shape[1]-x,gray.shape[0]-y)<.30*d:return
    tile=cv.getRectSubPix(gray,(43,43),(x,y))
    if np.ptp(cv.GaussianBlur(tile,(5,5),1.2))<17:return
    bright,dark=ring_models()
    icons=set()
    glyphs=set()
    dots=[]
    for norm,factor in refs:
        k=base.local_icon(norm,x*101/factor,y*101/factor,kernels,names)
        if k!="未知":icons.add(k)
        glyph=wide.zoom_symbol(gray,(x,y),factor,kernels,names,bright)
        if glyph:glyphs.add(glyph)
        score,u,v=max(base.peak(tile,cv.resize(p,None,fx=factor/172,fy=factor/172))
                      for p in (bright,dark))
        if math.hypot(u-21.5,v-21.5)<=5:dots.append(score)
    matches=icons|glyphs
    if len(matches)>1:return
    empty=names["empty"]
    if (not matches or matches=={empty}) and (
            sum(v>=.77 for v in dots)>=2 or empty in glyphs and max(dots,default=0)>=.59):
        return empty
    if icons and icons==glyphs and empty not in icons:return next(iter(icons))


def exposed(frame,a,b,base,predict):
    # Same perspective and model input as scan.corridor_scores, re-evaluated
    # at two reduced exposures of the same observed pixels. Both must pass.
    delta=b-a
    half=np.float32([-delta[1],delta[0]])*.15
    start,end=a+.16*delta,b-.16*delta
    s=np.float32([start-half,start+half,end+half,end-half])
    target=np.float32([[0,0],[0,39],[159,39],[159,0]])
    patch=cv.warpPerspective(frame,cv.getPerspectiveTransform(s,target),(160,40),flags=cv.INTER_CUBIC)
    tests=[cv.convertScaleAbs(patch,alpha=x) for x in (.85,.70)]
    values=predict(tests) if predict else None
    if values is None:values=base.local_scores(tests)
    return len(values)==2 and all(math.isfinite(v) and v>=base.NET_THRESHOLD for v in values)


class Review:
    def __init__(self,wide,debug):
        self.wide=wide
        self.debug=debug
        self.added=set()

    def endpoints(self,gray,grid,pitch,labels,strong,dots,kernels,names,detail,player):
        if not detail:return
        halo=focus(gray,pitch,self.wide.base)
        refs=[]
        for factor in (.97*pitch,pitch,1.03*pitch):
            refs.append((cv.resize(gray,None,fx=101/factor,fy=101/factor,interpolation=cv.INTER_AREA),factor))
        initial=set(labels)
        for u in np.ndindex(grid.shape[:2]):
            if u in initial or sum(abs(u[0]-v[0])+abs(u[1]-v[1])==1 for v in initial)<2:continue
            xy=grid[u]
            tag=alternate(gray,xy,pitch,refs,self.wide,kernels,names)
            if tag is None and halo[0]>=.435 and math.dist(xy,halo[1:3])<.08*pitch:
                cell=cv.getRectSubPix(gray,(43,43),tuple(map(float,xy)))
                if np.ptp(cell)>75 and cell.std()>16:tag="未知"
            if tag is None:continue
            labels[u]=tag
            self.added.add(u)
            if tag==names["empty"]:dots.add(u)
            elif tag!="未知":strong.add(u)
        if self.debug is not None:self.debug.update(newlabels={k:labels[k]for k in self.added},halo=halo)

    def links(self,frame,grid,scores,existing,labels,centre,predict):
        base=self.wide.base
        retained=set(existing)
        additions={}
        for pair,score in scores.items():
            if not math.isfinite(score) or pair in retained or any(u not in labels for u in pair):continue
            a,b=(grid[u] for u in pair)
            visible,shape=cross_profile(frame,a,b)
            if not visible:continue
            if score>=base.NET_THRESHOLD:additions[pair]="ridge"
            elif (centre in pair and shape["profile"]=="bright" and
                  shape["contrast"]>=48 and shape["coverage"]>=.90
                  and exposed(frame,a,b,base,predict)):
                additions[pair]="bright"
        retained.update(additions)
        if self.debug is not None:self.debug.update(newlinks=additions)
        return sorted(retained)


def recover(source,hint,words,line,predict,wide,debug=None,*,work=None):
    base=wide.base
    h,w=source.shape[:2]
    if h<480 or not 1.60<=w/h<=2.52 or hint not in range(6):return None
    title=base.read_floor(line)
    if title>5 or title and hint and title!=hint:return None
    width=round(w*720/h)
    view=cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_CUBIC)
    gray=cv.cvtColor(view,cv.COLOR_BGR2GRAY)
    if work is not None:kernels=work.detectors()
    else:
        with np.load(base.ROOT/"detectors.npz",allow_pickle=False) as f:kernels=dict(f)
    plus,minus=v1._button(gray,kernels,base.peak)
    large=minus[0]>=.84 and minus[0]-plus[0]>=.06
    small=plus[0]>=.81 and plus[0]-minus[0]>=.06
    marker=v1._person(gray,kernels,base,not small)
    if debug is not None:debug.update(plus=plus,minus=minus,marker=marker)
    if small and marker and marker[0]>=.81:
        if work is None:return v1.recover(source,hint,words,line,predict,wide,debug)
        if work.fixed is None:return None
        board=base.scan_frame(source,hint,words,predict,recheck_ui=True,work=work)
        if not board.get("ok") or not board.get("auto") or not board.get("template"):return None
        if board.get("markerScore",0)<.81:return None
        if v1._complete_primary(board,base):return board
        return dict(board,ok=False,auto=False,source="局部回看",template="zoom-grid",
                    floor=title or 0,message="主路未读全 · 仅回看已见格线，请缩小地图并移开遮挡。")
    panel=not large
    if small:
        pitch=101.
        z,x,y=focus(gray,pitch,base)
        if debug is not None:debug.update(halo=(z,x,y))
        if z<.435 or x>width*.62:return None
        origin=(x,y)
        player=None
    else:
        if not marker or marker[0]<.81:return None
        fit=v1._lattice(gray,marker,base)
        if not fit and large:fit=icon_pitch(gray,marker,base,kernels)
        if debug is not None:debug.update(fit=fit)
        if not fit:return None
        pitch,origin,n=fit
        if panel and (marker[0]<.82 or n<3 or origin[0]>width*.62):return None
        player=marker[1:3]
    audit=Review(wide,debug)
    data=wide._seen_grid(view,pitch,origin,kernels,not small,predict,dbg=debug,player=player,
                         words=line,panel=panel,review=audit)
    if not data:return None
    grid,cells,labels,edges=data
    here=next((u for u in cells if player and math.dist(grid[u],player)<.08*pitch),None)
    if not small:
        return v1._fragment((grid,cells,labels,edges,here,width),title,
                            "控件未确认，仅取左侧" if panel else "放大地图")
    # A selected detail can hide the player. Do not invent a current node.
    if len({i for i,j in cells})<2 or len({j for i,j in cells})<3:return None
    if not any(math.dist(grid[u],origin)<10 and labels[u] not in ("未知","空节点")
               for edge in edges for u in edge):return None
    ids={u:i for i,u in enumerate(cells)}
    nodes=[dict(row=i,col=j,x=round(float(grid[i,j,0])/width,6),y=round(float(grid[i,j,1])/720,6),
                type=labels[i,j],current=False)for i,j in cells]
    return dict(ok=False,auto=False,source="局部回看",template="zoom-grid",floor=title or 0,
                nodes=nodes,edges=[[ids[a],ids[b]]for a,b in edges],
                message="详情遮挡 · 仅回看左侧已见格线，未确认人物位置。请收起详情再规划。")
