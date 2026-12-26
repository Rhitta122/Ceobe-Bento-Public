"""BlackFlow grid registration from visible lattice, player marker and roads.
Keeps the prior 16:9 reader intact. No input control, no uploads."""
import math
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parent
if str(ROOT) not in sys.path:sys.path.insert(0,str(ROOT))
import scan as base
import cv2 as cv
import numpy as np
base.cv2=cv
base.np=np
cv.setNumThreads(3)

def labels(words,width,height):
    names=base.load_json(ROOT/'labels.json')
    legal=set(names.values())|{'命运所指','居民据点','林间空地','未知的诡秘'}
    texts=[]
    for x,y,word in words:
        if not 62<y<658:continue
        name=base.classify_word(word,legal)
        if name:
            offset=.38 if name in ('险路尽头','险路恶敌','险路小径') else .215
            texts.append((x*width/1280,y,offset,name))
    return texts,names

def propose(markers):
    # Fit pitch from pairwise differences, without assuming a particular layout.
    if len(markers)<4:return [101.]
    coords=np.array([z[:3]for z in markers[:72]],np.float32)
    a,b=np.triu_indices(len(coords),k=1)
    dx=coords[a,0]-coords[b,0]
    dy=coords[a,1]-coords[b,1]
    doff=coords[a,2]-coords[b,2]
    step=np.arange(88,182,.5,dtype=np.float32)[:,None]
    def near(q):
        return np.minimum(1,np.abs(q-np.rint(q))/.145)
    lost=near(dx/step)+near(dy/step-doff)
    ranking=np.argsort(lost.mean(axis=1),kind='stable')
    best=float(step[ranking[0],0])
    return [best]

def peak_at(view,kernel,scales):
    return max((base.peak(view,cv.resize(kernel,None,fx=s,fy=s)),s)for s in scales)

def trim_margins(edges,floor,here,seen,shape):
    # Layers one and two have one board. Only discard spurs outside an
    # entirely observed template; never create a road or skip a visible label.
    if floor not in (1,2):return None
    answers=[]
    height,width=shape
    for item in base.load_json(ROOT/'maps.json')['templates']:
        if item['floor']!=floor or not len(item['edges'])<=len(edges)<=len(item['edges'])+7:continue
        for ro in range(height-item['rows']+1):
            for co in range(width-item['columns']+1):
                mask={tuple(sorted(((r+ro,c+co),(s+ro,d+co))))for (r,c),(s,d)in item['edges']}
                if not mask<=edges:continue
                points={p for e in mask for p in e}
                if here not in points or not set(seen)<=points:continue
                if any(u in points and v in points for u,v in edges-mask):continue
                ends={(r+ro,c+co)for r,c in item['terminals']}
                if any(k in ('险路尽头','险路小径')and a not in ends for a,k in seen.items()):continue
                if len([e for e in edges-mask if set(e)&points])>2:continue
                answers.append((item,mask))
    if len(answers)==1:return answers[0]
    return None

def confirm_dark(source,layout,edges,grid,scores,wordmap):
    """Only on a nearly complete, enlarged board with one dark corridor.
    Both endpoints must already be visible. Recheck the *original* pixels
    under two mild exposures. Never infer a link from the template itself.
    """
    if len(edges)+1!=len(layout['edges']):return None
    pts={p for e in edges for p in e}
    candidates=[e for e,v in scores.items()if e not in edges and 0<v<base.NET_THRESHOLD
                and set(e)&pts and all(pt in wordmap and (pt in pts or
                    wordmap[pt] in ('险路尽头','险路恶敌','险路小径'))for pt in e)]
    if len(candidates)!=1:return None
    edge=candidates[0]
    fit=base.identify_layout(edges|{edge},layout['floor'])
    if not fit or fit['id']!=layout['id']:return None
    link=np.array([[grid[p]for p in edge]],np.float32)*(source.shape[0]/720)
    if edge[0][1]==edge[1][1]:link=link.transpose(1,0,2)
    for gamma in (.95,.86):
        sample=cv.LUT(source,np.uint8(np.power(np.arange(256)/255,gamma)*255))
        out=base.corridor_scores(sample,link)
        if min(out.values())<base.NET_THRESHOLD:return None
    return edge

def locate(frame,labels,kernels):
    h,w=frame.shape[:2]
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    # The zoom buttons belong to the viewport, not the map's zoomed content.
    zoom=gray[498:636,12:min(w//5,240)]
    keys=[peak_at(zoom,kernels[k],(.92,1.,1.08))[0]for k in ('MapZoomIn','MapZoomOut')]
    z,x,y=max(keys)
    if z<.798 or x<18 or abs(y+498-572)>43:return None
    enlarged=keys[1]>keys[0]
    pitch=propose(labels)[0]
    if enlarged and pitch<111 and len(labels)<5:return None
    # The player silhouette grows with the map. Search a small scale interval.
    scales=[pitch/101*t for t in (.97,1.,1.03)]
    (score,x,y),s=peak_at(gray[42:649,17:-17],kernels['current_marker'],scales)
    px=x+17+24*s;py=y+42+4*s
    if score<.672:return None
    # Refine the pitch and origin against text, using only inliers.
    d=pitch
    for _ in range(2):
        good=[]
        for x,y,delta,name in labels:
            c=round((x-px)/d);r=round((y-py)/d-delta)
            if math.hypot(px+c*d-x,py+(r+delta)*d-y)<min(24,.18*d):
                good.append((x,y,c,r+delta))
        if len(good)<3:break
        xc=np.median([x-c*d for x,y,c,r in good])
        yc=np.median([y-r*d for x,y,c,r in good])
        if math.hypot(xc-px,yc-py)>16:break
        px,py=float(xc),float(yc)
        denom=sum(c*c+r*r for x,y,c,r in good)
        if denom<=1:break
        tune=sum(c*(x-px)+r*(y-py)for x,y,c,r in good)/denom
        if abs(tune-pitch)<2.6:d=tune
    return z,enlarged,score,px,py,d,len(good)

def scan_image(source,hint,ocr_file,debug=None,predict=None):
    stop=base.fail
    h,w=source.shape[:2]
    ratio=w/h
    if h<480 or ratio<1.60 or ratio>2.52 or hint not in range(6):return stop("请截取完整横屏游戏窗口。")
    words=base.read_words(ocr_file,w,h)
    title=base.read_floor(words)
    if title>5 or (title and hint and hint!=title):return stop("请核对当前楼层。本图只支持常规前五层。")
    if any(any(tag in text for tag in ('本局参谋','小刻的肉鸽便当','核对余额','预览浮栏')) for _,_,text in words):
        return stop("跳过助手自身画面。")
    width=round(ratio*720)
    normal=cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_CUBIC)
    texts,names=labels(words,width,720)
    if len(texts)<3:return stop("没有足够的地图标记，请收起遮挡后重读。")
    with np.load(ROOT/'detectors.npz',allow_pickle=False) as data:kernels=dict(data)
    info=locate(normal,texts,kernels)
    if debug is not None:debug['info']=info;debug['labels']=len(texts)
    if not info:return stop("地图比例或人物位置待确认，请切到完整全图。")
    zoom,large,marker,x,y,d,n=info
    if n<3 or math.hypot((x-width/2)/width,(y-360)/880)>.70:
        return stop("节点文字和人物格位未对齐，请等画面稳定。")
    def axis(p,limit,lo,hi):
        first=p+d*math.ceil((lo-p)/d)
        return np.arange(first,limit-hi,d,dtype=np.float32)
    xs=axis(x,width,34,34);ys=axis(y,720,53,97)
    if min(len(xs),len(ys))<2:return stop("可见区域不足。")
    grid=np.stack(np.meshgrid(xs,ys),axis=-1)
    here=int(np.argmin(abs(ys-y))),int(np.argmin(abs(xs-x)))
    if math.dist((x,y),grid[here])>18:return stop("无法确定当前格。")
    wordmap={}
    for tx,ty,offset,name in texts:
        cy=ty-offset*d
        pos=int(np.argmin(abs(ys-cy))),int(np.argmin(abs(xs-tx)))
        if math.dist((tx,cy),grid[pos])>min(.22*d,28):continue
        wordmap[pos]=name if pos not in wordmap or name==wordmap[pos] else '未知'
    scores=base.corridor_scores(normal,grid,predict)
    edges=base.keep_boards({e for e,v in scores.items()if v>=base.NET_THRESHOLD},here,wordmap)
    layout=base.identify_layout(edges,title or hint)
    if not layout:
        clean=trim_margins(edges,title,here,wordmap,grid.shape[:2])
        if clean:
            if debug is not None:debug['spurs']=sorted(edges-clean[1])
            layout,edges=clean
    if layout and large and title==layout['floor'] and marker>=.75 and zoom>=.85:
        back=confirm_dark(source,layout,edges,grid,scores,wordmap)
        if back is not None:
            edges.add(back)
            if debug is not None:debug['dark_confirmation']=back
    cells={pt for edge in edges for pt in edge}
    supported=len(cells.intersection(wordmap))
    if debug is not None:
        debug['confidence']=[(k,round(v,3))for k,v in scores.items()if v>-10]
        debug.update(roads=len(edges),found=layout['id']if layout else '',observed=supported,
            cols=len(xs),rows=len(ys),current=here,edges=sorted(edges),labels_at=list(wordmap.items()))
    if not layout or here not in cells or len(edges)<7 or supported<3:
        return stop("请缩小到全图，核对人物位置与实际连线。")
    confidence=marker>=.695 and zoom>=.815 and (title==layout['floor'] or supported>=5)
    # For expanded maps a visible partial graph isn't enough. Require the complete
    # main board and all its terminals in frame before accepting a route.
    partial=False
    if large:
        main=[e for e in edges if min(e[0][1],e[1][1])<min(c for r,c in cells)+layout['columns']]
        if len(main)!=len(layout['edges']):
            # A unique template and registered player can establish a *view*,
            # never a route. Keep only observed roads. Do not fill from layout.
            if not confidence or len(main)<7 or n<4 or supported<4:
                return stop("地图已放大，主路不完整。请缩小后再看路线。")
            partial=True
    min_r=min(r for r,c in cells)
    min_c=min(c for r,c in cells)
    order={p:i for i,p in enumerate(sorted(cells))}
    nodes=[]
    gray=cv.cvtColor(normal,cv.COLOR_BGR2GRAY)
    gray=cv.resize(gray,None,fx=101/d,fy=101/d,interpolation=cv.INTER_AREA if d>=101 else cv.INTER_LINEAR)
    for r,c in order:
        cx,cy=map(float,grid[r,c])
        name=wordmap.get((r,c)) or base.local_icon(gray,cx*101/d,cy*101/d,kernels,names)
        nodes.append(dict(row=r-min_r,col=c-min_c,x=round(cx/width,6),y=round(cy/720,6),
                          type=name,current=(r,c)==here))
    paths=[[order[u],order[v]]for u,v in sorted(edges)]
    floor=layout['floor']
    if partial:
        return dict(ok=False,auto=False,source='局部回看',floor=floor,template=layout['id'],
                    nodes=nodes,edges=paths,message='局部地图仅供回看，请缩小全图后规划路线。')
    return dict(ok=True,auto=bool(confidence),floor=floor,template=layout['id'],nodes=nodes,edges=paths,
            markerScore=round(marker,3),zoomScore=round(zoom,3),pitch=round(float(d),1),
            message=f"第 {floor} 层 · {len(nodes)} 格 · {len(paths)} 条连线 · 已按画面比例核对")

def residual_symbol(source,x,y,pitch,kernels,*,terminal_only=False):
    """Read a centred terminal or fog glyph, never a hidden destination.
    Compare the core and silhouette at the SAME translation and scale.
    The exit shares the terminal's outline. The two fog icons share a rim.
    """
    h,w=source.shape[:2]
    side=round(pitch)
    if side<40 or min(x,y,w-x,h-y)<side/2:return None
    tile=cv.getRectSubPix(source,(side,side),(float(x),float(y)))
    b,g,r=tile[side*32//102:side*58//102,side//3:side*2//3].mean(axis=(0,1))
    if g-b>=12 and g-r>=4:
        target='final'
        shape=(66,67)
        iy,ix=14,14
    elif not terminal_only and min(b,r)-g>=7 and r-g>=11:
        target='hide_battle'
        shape=(40,50)
        iy,ix=6,10
    else:return None
    gray=cv.cvtColor(tile,cv.COLOR_BGR2GRAY)
    if target=='final':
        # Cap colourless glints but retain a second, unmodified view.
        blue,green,_=cv.split(tile)
        views=(gray,cv.min(green,cv.add(cv.subtract(green,blue),45)))
    else:views=(gray,)
    for view in views:
        hit=_match_residual(view,kernels,shape,iy,ix,target)
        if hit:return hit
    return None


def _match_residual(gray,kernels,shape,iy,ix,target):
    hits={}
    for dim in (102,108,113):
        cut=(dim-102)//2
        a=cv.resize(gray,(dim,dim))[cut:cut+102,cut:cut+102]
        zone=a[4:91,11:91] if target=='final' else a[17:73,17:85]
        for key,t in kernels.items():
            if t.shape!=shape:continue
            outside=cv.matchTemplate(zone,t,cv.TM_CCOEFF_NORMED)
            inside=cv.matchTemplate(zone[iy:-iy,ix:-ix],t[iy:-iy,ix:-ix],cv.TM_CCOEFF_NORMED)
            _,val,_,(u,v)=cv.minMaxLoc(.5*outside+.5*inside)
            if key not in hits or val>hits[key][0]:
                hits[key]=(val,inside[v,u],outside[v,u],u,v)
    if target not in hits or len(hits)<2:return None
    val,core,full,u,v=hits[target]
    gap=val-max(z[0] for k,z in hits.items() if k!=target)
    if target=='final':
        if (val>=.85 and core>=.84 and full>=.81 and gap>=.052
                and abs(u-7)<=5 and abs(v-9)<=6):return target
    elif (val>=.76 and core>=.83 and full>=.60 and gap>=.09
            and abs(u-9)<=5 and abs(v-8)<=5):return target
    return None


def zoom_symbol(gray,xy,pitch,kernels,names,ring,marker=False):
    """Read an existing zoom cell. No new geometry, positions or routes."""
    x,y=map(float,xy)
    if min(x,y,gray.shape[1]-x,gray.shape[0]-y)<pitch*.29:return None
    # Zoomed glyphs have different padding than the 1:1 map. Check both
    # the silhouette and the core, allowing overlap around the avatar.
    side=round(pitch*.60)
    raw=cv.getRectSubPix(gray,(side,side),(x,y))
    patch=cv.resize(raw,(71,71),interpolation=cv.INTER_AREA)
    hits=[]
    for key,t in kernels.items():
        if t.shape!=(40,50):continue
        full=cv.matchTemplate(patch[4:55,5:66],t,cv.TM_CCOEFF_NORMED)
        core=cv.matchTemplate(patch[10:49,15:56],t[6:-6,10:-10],cv.TM_CCOEFF_NORMED)
        # Same offset for both passes. Avoid partial off-centre matches.
        blend=.65*core+.35*full
        _,score,_,(a,b)=cv.minMaxLoc(blend)
        hits.append((score,core[b,a],full[b,a],key))
    hits.sort(reverse=True)
    if len(hits)<2:return None
    top,inside,outside,k=hits[0]
    if top>=.76 and top-hits[1][0]>=.09 and inside>=.80 and outside>=(.56 if marker else .63):
        return names[k]
    # Large zoom symbols use a different art box and share an outline.
    # Confirm the centre separately to distinguish the terminal from the exit.
    large=[]
    for key,t in kernels.items():
        if t.shape!=(66,67):continue
        inner=cv.matchTemplate(patch[11:60,11:60],t[14:52,14:52],cv.TM_CCOEFF_NORMED).max()
        outer=cv.matchTemplate(patch,t,cv.TM_CCOEFF_NORMED).max()
        large.append(((inner+outer)/2,inner,outer,key))
    large.sort(reverse=True)
    if len(large)>1:
        a,b,c,key=large[0]
        if a>=.68 and a-large[1][0]>.05 and b>=.60 and c>=.54 and max(b,c)>.75:return names[key]
    if marker or top>.52:return None
    # A faint junction needs two centred shape matches. Only inside the
    # registered grid, never used for the registration or road tests.
    r=cv.getRectSubPix(gray,(41,41),(x,y))
    circ=cv.matchTemplate(r,ring,cv.TM_CCOEFF_NORMED)
    u=cv.resize(raw,(61,61),interpolation=cv.INTER_AREA)
    dot=cv.matchTemplate(u[18:43,18:43],kernels['empty'],cv.TM_CCOEFF_NORMED)
    if circ[1:-1,1:-1].max()>=.59 and dot[1:-1,1:-1].max()>=.50:return names['empty']
    return None


def _same_rim_symbol(frame,gray,where,ref,key):
    # An upper label and its distinctive second half must register at the
    # SAME offset against a fully visible, independently identified twin.
    # Both samples come from this frame. A floor title alone is never a cell.
    terminal=key=='final'
    w,dy=(62,58) if terminal else (78,39)
    x,y=map(float,where)
    rx,ry=map(float,ref)
    text=cv.getRectSubPix(gray,(w,17),(rx,ry+dy)).clip(20,80)
    area=cv.getRectSubPix(gray,(w+12,29),(x,y+dy)).clip(20,80)
    if min(text.std(),area.std())<9:return False
    score=cv.matchTemplate(area,text,cv.TM_CCOEFF_NORMED)
    _,full,_,(u,v)=cv.minMaxLoc(score)
    if full<.74 or abs(u-6)>4 or abs(v-6)>4:return False
    suffix=cv.matchTemplate(area[:,w//2:],text[:,w//2:],cv.TM_CCOEFF_NORMED)
    if suffix[v,u]<.75:return False
    # Reject a pasted caption or a differently coloured icon underneath
    # the resource bar. Compare only icon pixels inside the actual viewport.
    cut=max(0,math.ceil(33-y))
    def chroma(a,b):
        tile=cv.getRectSubPix(frame,(56,54),(a,b-6))[cut:]
        blue,green,red=cv.split(tile.astype(np.float32))
        c=np.minimum(green-blue,2*(green-red)) if terminal else np.minimum(blue-green,red-green)
        return c.clip(0,15)
    ink=chroma(x,y)
    twin=chroma(rx,ry)
    mask=twin>11
    if mask.sum()<400 or ink.std()<1.4:return False
    if np.mean(ink[mask]>6)<.46:return False
    return cv.matchTemplate(ink,twin,cv.TM_CCOEFF_NORMED)[0,0]>=(.64 if terminal else .38)


def _zoom_rim(frame,gray,grid,pitch,cells,tags,edges,covered,kernels,names,ring,scores,predict):
    # The registration and all fragment acceptance tests have already passed.
    # Extending by at most one row must never turn a failed scan into a map.
    y=float(grid[0,0,1]-pitch)
    if not 12<=y<77:return {}
    refs=[]
    for u in np.ndindex(grid.shape[:2]):
        if covered(grid[u],True):continue
        key=residual_symbol(frame,*grid[u],pitch,kernels)
        if key and tags.get(u,names[key])==names[key]:
            refs.append((u,key))
    extra={}
    confirmed=set()
    for j,x in enumerate(grid[0,:,0]):
        if covered(np.float32([x,max(y,.11*pitch)]),True):continue
        hits=[(u,key) for u,key in refs
              if _same_rim_symbol(frame,gray,(x,y),grid[u],key)]
        if len({k for _,k in hits})!=1:continue
        key=hits[0][1]
        extra[j]=names[key]
        confirmed.update(u for u,k in hits if k=='final')
    if not extra:return {}
    # A partial fog cell needs an observed road down to an existing cell.
    # An isolated terminal can be shown but no horizontal road through the
    # status bar is inferred. Reuse the same corridor and occlusion gates.
    strip=grid[:2].copy()
    strip[1]=grid[0]
    strip[0,:,1]=y
    links=base.corridor_scores(frame,strip,predict)
    for j in list(extra):
        if ((0,j) in cells and links[(0,j),(1,j)]>=base.NET_THRESHOLD
                and not covered((strip[0,j]+strip[1,j])*.5,False)):
            edges.append(((-1,j),(0,j)))
        elif extra[j]!=names['final']:del extra[j]
    # A confirmed copy can sit one column outside the initial label bounds.
    # Admit that side only with a second visible glyph and three strong roads.
    for i,j in sorted(confirmed):
        if (i,j) in cells or i+1>=len(grid):continue
        adjacent=(i+1,j)
        name=zoom_symbol(gray,grid[adjacent],pitch,kernels,names,ring)
        if not name or name==names['empty'] or covered(grid[adjacent],True):continue
        if tags.get(adjacent,name)!=name:continue
        for col in (j-1,j+1):
            if (i,col) not in cells or (i+1,col) not in cells:continue
            pairs=[((i,j),adjacent)]+[tuple(sorted(((r,j),(r,col)))) for r in (i,i+1)]
            if not all(scores[u,v]>=6 and not covered((grid[u]+grid[v])*.5,False)
                       for u,v in pairs):continue
            cells.extend([(i,j),adjacent])
            edges.extend(pairs)
            tags[(i,j)]=names['final']
            tags[adjacent]=name
            break
    for j,label in extra.items():
        cells.append((-1,j))
        tags[-1,j]=label
    cells.sort()
    edges.sort()
    return extra

def zoom_fragment(source,words,predict=None):
    """Read-only, title-optional view of an enlarged Blackflow grid.
    Use the game zoom controls plus multiple rows of circular junctions.
    No map template, inferred edge, account data or guessed player position.
    """
    h,w=source.shape[:2]
    if h<400 or not 1.60<=w/h<=2.52:return None
    width=round(w*720/h)
    frame=cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_LINEAR if h<480 else cv.INTER_CUBIC)
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    with np.load(ROOT/'detectors.npz',allow_pickle=False) as data:kernels=dict(data)
    z,x,y=max(peak_at(gray[498:636,12:min(width//5,240)],kernels[k],(.92,1.,1.08))[0]
              for k in ('MapZoomIn','MapZoomOut'))
    if z<.84 or x<18 or abs(y+498-572)>43:return None
    dy,dx=np.mgrid[-16:17,-16:17]
    r=np.hypot(dx,dy)
    target=(130*np.exp(-((r-10)/2.2)**2)+165*np.exp(-(r/4.5)**2)).astype(np.uint8)
    score=cv.matchTemplate(gray[49:624,45:-45],target,cv.TM_CCOEFF_NORMED)
    yy,xx=np.where((score==cv.dilate(score,np.ones((15,15),np.uint8)))&(score>.79))
    if not 4<=len(xx)<=42:return None
    pts=np.column_stack((xx+61,yy+65))
    # Estimate the pitch separately from adjacent observed junctions, then
    # vote for the best common phase. Outlier HUD circles are not landmarks.
    delta=np.abs(pts[:,None,:]-pts[None,:,:])
    spans=delta.max(axis=2)
    steps=spans[(delta.min(axis=2)<5)&(spans>=159)&(spans<=181)]
    if len(steps)<4:return None
    pitch=float(np.median(steps))
    fit=(np.abs(delta-np.rint(delta/pitch)*pitch).max(axis=2)<=6)
    m=fit.sum(axis=1).argmax()
    anchors=pts[fit[m]]
    if len(anchors)<4:return None
    ij=np.rint((anchors-pts[m])/pitch)
    origin=np.median(anchors-ij*pitch,axis=0)
    def axis(k,lo,hi):
        a=origin[k]+pitch*math.ceil((lo-origin[k])/pitch)
        return np.arange(a,hi,pitch,dtype=np.float32)
    xs=axis(0,44,width-44);ys=axis(1,77,605)
    if len(xs)<3 or len(ys)<2:return None
    def nearest(x,y):
        return (int(np.argmin(abs(ys-y))),int(np.argmin(abs(xs-x))))
    grid=np.stack(np.meshgrid(xs,ys),axis=-1)
    dots={nearest(x,y) for x,y in anchors if math.dist((x,y),grid[nearest(x,y)])<7}
    # Sparse zoom views may show only four junctions. Require an
    # independent floor header, marker AND multiple centred glyphs below.
    sparse=len(dots)==4
    if sparse and not base.read_floor(words):return None
    if len(dots)<4 or len({r for r,c in dots})<2 or len({c for r,c in dots})<3:return None
    texts,names=labels(words,width,720)
    tags={}
    for tx,ty,off,label in texts:
        u=nearest(tx,ty-off*pitch)
        if u not in dots and math.dist((tx,ty-off*pitch),grid[u])<23:tags[u]=label
    scale=pitch/101
    small=cv.resize(gray,None,fx=1/scale,fy=1/scale,interpolation=cv.INTER_AREA)
    for u in np.ndindex(grid.shape[:2]):
        if u not in dots and u not in tags:
            x,y=grid[u]
            k=base.local_icon(small,x/scale,y/scale,kernels,names)
            if k!='未知':tags[u]=k
    # Recheck scarce text using the independent glyph detector.
    # Require both glyph evidence and a player marker before returning any fragment.
    compact=h<480 or len(tags)<2 or sparse
    icons=set()
    if compact:
        for u in np.ndindex(grid.shape[:2]):
            if u in dots or (u in tags and not sparse):continue
            extra=residual_symbol(frame,*grid[u],pitch,kernels)
            name=names[extra] if extra else zoom_symbol(gray,grid[u],pitch,kernels,names,target)
            if name and name!=names['empty'] and tags.get(u,name)==name:icons.add(u)
            if u in tags:continue
            if name==names['empty']:dots.add(u)
            elif name:tags[u]=name
        if len(tags)<3 or (sparse and len(icons)<4):return None
    if len(tags)<2:return None
    (s,x,y),sz=peak_at(gray[42:649,17:-17],kernels['current_marker'],[scale*t for t in (.97,1.,1.03)])
    marker=(x+17+24*sz,y+42+4*sz)
    here=nearest(*marker)
    if s<.76 or math.dist(marker,grid[here])>16:here=None
    if compact and (s<.82 or here is None or z<.88):return None
    visible=dots|set(tags)
    if here is not None:visible.add(here)
    # A dark line towards the edge of the frame is not an endpoint. Stop
    # at the last row and column supported by a junction, icon or marker.
    rmin,cmin=map(min,zip(*visible))
    rmax,cmax=map(max,zip(*visible))
    scores=base.corridor_scores(frame,grid,predict)
    scored=[e for e,v in scores.items()if v>=base.NET_THRESHOLD and
           all(rmin<=r<=rmax and cmin<=c<=cmax for r,c in e)]
    # A road prediction can extend into an opaque panel. Check real contrast
    # in source pixels after a small blur (resampling, noise and video blocks).
    # The HUD can contain text, so a textured patch alone is not an endpoint.
    a=max(3,round(pitch*h/720*.10))
    def covered(pt,endpoint):
        x,y=np.rint(pt*h/720).astype(int)
        region=source[y-a:y+a,x-a:x+a]
        if region.shape[:2]!=(2*a,2*a):return True
        gray0=cv.cvtColor(region,cv.COLOR_BGR2GRAY)
        smooth=cv.GaussianBlur(gray0,(5,5),max(.7,.07*a))
        contrast=np.ptp(smooth)
        if contrast<(18 if endpoint else 6):return True
        if endpoint or contrast>=48:
            # Light lettering over a solid background is not evidence of
            # a node or road. Dim corridors can have a nearly black centre.
            tone=np.median(region,axis=(0,1))
            if np.mean(np.max(np.abs(region-tone),axis=2)<=3)>.70:return True
        return False
    # Support a dim circular junction by shape only. This is deliberately
    # weaker than a name or registration anchor. It cannot add a road, create
    # a grid, assign a node type, or turn a fragment into a planning input.
    faint=(65*np.exp(-(r/4.)**2)-99*np.exp(-((r-7)/2.6)**2)
           +24*np.exp(-((r-11)/2.5)**2)+101).astype(np.uint8)
    def supported(u):
        if covered(grid[u],True):return False
        if u in visible:return True
        extra=residual_symbol(frame,*grid[u],pitch,kernels)
        name=names[extra] if extra else zoom_symbol(gray,grid[u],pitch,kernels,names,target)
        if name:
            later[u]=name
            return True
        tile=cv.getRectSubPix(gray,(41,41),tuple(map(float,grid[u])))
        if max(cv.matchTemplate(tile,ref,cv.TM_CCOEFF_NORMED)[1:-1,1:-1].max()
               for ref in (target,faint))>=.55:return True
        # The pointer can cover the centre of a large icon. Require the dark
        # disc and bright rim in several directions. Keep its type unknown.
        x,y=grid[u]
        if min(x,y,width-x,720-y)<pitch*.26:return False
        angle=np.arange(48)*(np.pi/24)
        distance=pitch*np.array([.15,.16,.17,.18,.218,.228,.238,.248])[:,None]
        sample=cv.remap(gray,(x+distance*np.cos(angle)).astype(np.float32),
                         (y+distance*np.sin(angle)).astype(np.float32),cv.INTER_LINEAR)
        contrast=sample[4:].mean(axis=0)-sample[:4].mean(axis=0)
        sectors=(contrast>15).reshape(4,12).sum(axis=1)
        return sectors.sum()>=28 and np.count_nonzero(sectors>=5)>=3 and np.median(contrast)>24
    later={}
    real={u for edge in scored for u in edge}
    real={u for u in real if supported(u)}
    scored=[e for e in scored if set(e)<=real and
            not covered((grid[e[0]]+grid[e[1]])*.5,False)]

    # Ordinary views can retain dim neighbours of visible points. Sparse
    # views may retain only links with both endpoints directly observed.
    anchored={q for e in scored if visible.intersection(e) for q in e}
    edges=[e for e in scored if set(e)<=(visible if sparse else anchored)]
    cells=sorted({p for e in edges for p in e})
    if sparse and (len(icons.intersection(cells))<4 or len(dots.intersection(cells))<4):return None
    if len(edges)<8 or (not sparse and len(dots.intersection(cells))<5) or len(set(tags).intersection(cells))<2:return None
    # With fewer than six visible junctions, require independent registration
    # against the player, a known header and multiple named cells.
    if len(dots.intersection(cells))<6 and (s<.82 or here not in cells or not base.read_floor(words) or
            len(set(tags).intersection(cells))<3 or len(edges)<12):return None
    for u in cells:
        if u in later:tags[u]=later[u]
        elif u==here and u not in tags and u not in dots:
            name=zoom_symbol(gray,grid[u],pitch,kernels,names,target,True)
            if name:tags[u]=name
    if here in cells and s>=.82 and 1<=base.read_floor(words)<=5:
        rim=_zoom_rim(frame,gray,grid,pitch,cells,tags,edges,covered,kernels,names,target,scores,predict)
        if rim:
            ys=np.insert(ys,0,ys[0]-pitch)
            cells=[(i+1,j) for i,j in cells]
            tags={(i+1,j):v for (i,j),v in tags.items()}
            dots={(i+1,j) for i,j in dots}
            edges=[((i+1,j),(k+1,l)) for (i,j),(k,l)in edges]
            here=(here[0]+1,here[1])
    order={p:i for i,p in enumerate(cells)}
    nodes=[dict(row=i,col=j,x=round(float(xs[j])/width,6),y=round(float(ys[i])/720,6),
                type=tags.get((i,j),'空节点' if (i,j)in dots else '未知'),current=(i,j)==here) for i,j in cells]
    return dict(ok=False,auto=False,source='局部回看',floor=base.read_floor(words) or 0,template='zoom-grid',
                nodes=nodes,edges=[[order[u],order[v]]for u,v in edges],
                message='放大地图 · 仅回看已扫区域。请缩小全图后规划路线。')


def _flat_band(frame,pitch,pt,vert):
    x,y=map(int,np.rint(pt))
    t=round(.23*pitch);n=round(.14*pitch)
    a=frame[y-t:y+t,x-t:x+t]
    if not vert:a=a.transpose(1,0,2)
    if a.shape[:2]!=(2*t,2*t):return False
    flanks=np.concatenate([a[:,:t-n],a[:,t+n:]],1)
    # Identify a stripe of one shared colour on BOTH flanks even under lettering.
    k=round(.065*pitch)
    spans=np.ptp(flanks.astype(np.int16),axis=1)
    stable=np.max(spans,axis=1)<=3
    vals=np.median(flanks,axis=1)
    for i in np.where(np.convolve(stable.astype(np.int16),np.ones(k),'valid')>=k)[0]:
        if np.max(np.ptp(vals[i:i+k],axis=0))>2:continue
        middle=a[i:i+k,t-n:t+n]
        if (np.max(np.abs(middle-vals[i]),axis=2)<=2).mean()>.58:return True
    return False

def _game_view(source):
    # Locate the game inside a broadcast by the exit tile, health strip,
    # hope and ingot markers. Work in reduced pixels even on a 4K stream.
    h,w=source.shape[:2]
    if h<395 or not 1.38<=w/h<=2.52:return
    scale=min(1.,540/h)
    view=source if scale==1 else cv.resize(source,None,fx=scale,fy=scale,interpolation=cv.INTER_AREA)
    h,w=view.shape[:2]
    b,g,r=cv.split(view[:int(h*.36)].astype(np.int16))
    def rect(mask):
        stats=cv.connectedComponentsWithStats(np.uint8(mask))[2][1:]
        return [(float(x),float(y),float(a),float(t))for x,y,a,t,n in stats if n>=12 and t>=7 and a>=2]
    red=[v for v in rect((r-b>45)&(r-g>45)) if v[0]<w*.42 and .66<=v[2]/v[3]<=1.46 and v[3]>h*.032]
    cyan=rect((b-r>74)&(g-r>44))
    gold=rect((r-b>95)&(g-b>64))
    hits=[]
    for rx,ry,rw,rh in red[:10]:
        cx=rx+rw*.5
        for gx,gy,gw,gh in cyan[:48]:
            if gx-cx<.46*w or not .77<=gw/gh<=1.6:continue
            for ax,ay,aw,ah in gold[:36]:
                height=(gx-ax)/.278
                if not .60*h<=height<=1.13*h or not .058<=aw/height<=.16:continue
                if not .039<=ah/height<=.071 or not .03<=gh/height<=.062:continue
                if max(abs(ay-gy),abs(ay-ry))>.018*height:continue
                if not any(.108*height<x-cx<.165*height and abs(y-ay)<.014*height and
                           .052*height<t<.08*height and a<.19*height for x,y,a,t in cyan):continue
                top=max(0,round(gy-.012*height))
                if top<=3:top=0
                left=max(0,round(cx-.06*height))
                right=min(w,round(gx+.22*height))
                if abs(top+height-h)<.13*h:height=h-top
                elif top==0:height=round(height*1.012)
                if not 1.54<=(right-left)/height<=2.45:continue
                if top+height>h+2:continue
                hits.append((left,top,right,min(h,top+round(height))))
    if len(hits)!=1:return
    return tuple(round(u/scale) for u in hits[0])


def _focus_circle(gray):
    # The pulsing selection halo is distinct from a player marker.
    y,x=np.mgrid[-85:86,-85:86]
    r=np.hypot(x,y)
    pat=(np.exp(-((r-71)/4.)**2)-.45*np.exp(-((r-58)/6.)**2)-.45*np.exp(-((r-81)/4.)**2)).astype(np.float32)
    clipped=cv.min(gray[:649,:round(gray.shape[1]*.69)].astype(np.float32),150)
    sm=clipped-cv.GaussianBlur(clipped,(29,29),9)
    return base.peak(sm,pat)


def _seen_grid(frame,pitch,origin,kernels,detail,predict,dbg=None,player=None,words=(),panel=True):
    h,w=frame.shape[:2]
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    def axis(a,lo,hi):
        return np.arange(a+pitch*math.ceil((lo-a)/pitch),hi,pitch,dtype=np.float32)
    xs=axis(origin[0],.30*pitch,w*.62 if panel else w-.40*pitch)
    ys=axis(origin[1],69,623 if detail else 603)
    if not 3<=len(xs)<=19 or not 2<=len(ys)<=6:return
    grid=np.stack(np.meshgrid(xs,ys),axis=-1)
    names=base.load_json(ROOT/'labels.json')
    y,x=np.mgrid[-16:17,-16:17]
    rad=np.hypot(x,y)
    ring=(130*np.exp(-((rad-10)/2.2)**2)+165*np.exp(-(rad/4.5)**2)).astype(np.uint8)
    faint=(65*np.exp(-(rad/4.)**2)-99*np.exp(-((rad-7)/2.6)**2)+24*np.exp(-((rad-11)/2.5)**2)+101).astype(np.uint8)
    if detail and player is not None:
        # Refine a marker centre from three or more independently measured
        # circular junctions before reading low-resolution inset footage.
        offsets=[]
        for u in np.ndindex(grid.shape[:2]):
            tile0=cv.getRectSubPix(gray,(61,61),tuple(map(float,grid[u])))
            score,dx0,dy0=max(base.peak(tile0,t) for t in (ring,faint))
            if score>.77:offsets.append((dx0-30.5,dy0-30.5))
        if len(offsets)>=3:
            shift=np.median(offsets,axis=0)
            if 4<=np.linalg.norm(shift)<=11 and (np.linalg.norm(np.array(offsets)-shift,axis=1)<5).sum()>=3:
                grid+=shift.astype(np.float32)
                xs=grid[0,:,0];ys=grid[:,0,1]
    small=cv.resize(gray,None,fx=101/pitch,fy=101/pitch,interpolation=cv.INTER_AREA) if detail else gray
    labels={}
    dots=set()
    strong=set()
    center=(int(np.argmin(abs(ys-origin[1]))),int(np.argmin(abs(xs-origin[0]))))
    def tile(u,dx,dy):
        return cv.getRectSubPix(gray,(dx,dy),tuple(map(float,grid[u])))
    for u in np.ndindex(grid.shape[:2]):
        cx,cy=map(float,grid[u])
        if np.ptp(cv.GaussianBlur(tile(u,23,23),(5,5),1.2))<17:continue
        extra=residual_symbol(frame,cx,cy,pitch,kernels)
        label=base.local_icon(small,cx*101/pitch,cy*101/pitch,kernels,names)
        if extra:label=names[extra];strong.add(u)
        elif detail:
            glyph=zoom_symbol(gray,(cx,cy),pitch,kernels,names,ring)
            if glyph and (label=='未知' or label==glyph):label=glyph
            if glyph and label==glyph:strong.add(u)
            if label=='未知' and max(cv.matchTemplate(tile(u,43,43),t,cv.TM_CCOEFF_NORMED)[1:-1,1:-1].max() for t in (ring,faint))>=.65:label='空节点'
        if label in ('作战','未知'):
            c=cv.getRectSubPix(frame,(round(pitch*.37),round(pitch*.30)),(cx,cy-pitch*.06))
            if c[:,:,2].mean()-c[:,:,0].mean()>16:
                if label=='作战':label='未知'
                if (c[:,:,2].astype(float)-c[:,:,1]>28).mean()>.21 and any('紧急作战' in w for _,_,w in words):
                    label='紧急作战' if detail and u==center else '未知'
        if label=='未知' and not (detail and player is not None and math.dist(grid[u],player)<11):continue
        if label=='空节点':dots.add(u)
        labels[u]=label
    # Only an actually read caption can fill a missing glyph. Restrict
    # these short words to the icon's own column, below the visible centre.
    if detail:
        for tx,ty,word in words:
            if word not in ('作战','紧急作战','诡意行商','不期而遇'):continue
            tx=tx*w/1280
            u=int(np.argmin(abs(ys-(ty-.215*pitch)))),int(np.argmin(abs(xs-tx)))
            if u in labels or math.dist(grid[u],(tx,ty-.215*pitch))>pitch*.14:continue
            crop=tile(u,48,45)
            if crop.std()>16 and np.ptp(crop)>75:labels[u]=word
    if dbg is not None:dbg['labels']=dict(labels)
    if len(labels)<7 or len(labels)-len(dots)<3:return
    center=(int(np.argmin(abs(ys-origin[1]))),int(np.argmin(abs(xs-origin[0]))))
    if math.dist(grid[center],origin)>12:return
    scores=base.corridor_scores(frame,grid,predict)
    def road(edge):
        a,b=edge
        x,y=np.rint((grid[a]+grid[b])*.5).astype(int)
        n=round(.10*pitch)
        tile=gray[y-n:y+n,x-n:x+n]
        if tile.shape!=(2*n,2*n):return False
        # Check cross-sections away from the exact midpoint as well.
        # A uniform bar with text may have a high centre contrast.
        if _flat_band(frame,pitch,(x,y),a[1]==b[1]):return False
        return np.ptp(cv.GaussianBlur(tile,(5,5),1.2))>=6 and np.mean(abs(tile.astype(float)-np.median(tile))<4)<.81
    links=[e for e,v in scores.items() if v>=base.NET_THRESHOLD and road(e)]
    if dbg is not None:dbg['links']=links
    if detail:
        if center not in labels and len(links)>=9 and any(center in e for e in links) and np.ptp(tile(center,32,32))>45:labels[center]='未知'
        if len(dots)<2 or len(strong-dots)<2 and not (player and len(labels)-len(dots)>=6 and strong-dots):return
        # An overlaid subtitle can cut through the lower glyph. Confirm
        # only by the exposed upper half matching a strong same-frame twin.
        for j,cx in enumerate(xs):
            u=len(ys)-1,j
            if u in labels or ys[-1]<570:continue
            adj=(u[0]-1,j)
            if adj not in labels or not any(u in pair for pair in links):continue
            def core(pt):
                x,y=grid[pt]
                return cv.getRectSubPix(frame,(54,23),(float(x),float(y-17)))
            a=core(u)
            b,g,r=a.astype(np.float32).mean(axis=(0,1))
            if min(r,b)-g<5:continue
            for v in strong:
                if labels[v]!='未知的凶戾':continue
                twin=core(v)
                sim=cv.matchTemplate(a,twin,cv.TM_CCOEFF_NORMED)[0,0]
                if sim>=.70:labels[u]='未知的凶戾';break
        if center not in labels:return
    elif center not in labels:labels[center]='未知'
    edges=[e for e in links if all(u in labels for u in e)]
    cells={u for e in edges for u in e}
    if not detail:cells.add(center)
    if dbg is not None:dbg['final']=labels
    if dbg is not None:dbg.update(rawlinks=links,strong=strong)
    if center not in cells or len(edges)<7 or len(cells-dots)<3:return
    if detail:
        if len(dots&cells)<2 or len(strong&cells-dots)<2 and not (player and len(cells-dots)>=6 and strong&cells-dots):return
    else:
        if len(cells)<10 or len(cells-dots)<5:return
    # Independently confirmed isolated terminals do not imply a link.
    cells.update(u for u in strong if labels[u]=='险路尽头')
    cells=sorted(cells)
    if dbg is not None:dbg.update(cells=cells,edges=edges)
    return grid,cells,labels,edges


def inset_fragment(source,words,hint,predict=None,dbg=None):
    bounds=_game_view(source)
    if bounds is None:return
    left,top,right,bottom=bounds
    h,w=source.shape[:2]
    vh=bottom-top
    vw=right-left
    width=round(vw*720/vh)
    if vh<315 or width<1080:return
    frame=cv.resize(source[top:bottom,left:right],(width,720),interpolation=cv.INTER_AREA if vh>=720 else cv.INTER_CUBIC)
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    local=[((x*w-1280*left)/vw,(y*h-720*top)/vh,t)for x,y,t in words]
    title=base.read_floor(local)
    if title>5 or (title and hint and title!=hint):return
    with np.load(ROOT/'detectors.npz',allow_pickle=False) as data:kernels=dict(data)
    zscores=[peak_at(gray[505:630,12:166],kernels[k],(.92,1.,1.08))[0] for k in ('MapZoomIn','MapZoomOut')]
    z,zx,zy=max(zscores)
    small=(vh<.94*h or vw<.93*w) and zscores[0]>zscores[1] and z>=.855 and abs(zy+505-583)<14
    if not small and not title:return
    if vw<.93*w and vh<.94*h and zscores[1]>zscores[0] and z>.84:
        part=zoom_fragment(frame,[(640,20,base.FLOORS[title])],predict)
        if part:
            for n in part['nodes']:
                n['x']=round((left+n['x']*vw)/w,6)
                n['y']=round((top+n['y']*vh)/h,6)
            return part
    panel=not small
    if small:
        if not title and not hint:return
        detail=False
        pitch=100.0
        origin=None
        confidence=0
    else:
        confidence,x,y=_focus_circle(gray)

        origin=(x,y)
        pitch=172.
        detail=True
    (s,x,y),scale=peak_at(gray[48:655],kernels['current_marker'],[pitch/101*t for t in (.96,1.,1.04)])
    marker=x+scale*24,y+48+scale*4
    if dbg is not None:dbg.update(bounds=bounds,marker=marker,s=s,zoom=z,origin=origin,confidence=confidence)
    if not detail:
        if s<.81:return
        origin=marker
    elif confidence<.435:
        if s<.81 or (not (vw<.93*w and vh<.94*h and z>=.84) and (z>=.80 or not any(850<x<1280 and any(t in text for t in ('抵达','前往','消耗','行動力','行动力','情报','节点','林间空地','空白'))for x,y,text in words))):return
        panel=z<.80
        origin=marker
    elif s<.81 and (z<.835 or confidence<.55):return
    result=_seen_grid(frame,pitch,origin,kernels,detail,predict,dbg,marker if s>=.82 else None,local,panel)
    if not result:return
    grid,cells,labels,edges=result
    here=next((u for u in cells if math.dist(grid[u],marker)<.08*pitch and s>=.81),None)
    if not detail and here is None:return
    order={u:i for i,u in enumerate(cells)}
    nodes=[dict(row=i,col=j,x=round(float(left+grid[i,j,0]*vw/width)/w,6),y=round(float(top+grid[i,j,1]*vh/720)/h,6),type=labels[i,j],current=(i,j)==here)for i,j in cells]
    return dict(ok=False,auto=False,floor=title or hint,template='zoom-grid',source='局部回看',nodes=nodes,
                edges=[[order[a],order[b]]for a,b in edges],message='节点详情或画中画 · 仅回看已确认的格与线。请收起详情并缩小全图后规划路线。')
