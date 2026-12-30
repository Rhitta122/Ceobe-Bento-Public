"""BlackFlow. Preserve the original fixed-size scanner on supported views.
Try geometry registration on complete maps, never turn a failed read into a graph.
"""
import json
import math
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
import wide
from blackflow_perf import FrameWork
from blackflow_detail import recover as recover_map_ui
from wide import base,cv,np

def visible_signs(source,board,*,compact=False):
    """Check existing icons at alternative scales when the label was not readable.
    Never replace a fog icon with the presumed identity of a map terminal."""
    h,w=source.shape[:2]
    pitch=float(board.get('pitch',101))*h/720
    wanted=[n for n in board['nodes'] if n['type']=='未知' and not n['current']]
    if len(wanted)>16:return
    with np.load(base.ROOT/'detectors.npz',allow_pickle=False) as data:
        symbols={k:data[k] for k in data.files if not k.startswith('MapZoom') and k!='current_marker'}
    isolated_terminals(source,board,pitch,symbols)
    names=base.load_json(base.ROOT/'labels.json')
    size=int(1.03*pitch)
    def match(point):
        x,y=point['x']*w,point['y']*h
        if min(x,y,w-x,h-y)<=size/2:return None
        extra=wide.residual_symbol(source,x,y,pitch,symbols)
        if extra:
            return names[extra]
        sample=cv.cvtColor(cv.getRectSubPix(source,(size,size),(x,y)),cv.COLOR_BGR2GRAY)
        scales=[cv.resize(sample,(sz,sz)) for sz in (94,100,106,112,118,124,130)]
        scores=sorted([(max(base.peak(view,kernel)[0] for view in scales),names[key])
                       for key,kernel in symbols.items()],reverse=True)
        if len(scores)>=2 and scores[0][0]>=.87 and scores[0][0]-scores[1][0]>=.045:
            return scores[0][1]
        return None
    # The slow compact retry compares up to 16 independent, unread icons.
    # Use at most the existing OpenCV thread cap. No work crosses frames,
    # and the caller alone writes the board, in the original order.
    if compact and len(wanted)>=3:
        import os
        workers=min(3,cv.getNumThreads(),max(1,(os.cpu_count() or 1)-1))
    else:
        workers=1
    if workers>1:
        from concurrent.futures import ThreadPoolExecutor
        try:
            with ThreadPoolExecutor(max_workers=workers) as pool:
                found=list(pool.map(match,wanted))
        except (OSError,RuntimeError):
            found=list(map(match,wanted))
    else:
        found=list(map(match,wanted))
    for point,name in zip(wanted,found):
        if name is not None:point['type']=name

def _fixed_axes(gray,nodes,kernels):
    """Refine 16:9 coordinates only, preserving node IDs and observed edges."""
    current=[n for n in nodes if n['current']]
    if len(current)!=1 or not 10<=len(nodes)<=96:return
    n=current[0]
    rows=max(v['row']for v in nodes)+1
    cols=max(v['col']for v in nodes)+1
    if not 3<=rows<=6 or not 5<=cols<=14:return
    yy,xx=np.indices((rows,cols),dtype=np.float32)
    left=n['x']*1280-n['col']*100.85
    top=n['y']*720-n['row']*101
    grid=np.stack([left+xx*100.85,top+yy*101],axis=-1)
    if any(v['row']<0 or v['col']<0 or math.dist((1280*v['x'],720*v['y']),grid[v['row'],v['col']])>1.2 for v in nodes):return
    score,x,y=base.peak(gray[69:621,49:1265],kernels['current_marker'])
    if score<.81:return
    marker=x+73,y+73
    if math.dist(grid[n['row'],n['col']],marker)>15:return
    names=base.load_json(base.ROOT/'labels.json')
    shapes={names[k]:v for k,v in kernels.items() if v.shape==(40,50)}
    icons={(v['row'],v['col']):(shapes[v['type']],)for v in nodes if not v['current']and v['type'] in shapes}
    # Use only high-scoring visible glyphs as extra registration anchors.
    # No type or node is transferred to the result in this step.
    far=[v for v in nodes if v['type']=='未知'and abs(v['col']-n['col'])>=3]
    for v in sorted(far,key=lambda v:-abs(v['col']-n['col']))[:10]:
        icons[v['row'],v['col']]=tuple(shapes.values())
    fit=wide._spacing_from_dots(gray,grid,kernels.get('empty'),marker,icons)
    if fit is None:return
    if abs(fit[1,0,1]-fit[0,0,1]-101)>1.6 or not 95<=fit[0,1,0]-fit[0,0,0]<=105:return
    if math.dist(fit[n['row'],n['col']],marker)>5:return
    return fit

def _battle_cue(line,x,y):
    # Tiny captions are sometimes separated into 紧 and 作战 by OCR.
    words=[(tx,ty,t)for tx,ty,t in line if abs(tx-x)<=35 and 8<=ty-y<=35]
    for tx,ty,t in words:
        if abs(tx-x)<=17 and ('紧急' in t or '急作' in t):return True
        if t not in ('紧','紧急','急')or not x-33<=tx<x:continue
        if any(v in ('作战','作')and 10<=u-tx<=43 and abs(h-ty)<=5 and abs((u+tx)/2-x)<=11 for u,h,v in words):return True
    return False

def _direct_badge(frame,x,y,current,line,kernels,names):
    # No label from template expectations. Recheck actual pixels only.
    if min(x,1280-x,y,720-y)<51:return
    area=cv.getRectSubPix(frame,(101,101),(float(x),float(y)))
    gray=cv.cvtColor(area,cv.COLOR_BGR2GRAY)
    center=area[29:60,32:69].astype(np.int16)
    red=center[:,:,2]-center[:,:,0]
    strength=float(np.mean(red))
    tinted=strength>=11 and np.mean(red>28)>=.095
    if current=='作战'and not tinted:return
    scores={}
    for k,t in kernels.items():
        if k.startswith('MapZoom') or k=='current_marker':continue
        h,w=t.shape
        yc=44 if h==40 else 50
        patch=gray[yc-h//2-7:yc+(h+1)//2+7,50-w//2-7:50+(w+1)//2+7]
        score,u,v=base.peak(patch,t)
        scores[k]=(score,u-w*.5-7,v-h*.5-7)
    hits=sorted(((s,k)for k,(s,u,v) in scores.items()),reverse=True)
    s,best=hits[0]
    if best in ('battle_normal','battle_elite')and tinted:
        z,u,v=scores['battle_elite']
        if z>.75 and z>=s-.08 and abs(u)<6.5 and abs(v)<6.5 and _battle_cue(line,x,y):
            return '紧急作战'
        return
    if current!='未知'or s<.79 or s-hits[1][0]<.065:return
    if max(map(abs,scores[best][1:]))>4:return
    if best=='battle_elite'or best=='battle_normal'and strength>6:return
    return names[best]

def _registered_icons(source,board,line,work):
    """Keep the original graph. A fit cannot add an edge or a cell."""
    if not board or not str(board.get('template','')).startswith('floor-'):return
    primary=board.get('auto')and board.get('ok')and 'pitch' not in board
    partial=board.get('source')=='局部回看'and not board.get('auto')and not board.get('ok')
    if not primary and not partial:return
    if not 93<=board.get('pitch',101)<=107:return
    nodes=board.get('nodes',[])
    if not nodes or not any(v['type']in ('作战','未知')for v in nodes):return
    h,w=source.shape[:2]
    frame=cv.resize(source,(1280,720),interpolation=cv.INTER_AREA if w>=1280 else cv.INTER_CUBIC)
    kernels=work.detectors()
    fit=_fixed_axes(cv.cvtColor(frame,cv.COLOR_BGR2GRAY),nodes,kernels) if primary else None
    if fit is not None and any(not(16<x<1264 and 55<y<625)for x,y in
                              (fit[v['row'],v['col']]for v in nodes)):return
    names=base.load_json(base.ROOT/'labels.json')
    for n in nodes:
        if fit is not None:
            x,y=map(float,fit[n['row'],n['col']])
            n['x']=round(x/1280,6)
            n['y']=round(y/720,6)
        else:
            if n['type']!='作战':continue
            x,y=n['x']*1280,n['y']*720
        if n['current']or n['type']not in ('作战','未知'):continue
        badge=_direct_badge(frame,x,y,n['type'],line,kernels,names)
        if badge:n['type']=badge


def fixed_symbols(source,board,line):
    """Read residual symbols on a registered 101 px grid; never infer links."""
    h,w=source.shape[:2]
    nodes=board['nodes']
    count=sum(n['type']=='未知' for n in nodes)
    if not nodes or count>16:return
    pitch=h*101/720
    with np.load(base.ROOT/'detectors.npz',allow_pickle=False) as data:
        kernels={k:data[k] for k in data.files if not k.startswith('MapZoom') and k!='current_marker'}
    y,x=np.mgrid[-50:51,-50:51]
    radius=np.hypot(y,x)
    for n in nodes:
        if n['type']!='未知':continue
        x,y=n['x']*w,n['y']*h
        if min(x,y,w-x,h-y)<pitch/2:continue
        square=cv.getRectSubPix(source,(round(pitch),)*2,(x,y))
        patch=cv.resize(cv.cvtColor(square,cv.COLOR_BGR2GRAY),(101,101))
        score=cv.matchTemplate(patch[35:66,35:66],kernels['empty'],cv.TM_CCOEFF_NORMED)
        _,best,_,(dx,dy)=cv.minMaxLoc(score)
        if best>=.50 and abs(dx-6)<=4 and abs(dy-6)<=5 and (
            patch[radius<10].std()>20 and patch[(radius>12)&(radius<20)].std()<12 or
            n['current'] and best>.52 and cv.matchTemplate(cv.resize(patch,(95,95))[33:62,33:62],
                kernels['empty'],cv.TM_CCOEFF_NORMED).max()>.53):
            n['type']='空节点'
            continue
        if n['current']:continue
        extra=wide.residual_symbol(source,x,y,pitch,kernels)
        if extra:
            n['type']='险路尽头' if extra=='final' else '未知的凶戾'
            continue
        # Faded red elite glyphs resemble normal battles. Check the colour
        # separately and require the complete symbol to beat all other icons.
        c=cv.getRectSubPix(source,(round(pitch*.37),round(pitch*.30)),(x,y-pitch*.06))
        if c[:,:,2].mean()-c[:,:,0].mean()<15:continue
        hits=sorted([(float(cv.matchTemplate(patch[19:71,18:82],t,cv.TM_CCOEFF_NORMED).max()),k)
                     for k,t in kernels.items() if t.shape==(40,50)],reverse=True)
        if hits[0][1]=='battle_elite' and hits[0][0]>.755 and hits[0][0]-hits[1][0]>.026:
            n['type']='紧急作战'
    isolated_terminals(source,board,pitch,kernels,line)


def isolated_terminals(source,board,pitch,kernels,line=()):
    h,w=source.shape[:2]
    nodes=board['nodes']
    # Unconnected terminals are often missing from the corridor graph.
    # Search only intersections of actually measured rows and columns.
    # Neither the layout nor a partial OCR word can add a road.
    at={(n['row'],n['col']) for n in nodes}
    xs={n['col']:n['x'] for n in nodes}
    ys={n['row']:n['y'] for n in nodes}
    for i,y in sorted(ys.items()):
        for j,x in sorted(xs.items()):
            if (i,j) in at:continue
            word=any(k=='尽头' and abs(tx-x*1280)<=20 and abs(ty-y*720-38)<=10 for tx,ty,k in line)
            found=wide.residual_symbol(source,x*w,y*h,pitch,kernels,terminal_only=True)
            if not found and word:
                # Keep the earlier independent text + full-symbol check.
                p=cv.getRectSubPix(source,(round(pitch),)*2,(x*w,y*h))
                a=cv.resize(cv.cvtColor(p,cv.COLOR_BGR2GRAY),(102,102))
                hits=sorted([(float(cv.matchTemplate(a[11:91,11:91],t,cv.TM_CCOEFF_NORMED).max()),k)
                             for k,t in kernels.items() if t.shape==(66,67)],reverse=True)
                found=hits[0][1]=='final' and hits[0][0]>.92 and hits[0][0]-hits[1][0]>.052
            if found:
                board['message']=board['message'].replace(f"{len(nodes)} 格",f"{len(nodes)+1} 格")
                nodes.append(dict(row=i,col=j,x=x,y=y,type="险路尽头",current=False))

def scan(path,hint,words=None):
    if hint not in range(6):
        return base.fail("地图识别目前支持第一至第五层。")
    if not Path(path).is_file() or Path(path).stat().st_size>64*1024**2:
        return base.fail("图片不存在或超过 64 MB。")
    if words and Path(words).stat().st_size>4*1024**2:
        return base.fail("文字标记过多，请重读。")
    source=cv.imdecode(np.fromfile(path,np.uint8),cv.IMREAD_COLOR)
    if source is None:return base.fail("无法读取地图图片。")
    return scan_frame(source,hint,words)

def cropped_island(board,title):
    """A clipped left column may hide the layout origin. For replay only:
    require a unique shifted template, header, marker and separated right grid.
    The template is an alignment check. It never supplies an edge or cell.
    """
    if (title not in (3,4,5) or not board.get('ok') or board.get('auto') or board.get('template')
            or board.get('markerScore',0)<.80 or board.get('zoomScore',0)<.80 or 'pitch' in board):return
    coords=[(v['row'],v['col']) for v in board['nodes']]
    at=[i for i,v in enumerate(board['nodes']) if v['current']]
    if len(at)!=1 or min(v['x'] for v in board['nodes'])>.125:return
    roads={(coords[i],coords[j])for i,j in board['edges']}
    shifted={((r,c+1),(y,x+1)) for (r,c),(y,x) in roads}
    layout=base.identify_layout(shifted,title)
    if not layout:return
    gap=layout['columns']-1
    cols={c for r,c in coords}
    if (coords[at[0]][1]>=gap or gap in cols or gap-1 not in cols or gap+1 not in cols or
            sum(c>gap for r,c in coords)<4 or sum(min(u[1],v[1])>gap for u,v in roads)<3):return
    return dict(board,ok=False,auto=False,source='局部回看',template=layout['id'],
                message='独立区域 · 仅补入已见格线，不跨空列规划。')

def side_panel(source):
    """Look for *two* aligned neutral slabs, a text strip between them
    and a persistent left edge. One dark map tile is not a chat overlay."""
    h,w=source.shape[:2]
    if h<350 or not 1.45<=w/h<=2.6:return None
    s=480/h
    start=int(.694*w)
    side=source[:round(.84*h),start:]
    if h!=480:
        side=cv.resize(side,(max(1,round((w-start)*s)),403),
                       interpolation=cv.INTER_AREA if h>480 else cv.INTER_LINEAR)
    b,g,r=cv.split(side.astype(np.int16))
    mask=((b>=17)&(b<42)&(g>=17)&(g<39)&(r>=12)&(r<37)&
          (b>=r-1)&(np.abs(b-g)<8)&(np.abs(g-r)<9)).astype(np.uint8)
    opened=cv.morphologyEx(mask,cv.MORPH_OPEN,np.ones((5,11),np.uint8))
    closed=cv.morphologyEx(opened,cv.MORPH_CLOSE,np.ones((21,5),np.uint8))
    parts=[tuple(map(int,row))for row in cv.connectedComponentsWithStats(closed)[2][1:]
           if row[2]>=27 and row[2]+row[0]>=mask.shape[1]-6 and row[0]>18
           and row[4]>.55*row[2]*row[3] and 33<=row[3]<=142]
    for x,y,u,t,_ in parts:
        if not(53<=y<=165 and t<84):continue
        for j,k,v,q,_ in parts:
            if q<62 or abs(j-x)>5 or not 12<=k-y-t<=56:continue
            a=max(x,j)
            if mask[y:k+q,a-12:a-3].mean()>.47:continue
            if mask[k:k+q,a+4:].mean()<.49:continue
            gap=side[y+t:k,a+1:]
            # A bright caption over the neutral bar. The right border
            # may be clipped, so use only the area actually present.
            if gap.size==0 or np.count_nonzero(gap.min(axis=2)>70)<10:continue
            return (start+min(x,j)/s,y/s,(k+q)/s)
    return None

def edge_support(source,x,y,z,left,d):
    # The inside of both flanks must be on the open side of the panel.
    # Reject a dark flat, a step, or a fixed-width straight UI separator.
    top,bottom=sorted((y,z))
    pitch=bottom-top
    if top<0 or bottom>source.shape[0] or not .85*d<pitch<1.15*d:return False
    lo=round(x-.195*d);hi=min(round(left-.014*d),round(x+.195*d))
    if hi-lo<.104*d or lo<0 or hi>=source.shape[1]:return False
    m=source[round(top+.345*pitch):round(top+.655*pitch),lo:hi]
    if not m.size or m.shape[0]<8:return False
    gray=cv.cvtColor(m,cv.COLOR_BGR2GRAY).astype(np.float32)
    # A dark seam has only one flank. Use the weakest side.
    center=np.arange(gray.shape[1])
    step=max(2,round(.055*d))
    far=max(step+1,round(.105*d))
    test=center[(center>=step)&(center+step<len(center))&(abs(center+lo-x)<.111*d)]
    if len(test)<2:return False
    right=gray[:,np.minimum(test[:,None]+np.arange(step,far+1),len(center)-1)]
    before=gray[:,np.maximum(test[:,None]-np.arange(step,far+1),0)]
    lower=gray[:,test]-np.maximum(before.mean(axis=2),right.mean(axis=2))
    peaks=lower.max(axis=1)
    roots=test[lower.argmax(axis=1)]
    return (peaks>=8).mean()>=.65 and np.median(peaks)>=11 and .4<=roots.std()<.041*d

def guard_secondary_edges(source,board):
    """A panel seam can mimic a vertical road. Keep only evidenced
    fragments with their original coordinates, never re-link across it."""
    if (not board.get('ok') or not board.get('auto') or board.get('floor',0)<3 or
            not board.get('template') or not board.get('edges')):return board
    nodes=board['nodes'];edges=board['edges']
    if not any(p['x']>.775 and p['y']<.72 for p in nodes):return board
    box=side_panel(source)
    if box is None:return board
    spec=next((v for v in base.load_json(base.ROOT/'maps.json')['templates']
               if v['id']==board['template'] and v['floor']==board['floor']),None)
    if not spec:return board
    gap=min(p['col'] for p in nodes)+spec['columns']
    if any(p['col']==gap for p in nodes):return board
    h,w=source.shape[:2];a,top,bottom=box
    pos=[(p['x']*w,p['y']*h) for p in nodes]
    distance=float(np.median([math.dist(pos[i],pos[j]) for i,j in edges]))
    if not .055*h<distance<.30*h:return board
    def touches(i,j):
        if min(nodes[i]['col'],nodes[j]['col'])<=gap:return False
        x,y=pos[i];b,z=pos[j]
        # Edge running on the panel seam, or any corridor disappearing
        # under the opaque panel. Require crossing the central segment.
        margin=distance*.135
        if nodes[i]['col']==nodes[j]['col']:
            if min(x,b)<=a-margin or min(max(y,z),bottom)-max(min(y,z),top)<=.28*distance:
                return False
            return not edge_support(source,.5*(x+b),y,z,a,distance)
        return max(x,b)>a+.14*distance and top-.17*distance<min(y,z)<bottom+.12*distance
    safe=[(i,j)for i,j in edges if not touches(i,j)]
    if len(safe)==len(edges):return board
    ids=sorted({v for e in safe for v in e})
    if len(safe)<7 or not any(nodes[i]['current']for i in ids):
        return base.fail('人物或连线被浮窗遮挡，请移开浮窗后重新读取。')
    index={j:i for i,j in enumerate(ids)}
    return dict(ok=False,auto=False,source='局部回看',floor=board['floor'],template=board['template'],
                nodes=[nodes[i] for i in ids],edges=[[index[i],index[j]]for i,j in safe],
                message='右侧有遮挡，仅记已见格线。移开浮窗后再看完整路线。')
def _alert_spur(source,board,line):
    # Damage notifications have a long horizontal shine under the text.
    # Retain the main map and registered island. Do not export an unlabelled
    # dangling tip if its only support sits inside that shine.
    if (not board.get('ok') or not board.get('auto') or not board.get('template')
            or board.get('floor',0)<3 or not board.get('edges')):return board
    h,w=source.shape[:2]
    nodes=board['nodes'];edges=board['edges']
    degree=[0]*len(nodes)
    for i,j in edges:degree[i]+=1;degree[j]+=1
    tips=[]
    for i,j in edges:
        if degree[i]==1:i,j=j,i
        a,b=nodes[i],nodes[j]
        if (degree[j]!=1 or degree[i]<3 or b['type']!='未知' or b['current']
                or a['row']!=b['row'] or abs(a['col']-b['col'])!=1):continue
        if min(a['x'],b['x'])<.753 or min(a['y'],b['y'])*h<.09*w:continue
        if max(a['y'],b['y'])*h<=.14*w:tips.append((i,j))
    if len(tips)!=1:return board
    i,j=tips[0]
    spec=next((v for v in base.load_json(base.ROOT/'maps.json')['templates']
                if v['id']==board['template'] and v['floor']==board['floor']),None)
    if not spec:return board
    gap=min(p['col']for p in nodes)+spec['columns']
    if (min(nodes[k]['col']for k in (i,j))<=gap or any(p['col']==gap for p in nodes)
            or any(p['current'] and p['col']>gap for p in nodes)):return board
    cells=[(p['row'],p['col'])for p in nodes]
    roads={tuple(sorted((cells[r],cells[t])))for r,t in edges}
    if not wide._primary_complete(spec,roads):return board
    # A readable node label or an intact lower boundary is a reason to
    # abstain from removing the branch, regardless of any previous image.
    last=nodes[j]
    if any(abs(x/1280-last['x'])*w<.034*w and 0<(y/720-last['y'])*h<.038*w
           and len(s)>1 for x,y,s in line):return board
    area=source[:round(.162*w),round(.74*w):]
    mask=cv.cvtColor(cv.resize(area,(200,124),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    light=cv.subtract(mask[89:99],mask[87:97])
    strength=(light>=27).mean(axis=1)
    row=int(np.argmax(strength))
    if strength[row]<.68:return board
    y=(row+89)*w/768
    d=abs(nodes[i]['x']-last['x'])*w
    if not .043*w<d<.14*w or abs(y-last['y']*h)>.16*d:return board
    if not any(x>=960 and 45<=y0<=154 and ('当前装载'in s or '损毁'in s or '徒步'in s)
               for x,y0,s in line):
        dark=mask[48:76,74:185]
        if (strength[row]<.8 or (dark<75).mean()<.61 or
                min((dark[:12]>130).mean(),(dark[15:]>130).mean())<.035):return board
    keep=[p for k,p in enumerate(nodes) if k!=j]
    pairs=[[r-int(r>j),t-int(t>j)]for r,t in edges if j not in (r,t)]
    return dict(board,nodes=keep,edges=pairs,
                message=f"第 {board['floor']} 层 · {len(keep)} 格 · {len(pairs)} 条连线 · 右上提示遮挡，支线待核")

def _move_banner(source,line):
    # The floating "i" banner can draw a bright road across the top island.
    if any(x>=960 and 44<=y<=158 and ('移动方式' in s or '已切换移' in s)
           for x,y,s in line):
        return True
    # Some subtitles/OCR engines hide the words but leave the icon legible.
    w=source.shape[1]
    roi=source[round(.04*w):round(.13*w),round(.70*w):]
    gray=cv.cvtColor(cv.resize(roi,(230,69),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    y,x=np.ogrid[-16:17,-16:17]
    radius=np.hypot(x,y)
    icon=np.uint8(((radius>13)&(radius<15))|((abs(x)<=1)&(abs(y)<8)))*255
    return cv.minMaxLoc(cv.matchTemplate(gray,icon,cv.TM_CCOEFF_NORMED))[1]>.69

def _exit_caption(image,point,pitch,line,work):
    # Require both the printed ending and its corresponding icon on this frame.
    h,w=image.shape[:2]
    x,y=point['x']*w,point['y']*h
    if not any(t.endswith('尽头') and abs(u*w/1280-x)<.22*pitch and
               abs(v*h/720-y-.38*pitch)<.095*pitch for u,v,t in line):return False
    side=round(pitch)
    if side<40 or min(x,y,w-x,h-y)<=side/2:return False
    tile=cv.getRectSubPix(image,(side,side),(x,y))
    b,g,r=cv.mean(tile[32*side//102:64*side//102,37*side//102:68*side//102])[:3]
    if g-b<12 or g-r<4:return False
    blue,green,_=cv.split(tile)
    contrast=cv.min(green,cv.add(cv.subtract(green,blue),45))
    names=base.load_json(base.ROOT/'labels.json')
    return sum(base.local_icon(cv.resize(contrast,(s,s)),s//2,s//2,
                        work.detectors(),names)=='险路尽头' for s in (98,102,106))>=2

def _small_goals(board,source,line,work):
    # A terminal may be hidden. Never assign its type from the template.
    spec=next((r for r in base.load_json(base.ROOT/'maps.json')['templates']
               if r['id']==board['template'] and r['floor']==board['floor']),None)
    if spec is None:return False
    goal={'final':'险路尽头','battle_boss':'险路恶敌'}.get(spec['terminal_type'])
    if not goal:return False
    nodes=board['nodes']
    left=min(x['col']for x in nodes)
    if any(x['col']==left+spec['columns'] for x in nodes):return False
    main=[x for x in nodes if x['col']<left+spec['columns']]
    top=min(x['row']for x in main)
    layout={tuple(q)for q in spec['terminals']}
    actual=set()
    for node in main:
        pos=node['row']-top,node['col']-left
        name=node['type']
        if pos in layout:
            if (goal=='险路尽头' and name=='未知' and not node['current']
                and _exit_caption(source,node,board['pitch']*source.shape[0]/720,line,work)):
                name=node['type']=goal
            if goal=='险路恶敌' and name=='未知' and not node['current'] and board['floor']==5:
                h,w=source.shape[:2]
                if wide._red_boss(source,node['x']*w,node['y']*h,board['pitch']*h/720,work.detectors()):
                    name=node['type']=goal
            if node['current'] or name not in (goal,'未知','未知的凶戾','未知的诡秘'):return False
            if name==goal:actual.add(pos)
        elif name in ('险路尽头','险路恶敌'):return False
    return bool(actual)

def _teal_badge(source,node,line,work):
    """Re-read a teal sign on the verified 16:10 grid. The silhouette
    is clearest in the red plane. Retain fog as fog, not its contents."""
    if node['type']!='未知' or node['current']:return node
    x=node['x']*1280;y=node['y']*720
    if min(x,y,1280-x,720-y)<42:return node
    text=[(u-x,t) for u,v,t in line if 14<v-y<32 and abs(u-x)<42]
    if len(text)>2 or not text:return node
    if len(text)==1 and text[0][1] in ('行商','诡意行商') and (text[0][1]!='行商' or 3<text[0][0]<27):
        label='诡意行商'
    elif (len(text)==1 and text[0][1] in ('未知的诡秘','未知的诡泌') or
          len(text)==2 and text[0][1]=='未知的' and text[1][1] in ('秘','泌')
          and -25<text[0][0]<0<text[1][0]<34):
        label='未知的诡秘'
    else:return node
    h,w=source.shape[:2]
    # Keep the measured fixed-grid pitch. Do not search neighbouring cells.
    side=round(h*81/720)
    tile=cv.getRectSubPix(source,(side,side),(node['x']*w,node['y']*h))
    if side!=81:tile=cv.resize(tile,(81,81))
    b,g,r=cv.split(tile[21:47,25:55].astype(np.int16))
    tint=((g-r>25)&(b-r>18)).mean()
    if label=='诡意行商':
        if tint<.65 or (g-r).mean()<38 or (g-b).mean()<6:return node
    elif not (.15<tint<.52 and (g-r).mean()>12 and abs((g-b).mean())<9):return node
    names=base.load_json(base.ROOT/'labels.json')
    for scale in (78,82):
        tone=cv.resize(tile[:,:,2],(scale,scale))
        if base.local_icon(tone,scale//2,scale//2,work.detectors(),names)!=label:return node
    return dict(node,type=label)

def _framed_controls(source,board,line,words,predict,work):
    """Only register controls on a black-matted 16:10 game. Do not
    construct roads, rescale output coordinates or infer a hidden goal."""
    if (not board.get('ok') or board.get('auto') or not board.get('template')
            or 'pitch' in board or board.get('source') or board.get('replay')
            or board.get('markerScore',0)<.81 or board.get('zoomScore',1)>=.80):
        return
    floor=board['floor']
    if floor not in (3,4,5) or not isinstance(words,list):return
    if not any(t==base.FLOORS[floor] and 400<x<900 and y<64 for x,y,t in line):return
    h,w=source.shape[:2]
    if h<480 or abs(w/h-16/9)>.01:return
    spec=next((x for x in base.load_json(base.ROOT/'maps.json')['templates']
               if x['id']==board['template'] and x['floor']==floor),None)
    if not spec or len(spec['edges'])!=len(board['edges']):return
    goal={'battle_boss':'险路恶敌','final':'险路尽头'}.get(spec['terminal_type'])
    if not goal:return
    exits={tuple(z) for z in spec['terminals']}
    marked=set()
    # Check the actual edges before invoking the second detector. In
    # particular an island or a completion across a gap is not accepted.
    nodes=board['nodes']
    coords=[(n['row'],n['col']) for n in nodes]
    roads={tuple(sorted((coords[a],coords[b]))) for a,b in board['edges']}
    if (len(set(coords))!=len(coords) or roads!={tuple(sorted(map(tuple,e))) for e in spec['edges']}
            or set(coords)!={p for edge in roads for p in edge}):return
    left=(w-(h*8+4)//5)//2
    if left<12:return
    # Require two dark side bars and a visible transition on BOTH sides.
    strip=source[h//8:9*h//10]
    for side in (strip,strip[:,::-1]):
        if (side[:,:left-4].max(axis=2)>12).mean()>.006:return
        if (side[:,left:left+8].max(axis=2)>12).mean()<.20:return
    if _move_banner(source,line) or side_panel(source) is not None:return
    inside=source[:,left:w-left]
    text=[dict(x,x=x['x']-left) for x in words if isinstance(x,dict) and
          isinstance(x.get('x'),(int,float)) and isinstance(x.get('w'),(int,float)) and
          left<=x['x'] and x['x']+x['w']<=w-left]
    cues=base.read_words(text,w-2*left,h)
    if base.read_floor(cues)!=floor or _move_banner(inside,cues) or side_panel(inside) is not None:return
    # Retain the compact reader's player, caption, controls, full
    # primary component and exit tests even when fixed geometry fits.
    alt=wide.scan_image(inside,floor,text,predict=predict,compact_retry=True)
    if (not alt.get('ok') or not alt.get('auto') or alt['template']!=board['template']
            or alt['floor']!=floor or alt['edges']!=board['edges']
            or len(alt['nodes'])!=len(board['nodes'])):return
    for a,b in zip(board['nodes'],alt['nodes']):
        if any(a[f]!=b[f] for f in ('row','col','current')):return
        if math.hypot((a['x']*w-left-b['x']*(w-2*left)),(a['y']-b['y'])*h)>.012*h:return
        if a['type']!=b['type'] and '未知' not in (a['type'],b['type']):return
        pos=a['row'],a['col']
        if pos in exits:
            if a['current'] or a['type']!=goal or b['type']!=goal:return
            marked.add(pos)
        elif a['type'] in ('险路尽头','险路恶敌') or b['type'] in ('险路尽头','险路恶敌'):return
    if not marked or marked!=exits:return
    verified=[]
    for original,other in zip(nodes,alt['nodes']):
        checked=_teal_badge(source,original,line,work)
        if checked is not original and other['type'] not in ('未知',checked['type']):return
        verified.append(checked)
    return dict(board,auto=True,zoomScore=alt['zoomScore'],nodes=verified)

def _action_glow(source,board,line):
    """The action counter can imitate a horizontal line into the empty
    gutter. A blank tip must not create a junction on the manual board."""
    nodes=board['nodes']
    # The fixed reader has seen both a registered main map and a
    # detached column. Never remove a confirmed, named or occupied cell.
    if ('pitch' in board or board.get('source') or not board.get('template')
            or board.get('floor') not in (3,4,5) or not board.get('edges')):return board
    if not any(t in ('行动力','行动力一') and 1107<x<1142 and 66<y<89 for x,y,t in line):return board
    h,w=source.shape[:2]
    if h<480 or abs(w/h-16/9)>.01:return board
    spec=next((s for s in base.load_json(base.ROOT/'maps.json')['templates']
               if s['id']==board['template'] and s['floor']==board['floor']),None)
    if not spec:return board
    cells=[(n['row'],n['col']) for n in nodes]
    gap=min(c for r,c in cells)+spec['columns']
    tips=[i for i,n in enumerate(nodes) if n['col']==gap]
    if len(tips)!=1 or len(set(cells))!=len(cells):return board
    k=tips[0];tip=nodes[k];x=tip['x']*1280;y=tip['y']*720
    if (tip['type']!='未知' or not 1060<x<1110 or not 128<y<153
            or any(n['col']>=gap and n['current'] for n in nodes)):return board
    edges=board['edges']
    adj=[a+b-k for a,b in edges if k in (a,b)]
    if len(adj)!=1:return board
    j=adj[0];anchor=nodes[j]
    if (anchor['col']!=gap+1 or anchor['row']!=tip['row']
            or anchor['type'] in ('未知','空节点') or not 1152<anchor['x']*1280<1198
            or not any(j in e and k not in e for e in edges)):return board
    if (not any(t==anchor['type'] and abs(u-anchor['x']*1280)<29 and 7<v-y<43 for u,v,t in line)
            or any(abs(u-x)<36 and 4<v-y<44 for u,v,t in line)):return board
    paths={tuple(sorted((cells[a],cells[b]))) for a,b in edges}
    if not wide._primary_complete(spec,paths):return board
    # Require the two illuminated controls, shaded field and a dark,
    # featureless patch at the hypothesised tip, all on this frame.
    area=source[round(h*60/720):round(h*170/720),round(w*1040/1280):round(w*1210/1280)]
    gray=cv.cvtColor(cv.resize(area,(170,110),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    if ((gray[8:26,31:57]>150).mean()<.1 or (gray[26:59,94:137]>150).mean()<.20
            or (gray[36:60,44:54]<60).mean()<.66):return board
    u,v=round(x)-1040,round(y)-60
    patch=gray[v-6:v+7,u-6:u+7]
    if int(patch.max())>50 or int(patch.max())-int(patch.min())>16:return board
    keep=[n for i,n in enumerate(nodes) if i!=k]
    pairs=[[a-int(a>k),b-int(b>k)] for a,b in edges if k not in (a,b)]
    return dict(board,nodes=keep,edges=pairs,auto=False,
                message=f"第 {board['floor']} 层 · {len(keep)} 格 · {len(pairs)} 条连线 · 行动力旁的支线待核")

def scan_frame(source,hint,words,predict=None):
    if hint not in range(6):return base.fail("地图识别目前支持第一至第五层。")
    h,w=source.shape[:2]
    line=base.read_words(words,w,h)
    title=base.read_floor(line)
    if title>5:return base.fail("第六层及特殊区域暂不支持全图识别。")
    if title and hint and title!=hint:return base.fail("所选楼层与画面标题不符，请切换到自动识别。")
    if any(any(tag in text for tag in ('本局参谋','小刻的肉鸽便当','核对余额','预览浮栏'))for _,_,text in line):
        return base.fail("跳过助手自身画面。")
    fixed=h>=450 and abs(w/h/(16/9)-1)<=.018
    work=FrameWork(base)
    if predict is None:predict=work.local
    main=base.scan_frame(source,hint,words,predict,work=work) if fixed else None
    replay=None
    shared=None
    if not main or not main['auto']:
        # Both passes see the same frame. Reuse only that frame's model
        # scores on an identical grid, never an earlier capture or another hint.
        shared={} if title in range(1,6) and h>=480 and 1.60<=w/h<1.75 else None
        other=wide.scan_image(source,hint,words,predict=predict,shared=shared)
        if (other.get('source')=='局部回看' and 'pitch' in other
                and not other['ok'] and not other['auto']):
            visible_signs(source,other)
        if not main or other['auto'] or other['ok'] or not main['ok']:
            main=other
        elif (not main.get('template') and other.get('source')=='局部回看'
              and 'pitch' in other and main['floor']==other['floor']):
            # Keep the manual reading. A live caller can use this second,
            # independently registered observation for history only.
            replay=other
    if fixed and title and not main['auto']:
        partial=cropped_island(main,title)
        if partial:return partial
    if main['ok'] and main['auto'] and main.get('template'):
        if 'pitch' in main:visible_signs(source,main)
        elif fixed:fixed_symbols(source,main,line)
        # Meter recognition is independently optional. No candidates on a partial map.
        try:
            import field_values
            values=field_values.suggestions(source)
            if values:main['meters']=values
        except (ValueError,KeyError,TypeError,IndexError,OSError,ImportError,cv.error):
            pass
    if not main['ok'] and main.get('source')!='局部回看' and len(line)>=2:
        # A selected node can occlude the map's right side. Check that
        # crop before reading a normal zoom grid through the detail pane.
        partial=wide.inset_fragment(source,line,hint,predict)
        if partial:return partial
        partial=wide.zoom_fragment(source,line,predict)
        if partial:return partial
    if not main['ok'] and not main.get('nodes') and not main.get('source'):
        extra=recover_map_ui(source,hint,words,line,predict,wide,work=work)
        if extra:
            if extra['ok']:fixed_symbols(source,extra,line)
            return extra
        # Only a final miss can use recalibrated pixels. A full map, its
        # normal fragments and the UI-scale retry all take precedence.
        if replay is None and len(line)>=2:
            extra=wide.inset_fragment(source,line,hint,predict,calibrated=True)
            if extra:return extra
            window=wide._inset_hud(source,work.detectors())
            if window is not None:
                extra=wide.inset_fragment(source,line,hint,predict,calibrated=True,window=window)
                if extra:return extra
    if fixed:
        _registered_icons(source,main,line,work)
        _registered_icons(source,replay,line,work)
    if replay is not None:
        main['replay']=replay
    if (not main.get('ok') and not main.get('nodes') and not main.get('source')
        and replay is None and title in range(1,6) and h>=480 and 1.60<=w/h<1.75
        and shared and shared.get('retry') and not _move_banner(source,line)
        and side_panel(source) is None):
        other=wide.scan_image(source,hint,words,predict=predict,compact_retry=True,shared=shared)
        if other.get('ok') and other.get('auto'):
            visible_signs(source,other,compact=True)
            if _small_goals(other,source,line,work):
                main=other
    if fixed and title and replay is None and main['ok'] and not main['auto']:
        confirmed=_framed_controls(source,main,line,words,predict,work)
        if confirmed:main=confirmed
        else:main=_action_glow(source,main,line)
    return _alert_spur(source,guard_secondary_edges(source,main),line)

if __name__=='__main__':
    try:
        result=scan(sys.argv[1],int(sys.argv[2]),sys.argv[3] if len(sys.argv)>3 else None)
    except (IndexError,ValueError,KeyError,TypeError):
        result=base.fail("地图文件、楼层或文字数据格式错误。")
    except FileNotFoundError:
        result=base.fail("缺少本地图片或地图识别资源。")
    except Exception as err:
        result=base.fail("地图识别失败，请检查应用资源和图片格式。"+type(err).__name__)
    sys.stdout.buffer.write((json.dumps(result,allow_nan=False,ensure_ascii=False)+"\n").encode('utf8'))
