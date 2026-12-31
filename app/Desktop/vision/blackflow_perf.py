"""Optional BlackFlow work scoped to one frame. No global cache or history."""
import numpy as np
import cv2 as cv
from functools import lru_cache
import model_inputs


@lru_cache(maxsize=1)
def decoded(payload):
    # Only public, fixed detector bytes. Reading the actual payload per
    # frame invalidates the cache even after a same-size resource update.
    with model_inputs.decode(payload) as src:
        kernels=dict(src)
    for value in kernels.values():value.flags.writeable=False
    return kernels


def components(roi,proto):
    # Enumerate 8-connected foreground contours, measuring only components
    # with the dimensions used by the original current-marker search.
    mask=np.uint8(roi>=192)
    contours,hierarchy=cv.findContours(mask,cv.RETR_CCOMP,cv.CHAIN_APPROX_SIMPLE)
    if hierarchy is None:return []
    found=[]
    for contour,tree in zip(contours,hierarchy[0]):
        if tree[3]>=0:continue
        x,y,w,h=cv.boundingRect(contour)
        if h<proto.shape[0]*.42 or h>2*proto.shape[0] or w>2*proto.shape[1] or w>=h:continue
        seed=tuple(int(u)for u in contour[0,0]-(x,y))
        n=cv.floodFill(mask[y:y+h,x:x+w].copy(),None,seed,2,flags=8)[0]
        if n>=proto.size*.06:found.append((x+w//2,y+h//2,h))
        if len(found)>40:break
    return found


class FrameWork:
    def __init__(self, base):
        self.base = base
        self.kernels = None
        self.net = None
        self.fixed = None

    def detectors(self):
        if self.kernels is None:
            self.kernels=decoded(self.base.model_inputs.payload(self.base.ROOT/"detectors.npz"))
        return self.kernels

    def local(self, patches):
        if self.net is None:
            self.net = cv.dnn.readNetFromONNX(np.frombuffer(self.base.model_inputs.payload(self.base.ROOT/"corridor.onnx"),np.uint8))
        return self.base.local_scores(patches,net=self.net)

    def near_player(self, frame, grid, predict, current):
        # On a low-confidence marker, test mandatory neighbours first.
        # No neighbouring line means keep_boards cannot include this cell.
        # This is used only by read_map, where a failed fixed scan always
        # passes on to the unchanged wide reader.
        scan = self.base.corridor_scores
        threshold = self.base.NET_THRESHOLD
        early = scan(frame,grid,predict,select=lambda a,b: current in (a,b))
        if not early or max(early.values())<threshold-.02:
            return None
        if any(abs(score-threshold)<=.02 for score in early.values()):
            return scan(frame,grid,predict)
        rest = scan(frame,grid,predict,select=lambda a,b: current not in (a,b))
        early.update(rest)
        return early


def useful_pairs(grid, labels, centre, detail, badges):
    # When centre was not read there is a count-based branch on the raw
    # links. Do not prune that branch. Keep every edge that can affect the
    # same-frame lower-rim twin check, including its not-yet-named neighbour.
    if detail and (centre not in labels or centre in badges):
        return None
    seen=set(labels)
    if not detail:seen.add(centre)
    rim=set()
    if detail and grid[-1,0,1]>=570:
        row=grid.shape[0]-1
        rim={(row,c) for c in range(grid.shape[1])
             if (row-1,c) in seen and ((row,c) not in seen or (row,c) in badges)}
    return lambda a,b: (a in seen and b in seen) or a in rim or b in rim
