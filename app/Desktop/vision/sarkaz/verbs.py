"""Independent price verification from the letters on the right of the prompt.
'刷新' and '打开纵向通路' have almost the same prefix, so compare suffixes first.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from sarkaz import load,score
import cv2 as cv
import numpy as np
HERE=Path(__file__).resolve().parent
PRICE=HERE/'verbs.npz'
class PriceReader:
    def __init__(self):self.patterns=load(PRICE)
    def scores(self,m):
        scores=[]
        for name,x,end in [('free',402,604),('open',437,563),('paid',440,553),('three',348,452),('one',348,452),('first',247,411)]:
            z=m[143:185,x:end]
            scores.append(round(100*score(z,self.patterns[name][0])))
        return scores
    @staticmethod
    def meaning(s):
        free,opened,paid,three,one,first=s
        if first>=53 and free>=54 and free>=max(opened,paid)+9:return 'free'
        if opened>=54 and opened>=max(free,paid)+10 and three>=50 and three>one:return 'open'
        if paid>=54 and paid>=max(free,opened)+10 and one>=50 and one>three:return 'paid'
        return 'unknown'
    def read(self,m):
        s=self.scores(m)
        return self.meaning(s),s