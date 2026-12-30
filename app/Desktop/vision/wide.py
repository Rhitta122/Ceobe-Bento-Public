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

def _small_controls(gray,kernels):
    # A normal map can still have small controls. Require the active
    # magnifier AND the aligned upper button. Ignore an open HUD drawer.
    sizes=(.79,.81,.83,.84,.85,.87,.89,.9)
    top=gray[517:578,9:88]
    bottom=gray[574:631,9:88]
    (top_score,ux,uy),us=peak_at(top,kernels['MapZoomIn'],sizes)
    if top_score<.73:return
    active=[peak_at(bottom,kernels[k],sizes)for k in ('MapZoomIn','MapZoomOut')]
    (z,x,y),scale=max(active)
    if z<.91 or abs(active[0][0][0]-active[1][0][0])<.075:return
    if abs(x-ux)>4 or abs(us-scale)>.09 or not 40<=57+y-uy<=55:return
    if abs(x+9-44)>10 or abs(y+574-600)>13:return
    return z,active[1]>active[0]

def locate(frame,labels,kernels,small=False):
    h,w=frame.shape[:2]
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    if small:
        controls=_small_controls(gray,kernels)
        if not controls:return None
        z,enlarged=controls
    else:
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

def _primary_complete(layout,edges):
    """Compare the observed left component, excluding separate islands."""
    if not edges or not layout:return False
    left=min(c for e in edges for _,c in e)
    main={e for e in edges if min(e[0][1],e[1][1])<left+layout['columns']}
    top=min(r for e in main for r,_ in e)
    return main=={tuple(sorted(((r+top,c+left),(s+top,t+left))))
                  for (r,c),(s,t) in layout['edges']}

def _hud_overlap(frame,grid,layout,edges,here,wordmap):
    """Filter only a detached, untitled component over the resource
    bar. A primary with a single missing corridor can only be used to
    restore the local coordinates for review, never to infer that edge.
    The colours locate the live hope/ingot pair, not a map coordinate.
    """
    if not edges or not layout or layout['floor']<3:return edges
    left=min(c for e in edges for _,c in e)
    gap=left+layout['columns']
    main={e for e in edges if min(e[0][1],e[1][1])<gap}
    if len(main)<len(layout['edges'])-1 or len(main)==len(edges):return edges
    top=min(r for e in main for r,_ in e)
    if not top:return edges
    expected={tuple(sorted(((r+top,c+left),(s+top,t+left))))for (r,c),(s,t)in layout['edges']}
    if not main.issubset(expected):return edges
    if max(r for e in main for r,_ in e)-top+1!=layout['rows']:return edges
    remaining=edges-main
    if not any(r<top for e in remaining for r,c in e):return edges
    h,w=frame.shape[:2]
    keep=set(edges)
    while remaining:
        unit={remaining.pop()}
        pts=set(next(iter(unit)))
        while True:
            link={e for e in remaining if pts.intersection(e)}
            if not link:break
            remaining-=link
            unit|=link
            pts.update(p for e in link for p in e)
        if here in pts or pts.intersection(wordmap):continue
        if min(c for _,c in pts)<gap:continue
        upper=[p for p in pts if p[0]<top]
        if len(upper)<2 or len(pts)-len(upper)>1:continue
        xy=[tuple(map(float,grid[p])) for p in upper]
        if min(x for x,y in xy)<w*.60 or max(y for x,y in xy)>h*.105:continue
        if len(set(r for r,c in upper))!=1:continue
        y=int(round(xy[0][1]))
        bar=frame[max(0,y-26):min(h,y+17),int(.57*w):].astype(np.int16)
        if not bar.size:continue
        b,g,r=cv.split(bar)
        gold=np.nonzero((r>155)&(g>114)&(r-b>105)&(g-b>75)&(r>g))[1]
        mint=np.nonzero((g>118)&(g-r>70)&(b-r>58)&(g>b))[1]
        if len(gold)<170 or len(mint)<90:continue
        x1=float(np.median(gold))+.57*w
        x2=float(np.median(mint))+.57*w
        if not (w*.64<x1<w*.84 and w*.79<x2<w*.95 and .08*w<x2-x1<.23*w):continue
        if min(x for x,_ in xy)<x1-42 or max(x for x,_ in xy)<x2-30:continue
        keep-=unit
    return keep

# Offset caption feature. Each row represents quantized, row-centred contrast,
# not a colour image. The icon check must also agree. Missing evidence abstains.
_TWIN_CAPTION=np.array([[2,0,-1,1,-1,-2,0,1,-1,-1,0,-2,0,1,1,1,1,0,-1,0,1,0,1,0,-1,0],
    [3,2,-3,1,1,-5,-3,2,2,1,5,-2,-5,0,3,3,3,0,-4,-2,2,-1,-1,3,-2,-4],
    [3,3,1,2,3,0,-2,2,1,1,2,-4,-8,-4,0,-2,0,-3,-6,-1,4,2,1,4,2,-3],
    [3,1,-1,-1,-2,-4,-4,1,-2,-2,4,0,-4,0,4,4,4,2,-3,-3,2,0,1,3,0,-3],
    [4,2,0,0,1,-3,-2,3,1,2,3,3,-3,-1,0,0,-2,-2,-2,-1,2,-1,-2,4,-1,-5],
    [1,-3,-2,1,3,-2,-1,4,-1,0,1,-1,-5,1,2,-1,0,0,-1,1,1,1,0,4,1,-5],
    [2,-2,0,1,1,0,-2,-2,-3,0,2,2,-2,-1,1,3,2,-1,-2,0,0,1,0,-1,1,0]],np.float32)

def _twin_boss(frame,x,y,pitch):
    """Visible third-floor alternate boss only. Never turn a fog label into a result."""
    if not 86<=pitch<=182:return False
    h,w=frame.shape[:2]
    if min(x,y,w-x,h-y)<.51*pitch:return False
    z=100.0/pitch
    tile=cv.warpAffine(frame,np.float32([[z,0,50-x*z],[0,z,50-y*z]]),(100,100),flags=cv.INTER_LINEAR)
    # Two separate lavender cores; bright and dim states. Check the gaps
    # between them and both outside tips before looking for the caption.
    def band(x,y):
        return cv.mean(tile[y-4:y+4,x-4:x+4])[:3]
    for xx,yy,bx,by in ((60,33,29,29),(34,51,62,57)):
        b,g,r=band(xx,yy)
        if g<63 or b-g<7 or r-g<3 or g-band(bx,by)[1]<38:return False
    if min(band(14,47)[1],band(85,27)[1])<42:return False
    return _boss_caption(tile)

def _red_boss(frame,x,y,pitch,kernels):
    # A crest above a red face and an independently visible printed caption.
    # The template's terminal location is not evidence of identity.
    h,w=frame.shape[:2]
    if not(.075*h<=pitch<=.24*h and min(x,y,w-x,h-y)>.52*pitch):return False
    z=100.0/pitch
    tile=cv.warpAffine(frame,np.float32([[z,0,50-x*z],[0,z,50-y*z]]),(100,100),flags=cv.INTER_LINEAR)
    b,g,r=cv.mean(tile[36:63,37:63])[:3]
    if r<43 or r-max(b,g)<26 or not _boss_caption(tile):return False
    gray=cv.cvtColor(tile,cv.COLOR_BGR2GRAY)
    model=kernels.get('battle_boss_cadejo')
    if model is None or model.shape!=(66,67):return False
    # Both scores must align around the same animation centre.
    _,body,_,(u,v)=cv.minMaxLoc(cv.matchTemplate(gray[4:96,5:96],model,cv.TM_CCOEFF_NORMED))
    if body<.50 or abs(u-12)>10 or abs(v-13)>9:return False
    crown=gray[4+v-3:4+v+23,5+u-2:5+u+69]
    return cv.minMaxLoc(cv.matchTemplate(crown,model[:20],cv.TM_CCOEFF_NORMED))[1]>=.37

def _boss_caption(tile):
    # A visible four-character caption, below the normal fog-title line.
    text=tile[74:100,18:82].min(axis=2).astype(np.float32)
    cells=text[7:20,6:58].reshape(13,4,13)
    if np.min(cells.mean(axis=(0,2)))<26 or np.min(cells.std(axis=(0,2)))<14:return False
    high=cv.resize(text-cv.GaussianBlur(text,(0,0),2.2),(32,13),interpolation=cv.INTER_AREA)
    high-=high.mean(axis=1)[:,None]
    peak=cv.minMaxLoc(cv.matchTemplate(high,_TWIN_CAPTION,cv.TM_CCOEFF_NORMED))
    return peak[1]>=.62 and abs(peak[3][0]-3)<=2 and abs(peak[3][1]-3)<=2

def scan_image(source,hint,ocr_file,debug=None,predict=None,*,compact_retry=False,shared=None):
    stop=base.fail
    h,w=source.shape[:2]
    ratio=w/h
    compact_view=h<480
    if h<400 or ratio<1.60 or ratio>2.52 or hint not in range(6):return stop("请截取完整横屏游戏窗口。")
    # 'crop:' is set only by the secondary OCR pass. These are registration
    # hints, never a reason to overwrite an emergency node.
    repeat=[z for z in ocr_file if isinstance(z,dict) and z.get('text')=='crop:作战'] if isinstance(ocr_file,list) else []
    words=base.read_words(ocr_file,w,h)
    title=base.read_floor(words)
    if title>5 or (title and hint and hint!=title):return stop("请核对当前楼层。本图只支持常规前五层。")
    if any(any(tag in text for tag in ('本局参谋','小刻的肉鸽便当','核对余额','预览浮栏')) for _,_,text in words):
        return stop("跳过助手自身画面。")
    width=round(ratio*720)
    texts,names=labels(words,width,720)
    if len(texts)<(4 if compact_view else 3):return stop("没有足够的地图标记，请收起遮挡后重读。")
    normal=cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_CUBIC)
    with np.load(ROOT/'detectors.npz',allow_pickle=False) as data:kernels=dict(data)
    info=locate(normal,texts,kernels)
    if shared is not None and not compact_retry:
        shared['retry']=not info and not repeat
    if compact_retry and (info or repeat or not title or compact_view or ratio>=1.75):
        return stop("请核实窗口比例与当前楼层。")
    small=not info and (compact_retry or (title==1 and len(texts)>=4))
    if small:
        info=locate(normal,texts,kernels,small=True)
        if debug is not None:debug['small']=True
    if debug is not None:debug['info']=info;debug['labels']=len(texts)
    if repeat and not small:return stop('复读仅用于首层紧凑视图。')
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
    # Fail before running the corridor model on a view that cannot
    # satisfy the evidence requirements after that expensive pass.
    if compact_view and (marker<.81 or zoom<.85 or n<4 or len(wordmap)<4):
        return stop("可见标记不足，请在地图停稳后重新读取。")
    if compact_retry and (marker<.81 or zoom<.91 or n<3 or len(wordmap)<3 or
                          any(v=='未知' for v in wordmap.values())):
        return stop("请在地图停稳后重读人物及标记。")
    if (compact_retry and shared and 'grid' in shared and np.array_equal(shared['grid'],grid)
          and np.array_equal(shared['pixels'],normal)):
        scores=shared['scores']
    else:
        scores=base.corridor_scores(normal,grid,predict)
        if small and not compact_retry and shared is not None:
            shared.update(grid=grid,pixels=normal,scores=scores)
    edges=base.keep_boards({e for e,v in scores.items()if v>=base.NET_THRESHOLD},here,wordmap)
    layout=base.identify_layout(edges,title or hint)
    if not layout and not small:
        clean=trim_margins(edges,title,here,wordmap,grid.shape[:2])
        if clean:
            if debug is not None:debug['spurs']=sorted(edges-clean[1])
            layout,edges=clean
    if not small and layout and large and title==layout['floor'] and marker>=.75 and zoom>=.85:
        back=confirm_dark(source,layout,edges,grid,scores,wordmap)
        if back is not None:
            edges.add(back)
            if debug is not None:debug['dark_confirmation']=back
    original_edges=edges
    edges=_hud_overlap(normal,grid,layout,edges,here,wordmap)
    masked=original_edges!=edges
    if debug is not None and masked:debug['filtered_bar']=sorted(original_edges-edges)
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
    # An island can have enough corridors to hide missing ones on the
    # main map. It cannot stand in for any of the primary corridors.
    expanded=max(c for _,c in cells)-min(c for _,c in cells)>=layout['columns']
    partial=False
    if compact_view or masked or expanded:
        # Never promote a weak registration. A cropped or uncertain map
        # may only contribute a read-only observation, not a route.
        if compact_view and (marker<.81 or zoom<.85 or n<4 or supported<4):
            return stop("可见标记不足，请在地图停稳后重新读取。")
        partial=not confidence or not _primary_complete(layout,edges)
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
        if (name=='未知' and layout['floor']==3 and (r,c)!=here and (r,c) not in wordmap
            and _twin_boss(normal,cx,cy,d)):
            name='险路恶敌'
        nodes.append(dict(row=r-min_r,col=c-min_c,x=round(cx/width,6),y=round(cy/720,6),
                          type=name,current=(r,c)==here))
    paths=[[order[u],order[v]]for u,v in sorted(edges)]
    floor=layout['floor']
    if compact_retry:
        # Do not use an independent island to excuse a missing primary road.
        # Keep real fog symbols, even on a possible exit cell.
        if (title!=floor or masked or partial or not confidence or
                not set(wordmap)<=cells or not _primary_complete(layout,edges)):
            return stop("请等人物、主路和出口同时显示。")
    elif small:
        # No missing, inferred or cropped edge is permitted on a new match.
        visible={tuple(sorted(((r-min_r,c-min_c),(sr-min_r,sc-min_c)))) for (r,c),(sr,sc) in edges}
        expected={tuple(sorted((tuple(a),tuple(b)))) for a,b in layout['edges']}
        terminals={tuple(a)for a in layout['terminals']}
        found={(n['row'],n['col']) for n in nodes if n['type']=='险路尽头'}
        if (not confidence or partial or layout['floor']!=1 or n<4 or marker<.78 or supported<4
            or not set(wordmap)<=cells or visible!=expected or found!=terminals or
            any(n['current'] and (n['row'],n['col']) in terminals for n in nodes)):
            return stop("请在整图停稳，核对首层人物、出口和实线。")
    if repeat:
        raw=base.read_words([z for z in ocr_file if z not in repeat],w,h)
        clean,_=labels(raw,width,720)
        if len(clean)<2 or not 2<=len(repeat)<=6 or len(wordmap)!=len(texts):
            return stop("请核实首层标记。")
        used=set()
        for box in repeat:
            xx=(box['x']+box['w']/2)*width/w
            yy=(box['y']+box['h']/2)*720/h-.215*d
            pos=int(np.argmin(abs(ys-yy))),int(np.argmin(abs(xs-xx)))
            cx,cy=map(float,grid[pos])
            if (pos not in cells or pos in used or pos==here or math.hypot(xx-cx,yy-cy)>.12*d
                or wordmap.get(pos)!='作战' or base.local_icon(gray,cx*101/d,cy*101/d,kernels,names)!='作战'):
                return stop("复读战斗标记与图标未相互印证。")
            used.add(pos)
    if partial:
        # A verified grid can still be one observed road short. Keep its
        # scale for a second icon read, never for filling the missing road.
        detail = {'pitch': round(float(d), 1)} if (
            expanded and confidence and not (compact_view or masked or large)) else {}
        return dict(ok=False,auto=False,source='局部回看',floor=floor,template=layout['id'],**detail,
                    nodes=nodes,edges=paths,message=("仅记已见格线，请移开遮挡并等地图停稳。" if compact_view or masked or expanded else "局部地图仅供回看，请缩小全图后规划路线。"))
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
    prior=_ring_fragment(source,words,predict)
    if prior is not None:return prior
    return _caption_grid(source,words,predict)

def _ring_fragment(source,words,predict=None):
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

def _game_view(source, *, insets=False):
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
    # On a downsampled game the health bar loses its narrow white divider.
    # Do not reuse this rectangle for route entry: only test a separate
    # complete 16:9 inset with a visible map zoom control and a live marker.
    recovered=not hits
    if recovered and insets:
        possible=set()
        for rx,ry,rw,rh in red[:10]:
            cx=rx+rw*.5
            for gx,gy,gw,gh in cyan[:48]:
                if not .8<=gw/gh<=1.5:continue
                height=(gx+.5*gw-cx)/1.493
                if not .60*h<=height<=.941*h or height*16/9>.939*w:continue
                if not .057<=rw/height<=.085 or not .060<=rh/height<=.10:continue
                if not .03<=gw/height<=.057 or not .027<=gh/height<=.061 or abs(gy-ry)>.018*height:continue
                if not any(.142*height<xx-cx<.182*height and abs(yy-ry)<.012*height and
                       .105*height<tw<.20*height and .018*height<th<.068*height
                       for xx,yy,tw,th in cyan):continue
                if not any(abs((gx+.5*gw-ax)/height-.32)<.014 and abs(ay-ry)<.011*height and
                       .051<aw/height<.158 and .041<ah/height<.067 for ax,ay,aw,ah in gold):continue
                top=round(ry-.012*height);left=round(cx-.06*height)
                right=left+round(height*16/9);bottom=top+round(height)
                if left< -2 or top< -2 or right>w+2 or bottom>h+2:continue
                possible.add((max(0,left),max(0,top),min(w,right),min(h,bottom)))
        hits=list(possible)
    if len(hits)!=1:return
    box=tuple(round(u/scale) for u in hits[0])
    return (box,recovered) if insets else box

def _spacing_from_dots(gray,grid,dot,marker,icons=None,*,square=False):
    """Fit independent column and row steps only from this frame's junctions and confirmed icons."""
    if dot is None or max(dot.shape)>32:return
    h,w=gray.shape
    hits=[];conf=[]
    for i,j in np.ndindex(grid.shape[:2]):
        x,y=map(float,grid[i,j])
        if min(x,w-x)<43 or min(y,h-y)<33:continue
        if icons and (i,j) in icons:
            tile=cv.getRectSubPix(gray,(134,74),(x,y))
            sim,u,v=max(base.peak(tile,glyph)for glyph in icons[i,j])
            if sim>.83:
                conf.append(sim);hits.append((j,i,u-67,v-31))
                continue
        score,u,v=base.peak(cv.getRectSubPix(gray,(85,65),(x,y)),dot)
        if score>=.65:conf.append(score);hits.append((j,i,u-42.5,v-32.5))
    if len(hits)<6:return
    p,d=np.split(np.float32(hits),2,axis=1)
    steps=[]
    for ix in range(2):
        span=p[:,None,ix]-p[None,:,ix]
        far=span>=(3 if ix==0 else 2)
        if far.sum()<3:return
        steps.append(np.median((d[:,None,ix]-d[None,:,ix])[far]/span[far]))
    error=d-p*np.float32(steps)
    keep=np.linalg.norm(error-np.median(error,axis=0),axis=1)<=2.9
    if keep.sum()<max(6,len(hits)*.68) or (np.array(conf)[keep]>.78).sum()<2:return
    p,d=p[keep],d[keep]
    if np.ptp(p[:,0])<4 or np.ptp(p[:,1])<2:return
    if min(len(np.unique(col)) for col in p.T)<3:return
    a=p-p.mean(axis=0)
    step=np.sum(a*(d-d.mean(axis=0)),axis=0)/np.sum(a*a,axis=0)
    offset=np.median(d-step*p,axis=0)
    if np.max(np.linalg.norm(d-step*p-offset,axis=1))>3.2:return
    spread=abs(step[0]-step[1])
    if np.max(abs(step))>5.6 or spread>6.8:return
    if spread<1.5 and (not square or np.max(abs(step))>3):return
    delta=(grid-grid[0,0])*(step/100)+offset
    if np.max(abs(delta))>49:return
    output=grid+delta
    if np.min(np.linalg.norm(output-marker,axis=2))>5:return
    return output

def _focus_circle(gray):
    # The pulsing selection halo is distinct from a player marker.
    y,x=np.mgrid[-85:86,-85:86]
    r=np.hypot(x,y)
    pat=(np.exp(-((r-71)/4.)**2)-.45*np.exp(-((r-58)/6.)**2)-.45*np.exp(-((r-81)/4.)**2)).astype(np.float32)
    clipped=cv.min(gray[:649,:round(gray.shape[1]*.69)].astype(np.float32),150)
    sm=clipped-cv.GaussianBlur(clipped,(29,29),9)
    return base.peak(sm,pat)


def _seen_grid(frame,pitch,origin,kernels,detail,predict,dbg=None,player=None,words=(),panel=True,review=None,*,anchor=None,aligned=None,require_fit=False,measured=False):
    h,w=frame.shape[:2]
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    def axis(a,lo,hi):
        return np.arange(a+pitch*math.ceil((lo-a)/pitch),hi,pitch,dtype=np.float32)
    xs=axis(origin[0],.30*pitch,w*.62 if panel else w-.40*pitch)
    ys=axis(origin[1],69,623 if detail else 603)
    if not 3<=len(xs)<=19 or not 2<=len(ys)<=6:return
    grid=np.stack(np.meshgrid(xs,ys),axis=-1)
    if require_fit and aligned is None and not detail and not panel and player is not None and pitch==100:
        aligned=_spacing_from_dots(gray,grid,kernels.get('empty'),player,square=measured)
    if require_fit and aligned is None:return
    if aligned is not None:
        if detail or panel or grid.shape!=aligned.shape:return
        grid=aligned
        xs=grid[0,:,0];ys=grid[:,0,1]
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
        # The small image is not resampled. Coordinates on the fitted
        # lattice are already in that image, unlike the detail crop.
        factor=1. if aligned is not None else 101/pitch
        label=base.local_icon(small,cx*factor,cy*factor,kernels,names)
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
    if review is not None:
        review.endpoints(gray,grid,pitch,labels,strong,dots,kernels,names,detail,player)
        from blackflow_badge import observed,confirm
        badge_points=observed(gray,grid,pitch,labels,strong,dots,kernels,names,detail)
    if aligned is not None:
        from blackflow_badge import observed
        extra=_bright_floor_dots(gray,grid,labels,kernels)-{center}
        for u in extra:labels[u]='空节点'
        dots.update(extra)
        size=float(grid[0,1,0]-grid[0,0,0])
        added=observed(gray,grid,size,labels,strong,dots,kernels,names,False)
        for u in added:
            if labels[u]=='不期而遇' and u!=center:extra.add(u)
            else:
                labels.pop(u,None)
                strong.discard(u)
        captioned=set()
        for u in np.ndindex(grid.shape[:2]):
            if u==center or u in labels:continue
            name=_inset_named(frame,*grid[u],kernels)
            if name:
                labels[u]=name
                captioned.add(u)
    if dbg is not None:dbg['labels']=dict(labels)
    if len(labels)<7 or len(labels)-len(dots)<3:return
    center=(int(np.argmin(abs(ys-origin[1]))),int(np.argmin(abs(xs-origin[0]))))
    if math.dist(grid[center],origin)>12:return
    eligible=None
    if review is not None:
        from blackflow_perf import useful_pairs
        eligible=useful_pairs(grid,labels,center,detail,badge_points)
    elif not detail and not panel and (anchor is not None or aligned is not None):
        # Only the two label sets plus the marker and the optional directly
        # observed glyph can enter the graph. Avoid scoring unused strips.
        ends=set(labels)|{center}
        if anchor is not None:
            distances=np.linalg.norm(grid-anchor,axis=2)
            ends.add(np.unravel_index(np.argmin(distances),distances.shape))
        eligible=lambda a,b:a in ends and b in ends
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
    # The caption pass can push a 48-strip board into a third native
    # batch. Apply the very same pixel vetoes first, only on the two
    # inset stages. No labels, predictions or geometry survive the frame.
    regular=None
    if review is None and not detail and not panel and (anchor is not None or aligned is not None):
        regular=set()
        def eligible(a,b):
            if a not in ends or b not in ends:return False
            if (aligned is None or a not in captioned and b not in captioned) and road((a,b)):
                regular.add((a,b))
                return True
            return aligned is not None and _inset_line(frame,grid[a],grid[b])
    scores=base.corridor_scores(frame,grid,predict,select=eligible)
    links=[e for e,v in scores.items() if v>=base.NET_THRESHOLD and
           (e in regular if regular is not None else road(e))]
    if review is not None:
        links=review.links(frame,grid,scores,links,labels,center,predict)
        confirm(badge_points,labels,strong,links,scores,base.NET_THRESHOLD)
    if aligned is not None:
        links=_inset_roads(frame,grid,labels,scores,links,extra,captioned)
    if not detail and not panel and (anchor is not None or aligned is not None):
        links=_below_boss(frame,grid,labels,links,anchor)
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
    cells.update(u for u in strong if labels.get(u)=='险路尽头')
    cells=sorted(cells)
    if dbg is not None:dbg.update(cells=cells,edges=edges)
    return grid,cells,labels,edges


def _below_boss(frame,grid,labels,links,anchor):
    # The long white title casts a dark sliver over a bright node below
    # it. A high score alone is unreliable there. Check the exposed ribbon
    # in each downward direction, even for a boss found only on re-read.
    tops={u for u,t in labels.items() if t=='险路恶敌'}
    if anchor is not None:
        distance=np.linalg.norm(grid-anchor,axis=2)
        u=tuple(np.unravel_index(np.argmin(distance),distance.shape))
        if distance[u]<=16 and u not in labels and _inset_title(frame,*anchor):tops.add(u)
    if not tops:return links
    return [(a,b) for a,b in links if a not in tops or b[0]!=a[0]+1 or
            _inset_line(frame,grid[a],grid[b])]

def _inset_anchor(frame,gray,kernels):
    kernel=kernels.get('battle_mid_boss_shwksc')
    if kernel is None:return
    # Locate using the original silhouette, independent of grid quantisation.
    corr=cv.matchTemplate(gray,kernel,cv.TM_CCOEFF_NORMED)
    _,best,_,(ix,iy)=cv.minMaxLoc(corr)
    if best<.82:return
    corr[max(0,iy-22):iy+23,max(0,ix-22):ix+23]=-1
    if cv.minMaxLoc(corr)[1]>best-.08:return
    x=ix+kernel.shape[1]/2
    y=iy+kernel.shape[0]/2+6
    if min(x,y,frame.shape[1]-x,frame.shape[0]-y)<51:return
    return x,y

def _inset_title(frame,x,y):
    text=cv.getRectSubPix(frame,(64,26),(float(x-.5),float(y+36.5))).min(axis=2).astype(np.float32)
    chars=text[7:20,6:58].reshape(13,4,13)
    if min(chars.mean(axis=(0,2)))<24 or min(chars.std(axis=(0,2)))<13:return
    high=cv.resize(text-cv.GaussianBlur(text,(0,0),2.2),(32,13),interpolation=cv.INTER_AREA)
    high-=high.mean(axis=1)[:,None]
    peak=cv.minMaxLoc(cv.matchTemplate(high,_TWIN_CAPTION,cv.TM_CCOEFF_NORMED))
    if peak[1]<.55 or max(abs(peak[3][0]-3),abs(peak[3][1]-3))>2:return
    return True

def _visible_inset_boss(frame,grid,cells,labels,edges,raw,anchor):
    if not raw or anchor is None or '险路恶敌' in labels.values():return
    x,y=anchor
    errs=np.linalg.norm(grid-(x,y),axis=2)
    u=tuple(map(int,np.unravel_index(np.argmin(errs),errs.shape)))
    if errs[u]>16 or u in labels or u in cells:return
    attach=[e for e in raw if u in e and e not in edges and
            abs(e[0][0]-e[1][0])+abs(e[0][1]-e[1][1])==1 and
            (e[0] if e[1]==u else e[1]) in cells]
    if not attach:return
    if not _inset_title(frame,x,y):return
    labels[u]='险路恶敌'
    cells.append(u)
    cells.sort()
    edges.extend(attach)

# Signed, quantised local contrast in a short title; sampled from the
# public calibration game. Not a lookup of a position, run or route.
_ELITE_TITLE=np.array([[-1, 0, 1, 1, 2, 2, 0, -2, 0, 2, 1, 0, -2, -2, 0, 0, 0, -1, -1, -1, 0, 1, -2, 0, 2, 0],
    [-1, 1, 1, -2, 0, 2, -2, -1, 2, 0, 1, 1, -2, -2, 1, -1, 2, 2, 2, -1, -2, 2, 0, 0, 1, 0],
    [-1, -1, 1, 1, 1, 0, 0, -2, 0, 0, 0, 2, 0, -1, 3, 0, -1, 1, 1, -2, -1, 2, -1, 1, 1, 0],
    [-1, -1, 2, 2, 0, 0, -2, -2, 1, 1, 1, 2, -1, -2, 1, -1, -2, 2, 0, -1, 1, 0, 1, -1, 2, -1],
    [-1, -1, 2, 1, 1, 2, 0, -1, 1, -1, 1, -1, 1, -2, 2, -1, -1, 3, 1, -1, 1, -2, 1, 0, 2, -1],
    [-1, 0, 0, 1, 0, 0, 0, -1, 1, 1, 1, 1, 1, -2, 1, -1, -1, 1, -2, -2, 2, 1, 2, 0, 2, 1]],np.float32)
_FATE_TITLE=np.array([[-1, -2, -2, 2, 2, -2, -2, 0, 1, 0, 2, 1, 0, -2, 1, 1, -1, 1, 2, -2, 0, 0, 1, 1, 1, -1],
    [-1, 0, 2, 1, 1, 2, 0, -2, 0, -1, 0, 0, -1, -1, 2, -1, 0, 0, -3, -2, 3, 1, 2, 0, 0, 0],
    [-1, 0, 1, -1, 0, 1, 0, 0, 1, -1, 2, 1, -1, -2, 1, 1, 1, 2, 2, -2, 0, 0, -1, 0, 1, -1],
    [-1, 0, 1, 0, 1, 0, 0, -2, 1, -1, 1, 1, 0, -2, 2, 0, 1, 0, 0, -2, 3, 0, 0, 0, 2, 0],
    [-1, 0, 3, 0, 2, 1, 0, -2, 2, 1, 1, 0, 0, -1, 0, -3, 2, 0, 1, -3, 0, -1, 1, 0, 2, 0],
    [-1, 0, 0, -2, 2, 0, -2, 0, 1, 1, 1, 1, 0, 1, -1, -1, 1, -1, 1, -2, 2, -1, 1, 0, 2, 0]],np.float32)
_FATE_CORE=np.array([[-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -2],
    [-1, -1, -1, -1, 0, 0, -1, -1, -1, -1, -1, -1],
    [-1, -1, 1, 3, 3, 2, 0, 0, -1, -2, -1, -1],
    [-1, 0, 3, 3, 2, 2, 2, 0, 0, -1, -1, -1],
    [-1, 2, 3, 2, 1, 1, 2, -1, -1, -1, -1, 0],
    [-1, 2, 3, 1, 0, 2, 3, -1, -1, -1, 0, 1],
    [-1, 1, 3, 3, 3, 3, 2, -1, 0, -1, -1, -1],
    [-1, -1, 1, 3, 3, 2, -1, 2, 2, 1, 0, 0],
    [-2, -1, -1, -1, -1, -1, -1, 1, -1, 0, -1, -1],
    [-2, -1, -1, -1, -1, -1, -1, 0, 0, 0, -1, -1]],np.float32)

def _inset_named(frame,x,y,kernels):
    """Read a caption only when the local colour and symbol also agree."""
    if min(x,y,frame.shape[1]-x,frame.shape[0]-y)<49:return
    patch=cv.getRectSubPix(frame,(84,96),(float(x-.5),float(y-.5)))
    b,g,r=cv.split(patch[22:62,18:66].astype(np.int16))
    if (r-np.maximum(b,g)>17).mean()>.27:
        elite=kernels.get('battle_elite')
        if elite is None or elite.shape!=(40,50):return
        roi=cv.cvtColor(patch[16:68,12:72],cv.COLOR_BGR2GRAY)
        score,u,v=base.peak(roi,elite)
        if score<.73 or math.hypot(u-30,v-26)>2.6:return
        name,positive,negative='紧急作战',_ELITE_TITLE,_FATE_TITLE
    elif (np.minimum(g,b)-r>17).mean()>.36:
        core=patch[19:67,15:71].min(axis=2).astype(np.float32)
        small=cv.resize(core,(14,12),interpolation=cv.INTER_AREA)
        match=cv.minMaxLoc(cv.matchTemplate(small,_FATE_CORE,cv.TM_CCOEFF_NORMED))
        if match[1]<.84 or match[3]!=(1,1):return
        name,positive,negative='命运所指',_FATE_TITLE,_ELITE_TITLE
    else:return
    text=patch[58:82,10:74].min(axis=2).astype(np.float32)
    chars=text[6:18,6:58].reshape(12,4,13)
    if min(chars.mean(axis=(0,2)))<27 or min(chars.std(axis=(0,2)))<15:return
    high=cv.resize(text-cv.GaussianBlur(text,(0,0),2.2),(32,12),interpolation=cv.INTER_AREA)
    high-=high.mean(axis=1)[:,None]
    def score(kernel):
        return cv.minMaxLoc(cv.matchTemplate(high,kernel,cv.TM_CCOEFF_NORMED))
    found=score(positive)
    if found[1]<.48 or found[1]-score(negative)[1]<.12:return
    if max(abs(z-3)for z in found[3])>1:return
    return name

def _bright_floor_dots(gray,grid,labels,kernels):
    """Confirm the point, dark moat and rim of an empty mark against bright floors."""
    dot=kernels.get('empty')
    if dot is None or dot.shape!=(18,18):return set()
    y,x=np.mgrid[-15:16,-15:16]
    radius=np.hypot(x,y)
    pts=set()
    for u in np.ndindex(grid.shape[:2]):
        if u in labels:continue
        cx,cy=map(float,grid[u])
        if min(cx,cy,gray.shape[1]-cx,gray.shape[0]-cy)<20:continue
        crop=cv.getRectSubPix(gray,(31,31),(cx,cy))
        score,tx,ty=base.peak(crop,dot)
        if score<.38 or math.hypot(tx-15.5,ty-15.5)>2:continue
        core=crop[radius<2]
        moat=crop[(radius>=4)&(radius<6)]
        rim=crop[(radius>=6)&(radius<8)]
        outer=crop[(radius>=12)&(radius<15)]
        if (outer.std()<=13 and core.mean()-moat.mean()>30 and
            rim.mean()-moat.mean()>10 and min(core)>np.median(moat)+16 and
            np.mean(rim>=np.median(moat)+6)>.65):
            pts.add(u)
    return pts

def _changing_ribbon(frame,a,b):
    # A plain UI rule scores well on the corridor network and has two
    # clean flanks. Reject a constant cross-section or a straight gradient.
    delta=b-a
    normal=np.float32((-delta[1],delta[0]))
    along=np.linspace(.30,.70,41,dtype=np.float32)
    across=np.linspace(-.13,.13,27,dtype=np.float32)
    xy=a+along[:,None,None]*delta+across[None,:,None]*normal
    strip=cv.remap(frame,xy[:,:,0],xy[:,:,1],cv.INTER_LINEAR)
    pix=cv.GaussianBlur(strip,(3,3),.7).astype(np.float32)
    left=np.median(pix[:,:4],axis=1)
    right=np.median(pix[:,-4:],axis=1)
    outside=np.maximum(pix-np.maximum(left,right)[:,None],np.minimum(left,right)[:,None]-pix)
    shape=outside.max(axis=2)[:,4:-4].clip(0)
    strength=shape.max(axis=1)
    if np.count_nonzero(strength>=6)<36:return False
    profile=shape/strength[:,None].clip(1)
    width=profile.sum(axis=1)
    centre=(profile*np.arange(-9,10)).sum(axis=1)/width.clip(1)
    return profile.std(axis=0).mean()>=.08 and width.std()>=.55 and centre.std()>=.45

def _inset_line(frame,a,b):
    from line_evidence import cross_profile
    visible,section=cross_profile(frame,a,b)
    return (visible and section['contrast']>=10 and 2<=section['spread']<=18
            and section['drift']<=5 and _changing_ribbon(frame,a,b))

def _inset_roads(frame,grid,labels,scores,links,extra,captioned=frozenset()):
    """Require independent transverse contrast for a narrow, measured strip."""
    confirmed={e for e in links if captioned.isdisjoint(e)}
    for e,v in scores.items():
        if e in confirmed or not math.isfinite(v) or v<base.NET_THRESHOLD:continue
        a,b=e
        if a not in labels or b not in labels:continue
        if _inset_line(frame,grid[a],grid[b]):confirmed.add(e)
    # Every new point must lead to an independently recognised neighbour.
    # Dots/badges require two. For a caption and a matching symbol require
    # a visible, non-uniform road to at least one old neighbour. Two new
    # labels cannot establish each other or connect disconnected islands.
    new=extra|captioned
    old=set(labels)-new
    for u in new:
        count=sum(u in e and any(v in old for v in e)for e in confirmed)
        if count<(1 if u in captioned else 2):labels.pop(u,None)
    return sorted(e for e in confirmed if all(u in labels for u in e))

def _measured_inset(gray,grid,dot):
    """Estimate one scale from repeated visible intersections. No map prior."""
    if dot is None or max(dot.shape)>32:return
    h,w=gray.shape
    hits=[]
    for i,j in np.ndindex(grid.shape[:2]):
        x,y=map(float,grid[i,j])
        if min(x,y,w-x,h-y)<29:continue
        score,u,v=base.peak(cv.getRectSubPix(gray,(57,57),(x,y)),dot)
        if score>=.73:hits.append((j,i,u-28.5,v-28.5))
    if len(hits)<5:return
    p,d=np.split(np.float32(hits),2,axis=1)
    delta=p[:,None]-p[None,:]
    diff=d[:,None]-d[None,:]
    far=abs(delta)>=2
    if not far.any():return
    scale=np.median(diff[far]/delta[far])
    error=d-scale*p
    keep=np.linalg.norm(error-np.median(error,axis=0),axis=1)<2.2
    if keep.sum()<max(5,len(hits)*.70):return
    p,d=p[keep],d[keep]
    span=np.ptp(p,axis=0)
    if min(span)<2 or max(span)<4:return
    a=p-p.mean(axis=0)
    scale=np.sum(a*(d-d.mean(axis=0)))/np.sum(a*a)
    if not .5<=abs(scale)<=3:return
    offset=np.median(d-scale*p,axis=0)
    if np.max(np.linalg.norm(d-scale*p-offset,axis=1))>2.5:return
    basis=grid+(grid-grid[0,0])*(scale/100)+offset
    if np.max(abs(basis-grid))>27:return
    return basis

def _refine_fragment(frame,gray,original,marker,here,kernels,predict,anchor):
    """Never replace a better board. Only revise a known review in this frame."""
    if anchor is None:return
    grid,cells,labels,edges=original
    aligned=_measured_inset(gray,grid,kernels.get('empty'))
    if aligned is None or math.dist(aligned[here],marker)>5:return
    dist=np.linalg.norm(aligned-anchor,axis=2)
    u=tuple(map(int,np.unravel_index(np.argmin(dist),dist.shape)))
    if u==here or dist[u]>3.5 or u in labels and labels[u]!='险路恶敌':return
    if not _inset_title(frame,*map(float,aligned[u])):return
    check=_seen_grid(frame,100.,marker,kernels,False,predict,player=marker,panel=False,aligned=aligned)
    if not check:return
    _,nodes,read,roads=check
    if u not in nodes or read[u]!='险路恶敌' or list(read.values()).count('险路恶敌')!=1:return
    if any(v in read and read[v]!=label for v,label in labels.items()):return
    if not set(cells).issubset(nodes) or not set(edges).issubset(roads):return
    if len(nodes)==len(cells) and len(roads)==len(edges):return
    return check

def _header_patches(z):
    h,w=z.shape[:2]
    b,g,r=cv.split(z[:int(h*.33)].astype(np.int16))
    def rect(mask):
        stats=cv.connectedComponentsWithStats(np.uint8(mask))[2][1:]
        return [tuple(map(int,[x,y,a,t]))for x,y,a,t,n in stats if n>=12 and t>=7 and a>=2]
    red=[v for v in rect((r-b>45)&(r-g>45)) if v[0]<w*.42 and .66<=v[2]/v[3]<=1.46 and v[3]>h*.032]
    cyan=rect((b-r>74)&(g-r>44))
    gold=rect((r-b>95)&(g-b>64))
    return red,cyan,gold

def _inset_hud(source,kernels):
    """Estimate crop from window-local anchors and a separate map control."""
    h,w=source.shape[:2]
    if h<395 or not 1.38<=w/h<=2.52:return
    old_h,old_w=h,w
    scale=min(1.,540/h)
    view=source if scale==1 else cv.resize(source,None,fx=scale,fy=scale,interpolation=cv.INTER_AREA)
    h,w=view.shape[:2]
    red,cyan,gold=_header_patches(view)
    boxes=set()
    for rx,ry,rw,rh in red[:10]:
        cx=rx+.5*rw
        for x,y,a,t in cyan[:48]:
            gx=x+a*.5
            if gx-cx<.49*w or not .71<=a/t<=1.68:continue
            for ax,ay,aw,ah in gold[:36]:
                if not .080<=(gx-ax)/w<=.26:continue
                for ratio in (16/9,1.60):
                    height=(gx-cx)/(ratio-.274)
                    offset=(gx-ax)/height
                    if not .276<=offset<=.356:continue
                    correction=.265 if offset<.31 else .292
                    height=(gx-cx)/(ratio-correction)
                    if not .60*h<=height<=1.022*h:continue
                    if max(abs(ry-y),abs(ry-ay))>.019*height:continue
                    if not .049<=rw/height<=.087 or not .053<=rh/height<=.105:continue
                    if not .023<=a/height<=.064 or not .020<=t/height<=.059:continue
                    if not .045<aw/height<.171 or not .035<ah/height<.072:continue
                    if not any(.115*height<xx-cx<.195*height and abs(yy-ry)<.014*height and
                            .082*height<tw<.204*height and .017*height<th<.08*height
                            for xx,yy,tw,th in cyan):continue
                    top=round(ry-.012*height);left=round(cx-.057*height)
                    right=left+round(height*ratio);bottom=top+round(height)
                    if left< -5 or top< -5 or right>w+6 or bottom>h+6:continue
                    if abs(left)<4:left=0
                    if abs(top)<4:top=0
                    if abs(right-w)<6:right=w
                    if abs(bottom-h)<6:bottom=h
                    boxes.add((max(0,left),max(0,top),min(w,right),min(h,bottom)))
                    if len(boxes)>3:return
    votes=[]
    for box in boxes:
        x,y,r,b=box
        crop=cv.cvtColor(view[y:b,x:round(x+.26*(b-y))],cv.COLOR_BGR2GRAY)
        gray=cv.resize(crop,(187,720),interpolation=cv.INTER_CUBIC)
        zscores=[peak_at(gray[505:630,12:166],kernels[k],(.92,1.,1.08))[0] for k in ('MapZoomIn','MapZoomOut')]
        plus,u,v=zscores[0]
        if plus<.83 or plus-zscores[1][0]<.05 or not 36<u+12<72 or abs(v+505-582)>19:continue
        votes.append(box)
    if len(votes)!=1:return
    return tuple(round(q*s) for q,s in zip(votes[0],(old_w/w,old_h/h)*2))

def inset_fragment(source,words,hint,predict=None,dbg=None,*,calibrated=False,window=None):
    measured=window is not None
    if measured and not calibrated:return
    found=(window,True) if measured else _game_view(source,insets=calibrated)
    if found is None:return
    bounds=found[0] if calibrated else found
    left,top,right,bottom=bounds
    h,w=source.shape[:2]
    vh=bottom-top
    vw=right-left
    width=round(vw*720/vh)
    if vh<315 or width<1080:return
    if calibrated and not measured and vh>=.94*h and vw>=.93*w:return
    frame=cv.resize(source[top:bottom,left:right],(width,720),interpolation=cv.INTER_AREA if vh>=720 else cv.INTER_CUBIC)
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    local=[((x*w-1280*left)/vw,(y*h-720*top)/vh,t)for x,y,t in words]
    title=base.read_floor(local)
    if title>5 or (title and hint and title!=hint):return
    with np.load(ROOT/'detectors.npz',allow_pickle=False) as data:kernels=dict(data)
    zscores=[peak_at(gray[505:630,12:166],kernels[k],(.92,1.,1.08))[0] for k in ('MapZoomIn','MapZoomOut')]
    z,zx,zy=max(zscores)
    small=(vh<.94*h or vw<.93*w) and zscores[0]>zscores[1] and z>=.855 and abs(zy+505-583)<14
    if measured:
        # Independent HUD anchors and zoom control are mandatory in this path.
        small=zscores[0]>zscores[1] and z>=.835 and abs(zy+505-583)<18
        # The zoom control can stay visible underneath the stage information.
        block=[txt for px,py,txt in local if 830<px<1280 and 170<py<282]
        if sum('一'<=ch<='鿿' for txt in block for ch in txt)>=16:return
        if any('情报' in t or '步行前往' in t for px,py,t in local if px>800 and 100<py<610):return
    if calibrated and (not small or not title):return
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
    recheck=small and not detail and title==3 and s>=.82
    evidence={} if recheck and dbg is None else dbg
    anchor=_inset_anchor(frame,gray,kernels) if recheck else None
    result=_seen_grid(frame,pitch,origin,kernels,detail,predict,evidence,marker if s>=.82 else None,local,panel,anchor=anchor,require_fit=calibrated,measured=measured)
    if not result:return
    grid,cells,labels,edges=result
    here=next((u for u in cells if math.dist(grid[u],marker)<.08*pitch and s>=.81),None)
    if not detail and here is None:return
    if recheck:
        _visible_inset_boss(frame,grid,cells,labels,edges,evidence.get('rawlinks'),anchor)
        precise=_refine_fragment(frame,gray,result,marker,here,kernels,predict,anchor)
        if precise is not None:
            grid,cells,labels,edges=precise
    order={u:i for i,u in enumerate(cells)}
    nodes=[dict(row=i,col=j,x=round(float(left+grid[i,j,0]*vw/width)/w,6),y=round(float(top+grid[i,j,1]*vh/720)/h,6),type=labels[i,j],current=(i,j)==here)for i,j in cells]
    return dict(ok=False,auto=False,floor=title or hint,template='zoom-grid',source='局部回看',nodes=nodes,
                edges=[[order[a],order[b]]for a,b in edges],message='节点详情或画中画 · 仅回看已确认的格与线。请收起详情并缩小全图后规划路线。')

def _caption_grid(source,words,predict=None):
    """Fallback when dark intersections cannot register an enlarged grid.
    Captions set the lattice only. Require the matching controls, independent
    glyphs, visible endpoints and observed roads. This cannot authorize a move.
    """
    h,w=source.shape[:2]
    floor=base.read_floor(words)
    if floor not in range(1,6) or h<480 or not 1.56<=w/h<=2.52:return
    texts,names=labels(words,1280,720)
    if not 6<=len(texts)<=35:return
    if any(any(k in v for k in ('装载后','移动方式','剩余次','选择零件','可移动次','移动至','确认前往'))
           for x,y,v in words if x>760):return
    # Require the screen bounds independently of captions or the route.
    bounds=_game_view(source)
    if not bounds or bounds[1]>h*.02 or bounds[3]<h*.98:return
    width=round(w*720/h)
    left,right=bounds[0]*width/w,bounds[2]*width/w
    step=propose(texts)[0]
    if not 166<=step<=178:return
    frame=cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_CUBIC)
    gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    with np.load(ROOT/'detectors.npz',allow_pickle=False)as data:kernels=dict(data)
    # On small UI the inactive magnifier and active lens scale together.
    l=max(0,round(left)+9)
    buttons=gray[481:640,l:l+90]
    if buttons.shape!=(159,90):return
    (a,ax,ay),sa=peak_at(buttons,kernels['MapZoomIn'],(.78,.82,.85,.88,.92,.96,1.))
    (b,bx,by),sb=peak_at(buttons,kernels['MapZoomOut'],(.78,.82,.85,.88,.92,.96,1.))
    if a<.70 or b<.89 or b<a+.045 or abs(ax-bx)>4 or abs(sa-sb)>.12 or not 40<=by-ay<=55:return
    if abs(bx+l-left-45)>13 or abs(by+481-600)>16:return
    pts=[]
    for x,y,off,t in texts:
        if not left+29<x*width/1280<right-29:continue
        pts.append((x*width/1280,y-off*step,t))
    if len(pts)<6:return
    uv=np.array([p[:2] for p in pts])
    delta=uv[:,None,:]-uv[None,:,:]
    agree=np.max(np.abs(delta-np.rint(delta/step)*step),axis=2)<12
    m=int(agree.sum(axis=1).argmax())
    if agree[m].sum()<max(6,len(pts)*.8):return
    origin=np.median(uv[agree[m]]-np.rint(delta[agree[m],m]/step)*step,axis=0)
    def axis(v,lo,hi):
        return np.arange(v+step*math.ceil((lo-v)/step),hi,step,dtype=np.float32)
    xs=axis(origin[0],left+29,right-29)
    ys=axis(origin[1],74,615)
    if not 3<=len(xs)<=13 or not 2<=len(ys)<=4:return
    grid=np.stack(np.meshgrid(xs,ys),axis=-1)
    def nearest(x,y):
        return int(np.argmin(np.abs(ys-y))),int(np.argmin(np.abs(xs-x)))
    wordsAt={}
    for x,y,t in pts:
        u=nearest(x,y)
        if math.dist((x,y),grid[u])>=12:continue
        if u in wordsAt and wordsAt[u]!=t:return
        wordsAt[u]=t
    if len(wordsAt)<6 or len({i for i,j in wordsAt})<2 or len({j for i,j in wordsAt})<3:return

    y,x=np.mgrid[-16:17,-16:17]
    r=np.hypot(x,y)
    ring=(130*np.exp(-((r-10)/2.2)**2)+165*np.exp(-(r/4.5)**2)).astype(np.uint8)
    faint=(65*np.exp(-(r/4.)**2)-99*np.exp(-((r-7)/2.6)**2)+24*np.exp(-((r-11)/2.5)**2)+101).astype(np.uint8)
    scale=step/101
    small=cv.resize(gray,None,fx=1/scale,fy=1/scale,interpolation=cv.INTER_AREA)
    tokens={}
    matched=set()
    dots=set()
    for u in np.ndindex(grid.shape[:2]):
        x,y=map(float,grid[u])
        patch=cv.getRectSubPix(gray,(61,61),(x,y))
        if np.ptp(cv.GaussianBlur(patch[9:-9,9:-9],(5,5),1.2))<18:continue
        if x<left+80 and y>508:continue
        if x>right-155 and y<132:continue
        if u not in wordsAt:
            score,xx,yy=max(base.peak(patch,k)for k in (ring,faint))
            if score>=.59 and math.hypot(xx-30.5,yy-30.5)<10.5:
                tokens[u]='空节点'
                dots.add(u)
            continue
        label=wordsAt[u]
        glyph=base.local_icon(small,x/scale,y/scale,kernels,names)
        if glyph=='未知':
            glyph=zoom_symbol(gray,(x,y),step,kernels,names,ring)
        if glyph and glyph!='未知':
            if glyph.replace('“','').replace('”','')!=label:continue
            matched.add(u)
        else:
            # A second caption elsewhere cannot rescue a cropped label.
            offset=.38 if label in ('险路尽头','险路恶敌','险路小径') else .215
            if not any(t.replace('耒知','未知').replace('末知','未知')==label and
                       math.dist((tx*width/1280,ty-offset*step),(x,y))<12
                       for tx,ty,t in words):continue
        if patch.std()<12:
            matched.discard(u)
            continue
        tokens[u]='“居民”据点' if label=='居民据点' else label
    if len(dots)<3 or len(matched)<2 or len(tokens)-len(dots)<5:return
    (s,x,y),sz=peak_at(gray[42:649,17:-17],kernels['current_marker'],[scale*t for t in (.97,1.,1.03)])
    marker=(x+17+24*sz,y+42+4*sz)
    here=nearest(*marker)
    if s<.84 or math.dist(marker,grid[here])>12:here=None
    if here is not None and here not in tokens:tokens[here]='未知'
    scores=base.corridor_scores(frame,grid,predict)
    links=[]
    for (u,v),strength in scores.items():
        if not strength>=base.NET_THRESHOLD or u not in tokens or v not in tokens:continue
        x,y=np.rint((grid[u]+grid[v])*.5).astype(int)
        if _flat_band(frame,step,(x,y),u[1]==v[1]):continue
        tile=gray[y-17:y+17,x-17:x+17]
        if tile.shape!=(34,34) or np.ptp(cv.GaussianBlur(tile,(5,5),1.2))<6:continue
        if np.mean(abs(tile.astype(float)-np.median(tile))<4)>=.81:continue
        links.append((u,v))
    cells={u for pair in links for u in pair}
    if len(links)<8 or len(cells&dots)<3 or len(cells&matched)<2 or len(cells&wordsAt.keys())<5:return
    cells=sorted(cells)
    order={u:i for i,u in enumerate(cells)}
    nodes=[dict(row=i,col=j,x=round(float(xs[j])/width,6),y=round(float(ys[i])/720,6),
                type=tokens[i,j],current=(i,j)==here) for i,j in cells]
    return dict(ok=False,auto=False,source='局部回看',floor=floor,template='zoom-grid',nodes=nodes,
                edges=[[order[u],order[v]] for u,v in links],message='放大地图 · 只回看本次已见格线。请缩小全图后规划路线。')
