"""Sui public 16:9 recording calibration. Only strong HUD evidence selects a mode."""
import numpy as np,cv2 as cv
from sarkaz import half,levels
from layout import layout,zoom
class Alignment:
 def __init__(self):
  self.mode=None;self.votes=[];self.anchor=None
 def trial(self,s,a):
  m=levels(a)
  if s.sc(m[:43,:78],'back')<.61:return None
  team=s.sc(m[428:479,691:779],'team')
  if team<.55:return None
  if team<.9:
   # 90% UI leaves map glyphs at the original coordinates. Require
   # anchors on opposite edges plus a real, vertically aligned coin bar.
   scaled=levels(layout(a,90))
   if s.sc(scaled[428:479,690:780],'team')>.87 and s.sc(scaled[:43,:78],'back')>.8 and s.sc(scaled[426:479,222:648],'cash')>.8:return 90
  if team<.78:return None
  q=m[426:479,259:623];glyph=s.bank['cash'][0]
  _,v,_,(x,y)=cv.minMaxLoc(cv.matchTemplate(q,glyph,cv.TM_CCOEFF_NORMED))
  x+=259;y+=426
  if v>=.78 and 433<=y<=440:
   if min(abs(x-g)for g in [539,490,441,392,343,294])<=2:return 820
   if min(abs(x-g)for g in [550,504,457,410,363,316])<=2:return 854
 def prepare(self,s,a,t):
  if self.mode is None:
   code=self.trial(s,a)
   if code:
    self.votes.append(code)
    if self.votes.count(code)>=2:self.mode=code;self.anchor=t
  else:code=self.mode
  if code==90:
   b=layout(a,90)
   # The candle counter follows the top right corner independently of
   # the residual grid. Keep the grid, labels and coloured lines unscaled.
   if s.zone(levels(b))[0] in (9,10):b[45:147,742:]=zoom(a,1.,0.)[45:147,742:]
   return b
  if code!=820:return a
  # Identity, HP and budget use edge anchors. Scale only the map center.
  b=layout(a,820)
  b[:44,:174]=cv.resize(a[:44,1:182],(174,44),interpolation=cv.INTER_AREA)
  b[:43,536:851]=cv.resize(a[:43,526:],(315,43),interpolation=cv.INTER_AREA)
  b[56:145,742:]=a[56:145,742:]
  return b
