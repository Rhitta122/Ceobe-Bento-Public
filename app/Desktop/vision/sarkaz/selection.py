from pathlib import Path
import cv2 as cv
import numpy as np
from sarkaz import load,levels,score
FILE=Path(__file__).resolve().parent/'selection.npz'
class Selector:
    def __init__(self):
        bank=load(FILE)
        self.w=bank['left']
        self.e=bank['right']
        self.actors={k[8:]:v for k,v in bank.items()if k.startswith('caption_')}
    def outline(self,m,row):
        result=[]
        for j,(x,y,k,u,v)in enumerate(row['nodes']):
            if x<101 or x>752 or v<30:continue
            a=m[y-13:y+14,x-99:x-56];b=m[y-13:y+14,x+55:x+100]
            left=max(score(a,p)for p in self.w[:3])
            if left<.51:continue
            right=max(score(b,p)for p in self.e[:3])
            if right>.51:result.append([j,round(100*left),round(100*right)])
        return result
    def caption(self,m):
        ans=sorted([(score(m[285:353,308:551],p),a)for a,v in self.actors.items()for p in v],reverse=True)
        if ans[0][0]>.73 and ans[0][0]-ans[1][0]>.12:return [ans[0][1],round(ans[0][0]*100)]
        return []

