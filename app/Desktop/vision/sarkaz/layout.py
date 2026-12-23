"""PC HUD scales separately from map plates. Never use vertical or cost
recognition on a uniformly zoomed full frame."""
import cv2 as cv
import numpy as np
from sarkaz import half,levels
def zoom(a,x=.5,y=.5,s=1.112):
    mat=np.array([[s,0,854*x*(1-s)],[0,s,480*y*(1-s)]],np.float32)
    return cv.warpAffine(a,mat,(854,480),flags=cv.INTER_LINEAR)
def small_hud(reader,a):
    # Return the canonical HUD ONLY if all three signatures agree. The
    # anchor displacement is about 28px at UI scale 90%.
    m=levels(a);glyph=reader.bank['idea'][0]
    _,v,_,(dx,dy)=cv.minMaxLoc(cv.matchTemplate(m[422:467,596:648],glyph,cv.TM_CCOEFF_NORMED))
    if v<.66 or abs(dx+596-604)>3 or abs(dy+422-435)>3:return False
    return reader.test(half(m[419:477,702:854]),'hud')>.36 and reader.fields(m)[1]>45
def layout(a,mode,center=False):
    if mode==820:
        v=cv.resize(a,(820,480),interpolation=cv.INTER_AREA)
        out=np.zeros_like(a);out[:,17:837]=v
        out[:45,:180]=a[:45,:180]
        out[418:,34:]=v[418:]
        return out
    if mode!=90:return a
    out=zoom(a) if center else a.copy()
    # Top title, top-left return, squad shortcut and bottom status strip
    # have four different anchor points.
    def strip(x,y,sy,sx):
        t=1.112
        mat=np.array([[t,0,854*x*(1-t)-sx.start],[0,t,480*y*(1-t)-sy.start]],np.float32)
        out[sy,sx]=cv.warpAffine(a,mat,(sx.stop-sx.start,sy.stop-sy.start),flags=cv.INTER_LINEAR)
    strip(.5,0,slice(0,45),slice(345,540))
    strip(0,0,slice(0,45),slice(0,173))
    strip(1,0,slice(0,45),slice(560,854))
    strip(1,1,slice(416,480),slice(0,854))
    return out

