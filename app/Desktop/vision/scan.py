"""BlackFlow full-map scanner. Local images only. No game control, network or persistence.

Usage: python -B scan.py <image> <floor 0..5> [Windows OCR words JSON]
Outputs one UTF-8 JSON object. Each edge indexes two nodes in the returned list.
Uses MAA's corridor classifier and template resources. See SOURCES.txt.
"""
from __future__ import annotations

import difflib
import json
import math
import os
import re
import sys
from pathlib import Path

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
os.environ.setdefault("OPENCV_IO_MAX_IMAGE_PIXELS", "42000000")
ROOT = Path(__file__).resolve().parent
if str(ROOT) not in sys.path: sys.path.insert(0, str(ROOT))
import model_inputs
FLOORS = ("", "玻利瓦尔肤层", "甜美的伤口", "血色空脉", "受害者腐殖", "卡德霍之颅", "源流交汇处", "盲目者所见")
LABEL_OFFSET = 21.5
NET_THRESHOLD = 2.2421875


def fail(message):
    return {"ok": False, "auto": False, "floor": 0, "template": "", "nodes": [], "edges": [], "message": message}


def load_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def read_words(path, width, height):
    """Merge character boxes on the same line before assigning to a grid."""
    boxes = []
    if path:
        data = path if isinstance(path, list) else load_json(path)
        if isinstance(data, dict):
            data = [data]
        for w in (data or [])[:1024]:
            if not isinstance(w, dict):
                continue
            text = "".join(re.findall(r"[\u3400-\u9fff]", str(w.get("text", ""))))
            if not text:
                continue
            x = float(w["x"]) * 1280 / width
            y = float(w["y"]) * 720 / height
            dx = float(w["w"]) * 1280 / width
            dy = float(w["h"]) * 720 / height
            if 0 < dx <= 255 and 0 < dy < 65:
                boxes.append([x, y + dy / 2, x + dx, text])
    lines = []
    for x, y, end, text in sorted(boxes):
        nearest = min((a for a in lines if -2 <= x - a[2] < 13 and abs(a[1] - y) < 6),
                      key=lambda a: x - a[2], default=None)
        if nearest is None:
            lines.append([x, y, end, text])
        else:
            nearest[2] = end
            nearest[3] += text
    return [((x + end) / 2, y, text) for x, y, end, text in lines]


def read_floor(words):
    for x, y, word in words:
        if 400 < x < 900 and y < 64:
            if "未萌生的摇篮" in word:
                return 7
            choices = [(difflib.SequenceMatcher(None, title, word).ratio(), f)
                       for f, title in enumerate(FLOORS) if f]
            score, floor = max(choices)
            if score >= .74 or "玻利瓦尔" in word:
                return 1 if "玻利瓦尔" in word else floor
    return 0


def classify_word(word, legal):
    for src, dst in (("耒知", "未知"), ("末知", "未知"), ("诡泌", "诡秘"), ("诡密", "诡秘"),
                     ("凶房", "凶戾"), ("秘必境", "秘境"), ("必境行商", "秘境行商")):
        word = word.replace(src, dst)
    if word in legal:
        return word
    if len(word) < 3:
        return ""
    matches = sorted(((difflib.SequenceMatcher(None, text, word).ratio(), text)
                      for text in legal if len(text) >= 3), reverse=True)
    if matches[0][0] >= .74 and matches[0][0] - matches[1][0] >= .1:
        return matches[0][1]
    return ""


def peak(region, kernel):
    out = cv2.matchTemplate(region, kernel, cv2.TM_CCOEFF_NORMED)
    _, score, _, (x, y) = cv2.minMaxLoc(out)
    return score, x + kernel.shape[1] / 2, y + kernel.shape[0] / 2


def best_axis(anchor, pts, step, low, high):
    """Anchor grid phase to player and nearby labels, not absolute window position."""
    dx = [(p - anchor + step/2) % step - step/2 for p in pts]
    close = [d for d in dx if abs(d) < 16]
    if len(close) >= 3:
        anchor += float(np.median(close))
    start = anchor + math.ceil((low - anchor) / step) * step
    return np.arange(start, high, step, dtype=np.float32)


def corridor_scores(frame, grid, predict=None, *, select=None):
    """Rectify strips between adjacent nodes using the model's input contract."""
    height, width = grid.shape[:2]
    pairs, patches = [], []
    target = np.float32([[0, 0], [0, 39], [159, 39], [159, 0]])
    for r in range(height):
        for c in range(width):
            for y, x in ((r, c+1), (r+1, c)):
                if y >= height or x >= width:
                    continue
                if select is not None and not select((r,c),(y,x)):
                    continue
                a, b = grid[r,c], grid[y,x]
                delta = b - a
                half = np.float32([-delta[1], delta[0]]) * .15
                start, end = a + .16 * delta, b - .16 * delta
                source = np.float32([start-half, start+half, end+half, end-half])
                warp = cv2.getPerspectiveTransform(source, target)
                patches.append(cv2.warpPerspective(frame, warp, (160,40), flags=cv2.INTER_CUBIC))
                pairs.append(((r,c), (y,x)))
    if not patches: return {}
    logits = predict(patches) if predict is not None and len(patches)>1 else None
    if logits is None:
        logits = local_scores(patches)
    return dict(zip(pairs, logits))


def corridor_input(patches):
    return cv2.dnn.blobFromImages(patches, 4/255., (160,40),
                                  (127.5,127.5,127.5), swapRB=True)


def local_scores(patches, *, net=None):
    if net is None: net = cv2.dnn.readNetFromONNX(np.frombuffer(model_inputs.payload(ROOT / "corridor.onnx"), np.uint8))
    # Small batches limit native work buffers on machines with little RAM.
    logits = []
    for start in range(0, len(patches), 24):
        blob = corridor_input(patches[start:start+24])
        net.setInput(blob)
        logits.extend(net.forward().ravel().tolist())
    return logits


def identify_layout(edges, floor):
    """Match the left map in its own rows. Never fill gaps or connect islands."""
    if not edges:
        return None
    if any(abs(r-s)+abs(c-d)!=1 or min(r,c,s,d)<0 for (r,c),(s,d) in edges):
        return None
    clean = {tuple(sorted(e)) for e in edges}
    first = min(c for e in clean for _,c in e)
    # A right-hand island can extend above or below the main map.
    # Compute the bounds from *each candidate's* left width. An observed
    # crossing at that boundary always vetoes that candidate.
    matches = []
    cache = {}
    for m in load_json(ROOT / "maps.json")["templates"]:
        if floor and m["floor"] != floor:
            continue
        if 4*len(clean) < 3*len(m["edges"]):
            continue
        width, height = m["columns"], m["rows"]
        # One missed line can erase the entire leftmost column. Test
        # that translation too, but never ignore seen cells to its left.
        for col0 in range(first, max(-1,first-2), -1):
            if (width,col0) not in cache:
                limit = col0+width
                part = [e for e in clean if min(e[0][1],e[1][1]) < limit]
                cells = {p for e in part for p in e}
                cache[(width,col0)] = part, min(r for r,c in cells), max(r for r,c in cells), max(c for r,c in cells)
            part, top, bottom, right = cache[(width,col0)]
            if right>=col0+width or bottom-top>=height or not 3*len(m["edges"])<=4*len(part)<=4*len(m["edges"]):
                continue
            expected = {tuple(sorted(map(tuple,e))) for e in m["edges"]}
            for origin in range(max(0,bottom-height+1),top+1):
                if all(((r-origin,c-col0),(s-origin,d-col0)) in expected for (r,c),(s,d) in part):
                    matches.append(m)
                    if len(matches)>1:
                        return None
    return matches[0] if matches else None


def keep_boards(edges, current, labels):
    """Discard isolated HUD strokes. Preserve disconnected right-side boards."""
    remaining = set(edges)
    kept = set()
    while remaining:
        first = min(remaining)
        cells, group = set(first), {first}
        remaining.remove(first)
        while True:
            joins = {edge for edge in remaining if cells.intersection(edge)}
            if not joins:
                break
            group.update(joins)
            remaining.difference_update(joins)
            cells.update(p for e in joins for p in e)
        if current in cells or cells.intersection(labels) or len(group) >= 3:
            kept.update(group)
    return kept


def local_icon(gray, x, y, kernels, names):
    """Fallback to template scores only if the grid's text could not be read."""
    hits = []
    for key, kernel in kernels.items():
        if key.startswith("MapZoom") or key == "current_marker":
            continue
        h, w = kernel.shape
        cx, cy = round(x), round(y) - (6 if h == 40 else 0)
        region = gray[max(0,cy-h//2-8):cy+h//2+9, max(0,cx-w//2-7):cx+w//2+8]
        if region.shape[0] < h or region.shape[1] < w:
            continue
        score, _, _ = peak(region, kernel)
        hits.append((score, names[key]))
    hits.sort(reverse=True)
    if hits and hits[0][0] > .68 and (len(hits) == 1 or hits[0][0] - hits[1][0] >= .052):
        return hits[0][1]
    return "未知"


def _dot_to_exit(frame, gray, dot, end, words, kernels, names):
    """A bright-floor junction and visible terminal must flank a real, dark, horizontal trace."""
    x, y = map(float, end)
    dx, dy = map(float, dot)
    if not 54 < x < 1226 or not 80 < y < 600 or not 54 < dx < 1226:
        return False
    captions = [s for u, v, s in words if abs(x-u) <= 22 and abs(y+38-v) <= 8]
    if not any((2 <= len(s) <= 3 and s.endswith("尽头")) or
               (len(s) == 4 and s[1] == "路" and s[-1] == "头") for s in captions):
        return False
    # A cached or displaced word is insufficient: there must be high-frequency
    # strokes across all four character cells on this frame.
    ix, iy = round(x), round(y)
    label = frame[iy+32:iy+44,ix-26:ix+26].min(axis=2).astype(np.float32).reshape(12,4,13)
    if (label.std(axis=(0,2)).min() < 14 or
            np.abs(np.diff(label,axis=2)).mean(axis=(0,2)).min() < 7):
        return False
    # Glints can wash out an icon. Reuse the detector with neutral glints
    # capped, requiring the normal score and separation from the exit icon.
    tile = cv2.getRectSubPix(frame, (105,105), (round(x),round(y)))
    blue, green, _ = cv2.split(tile)
    b, g, r = cv2.mean(tile[32:64,37:68])[:3]
    if g-b < 12 or g-r < 4:
        return False
    tone = cv2.min(green,cv2.add(cv2.subtract(green,blue),45))
    if local_icon(tone,52,52,kernels,names) != "险路尽头":
        return False
    # The small junction can ripple. Require a compact dark ring, bright
    # core/rim and a quiet background, not a flat patch or another caption.
    view = cv2.getRectSubPix(gray,(35,35),(dx,dy))
    high = cv2.GaussianBlur(view,(0,0),6).astype(np.float32) - view
    mask = high[3:-3,3:-3]
    ry, rx = np.where(mask >= 20)
    if (not 24 <= len(rx) <= 135 or mask.max() < 32 or mask.min() > -12 or
            not 5 <= np.ptp(rx) <= 16 or not 5 <= np.ptp(ry) <= 16 or
            math.hypot(rx.mean()-14,ry.mean()-14) > 8):
        return False
    # Examine the exposed interval, outside both node sprites. A jump,
    # missing middle or constant-width UI stroke cannot restore a line.
    sign = 1 if x > dx else -1
    # The 720-line working raster was already resampled. Keep the native
    # pixels of this narrow strip instead of bilinearly blurring it again.
    cx, cy = round(dx) + sign * 33, round(dy)
    crop = frame[cy-15:cy+16,cx-14:cx+15]
    band = cv2.GaussianBlur(crop,(3,3),.7).astype(np.float32)
    bg = np.minimum(np.median(band[:5],axis=0),np.median(band[-5:],axis=0))
    contrast = (bg-band[6:-6]).max(axis=2).clip(0)
    peaks = contrast.max(axis=0)
    if peaks.min() < 7 or np.median(peaks) < 14:
        return False
    profile = contrast/peaks
    width = profile.sum(axis=0)
    center = (np.arange(-9,10)@profile)/width
    return (np.max(abs(center)) <= 7 and np.max(abs(np.diff(center))) <= 2.5
            and 2 <= np.median(width) <= 12 and center.std() >= .35 and width.std() >= .35)


def _isolated_exit(frame, gray, grid, words, scores, edges, cells, layout, kernels, names):
    """Reconsider one *detected* pair lost to keep_boards. No filling from a template."""
    # Third- and fifth-floor goals use a different icon. Any invalid
    # detector output cancels this optional second look for the frame.
    if layout["floor"] not in (1,2,4) or not all(map(math.isfinite,scores.values())):
        return None
    dropped = {e for e,v in scores.items() if v >= NET_THRESHOLD} - edges
    if not dropped or len(dropped) > 4:
        return None
    origin = min(r for r,c in cells), min(c for r,c in cells)
    local = {tuple(sorted(map(tuple,e))) for e in layout["edges"]}
    def relative(p):
        return p[0]-origin[0], p[1]-origin[1]
    # Veto inconsistent translations. A separate board may never supply
    # a missing part of the primary shape. Never turn an incomplete shape
    # into a complete one on this path.
    limit = origin[1]+layout["columns"]
    seen = {(relative(a),relative(b)) for a,b in edges if min(a[1],b[1]) < limit}
    if not seen < local or 4*len(seen) < 3*len(local) or len(local)-len(seen) < 2:
        return None
    marked = {tuple(p) for p in layout["terminals"]}
    hit = []
    for edge in dropped:
        a, b = edge
        if a[0] != b[0] or (relative(a),relative(b)) not in local:
            continue
        if cells.intersection(edge) or any(set(edge).intersection(other) for other in dropped if other != edge):
            continue
        if any(not any(q[1] == p[1] for q in cells) for p in edge) or not any(q[0] == a[0] for q in cells):
            continue
        for dot, end in ((a,b),(b,a)):
            if (relative(end) in marked and relative(dot) not in marked and
                    _dot_to_exit(frame,gray,grid[dot],grid[end],words,kernels,names)):
                hit.append((edge,end))
    return hit[0] if len(hit) == 1 else None


def scan(path, hint, ocr_file=None):
    if not 0 <= hint <= 5:
        return fail("地图识别目前支持第一至第五层。")
    if not Path(path).is_file() or Path(path).stat().st_size > 64 * 1024**2:
        return fail("图片不存在或超过 64 MB。")
    source = cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_COLOR)
    if source is None:
        return fail("无法读取地图图片。")
    return scan_frame(source, hint, ocr_file)


def scan_frame(source, hint, ocr_file=None, predict=None, *, recheck_ui=False, work=None):
    height, width = source.shape[:2]
    if height < 450 or abs(width / height / (16/9) - 1) > .018:
        return fail("请截取接近 16∶9 的完整游戏画面，移除窗口边框与黑边。")
    words = read_words(ocr_file, width, height)
    title = read_floor(words)
    if title > 5:
        return fail("第六层及特殊区域暂不支持全图识别。")
    if title and hint and hint != title:
        return fail("所选楼层与画面标题不符，请切换到自动识别。")
    floor = title or hint
    if recheck_ui and work is not None and work.fixed is not None:
        frame, gray = work.fixed
    else:
        frame = cv2.resize(source, (1280,720), interpolation=cv2.INTER_AREA if width >= 1280 else cv2.INTER_CUBIC)
        gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
    if work is not None:
        kernels = work.detectors()
    else:
        with model_inputs.bank(ROOT / "detectors.npz") as data:
            kernels = dict(data)
    names = load_json(ROOT / "labels.json")
    legal = set(names.values()) | {"命运所指", "居民据点", "林间空地", "未知的诡秘"}
    zoom = gray[468:621,24:86]
    ready = peak(zoom, kernels["MapZoomIn"])[0]
    zoom_out = peak(zoom, kernels["MapZoomOut"])[0]
    if zoom_out > .81 and zoom_out > ready:
        return fail("请先点击游戏左下角的缩小按钮，再读取全图。")
    signal = [(x, y, classify_word(word, legal)) for x, y, word in words if 60 < x < 1260 and 94 < y < 634]
    signal = [(x,y,s) for x,y,s in signal if s]
    if recheck_ui:
        from blackflow_scale import measured_zoom
        if len(signal) >= 4:
            return fail("已尝试按文字定位，不重复扫描。")
        ready = measured_zoom(gray, kernels, peak, ready, zoom_out)
    if ready < .75 and len(signal) < 4:
        if work is not None and not recheck_ui and ready>=.54 and zoom_out<=.81:
            work.fixed = (frame,gray)
        return fail("未检测到黑流树海全图，请手动缩小地图。")
    marker, mx, my = peak(gray[69:621, 49:1265], kernels["current_marker"])
    if marker < .625:
        return fail("未能定位当前人物标记，请等画面稳定或移开遮挡。")
    # The person stands just to the left of their actual map cell.
    px, py = mx+49+24, my+69+4
    xs = best_axis(px, [x for x,y,s in signal], 100.85, 60, 1248)
    ys = best_axis(py, [y-LABEL_OFFSET for x,y,s in signal if s not in ("险路恶敌","险路尽头")], 101., 84, 604)
    grid = np.stack(np.meshgrid(xs,ys), axis=-1)
    current = (int(np.argmin(abs(ys-py))), int(np.argmin(abs(xs-px))))
    if math.dist((px,py), grid[current]) > 26:
        return fail("人物与地图格子未对齐，请稍后重试。")
    words_at = {}
    for x,y,s in signal:
        cy = y - (38 if s in ("险路恶敌","险路尽头") else LABEL_OFFSET)
        cell = int(np.argmin(abs(ys-cy))), int(np.argmin(abs(xs-x)))
        if math.dist((x,cy), grid[cell]) < 25:
            words_at[cell] = s
    if work is not None and marker<.81:
        scores = work.near_player(frame,grid,predict,current)
        if scores is None: return fail("人物不在识别出的连线上，请重新读取完整地图。")
    else:
        scores = corridor_scores(frame, grid, predict)
    edges = {e for e, logit in scores.items() if logit >= NET_THRESHOLD}
    edges = keep_boards(edges, current, words_at)
    if len(edges) < 7:
        return fail("有效连线不足，请检查画面是否为完整缩小后的地图。")
    cells = {cell for e in edges for cell in e}
    if current not in cells:
        return fail("人物不在识别出的连线上，请重新读取完整地图。")
    layout = identify_layout(edges, floor)
    if not floor and not layout:
        return fail("楼层与构型都无法确认，请指定楼层后再读一次。")
    floor = floor or layout["floor"]
    # Never invent edges for an expected layout. Text can rescue isolated nodes.
    observed = len(cells & set(words_at))
    if not layout and (observed < 4 or not title):
        return fail("已看到地图，但未能可靠确认楼层与连线。")
    # Never let this second look promote a manual read, change the shape,
    # or move the origin. Only an already registered main view qualifies.
    recovered = None
    if (not recheck_ui and layout and title == floor and marker >= .81 and ready >= .85
            and observed >= 4 and not any("切换" in s for _,_,s in words)):
        # Orphan OCR boxes also participate in the exported coordinates.
        # Never borrow a terminal position with a different row/column origin.
        top = min(r for r,c in cells)
        left = min(c for r,c in cells)
        aligned = all(r >= top and c >= left for r,c in words_at)
        pair = _isolated_exit(frame,gray,grid,words,scores,edges,cells,layout,kernels,names) if aligned else None
        if pair:
            edge, recovered = pair
            edges.add(edge)
            cells.update(edge)
    cells.update(words_at)
    first_r = min(r for r,c in cells)
    first_c = min(c for r,c in cells)
    indices = {cell:i for i,cell in enumerate(sorted(cells))}
    nodes = []
    for r,c in indices:
        x,y = map(float,grid[r,c])
        name = ("险路尽头" if (r,c) == recovered else
                words_at.get((r,c)) or local_icon(gray,x,y,kernels,names))
        nodes.append(dict(row=r-first_r,col=c-first_c,x=round(x/1280,6),y=round(y/720,6),
                          type=name,current=(r,c)==current))
    links = [[indices[a],indices[b]] for a,b in sorted(edges)]
    auto = bool(layout and ready >= .8 and marker >= .68 and (observed >= 3 or len(edges) >= 10))
    label = "构型已核对" if layout else "构型待核对，保留可见连线"
    return dict(ok=True,auto=auto,floor=floor,template=layout["id"] if layout else "",
                nodes=nodes,edges=links,markerScore=round(marker,3),zoomScore=round(ready,3),
                message=f"第 {floor} 层 · {len(nodes)} 格 · {len(links)} 条连线 · {label}")


if __name__ == "__main__":
    try:
        import cv2
        import numpy as np
        cv2.setNumThreads(4)
        result = scan(sys.argv[1], int(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else None)
    except (IndexError,ValueError,KeyError,TypeError):
        result = fail("地图文件、楼层或 OCR 数据格式错误。")
    except FileNotFoundError:
        result = fail("缺少本地图片或地图识别资源。")
    except Exception as exc:
        result = fail("地图识别失败，请检查应用资源和图片格式。" + type(exc).__name__)
    sys.stdout.buffer.write((json.dumps(result,ensure_ascii=False,allow_nan=False)+"\n").encode("utf-8"))
