"""BlackFlow, conservative no-text fallback after the stock readers decline.

The left display control and the moving grid have separate coordinate systems.
No guessed words, modified input, state, or supplied scale. A detail view can
only be a replay fragment. Use the original corridor model and native callback.
"""
import math
import cv2 as cv
import numpy as np


def _button(gray, kernels, peak):
    # At 720p the stock wide reader accepts centres in [529, 615].
    # Scale the two existing kernels, never the frame or detector outputs.
    region = gray[510:639, 12:103]
    hits = []
    for tag in ("MapZoomIn", "MapZoomOut"):
        k = kernels[tag]
        dims = {(round(k.shape[1]*i/100), round(k.shape[0]*i/100)) for i in range(80,121)}
        matches = []
        for size in sorted(dims):
            score, x, y = peak(region, cv.resize(k, size))
            if 24 <= x+12 <= 86 and 529 <= y+510 <= 615:
                matches.append((score, x+12, y+510))
        hits.append(max(matches, default=(0., 0., 0.)))
    return hits


def measured_zoom(gray, kernels, peak, ready, zoom_out):
    # The extra pass cannot supply the score, only request a fresh measurement.
    # Never override a functioning fixed detector or a credible negative control.
    if not .54 <= ready < .75 or zoom_out > .81: return 0.
    plus, minus = _button(gray, kernels, peak)
    return plus[0] if plus[0]>=.81 and plus[0]-max(ready,minus[0])>=.06 else 0.


def _person(gray, kernels, base, large):
    # Search near actual white silhouettes, with the same template offsets
    # as scan.py. No arbitrary background maximum can establish a grid.
    roi = gray[42:649,17:-17]
    from blackflow_perf import components
    proto = kernels["current_marker"]
    candidates = components(roi,proto)
    if not 1 <= len(candidates) <= 40:
        return None
    matches = []
    for scale in (range(110,186,5) if large else (100,)):
        factor = scale/100
        pat = cv.resize(proto,None,fx=factor,fy=factor,interpolation=cv.INTER_CUBIC)
        ph,pw = pat.shape
        for cx,cy,bh in candidates:
            if not ph*.42 <= bh <= ph: continue
            left = max(cx - pw, 0)
            top = max(cy - ph, 0)
            patch = roi[top:cy+ph,left:cx+pw]
            if patch.shape[0]<ph or patch.shape[1]<pw: continue
            score, x, y = base.peak(patch,pat)
            matches.append((score, x+left+17+24*factor, y+top+42+4*factor, 101.*factor))
    if not matches: return None
    best = max(matches)
    if any(p >= .81 and math.dist((x,y),best[1:3]) > best[3]*.25
           for p,x,y,_ in matches): return None
    return best


def _measure(marks, person):
    _, x, y, approx = person
    if len(marks)<2: return None
    a = np.array(marks,dtype=float)
    offsets,measured = a[:,:2],a[:,2:]
    pitch = (measured-(x,y))/np.where(offsets!=0,offsets,1.)
    d = float(np.median(pitch[offsets!=0]))
    if not (111 <= d <= 182 and abs(d/approx-1.)<.10): return None
    for _ in range(2):
        residual = measured-d*offsets
        origin = np.median(residual,axis=0)
        valid = np.linalg.norm(residual-origin,axis=1)<=6
        if valid.sum()<2: return None
        xy = measured[valid]
        ij = offsets[valid]
        if math.dist(origin,(x,y))>12: return None
        d = float(((xy-origin)*ij).sum()/(ij**2).sum())
    if not (111 <= d <= 182 and abs(d/approx-1.)<.10): return None
    return d,tuple(map(float,origin)),int(valid.sum())


def _lattice(gray, person, base):
    # Register independent circular junctions, using the existing profiles
    # from wide._seen_grid. A marker proposes a pitch, the dots measure it.
    _, x, y, approx = person
    yy, xx = np.mgrid[-16:17,-16:17]
    r = np.hypot(xx,yy)
    ring = 130*np.exp(-((r-10)/2.2)**2)+165*np.exp(-(r/4.5)**2)
    dark = 65*np.exp(-(r/4.)**2)-99*np.exp(-((r-7)/2.6)**2)+24*np.exp(-((r-11)/2.5)**2)+101
    patterns = [cv.resize(np.uint8(p),None,fx=approx/172,fy=approx/172,
                          interpolation=cv.INTER_AREA) for p in (ring,dark)]
    h,w = gray.shape
    marks = []
    rad = round(.30*approx)
    for i in range(math.ceil((69-y)/approx),math.floor((623-y)/approx)+1):
        for j in range(math.ceil((34-x)/approx),math.floor((w-34-x)/approx)+1):
            if (i,j) == (0,0): continue
            cx,cy = x+j*approx,y+i*approx
            left,top = max(0,round(cx)-rad),max(0,round(cy)-rad)
            tile = gray[top:round(cy)+rad,left:round(cx)+rad]
            score,u,v = max(base.peak(tile,p) for p in patterns)
            if score >= .77:
                marks.append((j,i,left+u,top+v))
    return _measure(marks,person)


def _fragment(result, title, reason):
    if not result: return None
    grid,cells,labels,edges,here,width = result
    ordered = {u:i for i,u in enumerate(cells)}
    if len(edges)<7 or not 6<=len(cells)<140 or here not in ordered: return None
    nodes = [dict(row=i,col=j,x=round(float(grid[i,j,0])/width,6),
                  y=round(float(grid[i,j,1])/720,6),type=labels[i,j],current=(i,j)==here)
             for i,j in cells]
    return dict(ok=False,auto=False,source="局部回看",template="zoom-grid",
                floor=title or 0,nodes=nodes,edges=[[ordered[a],ordered[b]] for a,b in edges],
                message=reason+" · 仅回看已确认的格与线，请收起详情并缩小全图后规划路线。")


def _complete_primary(board, base):
    # The original classifier admits partial templates. A rescued control gets
    # no such privilege. All primary roads must be observed, without crossings.
    coords = [(n["row"],n["col"]) for n in board["nodes"]]
    roads = {tuple(sorted((coords[i],coords[j]))) for i,j in board["edges"]}
    layout = base.identify_layout(roads,board["floor"])
    if not layout or layout["id"]!=board["template"]: return False
    width = layout["columns"]
    if sum(bool(n["current"]) and n["col"]<width for n in board["nodes"])!=1: return False
    primary = {e for e in roads if min(u[1] for u in e)<width}
    if not primary or len(primary)!=len(layout["edges"]): return False
    if board["floor"]<3 and len(roads)!=len(primary): return False
    if any(c==width for r,c in coords): return False
    top = min(r for pair in primary for r,c in pair)
    local = {tuple(sorted(((r-top,c),(s-top,d)))) for (r,c),(s,d) in primary}
    expected = {tuple(sorted(map(tuple,e))) for e in layout["edges"]}
    return local == expected


def recover(source, hint, words, line, predict, wide, debug=None):
    """Call only after stock read_map.scan_frame returns no nodes."""
    base = wide.base
    h,w = source.shape[:2]
    fixed = abs(w/h/(16/9)-1)<=.018
    if h<480 or not 1.60 <= w/h <= 2.52 or hint not in range(6): return None
    title = base.read_floor(line)
    if title>5 or (title and hint and title!=hint): return None
    width = round(w*720/h)
    view = cv.resize(source,(width,720),interpolation=cv.INTER_AREA if h>=720 else cv.INTER_CUBIC)
    gray = cv.cvtColor(view,cv.COLOR_BGR2GRAY)
    with np.load(base.ROOT/"detectors.npz",allow_pickle=False) as data:
        kernels = dict(data)
    plus,minus = _button(gray,kernels,base.peak)
    large = minus[0]>=.84 and minus[0]-plus[0]>=.06
    small = plus[0]>=.81 and plus[0]-minus[0]>=.06
    if debug is not None: debug.update(plus=plus,minus=minus)
    panel = not large and not small
    marker = _person(gray,kernels,base,not small)
    if debug is not None: debug.update(marker=marker)
    if marker is None or marker[0]<.81: return None
    if small:
        if not fixed: return None
        # The original fixed reader handles geometry, text and confidence.
        # No substitution of pixels or of meter readings in a repaired frame.
        board = base.scan_frame(source,hint,words,predict,recheck_ui=True)
        if not board.get("ok") or not board.get("auto") or not board.get("template"):
            return None
        if board.get("markerScore",0)<.81: return None
        if _complete_primary(board,base): return board
        return dict(board,ok=False,auto=False,source="局部回看",template="zoom-grid",
                    floor=title or 0,message="主路未读全 · 仅回看已见格线，请缩小地图并移开遮挡。")
    fit = _lattice(gray,marker,base)
    if debug is not None: debug.update(fit=fit)
    if not fit: return None
    pitch,origin,n = fit
    if panel and (marker[0]<.82 or n<3 or origin[0]>width*.62): return None
    data = wide._seen_grid(view,pitch,origin,kernels,True,predict,
                           dbg=debug,player=marker[1:3],words=line,panel=panel)
    if not data: return None
    grid,cells,labels,edges = data
    here = next((u for u in cells if math.dist(grid[u],marker[1:3])<.08*pitch),None)
    return _fragment((grid,cells,labels,edges,here,width),title,
                     "控件未确认，仅取左侧" if panel else "放大地图")
