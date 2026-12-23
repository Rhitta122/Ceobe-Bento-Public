"""Local, optional meter suggestions on a confirmed BlackFlow map.

Use the icon and numeric baselines, not a fixed desktop aspect ratio. Zero and
"not read" have distinct representations. No OCR value is self-confirming.
"""
from pathlib import Path
import json
import numpy as np
import cv2 as cv
ROOT=Path(__file__).resolve().parent

def groups(mask):
    return cv.connectedComponentsWithStats(mask.astype(np.uint8),connectivity=8)[2][1:]

def anchor(image):
    h,w=image.shape[:2]
    if h<480 or not 1.60<=w/h<=2.52:return None
    # Inspect just the top of the game scene. Keep a common grid for all scales.
    area=cv.resize(image[:h//3],(round(1080*w/h),360),interpolation=cv.INTER_AREA if h>=1080 else cv.INTER_CUBIC)
    b,g,r=cv.split(area.astype(np.int16))
    cyan=(g>114)&(b>99)&(r<40)&(b<g+9)
    matches=[(x+wi*.5,y+he*.5,(wi/59.+he/52.)*.5)
        for x,y,wi,he,n in groups(cyan)
        if x>area.shape[1]*.705 and y<76 and 45<=wi<=71 and 38<=he<=64 and
        1.04<wi/he<1.27 and .15<n/(wi*he)<.55 and n>360]
    if len(matches)!=1:return None
    x,y,scale=matches[0]
    if not (x+197*scale < area.shape[1] and .81<scale<1.18):return None
    return area,x,y,1.5*scale

def shapes(anchor_info,tag,strict=.0):
    if anchor_info is None:return []
    a,ax,ay,s=anchor_info
    width=a.shape[1]
    if tag=='ap': left,right,top,bottom=3,67,88,141
    elif tag=='hope': left,right,top,bottom=-192,-65,-3,27
    elif tag=='gold': left,right,top,bottom=53,135,-3,27
    elif tag=='life':
        ax=width-ax;left,right,top,bottom=-18,72,4,36
    else:return []
    x=max(0,round(ax+left*s));y=max(0,round(ay+top*s))
    v=a[y:round(ay+bottom*s),x:round(ax+right*s)].astype(np.float32)
    if v.size==0:return []
    b,g,r=cv.split(v)
    if tag=='hope':strength=np.minimum(r-b,(g-b)*1.22)
    elif tag=='life':strength=b-r
    else:strength=np.minimum(np.minimum(r,g),b)
    threshold={'ap':184,'hope':120,'life':125,'gold':142}[tag]+strict
    ink=strength>threshold
    out=[]
    high,lo,wid={'ap':(40,27,33),'life':(21,14,17),'hope':(21,13,16),'gold':(21,13,16)}[tag]
    for u,v0,cw,ch,n in groups(ink):
        mx=(x+u+cw*.5-ax)/s
        my=(y+v0+ch*.5-ay)/s
        if not (lo<=ch/s<=high and 2<cw/s<=wid and n>=12*s*s):continue
        if abs(my-{'ap':113.6,'hope':10.8,'life':18.,'gold':10.8}[tag])>3.85:continue
        if tag=='hope' and mx < -178:continue
        sig=strength[v0:v0+ch,u:u+cw]
        out.append((float(mx),float(my),float(cw/s),float(ch/s),sig))
    out.sort(key=lambda q:q[0])
    if not out or len(out)>(3 if tag=='gold' else 2):return []
    first=out[0][0]-out[0][2]/2;last=out[-1][0]+out[-1][2]/2
    if tag=='ap'and abs((first+last)/2-35.8)>5.2:return []
    if tag=='gold'and not 120<last<132:return []
    if tag=='life'and not -3<first<27:return []
    if len(out)>1 and any(not (4<j[0]-i[0]<(32 if tag=='ap'else 20))for i,j in zip(out,out[1:])):return []
    return out

def font(tag):
    return tag if tag in ('life','ap') else 'counter'

def feature(tag,part):
    _,_,w,h,signal=part
    mid={'ap':165,'hope':109,'life':102,'gold':137}[tag]
    # Measure normalized stroke density. Exclude hue, background and absolute size.
    block=cv.resize(np.clip((signal-mid)/133+.5,0,1),(7,10),interpolation=cv.INTER_AREA)
    piece=block.ravel()-.5
    v=piece/max(float(np.linalg.norm(piece)),1e-6)
    return np.r_[w/h,v].astype(np.float32)

def nearest(tag,part,profiles):
    v=feature(tag,part)
    out=[]
    for key,avg in profiles[font(tag)].items():
        diff=abs(v[0]-avg[0])
        cosine=float(v[1:]@avg[1:])
        out.append((cosine-1.3*diff,str(key)))
    out.sort(reverse=True)
    return out[0][1],float(out[0][0]),float(out[0][0]-out[1][0])

def load():
    data=json.loads((ROOT/'meter-shapes.json').read_bytes())
    return {k:{c:np.array(row,np.float32)for c,row in d.items()} for k,d in data.items()}

def digits(ctx,field,profiles,trace=None):
    readings=[]
    for step in (0,-10,10):
        shapes_at=shapes(ctx,field,step)
        match=[nearest(field,p,profiles) for p in shapes_at]
        if trace is not None:trace.append(match)
        if not match or any(v<.87 or d<.10 for _,v,d in match):continue
        label=''.join(k for k,v,d in match)
        if len(label)>1 and label[0]=='0':continue
        readings.append(label)
    if len(readings)<2 or len(set(readings))!=1:return None
    return int(readings[0])

def suggestions(frame,profiles=None,trace=None):
    ctx=anchor(frame)
    if ctx is None:return {}
    profiles=profiles or load()
    values={}
    for tag in ('ap','life','hope','gold'):
        debug=trace.setdefault(tag,[]) if trace is not None else None
        v=digits(ctx,tag,profiles,debug)
        if v is not None:values[tag]=v
    return values
