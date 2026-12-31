import cv2 as cv
import numpy as np
def signal(a):
    return cv.max(cv.max(a[:,:,0],a[:,:,1]),a[:,:,2]) if a.ndim==3 else a
def segments(roi,threshold,minimum,maximum):
    col=np.amax(roi,axis=0)>threshold
    e=np.flatnonzero(np.diff(np.r_[0,col,0]))
    group=[]
    for a,b in zip(e[::2],e[1::2]):
        if b-a<2:continue
        z=roi[:,a:b];w=np.where(z>threshold)[0]
        y0,y1=w.min(),w.max()+1
        if y1-y0<minimum or y1-y0>maximum or b-a>1.07*maximum:return []
        patch=z[y0:y1]
        val=cv.resize(patch,(10,16),interpolation=cv.INTER_LINEAR).astype(float)
        val-=val.mean()
        flat=val.ravel()
        n=np.linalg.norm(flat)
        if n<156:return []
        group.append([a,b,y0,y1,flat/n])
    return group
def cut(a,threshold):
    m=signal(a[434:474,480:610])
    return (segments(m[23:40,92:129],threshold,10,15),segments(m[:21,:86],threshold,10,18))

def read_number(parts,table,has_divider):
    if not (3<=len(parts)<=6 if has_divider else 1<=len(parts)<=2):return None
    if has_divider:
        if abs((parts[0][0]+parts[-1][1])/2-43.6)>4:return None
    else:
        if abs((parts[0][0]+parts[-1][1])/2-19)>1.9:return None
    tags,vec=table
    chars=[];conf=1.
    for x,x1,y,y1,k in parts:
        val=vec@k
        ix=int(np.argmax(val));t=int(tags[ix])
        best=float(val[ix]);alt=float(val[tags!=t].max())
        if best<.70 or (best-alt<.044 and best<.94):return None
        if (x1-x<=(y1-y)*.51) != (t==1) and t!=10 and best<.87:return None
        conf=min(conf,best)
        chars.append('/'if t==10 else str(t))
    s=''.join(chars)
    if s.count('/')!=int(has_divider):return None
    if not all(z and (len(z)==1 or z[0]!='0')for z in s.split('/')):return None
    if has_divider:
        ix=s.index('/')
        if ix>3 or ix<1 or len(s)-ix>3 or s.endswith('/0'):return None
        if any(p[3]-p[2]<13 for p in parts[:ix])or any(p[3]-p[2]>14 for p in parts[ix+1:]):return None
    return s,conf
def read_meter(im,table):
    if im.ndim!=3:return [-1,-1,-1]
    votes=[{},{}]
    raw=signal(im[434:474,480:610])
    for k in [156,146,166,137,178]:
        for i,regions in enumerate((segments(raw[23:40,92:129],k,10,15),segments(raw[:21,:86],k,10,18))):
            hit=read_number(regions,table,i==1)
            if hit:votes[i].setdefault(hit[0],[]).append(hit[1])
    def best(i,unknown):
        if len(votes[i])!=1:return unknown
        key,val=next(iter(votes[i].items()))
        if len(val)<2 and max(val)<.92:return unknown
        return key
    idea=best(0,'-1')
    load,cap=best(1,'-1/-1').split('/')
    return list(map(int,[idea,load,cap]))
def model(source):
    from sarkaz import model_inputs
    with model_inputs.bank(source) as v:
        return (v['digits'],v['vectors'].astype(np.float32)/1000)

