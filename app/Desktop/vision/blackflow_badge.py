"""Replay-only badge occlusion check. Never supply coordinates or roads."""
import math
import cv2 as cv
import numpy as np


def _badge(gray):
    # 101-pixel grid coordinates. Require a small bright disc with a dark rim
    # at the upper-right of a junction. A mere white speck is insufficient.
    yy,xx=np.mgrid[:101,:101]
    mask=np.uint8(gray>=128)
    # The printed pictogram can split the disc into separate white islands.
    # Join tiny gaps in the *locator mask only*. Score original pixels below.
    mask=cv.morphologyEx(mask,cv.MORPH_CLOSE,np.ones((3,3),np.uint8))
    shapes=cv.connectedComponentsWithStats(mask)[2][1:]
    disks=[]
    for left,top,w,h,n in shapes:
        if not (14<=w<=30 and 14<=h<=30 and .72<=w/h<=1.39 and n>.30*w*h):continue
        x,y=left+(w-1)*.5,top+(h-1)*.5
        if not 60<=x<=75 or not 28<=y<=44:continue
        radius=(w+h)*.25
        distance=np.hypot(xx-x,yy-y)/radius
        inner=gray[(distance>=.65)&(distance<=.93)]
        rim=gray[(distance>=1.10)&(distance<=1.24)]
        if np.median(inner)-np.median(rim)<48:continue
        disks.append((float(x),float(y),float(radius)))
    return disks[0] if len(disks)==1 else None


def _masked(patch,disk,templates,dim):
    # Measure only source pixels outside the observed badge and its halo.
    tile=cv.resize(patch,(dim,dim),interpolation=cv.INTER_AREA)
    mid=dim//2
    area=tile[mid-26-5:mid+14+5,mid-25-5:mid+25+5]
    yy,xx=np.mgrid[:40,:50]
    x,y,r=disk
    mask=np.uint8(np.hypot(xx-25-(x-50)*dim/101,yy-26-(y-50)*dim/101)>r*dim/101*1.35+4)
    inner=mask.copy()
    inner[:6]=0;inner[-6:]=0;inner[:,:10]=0;inner[:,-10:]=0
    if mask.sum()<850 or inner.sum()<240:return []
    results=[]
    for key,kernel in templates.items():
        if kernel.shape!=(40,50):continue
        full=cv.matchTemplate(area,kernel,cv.TM_CCOEFF_NORMED,mask=mask)
        core=cv.matchTemplate(area,kernel,cv.TM_CCOEFF_NORMED,mask=inner)
        combined=.5*full+.5*core
        if not np.isfinite(combined).all():return []
        _,score,_,(u,v)=cv.minMaxLoc(combined)
        results.append((float(score),key,float(full[v,u]),float(core[v,u]),u-5,v-5))
    return sorted(results,reverse=True)


def observed(gray,grid,pitch,labels,strong,dots,kernels,names,detail,trace=None):
    known=set(labels)
    for u in np.ndindex(grid.shape[:2]):
        if u in known:continue
        if sum(abs(u[0]-a)+abs(u[1]-b)==1 for a,b in known)<2:continue
        x,y=map(float,grid[u])
        if min(x,y,gray.shape[1]-x,gray.shape[0]-y)<pitch*.40:continue
        patch=cv.getRectSubPix(gray,(round(pitch),)*2,(x,y))
        canonical=cv.resize(patch,(101,101),interpolation=cv.INTER_AREA)
        disk=_badge(canonical)
        if not disk:continue
        results=[_masked(patch,disk,kernels,d)for d in (101,111,118)]
        if trace is not None:trace.append((u,disk,[r[:2] for r in results]))
        verdicts=[]
        for hits in results:
            if len(hits)<2:continue
            score,key,full,core,dx,dy=hits[0]
            if score>=.76 and score-hits[1][0]>=.09 and full>=.63 and core>=.80:
                verdicts.append(key)
        if len(verdicts)<2:
            # A bright badge still obscures much of the art. Require stable
            # visible cores and a real caption band, but leave the type unset.
            cores=[r[0][1] for r in results if len(r)>=2 and r[0][3]>=.83 and
                   r[0][3]-max(k[3] for k in r[1:])>=.09 and
                   max(abs(r[0][4]),abs(r[0][5]))<=4]
            caption=canonical[65:80,15:86]
            if (len(cores)>=2 and len({r[0][1] for r in results if r})==1
                and caption.std()>16 and np.ptp(caption)>75):
                labels[u]="未知"
            continue
        if len(set(verdicts))!=1:continue
        label=names[verdicts[0]]
        if label in ("作战","紧急作战"):continue
        labels[u]=label
        strong.add(u)
    return set(labels)-known


def confirm(points,labels,strong,links,scores,threshold):
    # A badge cannot create a road. Require two accepted original logits
    # meeting earlier, independently observed endpoints. Reject lone spurs.
    for point in points:
        count=sum(point in pair and scores[pair]>=threshold
                  and all(u==point or (u in labels and u not in points)for u in pair)for pair in links)
        if count<2:
            labels.pop(point,None)
            strong.discard(point)
