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
    if large:
        main=[e for e in edges if min(e[0][1],e[1][1])<min(c for r,c in cells)+layout['columns']]
        if len(main)!=len(layout['edges']):return stop("地图已放大，主路不完整。请缩小后再看路线。")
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
    return dict(ok=True,auto=bool(confidence),floor=floor,template=layout['id'],nodes=nodes,edges=paths,
            markerScore=round(marker,3),zoomScore=round(zoom,3),pitch=round(float(d),1),
            message=f"第 {floor} 层 · {len(nodes)} 格 · {len(paths)} 条连线 · 已按画面比例核对")
