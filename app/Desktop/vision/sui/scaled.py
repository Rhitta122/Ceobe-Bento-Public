"""Read a stretched game field underneath the native HUD.

The locked reader has first refusal. Only after it declines a frame, re-check
the geometry with a second independently anchored field. This supplies a
navigation preview, never training labels, forecasts or progression evidence.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from live import Live, Alignment, build, strong, levels, cv, np, json
import struct

def external_edges(u):
    # A single column, a matched glyph or a price alone cannot identify scale.
    raw=u['nodes']
    good={i for i,(_,_,_,score,caption) in enumerate(raw) if score>=80 and caption>=61}
    columns={raw[i][0]for i in good}
    bridges={(i,j) for i,j,c in u['edges'] if i in good and j in good and c>=72}
    return len(good)>=4 and 2<=len(columns)<=3 and len(bridges)>=2 and any(
        282<=raw[j][0]-raw[i][0]<=292 for i,j in bridges)

def internal_edges(u):
    hard={v[0]for v in u['sky']if strong(v,True)}
    cols={i%7 for i in hard}
    return (len(hard)>=12 and len(cols)>=4 and sum(abs(i%7-3)>=2 for i in hard)>=4
        and sum(i in hard and j in hard and p>=78 and g>=10 for i,j,p,g in u.get('ink',[]))>=6)

class Desk(Live):
    def scan(self,a):
        result=self._native(a)
        try:
            from view_fit import guarded
            result=guarded(a,result,self.reader,self._native)
            if result.get('floor') in (9,10):
                from view_fit import fill_grid
                return fill_grid(a,result,self.reader.grid)
            return result
        except (ImportError,ValueError,TypeError,KeyError,IndexError,cv.error,OSError):
            return result
    def _native(self,a):
        main=super().scan(a)
        if main.get('ok') or main.get('message')!='未确认界园路线，请收起挡住节点的面板':
            return main
        # Require native, unoccluded HUD and floor title. Keep these at their
        # own scale. The horizontal distance between route columns is different.
        x=cv.resize(a,(854,480),interpolation=cv.INTER_AREA)
        r=self.reader; gray=levels(x)
        c=Alignment()
        if c.trial(r,x)!=854 or not r.field(gray):return main
        z,q=r.zone(gray)
        if not z or q<67:return main
        if z>8 and r.sc(gray[94:118,767:837],'fire')<.58:return main
        c.mode=820
        y=c.prepare(r,x,1)
        y[:46]=x[:46];y[418:]=x[418:]
        k,u=r.probe(y)
        if u.get('z')!=z:return main
        if k=='map' and z<=8:
            if not external_edges(u):return main
        elif k=='sky' and z>8:
            if not internal_edges(u):return main
        else:return main
        # Currency in these recordings is often overlaid by the stream.
        alt=build(k,u,[(None,),(None,)],820,{})
        if not alt.get('ok'):return main
        g=alt['Garden']
        g.update(DeskFit=True,Eligible=False,Forecast=[],Anchor=False)
        alt['message']+='   ·   已校正地图宽度'
        return alt

def stream():
    unit=Desk()
    while True:
        header=sys.stdin.buffer.read(8)
        if len(header)!=8:return
        w,h=struct.unpack('<II',header)
        if not w or not h or w*h>26000000:return
        raw=sys.stdin.buffer.read(w*h*3)
        if len(raw)!=w*h*3:return
        try:value=unit.scan(np.frombuffer(raw,np.uint8).reshape(h,w,3))
        except Exception as e:value=dict(ok=False,template='sui',message='读图失败 · '+type(e).__name__)
        finally:del raw
        sys.stdout.buffer.write((json.dumps(value,ensure_ascii=False,allow_nan=False)+'\n').encode('utf-8'))
        sys.stdout.buffer.flush()
if __name__=='__main__' and sys.argv[1:]==['--frames']:
    stream()
