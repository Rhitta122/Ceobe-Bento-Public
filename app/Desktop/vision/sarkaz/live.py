"""Local Windows client adapter. No network or frame retention."""
from pathlib import Path
import sys,json
sys.path.insert(0,str(Path(__file__).resolve().parent))
import cv2 as cv
import numpy as np
from sarkaz import load,Reader,NAMES,ZONES,score,levels
from digits import read_meter
from layout import layout,small_hud
from selection import Selector
from verbs import PriceReader

def fail(msg,**context):
    return dict(ok=False,message=msg,template='sarkaz',MindMap=context or None)

def crop(a):
    h,w=a.shape[:2]
    # Only remove uniform letterboxing. A genuine wider viewport retains
    # its own HUD anchors, so accepting a forced resize would be unsafe.
    if w<660 or h<370 or w*h>26000000:return
    if abs(w/h-16/9)<.025:return a
    if w/h>16/9:
        n=round(h*16/9);p=(w-n)//2
        if p>0 and max(a[:,:p-1].mean(),a[:,p+n+1:].mean())<16:return a[:,p:p+n]
    else:
        n=round(w*9/16);p=(h-n)//2
        if p>0 and max(a[:p-1].mean(),a[p+n+1:].mean())<16:return a[p:p+n]

class Live:
    def __init__(self):
        self.reader=Reader()
        self.pick=Selector()
        self.price=PriceReader()
        names=load(Path(__file__).with_name('duo.npz'))
        self.pick.actors.update({k[8:]:v for k,v in names.items()})
        self.pick.actors['不容拒绝']=self.reader.bank['title']

    def scan(self,a):
        if a is None:return fail('读取窗口图像失败')
        z=crop(a)
        if z is None:return fail('请用 16∶9 客户区，或手动录入地图')
        frame=cv.resize(z,(854,480),interpolation=cv.INTER_AREA)
        reader=self.reader
        mode=90 if small_hud(reader,frame)else 0
        im=layout(frame,mode)
        q=reader.analyze(im)
        if not mode and (not q.get('edges') or not q.get('zone') or min(q['hud'])<44):
            test=layout(frame,820)
            alt=reader.analyze(test)
            def confidence(u):
                return (bool(u.get('edges')),bool(u.get('zone')),min(u.get('hud')),len(u.get('nodes',[])))
            if confidence(alt)>confidence(q):im,q,mode=test,alt,820
        zone=q.get('zone')if q.get('zs',0)>=55 else 0
        popup=layout(frame,mode,True)
        m=levels(popup)
        if reader.pop(m):
            tag=self.price.read(m)[0]
            return fail('正在确认纵向通路' if tag=='open'else '节点操作中，等画面稳定',Prompt=tag)
        if not q.get('edges'):
            # On loading screens the HUD signatures cannot determine the
            # viewport. Require a strong, unique title under either layout.
            hints=[self.pick.caption(levels(layout(frame,md,True))) for md in (0,820,90)]
            names={k[0]for k in hints if k and k[1]>=84}
            if len(names)==1:
                name=names.pop()
                return fail('战斗标题 '+name,Caption=name)
        nodes=q.get('nodes',[])
        hit=self.pick.outline(levels(im),q) if nodes else []
        # The right pane obscures the next column. An enemy portrait, a
        # button or the word COMBAT can match a faint, inactive icon.
        has_panel=len(hit)==1 and min(hit[0][1:])>=65 and 220<=nodes[hit[0][0]][0]<=355
        keep={j:i for i,j in enumerate(k for k,t in enumerate(nodes)
              if 69<=t[0]<786 and not (has_panel and t[0]>=485 and (t[3]<66 or t[4]<46)))}
        special=bool(min(q['hud'])>=41 and len(keep)==1 and
            (zone==8 and nodes[next(iter(keep))][2]==14 or
             zone in (6,7) and nodes[next(iter(keep))][2]==5 and nodes[next(iter(keep))][4]>=62))
        links=[[keep[j],keep[k]]for j,k in q.get('edges',[])if j in keep and k in keep]
        # Node detail panel may hide every forward line. Still read the
        # visible column for meter updates. Never invent the covered links.
        column_only=(not links and zone and min(q['hud'])>=50 and q['zs']>=73 and
                     len(keep)>=2 and (has_panel or q.get('at',-1) in keep) and
                     all(nodes[i][3]>=86 for i in keep) and
                     any(nodes[i][4]>=75 for i in keep))
        if not (links or special or column_only):return fail('把当前格和下一列移到画面中，等连线和构想数字稳定')
        left=min(nodes[k][0]for k in keep)
        positions=[];unclear=[]
        current=q.get('at',-1)
        for k,j in keep.items():
            x,y,key,conf,tag=nodes[k]
            if conf<65 or tag<40:unclear.append(j)
            # Do not assert normal vs emergency from their shared silhouette.
            typ='未知'if not key or key in (1,2)and tag<40 else NAMES[key]
            positions.append(dict(col=round((x-left)/287.5),row=round((y-95)/40),
                x=round((x-17)/820 if mode==820 else x/854,6),y=round(y/480,6),
                type=typ,current=k==current))
        selected=keep.get(hit[0][0],-1)if len(hit)==1 else -1
        prices=sorted(keep[j]for j in q.get('cost',[])if j in keep and current in keep and
                      nodes[j][0]==nodes[current][0]and abs(nodes[j][1]-nodes[current][1])==80)
        meter=q.get('meter')or read_meter(im,reader.digits)
        idea,weight,cap=[n if 0<=n<=999 else None for n in meter]
        # Client scaling and compressed footage can offset the idea icon
        # by two pixels without moving the weight reading. Use the glyph
        # above the number as an independent local reference. An ambiguous
        # reading remains unknown. No temporal reuse of a former balance.
        if not cap or weight is None:weight=cap=None
        if len(keep)>0:
            icon=reader.bank['idea'][0]
            _,certainty,_,pt=cv.minMaxLoc(cv.matchTemplate(levels(im)[426:465,570:615],icon,cv.TM_CCOEFF_NORMED))
            dx,dy=pt[0]-6,pt[1]-6
            if certainty>.84 and abs(dx)<=3 and abs(dy)<=2 and (dx!=0 or dy!=0):
                roi=im.copy()
                roi[457:474,572:609]=im[457+dy:474+dy,572+dx:609+dx]
                proposal=read_meter(roi,reader.digits)[0]
                if 0<=proposal<=99:
                    idea=proposal if idea is None or proposal==idea else None
        data=dict(Meter=dict(Ideas=idea,Weight=weight,Capacity=cap),Unclear=unclear,Prices=prices,Selected=selected,
                  UiMode=mode,Changed=reader.changed(levels(im))>=60)
        strong=sum(1 for k in keep if nodes[k][3]>=68 and nodes[k][4]>=48)
        ok=bool(zone and (special or column_only or strong>=2)and min(q['hud'])>=38)
        note=(ZONES[zone]if zone else '请核对区域')+'  ·  '+str(len(positions))+' 格  ·  '+str(len(links))+' 条线'
        if current not in keep and not special:note+='  ·  需定位'
        return dict(ok=True,auto=ok,floor=zone,template='sarkaz',nodes=positions,edges=links,MindMap=data,message=note,source='窗口识别')

def stream():
    import struct
    reader=Live()
    while True:
        header=sys.stdin.buffer.read(8)
        if len(header)!=8:return
        w,h=struct.unpack('<II',header)
        if not w or not h or w*h>26000000:return
        raw=sys.stdin.buffer.read(w*h*3)
        if len(raw)!=w*h*3:return
        try:value=reader.scan(np.frombuffer(raw,np.uint8).reshape(h,w,3))
        except Exception as err:value=fail('图像分析失败 · '+type(err).__name__)
        finally:del raw
        sys.stdout.buffer.write((json.dumps(value,ensure_ascii=False,allow_nan=False)+'\n').encode('utf-8'))
        sys.stdout.buffer.flush()

if __name__=='__main__':
    if sys.argv[1:]==['--frames']:
        stream()
        sys.exit(0)
    try:
        filename=Path(sys.argv[1])
        data=cv.imdecode(np.fromfile(filename,dtype='uint8'),cv.IMREAD_COLOR)
        value=Live().scan(data)
    except Exception as error:
        value=fail('读取萨卡兹地图失败 · '+type(error).__name__)
    sys.stdout.buffer.write((json.dumps(value,ensure_ascii=False,allow_nan=False)+'\n').encode('utf-8'))

