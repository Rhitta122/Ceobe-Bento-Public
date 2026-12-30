"""Conservative cross sections for already registered neighbouring points."""
import numpy as np
import cv2 as cv

def cross_profile(frame,a,b):
    # Work per raster column across the middle half of a measured corridor.
    delta=b-a
    pitch=float(np.linalg.norm(delta))
    normal=np.array((-delta[1],delta[0]),np.float32)
    centre=np.linspace(.26,.74,max(24,round(pitch*.48)),dtype=np.float32)
    transect=np.linspace(-.22,.22,45,dtype=np.float32)
    xy=a+centre[:,None,None]*delta+transect[None,:,None]*normal
    strip=cv.remap(frame,xy[:,:,0],xy[:,:,1],cv.INTER_LINEAR)
    gray=cv.cvtColor(strip,cv.COLOR_BGR2GRAY)
    gray=cv.GaussianBlur(gray,(3,3),.7).astype(np.float32)
    bg=np.maximum(np.median(gray[:,:8],axis=1),np.median(gray[:,-8:],axis=1))
    signal=gray-bg[:,None]
    present,detail=_test(signal,pitch)
    if present:return True,dict(detail,profile="bright")
    # A translucent neutral corridor can be darker than the green canopy.
    # Require a consistent colour-channel extremum beyond BOTH flanks.
    rgb=cv.GaussianBlur(strip,(3,3),.7).astype(np.float32)
    left=np.median(rgb[:,:8,:],axis=1)
    right=np.median(rgb[:,-8:,:],axis=1)
    outside=np.maximum(rgb-np.maximum(left,right)[:,None,:],np.minimum(left,right)[:,None,:]-rgb)
    present,detail=_test(outside.max(axis=2),pitch)
    return present,dict(detail,profile="colour")

def _test(signal,pitch):
    peak=signal[:,12:-12].max(axis=1)
    ridge=signal[:,12:-12].argmax(axis=1)-10
    bright=peak>=6
    narrow=(signal>=np.maximum(6,peak[:,None]*.5)).sum(axis=1)<=22
    centred=abs(ridge)<=8
    seen=bright & narrow & centred
    boundaries=np.flatnonzero(np.r_[True,seen,True])
    max_gap=int(np.diff(boundaries).max()-1)
    quality=dict(coverage=round(float(seen.mean()),3),contrast=round(float(np.median(peak)),2),
                 drift=round(float(np.median(abs(ridge))),2),gap=max_gap,
                 spread=round(float(np.median((signal>=np.maximum(6,peak[:,None]*.5)).sum(axis=1))),2))
    # A sustained narrow light trace must survive comparisons with both
    # flanks. The stock occlusion test's width limits any unsupported run.
    return seen.mean()>=.75 and max_gap <= .065*pitch,quality
