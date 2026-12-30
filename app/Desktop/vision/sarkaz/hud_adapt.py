"""Map-only recovery for an independently positioned HUD.

The host calls rescue after its native result. Never pass corrected pixels to
a full reader. Align control regions for evidence only. The central map is
processed separately and has no currency or prediction model attached.
"""
from copy import copy
import cv2 as cv
import numpy as np

def _confidence(m,reader,sui):
    if sui:
        return (reader.sc(m[427:479,694:777],'team'),reader.sc(m[:43,:78],'back'),
                reader.sc(m[429:479,222:648],'cash'))
    return tuple(q/100 for q in reader.fields(m))

def _find(m,reader,sui):
    # Locate the unchanging squad symbol or idea icon, not the digits.
    symbol='team' if sui else 'idea'
    proto=reader.bank[symbol][0]
    h,w=proto.shape
    refx,refy=(720,444) if sui else (576,431)
    cx,cy=refx+w*.5,refy+h*.5
    box=m[421:,refx-118:min(854,refx+w+70)]
    hits=[]
    for ratio in (.85,.90,.95,1.):
        tpl=cv.resize(proto,None,fx=ratio,fy=ratio,interpolation=cv.INTER_AREA)
        _,score,_,(x,y)=cv.minMaxLoc(cv.matchTemplate(box,tpl,cv.TM_CCOEFF_NORMED))
        hits.append((float(score),x+refx-118+tpl.shape[1]*.5,y+421+tpl.shape[0]*.5,ratio))
    quality,x,y,approx=max(hits)
    if quality<.65 or abs(x-cx)<4 or abs(y-cy)>9:return
    if any(abs(x-u)>6 and q>quality-.035 for q,u,_,_ in hits):return
    # The horizontal position determines the inverse transform about a left,
    # centre or right anchor. Select using two distinct original HUD controls.
    results=[]
    for pivot in (0.,427.,854.):
        z=(x-pivot)/(cx-pivot)
        if not .835<=z<.998 or abs(z-approx)>.085:continue
        for bottom in (451.,480.):
            if abs(y-cy*z-bottom*(1-z))>2.4:continue
            mat=np.float32([[z,0,(pivot-.5)*(1-z)],[0,z,(bottom-422.5)*(1-z)]])
            band=cv.warpAffine(m[422:],mat,(854,58),flags=cv.WARP_INVERSE_MAP|cv.INTER_LINEAR)
            if sui:
                a=reader.sc(band[5:57,694:777],'team')
                b=reader.sc(band[7:57,222:648],'cash')
            else:
                a=reader.test(cv.resize(band[6:56,704:854],(75,25),interpolation=cv.INTER_AREA),'hud')
                b=reader.test(band[5:39,570:611],'idea')
            if min(a,b)<.67:continue
            results.append((min(a,b)+.5*(a+b),pivot,bottom,z,mat))
    if not results:return
    results.sort(key=lambda k:k[0],reverse=True)
    first=results[0]
    # Similar alignments are common on rounded pixels. If two distinct
    # horizontal anchors survive the independent checks, require the same map.
    rival=next((v for v in results[1:] if v[1]!=first[1] and v[0]>first[0]-.06),None)
    return [first[-1]]+([] if rival is None else [rival[-1]])

def _map(result,zone):
    if not result.get('ok') or not result.get('auto') or result.get('floor')!=zone:return False
    nodes=result.get('nodes',[]);edges=result.get('edges',[])
    if len(nodes)<2 or sum(v.get('type','未知')!='未知' for v in nodes)<2:return False
    if not edges:
        # The native reader can confirm the exposed column behind the
        # stage drawer. No cheap or implicit transitions are added to it.
        mind=result.get('MindMap')
        if (not mind or mind.get('Unclear') or len({n['col'] for n in nodes})!=1
            or (mind.get('Selected',-1)<0 and not any(n.get('current') for n in nodes))):
            return False
    if len({(n.get('row'),n.get('col')) for n in nodes})!=len(nodes):return False
    if sum(bool(n.get('current')) for n in nodes)>1:return False
    if not all(0<=n['x']<=1 and 0<=n['y']<=1 for n in nodes):return False
    if len({tuple(sorted(e))for e in edges})!=len(edges):return False
    return all(0<=x<len(nodes) and 0<=y<len(nodes) and x!=y for x,y in edges)

def _shape(o):
    return (tuple(tuple(n.get(k) for k in ('col','row','type','current')) for n in o.get('nodes',[])),sorted(o.get('edges',[])))

def _expands(a,b):
    # A reduced-width fallback can lock onto just the first column of a
    # normal-width map. Require an exact extension of that same column.
    if a.get('floor')!=b.get('floor') or len(a['nodes'])>=len(b['nodes']):return False
    n=len(a['nodes'])
    if _shape(b)[0][:n]!=_shape(a)[0]:return False
    if [e for e in sorted(b['edges']) if max(e)<n]!=sorted(a['edges']):return False
    if any(abs(s['x']-t['x'])>.009 or abs(s['y']-t['y'])>.009 for s,t in zip(a['nodes'],b['nodes'])):return False
    if any(t['col']==0 or t.get('current') for t in b['nodes'][n:]):return False
    if not any(min(e)<n<=max(e) for e in b['edges']):return False
    u,v=a['MindMap'],b['MindMap']
    if any(u.get(k)!=v.get(k) for k in ('Selected','Prices','Changed')):return False
    if u.get('Unclear')!=[i for i in v.get('Unclear',[]) if i<n]:return False
    return all(value is None or v['Meter'].get(k)==value for k,value in u['Meter'].items())

def _title(m,reader,sui,raw,score,mats):
    # The title pivots at the centre of the top edge. The footer scale is
    # a proposal, not a constraint. An intact title needs no correction.
    if raw and score>=78:return raw,score
    probe=m[:46].copy()
    def read(z,dx=0.):
        mat=np.float32([[z,0,426.5+(345-426.5)*z+dx],[0,z,.5*(z-1)]])
        probe[:45,345:540]=cv.warpAffine(m[:48],mat,(195,45),
                                  flags=cv.WARP_INVERSE_MAP|cv.INTER_LINEAR)
        return reader.zone(probe)
    ratios=[float(t[0,0]) for t in mats]
    ratios.extend((.90,.925,.95,.975))
    # A 820px field has a physically wider native title on the 854px canvas.
    if not sui:ratios.extend((1.020,854/820))
    trials=[]
    for z in ratios:
        name,q=read(z)
        if not name or q<74:continue
        if raw and raw!=name:return None
        trials.append((q,name,z))
    if not trials or len({f for _,f,_ in trials})!=1:return None
    q,floor,z=max(trials)
    if not raw and (q<78 or q<score+6):return None
    for dx in (-.6,.6):
        k,t=read(z,dx)
        if k!=floor or t<(72 if raw else 73):return None
    return floor,q

def _price_bank(src,m,reader,mode,sui):
    # The graph reader calls its price predicate on a rectangular view of m.
    # Map the boundary of that view to the input and read *original* pixels.
    # Neither a rectified HUD nor a resized map is evidence for a paid link.
    bound=copy(reader)
    method=reader.sc if sui else reader.test
    tag='three' if sui else 'price'
    h,w=src.shape[:2]
    base=820 if mode==820 else 854
    x0=17 if mode==820 else 0
    def actual(tile,key):
        if key!=tag:return method(tile,key)
        if tile.size==0 or tile.strides!=m.strides or not np.shares_memory(m,tile):
            raise ValueError('nonlocal price region')
        # Only array offsets are used. No data are read through pointers.
        y,x=divmod(tile.ctypes.data-m.ctypes.data,m.strides[0])
        left,right=[round((i-x0)*w/base) for i in (x,x+tile.shape[1])]
        top,bottom=[round(j*h/480) for j in (y,y+tile.shape[0])]
        if not 0<=left<right<=w or not 0<=top<bottom<=h:return 0.
        crop=cv.cvtColor(src[top:bottom,left:right],cv.COLOR_BGR2GRAY)
        best=0.
        for glyph in reader.bank[tag]:
            ph,pw=glyph.shape
            size=(round(pw*w/base),round(ph*h/480))
            if size[0]>crop.shape[1] or size[1]>crop.shape[0]:continue
            kernel=glyph if size==(pw,ph) else cv.resize(glyph,size,interpolation=cv.INTER_LINEAR)
            best=max(best,float(cv.minMaxLoc(cv.matchTemplate(crop,kernel,cv.TM_CCOEFF_NORMED))[1]))
        return best
    if sui:bound.sc=actual
    else:bound.test=actual
    return bound

def _garden(src,frame,m,r,floor,quality):
    # Live.build with an empty model cannot run a trained forecast. Sky
    # candidates must independently satisfy the locked grid geometry.
    from scaled import build,internal_edges,external_edges,strong
    if floor in (9,10):
        if quality<78 or r.sc(m[94:118,767:837],'fire')<.58:return
        reader=copy(r)
        reader.candle=lambda gray:(None,)
        u=reader.readsky(m,frame,floor)
        if not u or not internal_edges(u):return
        starts=[v[0]for v in u['sky']if v[1]==11 and strong(v,True)]
        if len(starts)!=1 or starts[0] not in ((17,)if floor==9 else(15,17,19)):return
        kind='sky'
    elif 1<=floor<=8:
        reader=_price_bank(src,m,r,854,True)
        u=reader.ordinary(m,frame,floor)
        if not u:return
        if not external_edges(u):
            # A clipped first column can have one faded label. Require a
            # marked current, two separate routes and a physical vertical.
            seen=u['nodes']
            hard={i for i,v in enumerate(seen)if v[3]>=86 and v[4]>=78}
            bridges=[(i,j)for i,j,s in u['edges']if s>=65 and
                     282<=seen[j][0]-seen[i][0]<=292 and j in hard and seen[i][3]>=86]
            if (len(hard)<4 or u['at'] not in hard or len(set(i for i,j in bridges))<2 or
                len(set(j for i,j in bridges))<2 or not any(
                    s>=86 and i==u['at'] and (i,j)in bridges for i,j,s in u['edges']) or
                not any(i in hard and j in hard and k==1 for i,j,k in u['vert'])):return
        kind='map'
    else:return
    b=build(kind,u,[(None,),(None,)],854,{})
    if not _map(b,floor):return
    g=b['Garden']
    g.update(Life=None,Hope=None,Candle=None,Forecast=[],Eligible=False,Anchor=False)
    if kind=='sky' and (g['Origin']in g['Weak'] or len(b['edges'])<6):return
    return b

def _story(src,frame,r,owner,zone,quality,mode):
    # The native HUD reader also invokes digit recognition. Only ask the
    # underlying geometry and outline detectors for this fallback.
    from sarkaz import NAMES,ZONES
    from layout import layout
    im=layout(frame,mode)
    m=cv.cvtColor(im,cv.COLOR_BGR2GRAY)
    if r.pop(m):return
    nodes=r.places(m,r.peeks(m))
    if len(nodes)<2:return
    reader=_price_bank(src,m,r,mode,False)
    edges,vertical,at,cost=reader.graph(im,m,nodes)
    hit=owner.pick.outline(m,dict(nodes=nodes))
    panel=(len(hit)==1 and min(hit[0][1:])>=65 and 220<=nodes[hit[0][0]][0]<=355)
    keep=r.visible(im,nodes,edges,panel,mode)
    if len(keep)<2:return
    links=[[keep[j],keep[k]]for j,k in edges if j in keep and k in keep]
    strong=[k for k in keep if nodes[k][3]>=68 and nodes[k][4]>=48]
    column=(mode==0 and not links and quality>=78 and (panel or at in keep)
            and len({nodes[k][0]for k in keep})==1 and all(nodes[k][3]>=86 for k in keep)
            and min(nodes[k][4]for k in keep)>=65 and max(nodes[k][4]for k in keep)>=75)
    if not column:
        if (len(strong)<3 or len(links)<2 or not any(
                i in keep and j in keep and 281<=nodes[j][0]-nodes[i][0]<=294 and
                i in strong and j in strong for i,j in edges)):return
        if mode==820 and (len(strong)<4 or quality<75):return
    left=min(nodes[k][0]for k in keep)
    points=[];unclear=[]
    for k,j in keep.items():
        x,y,key,confidence,caption=nodes[k]
        if confidence<65 or caption<40:unclear.append(j)
        typ='未知'if not key or key in (1,2)and caption<40 else NAMES[key]
        points.append(dict(col=round((x-left)/287.5),row=round((y-95)/40),
            x=round((x-17)/820 if mode==820 else x/854,6),y=round(y/480,6),
            type=typ,current=k==at))
    selected=keep.get(hit[0][0],-1) if len(hit)==1 else -1
    prices=sorted(keep[j] for j in cost if j in keep and at in keep and
                  nodes[j][0]==nodes[at][0] and abs(nodes[j][1]-nodes[at][1])==80)
    mind=dict(Meter=dict(Ideas=None,Weight=None,Capacity=None),Prices=prices,Selected=selected,
              Unclear=unclear,UiMode=mode,Changed=r.changed(m)>=60)
    note=ZONES[zone]+'  ·  '+str(len(points))+' 格  ·  '+str(len(links))+' 条线'
    if at not in keep:note+='  ·  需定位'
    value=dict(ok=True,auto=True,floor=zone,template='sarkaz',nodes=points,edges=links,
               MindMap=mind,message=note,source='窗口识别')
    if _map(value,zone):return value

def rescue(src,original,reader,scan,sui):
    found=_recover(src,original,reader,scan,sui)
    if not sui and found is original and src is not None and original.get("ok"):
        reviewed=_guard_capacity(src,_narrow_caption(src,original,reader),reader)
        return _native_shoulder(src,_verify_pitch(src,reviewed,reader),reader)
    if (sui or found is not original or original.get('ok') or original.get('nodes')
            or original.get('MindMap') or original.get('Garden') or src is None
            or src.ndim!=3 or src.shape[2]!=3):return found
    h,w=src.shape[:2]
    owner=getattr(scan,'__self__',None)
    if h<370 or w<660 or h*w>26000000 or not hasattr(owner,'pick'):return found
    return _wide_neighbor(src,_pan_story(src,reader,owner),reader) or _frame_story(src,reader,scan) or _narrow_story(src,reader,scan) or _stream_story(src,reader,scan) or found

def _recover(src,original,reader,scan,sui):
    mind=original.get('MindMap') or {}
    partial=bool(not sui and original.get('ok') and not original.get('auto') and
                 not original.get('floor') and original.get('nodes') and original.get('edges') and mind)
    single=bool(not sui and original.get('ok') and original.get('auto') and original.get('floor')
                and mind.get('UiMode')==820 and len(original.get('nodes',[]))>=2
                and all(n.get('col')==0 for n in original['nodes']))
    if (src is None or (not (partial or single) and (original.get('ok') or original.get('nodes') or mind))
        or original.get('Garden') or src.ndim!=3 or src.shape[2]!=3):return original
    if sui and original.get('message') not in ('未看到完整界园地图栏','未确认界园路线，请收起挡住节点的面板'):
        return original
    h,w=src.shape[:2]
    if h<370 or w<660 or abs(w/h-16/9)>.022 or w*h>26000000:return original
    frame=cv.resize(src,(854,480),interpolation=cv.INTER_AREA)
    m=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    zone,q=reader.zone(m)
    if q<43:return original
    a,b,c=_confidence(m,reader,sui)
    if b<.56:return original
    mats=_find(m,reader,sui) or []
    native=min(a,c)>=.66
    wide_only=False
    if not mats and not sui and not single and (not native or zone and q>=76):
        # The 820px layout pegs the footer at the right. Check only its
        # controls here, never a meter. Confirm the body separately below.
        aligned=m.copy()
        aligned[422:,34:]=cv.resize(m[422:],(820,58),interpolation=cv.INTER_AREA)
        mats=_find(aligned,reader,False) or []
        wide_only=bool(mats)
    if not mats and not native:return original
    if single and not mats:return original
    if sui and not mats and zone and q>=67 and reader.field(m):return original
    if not mats and zone and q>=76:return original
    title=_title(m,reader,sui,zone,q,mats)
    if not title:return original
    floor,quality=title
    if sui:
        value=_garden(src,frame,m,reader,floor,quality)
        return value or original
    owner=getattr(scan,'__self__',None)
    if not hasattr(owner,'pick') or mind.get('Prompt') or mind.get('Caption'):return original
    value=None if wide_only else _story(src,frame,reader,owner,floor,quality,0)
    if not value and not single:value=_story(src,frame,reader,owner,floor,quality,820)
    if not value:return original
    if partial and _shape(value)!=_shape(original):
        # A provisional, floorless 820px column can be an exact prefix.
        # Do not import the original provisional resource readings.
        if not mats or mind.get('UiMode')!=820 or any(
                n.get('col')!=0 for n in original['nodes']):return original
        previous=dict(original,floor=floor,MindMap=dict(mind,Meter={}))
        if not _expands(previous,value):return original
    if single:
        value['MindMap']['Meter']=mind['Meter'].copy()
        if not _expands(original,value):return original
    return value

def _pan_anchor(gray,bank,x,y,right,bottom,sx,sy,cut=0):
    h,w=bank.shape
    patch=cv.resize(bank,(round(w*sx),round(h*sy)),interpolation=cv.INTER_LINEAR)
    tpl=patch[cut:];roi=gray[y:bottom,x:right]
    if min(tpl.shape)<8 or roi.shape[0]<tpl.shape[0] or roi.shape[1]<tpl.shape[1]:return (0,0,0)
    _,q,_,(u,v)=cv.minMaxLoc(cv.matchTemplate(roi,tpl,cv.TM_CCOEFF_NORMED))
    return q,x+u+patch.shape[1]/2,y+v-cut+patch.shape[0]/2

def _pan_pose(src,r):
    # Rendered viewport: independent left and right anchors. Do not squeeze
    # a genuinely wide window or treat a missing title as a previous floor.
    h,w=src.shape[:2];a=w/h
    wide=2.04<=a<=2.42
    if not wide and abs(a-16/9)>.022:return
    scale=h/480;size=round(w/scale)
    gray=cv.cvtColor(cv.resize(src,(size,480),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    idea=r.bank['idea'][0];squad=r.bank['hud'][0][:,:32]
    q,x,y=_pan_anchor(gray,idea,size-348,410,size-209,464,1.05,1.)
    # A damaged first icon alone is never enough evidence of zoom.
    team,u,v=_pan_anchor(gray,squad,size-214,414,size-33,480,2.10,2.)
    # Estimate the horizontal scale from the separation of the controls,
    # not the overall aspect ratio. A subtitled recording may lose both.
    sx=(u-x)/151
    footer=(q>=.81 and abs(y-443)<=7 and team>=.74 and abs(v-y-7)<=3 and 1.015<=sx<=1.115)
    if not footer:
        if wide or (team<.8 and np.mean(gray[422:474]>208)<.10):return
        sx=1.08
    sy=1. if wide else 1.045
    center=size//2
    if wide:
        back,bx,by=_pan_anchor(gray,r.bank['back'][0],0,0,135,55,2*sx,2.)
        if back<.79 or abs(by-23)>3 or abs(y-443)>2.5:return
    else:
        # Only a partly clipped top edge is eligible here.
        back,bx,by=_pan_anchor(gray,r.bank['back'][0],0,0,110,42,2*sx,2*sy,11)
        if back<.78 or not 6<=by<=13:return
    # Correlation is insensitive to brightness. Reject a dimmed back
    # arrow when a menu or a transition covers the otherwise intact map.
    block=gray[max(0,int(by)-14):int(by)+14,max(0,int(bx)-31):int(bx)+31]
    if block.size==0 or (block>193).mean()<.019:return
    ty=by-23*sy
    cut=max(0,round(-ty-10*sy))
    if cut>8:return
    L=center-75;R=center+80
    title=sorted(((*_pan_anchor(gray,b,L,0,R,43,sx,sy,cut),i)for i,b in r.zones.items()),reverse=True)
    best,tx,uy,floor=title[0]
    if not (1<=floor<=5 and best>=.74 and best-title[1][0]>=.115
            and abs(tx-center)<=16 and abs(uy-ty-20*sy)<=2.5):return
    if not footer:
        # Require an unambiguous clipped header plus independent plate and
        # path evidence below. No bottom readings on this route.
        if back<.86 or best<.84 or best-title[1][0]<.22:return
        x=y=None
    return floor,sx,sy,ty,x,y,wide


def _pan_single(strip,table,idea):
    from digits import segments,signal
    if not 0<=idea<=9:return False
    m=signal(strip)[23:40,92:129]
    if max(m[:,:10].max(),m[:,27:].max())>=100:return False
    tags,vec=table
    count=0
    for k in (137,156,178):
        p=segments(m,k,10,15)
        if len(p)==1:
            l,u,y,v,f=p[0]
            if abs((l+u)*.5-19.)>1.9:continue
            s=vec@f
            if int(tags[s.argmax()])!=idea:return False
            if s.max()>=.90 and s.max()-s[tags!=idea].max()>=.14:count+=1
    return count>=2

def _pan_warning(strip,table):
    # Over-capacity: detect a white divider and limit on a red HUD.
    # Normalize only the red numerator, using a background per scanline.
    # Require a complete one-digit span, including both empty margins.
    from digits import segments
    a=strip[:21,:86].astype(np.float32)
    tags,vec=table
    def vote(feature,score,margin):
        s=vec@feature
        best=int(np.argmax(s));k=int(tags[best])
        if s[best]>=score and s[best]-s[tags!=k].max()>=margin:return k
    b,g,red=cv.split(a)
    ground=red-np.maximum(b,g)
    if min(np.median(ground[6:19,:18]),np.median(ground[6:19,65:]))<37:return
    white=a.min(axis=2);white[:3]=0
    slots=segments(white,140,10,14)
    if len(slots)!=2:return
    (sl,sr,sy,sz,mark),(cl,cr,cy,cz,last)=slots
    if not(40<=sl<=43 and 48<=cl<=52 and cr<=59 and min(sy,cy)>=6 and min(sz,cz)>=17):return
    if vote(mark,.88,.21)!=10:return
    capacity=vote(last,.86,.14)
    if not capacity or capacity>=9:return
    if max(white[:,:sl-1].max(),white[:,cr+1:].max())>=115:return
    crop=red[:,:sl-1]
    contrast=crop-np.median(crop[:,:17],axis=1,keepdims=True)
    contrast[:3]=0
    if contrast[:,0:24].max()>21 or contrast[3:].max()<61:return
    candidates=[]
    for cut in (26,32,38):
        lead=segments(contrast*3,cut*3,14,17)
        if len(lead)!=1:continue
        l,rr,y,stop,f=lead[0]
        if not (25<=l<=31 and 37<=rr<=sl-1 and 8<=rr-l<=13 and y<=4 and 17<=stop<=19):continue
        if abs((l+cr)*.5-42.7)>2:continue
        if (ground[y:stop,l:rr]>84).sum()<27:continue
        digit=vote(f,.74,.22)
        if digit is not None:candidates.append(digit)
    if candidates and len(set(candidates))==1 and capacity<candidates[0]<=9:return candidates[0],capacity

def _pan_meter(src,r,pose):
    from digits import read_meter
    _,sx,sy,ty,x,y,_=pose
    empty=dict(Ideas=None,Weight=None,Capacity=None)
    if x is None:return empty
    h,w=src.shape[:2];s=h/480
    # Only the observed 130x40 HUD strip. Map pixels are never used to
    # reconstruct a digit. Require agreement under subpixel shifts.
    roi=np.zeros((474,610,3),np.uint8)
    tests=[];strips=[]
    for dx,dy in ((0,0),(-.42,-.32),(.42,.32),(-.24,.24),(.17,-.15)):
        if len(tests)==3:
            # A thin stroke can disappear under resampling. Require a
            # central read and agreement at two additional offsets.
            a,b,c=[t[0] for t in tests]
            if len({tuple(t[1:]) for t in tests})!=1:break
            if min(tests[0][1:])<0 and (a!=b or c!=-1 or not _pan_single(strips[0],r.digits,a)):break
            if a<0 or a==b==c or min(b,c)>=0 or max(b,c)!=a:break
        u=x-110*sx+dx;v=y-9*sy+dy
        if u<0 or v<0 or s*(u+130*sx)>w or s*(v+40*sy)>h:return empty
        aff=np.float32([[s*sx,0,s*(u+.5*sx)-.5],[0,s*sy,s*(v+.5*sy)-.5]])
        roi[434:,480:]=cv.warpAffine(src,aff,(130,40),flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
        tests.append(read_meter(roi,r.digits))
        if len(tests)<=3:strips.append(roi[434:,480:].copy())
    idea,weight,cap=[a if a==b==c else -1 for a,b,c in zip(*tests[:3])]
    if len(tests)==5 and tests[3]==tests[4]==tests[0]:idea=tests[0][0]
    if all(t[1:]==[-1,-1] for t in tests):
        first=_pan_warning(strips[0],r.digits)
        if first is not None and all(_pan_warning(u,r.digits)==first for u in strips[1:]):
            weight,cap=first
    if 0<=idea<=99:empty['Ideas']=idea
    if 0<=weight<=999 and 1<=cap<=99:empty.update(Weight=weight,Capacity=cap)
    return empty

def _pan_dots(m,px,py):
    # A dimmed column can still show three separated dots. Test their
    # common horizontal center, width, pitch, and both dark valleys; do
    # not relax the brightness threshold on ordinary route segments.
    tile=m[py+38:py+64,px-8:px+9].astype(np.int16)
    if tile.shape!=(26,17):return False
    core=tile[:,5:12]
    surround=np.maximum(tile[:,:4].max(1),tile[:,13:].max(1))
    for i in range(2,6):
        rows=core[i-1:i+18].reshape(-1,7)
        centers=[rows[k:k+3] for k in (0,8,16)]
        if any(len(a)<3 for a in centers):continue
        valleys=np.maximum(core[i+3:i+6].max(0),core[i+11:i+14].max(0))
        high=np.stack([np.sort(a,axis=0)[1] for a in centers])
        low=np.array([surround[i+k-1:i+k+2].max() for k in (0,8,16)])
        lit=(high>=99)&(high-low[:,None]>=58)&(high-valleys>=61)
        common=lit.all(axis=0)
        if (common[:-1]&common[1:]).any():return True
    return False

def _pan_here(im,points):
    # Only recover a faint crest when both cyan corner strokes are clear.
    # Opposing arrows and the live tile are independent. Multiple possible
    # crests must stay unplaced, even if only one of them is bright.
    hits=[]
    for j,(x,y,*_) in enumerate(points):
        box=im[y-32:y-15,x-35:x+36]
        if box.shape!=(17,71,3):continue
        b,g,r=cv.split(box.astype(np.int16))
        a=(b-r>28)&(g-r>22)&(b>80)&(g>70)&(b>=g-6)
        bar=a[:,11:59].sum(1)
        strength=int(bar[1:6].max()-bar[[0,7,8]].mean())
        if strength<24:
            if strength<20 or bar[1:6].max()<22:continue
            side=a[6:15]
            if min(side[:,4:10].any(1).sum(),side[:,60:67].any(1).sum())<4:continue
            if side[:,11:59].sum()>6:continue
        hits.append(j)
    return hits[0] if len(hits)==1 else -1

def _pan_stripe(m,x,y,z,w):
    # A split outer lane can span two or more rows. Require a complete
    # bright path between the two mouths. No interpolation or gap filling.
    if abs(w-y)<160 or not 281<=z-x<=294:return False
    top=min(y,w)-24
    gap=m[top:max(y,w)+25,x+80:z-94]
    if top<0 or gap.shape[0]!=abs(w-y)+49 or gap.shape[1]<102:return False
    _,labels=cv.connectedComponents((gap>=150).astype(np.uint8))
    for key in np.unique(labels[y-top-16:y-top+17,0]):
        if not key:continue
        path=labels==key
        width=path.sum(0)
        if width.min()<2 or width.max()>14:continue
        lo=path.argmax(0);hi=len(path)-1-path[::-1].argmax(0)
        if not np.array_equal(width,hi-lo+1):continue
        center=top+(lo+hi)*.5
        if abs(center[0]-y)>16 or abs(center[-1]-w)>21:continue
        slope=np.diff(center)*(1 if w>y else -1)
        if slope.min() < -1 or slope.max()>5:continue
        if np.ptp(center[:12])>8 or np.ptp(center[-12:])>12:continue
        if abs((center[0]+center[-1])*.5-center[len(center)//2])>26:continue
        return True
    return False

def _pan_forks(im,points,edges):
    # Only inspect a gap when each endpoint already forks. Reject any
    # shortcut which would cross a witnessed road in the same pair.
    g=None
    for j,(x,y,*_) in enumerate(points):
        if sum(u==j and points[v][0]>x for u,v in edges)<2:continue
        for k,(z,w,*_) in enumerate(points):
            if (abs(w-y)<160 or not 281<=z-x<=294 or [j,k]in edges
                or sum(v==k and points[u][0]==x for u,v in edges)<2):continue
            if any(points[u][0]==x and points[v][0]==z and
                   (points[u][1]-y)*(points[v][1]-w)<0 for u,v in edges):continue
            if g is None:g=im.max(axis=2)
            if _pan_stripe(g,x,y,z,w):edges.append([j,k])

def _pan_icon(r,m,x,y,skip):
    from sarkaz import score,half
    patch=half(m[y-20:y+20,x-24:x+24])[skip:]
    votes={}
    for k,symbol in r.tokens:
        tail=symbol[skip:]
        if tail.size and tail.std()>12:
            votes[k]=max(votes.get(k,0.),score(patch,tail))
    return sorted(((round(100*v),k) for k,v in votes.items()),reverse=True)

def _pan_top(r,m,x,tagged):
    # A banner can obscure the upper half of a four-row column.
    # The bottom half and the entire caption must independently agree.
    from sarkaz import score
    a=m[114:134,x-69:x-18]
    if a.shape!=(20,51):return
    tags=sorted((round(max(score(a,b)for b in ps)*100),k)
                for k,ps in r.tags.items())
    conf,k=tags[-1]
    if conf<92 or conf-tags[-2][0]<8 or tagged not in (0,k):return
    scores=_pan_icon(r,m,x,95,8)
    if len(scores)<2 or scores[0][1]!=k or scores[0][0]-scores[1][0]<13:return
    if scores[0][0]<85:
        if scores[0][0]<80 or conf<94:return
        scores=_pan_icon(r,m,x,95,11)
        if len(scores)<2 or scores[0][1]!=k or scores[0][0]<90 or scores[0][0]-scores[1][0]<17:return
    return x,95,k,scores[0][0],conf

def _pan_left(r,m,x,y,k,icon):
    # Never use an unconstrained match on a cropped "OPS." suffix.
    # Require the independent symbol to agree with an anchored suffix.
    from sarkaz import score
    if k not in r.tags or icon<76 or (m[y+19:y+39,x+10:x+55]>130).sum()<50:return k,0
    main=_pan_icon(r,m,x,y,0)
    if len(main)<2:return k,0
    strength,winner=main[0]
    if k in (1,2) and winner in (1,2):k=winner
    if k!=winner or strength-main[1][0]<12:return k,0
    def margin(skip):
        roi=m[y+19:y+39,x-69+skip:x-18]
        if roi.shape!=(20,51-skip):return 0,0
        values={}
        for typ,bank in r.tags.items():
            values[typ]=round(100*max((score(roi,p[:,skip:])for p in bank
                                      if p[:,skip:].std()>16),default=0.))
        return values[k],values[k]-max(v for t,v in values.items()if t!=k)
    if x>=65 and strength>=85 and icon>=85:
        val,lead=margin(69-x)
        if val>=90 and lead>=2 and k not in (1,2):return k,val
    if k==10 and strength>=70 and strength-main[1][0]>=19 and x>=64:
        # WISH is shorter than other labels. Its letters end before
        # the larger suffix window. Require its visible leading strokes.
        a,b=margin(6);c,d=margin(10)
        if a>=68 and b>=9 and c>=73 and d>=5:return k,c
    if strength<85 or icon<85:return k,0
    value,lead=margin(14)
    if k in (1,2):
        if value>=92 and lead>=9 and strength-main[1][0]>=17:return k,value
    elif value>=92 and lead>=3:return k,value
    elif k not in (6,10):
        value,lead=margin(23)
        if value>=94 and lead>=6:return k,value
    return k,0

def _pan_peer(r,m,p,peers):
    # For a truncated prefix demand a complete caption of the same
    # noncombat type *in this frame*, as well as two good symbol readings.
    from sarkaz import score
    x,y,k,icon,tag=p
    if not 57<=x<90 or k!=3 or tag>=55 or icon<87:return
    dst=m[y+19:y+39,x+5:x+66]
    if (dst>130).sum()<135 or np.count_nonzero(np.ptp(dst,axis=0)>64)<26:return
    for cut in (0,8):
        s=_pan_icon(r,m,x,y,cut)
        if len(s)<2 or s[0][1]!=k or s[0][0]<87 or s[0][0]-s[1][0]<14:return
    choices={}
    for u,v,t,ic,tc in peers:
        if u<100 or u+66>m.shape[1] or t not in r.tags or min(ic,tc)<85:continue
        label=m[v+22:v+36,u+9:u+62]
        if label.std()<23:continue
        choices[t]=max(choices.get(t,0),round(100*score(dst,label)))
    hit=choices.pop(k,0)
    if hit>=85 and choices and hit-max(choices.values())>=12:return x,y,k,icon,hit

def _pan_rim_origin(r,im,m,points,selected):
    # An offset viewport may leave a clipped current tile (above and
    # below it must be empty). Do not derive its class from distance.
    group=[q for q in points if q[0]==points[0][0]]
    if selected<0 or selected>=len(group) or len(group)<2 or any(min(q[3:])<80 for q in group):return
    x=round(group[0][0]-287.5); y=215
    if not 44<=x<69:return
    for py in (95,135,175,255,295,335):
        rivals=_pan_icon(r,m,x,py,0)
        if rivals and rivals[0][0]>=72:return
    if _pan_here(im,[(x,y)]+points)!=0:return
    blue,green,red=im[y+23:y+35,x-8:x+10].mean(axis=(0,1))
    if min(blue,green)<red+34 or abs(blue-green)>10:return
    glyph=m[y+19:y+39,x+10:x+63]
    if (glyph>130).sum()<196 or np.count_nonzero(np.ptp(glyph,axis=0)>75)<35:return
    peaks=_pan_icon(r,m,x,y,0)
    lower=_pan_icon(r,m,x,y,8)
    if len(peaks)<2 or len(lower)<2:return
    if peaks[0][1]!=13 or peaks[0][0]<82 or peaks[0][0]-peaks[1][0]<24:return
    if lower[0][1]!=13 or lower[0][0]<82 or lower[0][0]-lower[1][0]<10:return
    signals=[(0,j+1,x,y,t[0],t[1])for j,t in enumerate(group)]
    roads=r.horizontal(im.max(axis=2),signals)
    if roads[selected]<.88 or (roads>=.88).sum()<2:return
    return x,y,13,peaks[0][0],lower[0][0]

def _pan_inset(r,m,p,all_nodes):
    # The draw area is padded by 17 pixels. The label to the right is
    # still intact as the left English prefix leaves the screen. Compare
    # ambiguous crossed swords with an uncut caption in the same view.
    from sarkaz import score
    x,y,k,ic,tag=p
    if not 53<=x<84 or ic<85:return
    symbol=_pan_icon(r,m,x,y,0);tail=_pan_icon(r,m,x,y,7)
    if len(symbol)<2 or len(tail)<2:return
    if k in (1,2)and symbol[0][1]in (1,2):k=symbol[0][1]
    if any(t[0][1]!=k or t[0][0]<91 or t[0][0]-t[1][0]<15 for t in (symbol,tail)):return
    d=m[y+19:y+39,x+5:x+66]
    if d.std()<29 or (d>125).sum()<95 or (np.ptp(d,axis=0)>64).sum()<25:return
    if k in (1,2):
        found={}
        for a,b,key,icon,label in all_nodes:
            if not 97<=a<=768 or min(icon,label)<86:continue
            other=m[b+22:b+36,a+9:a+62]
            if other.std()<24:continue
            found[key]=max(found.get(key,0),score(d,other))
        own=found.pop(k,0)
        if not found or own<.91 or own-max(found.values())<.17:return
        cut=max(8,86-x)
        if cut>29:return
        suffix=m[y+19:y+39,17:x-18]
        if not any(t[:,cut:].std()>17 and score(suffix,t[:,cut:])>=.92 for t in r.tags[k]):return
        return x,y,k,ic,round(own*100)
    if k not in (3,4,5,6,10)or symbol[0][0]-symbol[1][0]<23:return
    if tail[0][0]-tail[1][0]<18 or d.std()<37 or (d>125).sum()<125:return
    return x,y,k,ic,0

def _pan_covered(src,r):
    # Independent references for a 16:9 broadcast if a score or ticker
    # obscures the usual controls. Require the measured 820 grid, not just
    # a plausible title. These checks alone never establish map status.
    from layout import layout
    from sarkaz import score
    H,W=src.shape[:2]
    if abs(W/H-16/9)>.012:return
    im=layout(cv.resize(src,(854,480),interpolation=cv.INTER_AREA),820)
    m=cv.cvtColor(im,cv.COLOR_BGR2GRAY)
    low=m[427:461,570:611]
    if np.count_nonzero(low>94)<155:return
    idea,cx,cy=_pan_anchor(m,r.bank['idea'][0],570,427,611,461,1.,1.)
    if idea<.9 or abs(cx-590)>1.5 or abs(cy-443)>1.5:return
    title=m[5:36,362:501]
    if np.count_nonzero(title>130)<90:return
    best=sorted(((score(title,v),i)for i,v in r.zones.items()),reverse=True)
    q,floor=best[0]
    if not(1<=floor<=5 and q>=.67 and q-best[1][0]>=.16):return
    tpl=r.zones[floor]
    _,_,_,(tx,ty)=cv.minMaxLoc(cv.matchTemplate(title,tpl,cv.TM_CCOEFF_NORMED))
    if abs(tx-30)>2 or abs(ty-6)>2:return
    if q<.79:
        # A banner can shade the lower part of the title. Neither half
        # may move relative to the other or disappear behind the banner.
        block=title[ty:ty+tpl.shape[0],tx:tx+tpl.shape[1]]
        if idea<.95 or score(block[:10],tpl[:10])<.75 or score(block[9:],tpl[9:])<.60:return
        if min(block[:10].std(),block[9:].std())<20:return
    team,back,_=r.fields(m)
    if (team>=50 and back>=43) or r.pop(m):return
    sign,x,y=_pan_anchor(m,r.bank['thought'][0],413,423,479,480,2.,2.)
    pose=(floor,1.,1.,0.,cx,cy,False)
    if sign<.61 or abs(x-443)>2 or abs(y-453)>2:
        # Only fall back if a small pointer really covers this icon.
        # Require a separately readable meter at the measured coordinates.
        b,g,a=cv.split(im[424:480,420:468].astype(np.int16))
        yellow=(a-b>75)&(g-b>55)&(a>=g-5)&(a>170)&(g>140)
        if idea<.96 or not 90<=yellow.sum()<=360:return
        yy,xx=np.where(yellow)
        if max(np.ptp(xx),np.ptp(yy))>32 or not yellow[9:40,11:34].any():return
        if None in _pan_meter(im,r,pose).values():return
    elif np.count_nonzero(m[428:476,416:469]>100)<96:return
    return im,pose

def _pan_drawer(m,v,focus,owner):
    # Opening details can leave one full column and no horizontal
    # roads. Both selection arrows plus the repeated enlarged symbol
    # inside the drawer must agree with the exposed tile.
    if len(focus)!=1 or not 248<=v[0][0]<=310:return False
    j=focus[0];px,py=v[j][:2]
    if v[j][3]<85 or v[j][4]<85 or min(p[4]for p in v)<75:return False
    pair=owner.pick.outline(m[:,px-101:px+101],dict(nodes=[(101,py,*v[j][2:])]))
    if len(pair)!=1 or min(pair[0][1:])<85:return False
    glyph=m[py-14:py+14,px-16:px+16]
    if glyph.std()<20:return False
    area=m[106:157,575:634]
    tag=cv.resize(glyph,None,fx=1.4,fy=1.4,interpolation=cv.INTER_LINEAR)
    _,q,_,(u,w)=cv.minMaxLoc(cv.matchTemplate(area,tag,cv.TM_CCOEFF_NORMED))
    return q>=.86 and abs(u+tag.shape[1]*.5-29)<=4 and abs(w+tag.shape[0]*.5-26)<=4

def _pan_story(src,r,owner):
    from sarkaz import NAMES,ZONES,half,score
    pose=_pan_pose(src,r)
    covered=pose is None
    if covered:
        other=_pan_covered(src,r)
        if not other:return
        im,pose=other
        width=854
    else:
        _,sx,sy,ty,_,_,_=pose
        h,w=src.shape[:2];s=h/480;width=round(w/(s*sx))
        aff=np.float32([[s*sx,0,s*.5*sx-.5],[0,s*sy,s*(ty+.5*sy)-.5]])
        im=cv.warpAffine(src,aff,(width,480),flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
    floor,sx,sy,ty,x,y,wide=pose
    m=cv.cvtColor(im,cv.COLOR_BGR2GRAY)
    # A key overlay can fade in before its surrounding text. Its position
    # is relative to the center, not to the original 16:9 left edge.
    c=width//2
    key=half(m[176:242,c-36:c+34])
    _,sim,_,(kx,ky)=cv.minMaxLoc(cv.matchTemplate(key,r.bank['key'][0],cv.TM_CCOEFF_NORMED))
    if sim>=.50:return
    key_caption=False
    if sim>=.31 and 5<=kx<=11 and 2<=ky<=6:
        # A thin English caption can hit the top of the key. If the
        # entire lower third is empty, require the actual caption below.
        if not covered or sim>=.37 or key[ky+15:ky+23,kx:kx+22].max()>80:return
        key_caption=True
    if covered:
        # During cross-fades even full-strength HUD corners can survive.
        # Reject a dim playfield over text leaking into the unused strip.
        visible=m[81:386,40:814]
        if np.count_nonzero(visible>222)<visible.size*.003:
            band=m[376:415,40:814]
            ink=cv.morphologyEx(band,cv.MORPH_TOPHAT,np.ones((5,5),np.uint8))
            if np.count_nonzero(ink>14)>band.size*.013:return
    # A full column must have all its normal lane heights. Never contract
    # the spacing to pass over a column lost behind a popup.
    # A right-side refresh toast can expose and conceal the last column
    # every other frame. Preserve steady reads of the changed tile below.
    changed=r.test(m[54:114,width-200:],'change')>=.68
    cols={};supplement=set()
    found=r.places(m,r.peeks(m))
    inset={}
    for px,py,k,icon,label in found:
        if covered:
            # A half crest at the edge is not enough. Keep the entire
            # symbol and the inner (English) caption with a real approach.
            if not 49<=px<=810:continue
            if px<84 and k!=13:
                inset.setdefault(px,[]).append(_pan_inset(r,m,(px,py,k,icon,label),found))
                continue
            if px<84:
                if py!=215 or icon<87:continue
                signs=[_pan_icon(r,m,px,py,d)for d in (0,7)]
                if not all(len(s)>1 and s[0][1]==k and s[0][0]>=92 and s[0][0]-s[1][0]>=22 for s in signs):continue
                if (m[py+19:py+39,px+10:px+55]>130).sum()<125:continue
                label=0
            if px>770 and (icon<86 or label<86):continue
        else:
            if not 57<=px<=width-60:continue
            if px<69:k,label=_pan_left(r,m,px,py,k,icon)
        cols.setdefault(px,[]).append((px,py,k,icon,label))
    v=[];gap=False
    for px,g in cols.items():
        if covered and px<84:
            if (len(g)==1 and not v and any(281<=other-px<=294 for other in cols)):
                v.extend(g);supplement.add(g[0][:2])
            continue
        if x is not None and 57<=px<90 and len(g)>=2 and not any(q[4]>=72 for q in g):
            peers=[p for rows in cols.values()for p in rows]
            extra=[_pan_peer(r,m,p,peers)for p in g]
            if all(extra):g=extra;supplement.update(p[:2]for p in g)
        n=len(g)
        rim=False
        if (57<=px<69 and x is not None and len(cols)>=2 and n==3
            and [a[1]for a in g]==[175,255,335]
            and all(a[3]>=85 for a in g)
            and (m[114:134,px+10:px+55]>130).sum()>=90):
            # The upper tile of a clipped left column is dimmed during
            # reconstruction. Keep position only. Require a measured road
            # at all four heights, plus a focused adjacent column.
            icons=_pan_icon(r,m,px,95,0)
            if icons and icons[0][0]>=60:
                g=[(px,95,0,icons[0][0],0)]+g;n=4;rim=True
        if (x is not None and len(cols)>=2 and px>=72 and n in (3,4)
            and not (changed and px>=width-200)and
            [v[1]for v in g[-3:]]==[175,255,335]and (n==3 or g[0][1]==95 and g[0][3]<82)and
            all(v[3]>=84 and v[4]>=85 for v in g[-3:])):
            first=_pan_top(r,m,px,0 if n==3 else g[0][2])
            if first:
                g=[first]+g[-3:];n=4;supplement.add((px,95))
        if not 1<=n<=4 or [a[1]for a in g]!=list(range(255-40*n,255-40*n+80*n,80)):continue
        if not rim and max(a[4]for a in g)<72:continue
        # A cursor may cover part of one symbol. Require independent
        # agreement with the *whole* caption and the rest of that column.
        weak=[a for a in g if a[3]<82]
        if px<69:
            # In a left-border column some rows can be dimmed. Keep
            # positions only for symbols that have a real road.
            if not rim and (n<2 or min(a[3]for a in g)<76 or len(weak)>1):continue
            if not rim and weak and weak[0][4]<72:continue
            supplement.update(a[:2]for a in g)
        elif weak:
            if n<3 or len(weak)>1 or x is None:continue
            ax,ay,k,ic,tag=weak[0]
            if ic<63 or tag<90 or ax<71 or k in (1,2,14):continue
            tile=m[ay+19:ay+39,ax-71:ax-15]
            alt=max(score(tile,b) for key in r.tags if key!=k for b in r.tags[key])
            if tag/100-alt<.09:
                if k not in (5,9) or ic<70 or tag<94 or tag/100-alt<(.03 if covered else .052):continue
                shape=_pan_icon(r,m,ax,ay,8)
                if len(shape)<2 or shape[0][1]!=k or shape[0][0]<88 or shape[0][0]-shape[1][0]<12:continue
        if x is None and (min(a[3]for a in g)<85 or min(a[4]for a in g)<69):continue
        if v and not 281<=px-v[-1][0]<=294:
            # When a detail panel hides the next column, do not append
            # an isolated crest glimpsed a further column to the right.
            a=v[-1][0]
            if (x is None or changed or a==v[0][0] or not 568<=px-a<=582 or
                px!=max(cols) or min(min(p[3:])for p in v)<80 or not any(
                    281<=j-a<=294 and any(q[3]<82 for q in col)
                    for j,col in cols.items())):return
            gap=True;break
        v.extend(g)
    border=0
    if covered and v and len(inset)==1:
        px,g=next(iter(inset.items()))
        if (2<=len(g)<=4 and all(g) and 281<=v[0][0]-px<=294 and
            [p[1]for p in g]==[255-40*len(g)+80*i for i in range(len(g))]):
            border=len(g);v=g+v
    if len(v)<2:return
    if key_caption:
        # Center of the weak match must be on an independently
        # recognized nameplate, not on the road or a floating dialog.
        if not any(px-71<=c-36+kx*2+22<=px+71 and py+17<=176+ky*2+18<=py+40
                   and tag>=90 and icon>=88 for px,py,_,icon,tag in v):return
    focus=[]
    # Recenter local arrow checks, including near the right of a wide view.
    for j,(px,py,k,icon,label) in enumerate(v):
        if not 101<=px<=width-101 or label<65:continue
        hit=owner.pick.outline(m[:,px-101:px+101],dict(nodes=[(101,py,k,icon,label)]))
        if len(hit)==1 and min(hit[0][1:])>=71:focus.append(j)
    selected=focus[0] if len(focus)==1 else -1
    if gap and (selected<0 or v[selected][0]!=v[-1][0]):return
    if not covered and x is not None and not changed and selected>=0 and v[0][0]>300:
        lead=_pan_rim_origin(r,im,m,v,selected)
        if lead:v=[lead]+v;selected+=1;supplement.add(lead[:2])
    current=_pan_here(im,v)
    if v[0][2]==0 and (current<0 or selected<0 or
        v[current][0]!=v[selected][0] or not 281<=v[current][0]-v[0][0]<=294):
        # An inconclusive left edge must not erase a usable middle view.
        v=v[4:]
        if len(v)<2:return
        selected=selected-4 if selected>=4 else -1
        current=_pan_here(im,v)
        supplement={p for p in supplement if p[0]>=v[0][0]}
    # No English prefix remains on this left-edge pennant. A full crest,
    # green caption and two independent symbol crops are required.
    if current>=0:
        cx,cy,ck,ic,tag=v[current]
        if cx<69 and ck==10 and not tag and ic>=90 and x is not None:
            blue,green,red=im[cy+23:cy+35,cx-28:cx+10].mean(axis=(0,1))
            if (green>red+42 and blue>red+24 and green>blue+10 and
                (m[cy+19:cy+39,cx+10:cx+55]>130).sum()>=150):
                full=_pan_icon(r,m,cx,cy,0);low=_pan_icon(r,m,cx,cy,8)
                if all(len(a)>=2 and a[0][1]==ck and a[0][0]>=93 and a[0][0]-a[1][0]>=18 for a in (full,low)):
                    v[current]=(cx,cy,ck,ic,93)
    # Do not derive a toll or player action from a resized glyph.
    probe=copy(r)
    probe.start=lambda *_:-1
    probe.test=lambda tile,key:0. if key=='price' else r.test(tile,key)
    edges,_,_,_=probe.graph(im,m,v)
    _pan_forks(im,v,edges)
    for j in range(len(v)-1):
        a,b=v[j],v[j+1]
        if a[0]==b[0] and b[1]-a[1]==80 and [j,j+1] not in edges and _pan_dots(m,a[0],a[1]):
            edges.append([j,j+1])
    if border:
        # An inset column must provide real exits for every one of
        # its visible rows. Discard the strip on incomplete evidence.
        if all(any(a==j and b>=border for a,b in edges)for j in range(border)):
            v[:border]=[(*p[:4],p[4]or 80)for p in v[:border]]
        else:
            v=v[border:]
            edges=[[a-border,b-border]for a,b in edges if min(a,b)>=border]
            current=current-border if current>=border else -1
            selected=selected-border if selected>=border else -1
            focus=[p-border for p in focus if p>=border]
        if len(v)<2:return
    same=v[0][0]==v[-1][0]
    if same:
        if supplement or selected<0 or min(min(q[3],q[4]) for q in v)<72:return
    else:
        xs=sorted({j[0]for j in v})
        joins={(v[i][0],v[j][0]) for i,j in edges if v[i][0]!=v[j][0]}
        if len(edges)<2 or not all((p,q) in joins for p,q in zip(xs,xs[1:])):return
        linked={j for a,b in edges for j in (a,b) if v[a][0]!=v[b][0]}
        if any(k not in linked and (row[3]<82 or row[:2] in supplement or row[0]<65) for k,row in enumerate(v)):return
    if covered:
        # A normal shop shares the floor title and both footer icons.
        if len(focus)>1:return
        if not same:
            # Keep a cropped origin only with its three observed exits.
            # The right-hand title is visible; neither a left suffix nor
            # a column number is used to classify the origin.
            if not border and v[0][0]<84:
                if len([j for i,j in edges if i==0 and v[j][0]>v[0][0]])>=3:
                    v[0]=(*v[0][:4],90)
                else:
                    v=v[1:];current=current-1 if current>0 else -1
                    selected=selected-1 if selected>0 else -1
                    edges=[[i-1,j-1]for i,j in edges if i and j]
                    if not v or v[0][0]==v[-1][0]:return
            if v[-1][0]>770:
                if not all(any(t==k and v[i][0]<u for i,t in edges)
                           for k,(u,*_)in enumerate(v)if u>770):
                    v=[p for p in v if p[0]<=770];edges=[[i,j]for i,j in edges if max(i,j)<len(v)]
                    if not v or v[0][0]==v[-1][0]:return
                    if current>=len(v):current=-1
                    if selected>=len(v):selected=-1
        if same:
            if not _pan_drawer(m,v,focus,owner):return
        else:
            crisp={i for i,p in enumerate(v)if p[3]>=84 and p[4]>=74}
            if len(crisp)<3:
                # After a choice, stale alternatives can go completely
                # dark. Keep only their positions, never guess the name.
                if (len(crisp)!=2 or current not in crisp or min(p[3] for p in v)<86 or
                    not any(i in crisp and j in crisp and v[i][0]!=v[j][0]for i,j in edges)):return
            strong=sum(i in crisp and j in crisp and v[i][0]!=v[j][0]for i,j in edges)
            if strong<2:
                if (strong!=1 or current not in crisp or min(p[3]for p in v)<87 or
                    sum(v[i][0]!=v[j][0]for i,j in edges)<3):return
    points=[];unclear=[]
    for j,(px,py,k,icon,label)in enumerate(v):
        if label<55 or not k:unclear.append(j)
        typ='未知' if j in unclear else NAMES[k]
        points.append(dict(col=round((px-v[0][0])/287.5),row=round((py-95)/40),
            x=round((px-17)/820 if covered else px*sx*s/w,6),y=round((py*sy+ty)/480,6),type=typ,current=j==current))
    if len(points)-len(unclear)<2:return
    if current in unclear:current=-1
    if current<0:
        for p in points:p['current']=False
    meter=_pan_meter(im if covered else src,r,pose)
    mind=dict(Meter=meter,Prices=[],Selected=selected,Unclear=unclear,UiMode=820 if covered else 1020 if wide else 1080,Changed=bool(changed))
    note=ZONES[floor]+'  ·  '+str(len(points))+' 格  ·  '+str(len(edges))+' 条线'
    if current<0:note+='  ·  需定位'
    value=dict(ok=True,auto=True,floor=floor,template='sarkaz',nodes=points,edges=edges,
               MindMap=mind,message=note,source='窗口识别')
    if _map(value,floor):return value


def _frame_box(src):
    """Find a centered, capped 16:9 viewport inside a framed input.
    Reject one-sided crops and arbitrary resizes, with no desktop capture.
    """
    h,w=src.shape[:2]
    if h<410 or w<720 or not 1.38<w/h<2.28:return
    eye=src[h//6:-h//6:max(1,h//96)]
    n=max(5,w//160);limit=w//6
    bars=eye[:,:n],eye[:,-n:]
    tones=[np.median(strip,axis=(0,1)) for strip in bars]
    if (max(abs(tones[0]-tones[1]))>6 or max(max(v)for v in tones)>82
        or any((np.abs(strip-avg).max(2)>9).mean()>.08 for strip,avg in zip(bars,tones))):return
    def edge(a,tone):
        d=np.max(np.abs(a.astype(np.int16)-np.rint(tone).astype(np.int16)),axis=2)
        first=int(np.argmax((d>9).mean(0)>.28))
        if first<n+2 or first>limit-4:return 0,0
        lo=max(n,first-3);hi=first+4
        diff=cv.absdiff(a[:,lo:hi],a[:,lo-1:hi-1])
        sharp=np.minimum(diff.max(axis=2),40).mean(0)
        i=int(sharp.argmax())
        return lo+i,float(sharp[i])
    l,u=edge(eye[:,:limit],tones[0])
    r,v=edge(eye[:,::-1][:,:limit],tones[1])
    fuzz=max(3,round(w*.003))
    if min(l,r)<n or abs(l-r)>fuzz or min(u,v)<2 or max(u,v)<3.6:return
    side=l if u>=v else r
    width=w-2*side
    if width<660:return
    band=cv.cvtColor(src[:,w//9:-w//9:max(2,w//360)],cv.COLOR_BGR2GRAY)
    pad=max(5,h//120);maxcap=round(h*.135)
    def seam(top,bottom):
        strip=band[top-1:bottom]
        values=np.minimum(cv.absdiff(strip[1:],strip[:-1]),48).mean(1)
        i=int(values.argmax())
        return top+i,float(values[i])
    # Use only boundaries that fit *both* the observed margins and shape.
    # A bright HUD rule inside the game must not become a new window top.
    expected=round(width*9/16)
    if expected>h-2*pad or expected<370:return
    bottom,b=seam(max(h-maxcap,expected+pad),h-pad+1)
    radius=max(4,round(expected*.009))
    guess=bottom-expected
    lo=max(pad,guess-radius);hi=min(maxcap,guess+radius)+1
    if lo>=hi or b<5:return
    top,t=seam(lo,hi)
    if t<3.5 or bottom-top<370 or abs(width/(bottom-top)-16/9)>.020:return
    return side,top,w-side,bottom

def _stream_box(src):
    """A complete, bright inner rim, never a guessed crop around map text."""
    h,w=src.shape[:2]
    if (w<900 or h<510 or w>4096 or h>2304 or not 1.53<w/h<2.32):return

    def pairs(view):
        height,width=view.shape[:2]
        # Opposite edges change in opposite directions at the inner rim.
        # Several independent lines must agree, even on busy livestreams.
        gray=cv.cvtColor(view[height*3//10:height*7//10:max(1,height//60)],cv.COLOR_BGR2GRAY)
        step=np.diff(gray.astype(np.int16),axis=1)
        def peaks(sign,left,right):
            changes=sign*step
            support=(changes>22).mean(0)
            candidates=np.flatnonzero(support[left-1:right-1]>=.64)+left
            if not len(candidates):return []
            scores=np.clip(changes[:,candidates-1],0,145).mean(0)
            out=[]
            for j in np.argsort(-scores):
                x=int(candidates[j])
                if all(abs(x-q[0])>4 for q in out):out.append((x,float(scores[j])))
                if len(out)==5:break
            return out
        a=peaks(-1,7,int(width*.39))
        if not a:return []
        b=peaks(1,int(width*.61),width-7)
        return [(lo,hi,p+q)for lo,p in a for hi,q in b if .61*width<=hi-lo<=.94*width]

    sides=pairs(src)
    if not sides:return
    ends=pairs(src.transpose(1,0,2))
    choices=[]
    for x,u,sx in sides:
        for y,v,sy in ends:
            ratio=(u-x)/(v-y)
            if u-x<720 or v-y<406 or abs(ratio-16/9)>.022:continue
            score=sx+sy-700*abs(ratio-16/9)
            choices.append((score,(x,y,u,v)))
    choices.sort(reverse=True)
    if not choices:
        # The side edges of a window can be clear against the desktop
        # while the top and bottom meet a dark title bar. Require paired
        # horizontal intensity steps between it and the original game.
        for x,u,sx in sides:
            if sx<125 or not .82*w<u-x<.94*w:continue
            band=src[:,x+(u-x)//5:u-(u-x)//5:max(1,w//80)]
            m=cv.cvtColor(band,cv.COLOR_BGR2GRAY).astype(np.int16)
            height=round((u-x)*9/16)
            if height>=h-16 or height<.79*h:continue
            y=np.arange(6,h-height-5);v=y+height
            def step(edge,sign):
                outer=m[edge-3*sign-1];inner=m[edge+sign]
                return (((outer-inner)>6)&(outer<83)&(inner<46)).mean(1)
            score=np.minimum(step(y,1),step(v,-1))
            if score.size and score.max()>.68:
                best=int(np.argmax(score));y0=int(y[best]);v0=int(v[best])
                if np.max(np.abs(y[score>.66]-y0),initial=0)<=5:
                    choices.append((sx,(x,y0,u,v0)))
        if len(choices)!=1:return
    if any(score>=choices[0][0]-22 and max(abs(x-y) for x,y in zip(box,choices[0][1]))>6
           for score,box in choices[1:]):return
    return choices[0][1]

def _stream_story(src,r,scan):
    box=_stream_box(src)
    if box is None:return
    value=_stream_regular(src,r,scan,box)
    if value:return value
    return _stream_detail(src,r,scan,box)

def _stream_regular(src,r,scan,box):
    x,y,u,v=box
    view=src[y:v,x:u]
    gray=cv.cvtColor(cv.resize(view,(854,480),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    # Open collectibles cover the lower roads. Check the tab itself:
    # a light vertical edge and a missing filled tile survive the fade.
    if ((gray[432:468,73:101]>120).sum(0).max()>=23 or
        np.median(gray[432:469,91:126])<43):return
    value=_frame_story(src,r,scan,box)
    if not value:return
    nodes=value.get('nodes')or[]
    data=value.get('MindMap')or{}
    if (len(nodes)<3 or data.get('Changed')
        or len({p['col']for p in nodes})<2
        or not any(nodes[i]['col']!=nodes[j]['col']for i,j in value.get('edges',[]))):return
    return value

def _native_shoulder(src,result,r):
    # A complete rightmost sequence can have verified icons, roads and
    # leading nameplates even though the trailing text is off screen.
    from sarkaz import levels,ZONES
    from layout import layout
    if (src.ndim!=3 or src.shape[2]!=3 or src.shape[0]<370 or src.shape[1]<660
        or src.shape[0]*src.shape[1]>26000000):return result
    data=result.get('MindMap')or{}
    nodes=result.get('nodes')or[]
    if data.get('UiMode')==820 and len(nodes)>=2:
        h,w=src.shape[:2]
        if abs(w/h-16/9)<=.004:
            # A collection list leaves the old map visible in the
            # background. Verify the opened tab, not the background grid.
            tile=levels(cv.resize(src[round(h*.9):round(h*.975),round(w*73/854):round(w*126/854)],(53,36),interpolation=cv.INTER_AREA))
            if ((tile[:,:28]>144).sum(0).max()>=33 and np.median(tile[:,18:])<36
                and (tile[:,20:]>128).mean()<.2):
                return dict(ok=False,message='收藏品列表遮住地图，请先收起',template='sarkaz',MindMap=None)
    if (not result.get('auto')or data.get('UiMode')!=820 or len(nodes)<4
        or data.get('Selected',-1)!=-1 or data.get('Changed')or data.get('Prices')
        or data.get('Unclear')or any(n.get('current')for n in nodes)):return result
    h,w=src.shape[:2]
    if abs(w/h-16/9)>.004:return result
    bounds=[round(n['x']*820+17)for n in nodes]
    if not 494<=max(bounds)<=540:return result
    im=layout(cv.resize(src,(854,480),interpolation=cv.INTER_AREA),820);m=levels(im)
    zone,q=r.zone(m)
    if (not zone or zone!=result.get('floor')or q<80 or min(r.fields(m))<68 or r.pop(m)):return result
    raw=r.places(m,r.peeks(m))
    pt={(x,y)for x,y,k,i,t in raw if i>=73 and t>=68}
    if any((x,round(n['y']*480))not in pt for x,n in zip(bounds,nodes)):return result
    if not any(786<=p[0]<=821 for p in raw):return result
    edges,vertical,at,prices=r.graph(im,m,raw)
    if prices or at>=0:return result
    updated=dict(result,nodes=[dict(n)for n in nodes],edges=list(result['edges']),MindMap=dict(data))
    _frame_extend(im,m,r,raw,updated)
    if len(updated['nodes'])<=len(nodes)or updated['nodes'][:len(nodes)]!=nodes:return result
    # Require corroboration from the native edge vote for every new
    # crossing. Preserve every pre-existing node, resource and link.
    seen={((raw[i][0],raw[i][1]),(raw[j][0],raw[j][1]))for i,j in edges}
    xy=[(round(n['x']*820+17),round(n['y']*480))for n in updated['nodes']]
    for i,j in updated['edges'][len(result['edges']):]:
        if xy[i][0]!=xy[j][0] and (xy[i],xy[j])not in seen:return result
    if not _map(updated,zone):return result
    updated['message']=ZONES[zone]+'  ·  '+str(len(xy))+' 格  ·  '+str(len(updated['edges']))+' 条线  ·  需定位'
    return updated

def _single_stroke(gray,x,y,u,v):
    # Verify one continuous bright arm to a selected tile, between the
    # end arrows. The isthmus must contain only one narrow, smooth stroke.
    if abs(y-v)>80 or not 282<=u-x<=294:return False
    base=min(y,v)-21
    gap=gray[base:max(y,v)+22,x+95:u-93]
    if gap.shape[1]<94:return False
    _,lab=cv.connectedComponents((gap>=150).astype(np.uint8))
    for k in np.unique(lab[y-base-17:y-base+18,0]):
        if not k:continue
        mask=lab==k;size=mask.sum(axis=0)
        if size.min()<2 or size.max()>9:continue
        lo=mask.argmax(axis=0);hi=len(mask)-1-mask[::-1].argmax(axis=0)
        if not np.array_equal(size,hi-lo+1):continue
        mid=base+(lo+hi)*.5
        if max(abs(mid[0]-y),abs(mid[-1]-v))>18:continue
        if abs(mid[len(mid)//2]-.5*(y+v))>15:continue
        step=np.diff(mid)*(-1 if v<y else 1)
        if step.min()>=-1 and step.max()<=3 and np.ptp(mid)<=abs(y-v)+8:return True
    return False

def _wide_neighbor(src,result,r):
    # On wide screens the detail pane sometimes dims the merchant.
    # Do not extrapolate from column count or from the repeated drawer icon.
    from sarkaz import levels,score,half,NAMES,ZONES
    if not result:return result
    meta=result.get('MindMap')or{};v=result.get('nodes')or[]
    if (meta.get('UiMode')!=1020 or meta.get('Changed')or meta.get('Prices')
        or meta.get('Unclear')or meta.get('Selected',-1)<0 or len(v)<4):return result
    pose=_pan_pose(src,r)
    if not pose or not pose[-1]:return result
    h,w=src.shape[:2];s=h/480
    floor,sx,sy,ty=pose[:4]
    if floor!=result['floor']:return result
    mat=np.float32([[s*sx,0,s*.5*sx-.5],[0,s*sy,s*(ty+.5*sy)-.5]])
    im=cv.warpAffine(src,mat,(round(w/(s*sx)),480),flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
    m=levels(im)
    raw=[(round(p['x']*w/(s*sx)),round((p['y']*480-ty)/sy)) for p in v]
    if meta['Selected']>=len(raw) or any(x<8 or x>=m.shape[1] or not 40<=y<=440 for x,y in raw):return result
    at=_pan_here(im,raw)
    if at<0 or not v[at]['current']:return result
    # Restore a confirmed *marker* only. No amount, no paid traversal
    # and no new vertical line inferred from a screenshot.
    tolls=[]
    for i,(x,y) in enumerate(raw):
        u,b=raw[at]
        if x!=u or abs(b-y)!=80 or not any({i,at}==set(e)for e in result['edges']):continue
        if x+72>=m.shape[1] or y<12 or y+16>=m.shape[0]:continue
        if r.vertical(m,x,min(b,y))!=2 or r.test(m[y-12:y+16,x+17:x+72],'price')<.76:continue
        tile=levels(src[round((ty+sy*(y-12))*s):round((ty+sy*(y+16))*s),
                        round((x+17)*sx*s):round((x+72)*sx*s)])
        conf,cx,cy=_pan_anchor(tile,r.bank['price'][0],0,0,tile.shape[1],tile.shape[0],sx*s,sy*s)
        if conf>=.76 and abs(cy-.5*tile.shape[0])<=3:tolls.append(i)
    if tolls:result=dict(result,MindMap=dict(meta,Prices=tolls))
    end=max(p[0]for p in raw)
    if raw[meta['Selected']][0]!=end or not 300<=end<=460:return result
    origins=[i for i,a in enumerate(raw)if a[0]==end]
    if [raw[i][1]for i in origins]!=[135,215,295]:return result
    x=end+288;y=215
    if x+75>=m.shape[1]:return result
    title=m[y+19:y+39,x-72:x-18]
    ranks=sorted(((max(score(title,q)for q in bank),k)for k,bank in r.tags.items()),reverse=True)
    if ranks[0][1]!=5 or ranks[0][0]<.94 or ranks[0][0]-ranks[1][0]<.13:return result
    icon=half(m[y-20:y+20,x-24:x+24])
    for part,limit in ((7,.88),(10,.78)):
        votes={}
        for k,b in r.tokens:
            votes[k]=max(votes.get(k,0.),score(icon[:,:part+3],b[:,:part]))
        if votes.get(5,0.)<limit or votes[5]-max(a for k,a in votes.items()if k!=5)<.17:return result
    if not all(_single_stroke(m,end,raw[j][1],x,y)for j in origins):return result
    node=dict(col=v[-1]['col']+1,row=(y-95)//40,type=NAMES[5],current=False,
              x=round(x*sx*s/w,6),y=round((y*sy+ty)/480,6))
    out=dict(result,nodes=v+[node],edges=result['edges']+[[j,len(v)]for j in origins])
    out['message']=ZONES[floor]+'  ·  '+str(len(out['nodes']))+' 格  ·  '+str(len(out['edges']))+' 条线'
    return out if _map(out,floor)else result

def _fan_strokes(im,m,x,u):
    """Extra evidence where a near edge or a partial plate needs all three arms.
    Follow the dim approach and the middle track densely, in addition to
    Reader.horizontal. The bottom arm has a separate continuous white trace.
    """
    cols=np.arange(x+86,u-96)
    span=(cols-x-66.5)/(u-x-133)
    # In this fan the outer road ends above the centre of the merchant.
    arc=(135+67/(1+np.exp(-10.6*(span-.5)))).round().astype(np.int32)
    ys=np.stack([arc,np.full_like(arc,215)])[:,None,:]+np.arange(-8,9)[None,:,None]
    field=im[:,x+86:u-96].max(2).astype(np.int16)
    j=cols-cols[0]
    bar=field[ys,j]
    relief=bar-np.maximum(field[ys-6,j],field[ys+6,j])
    ink=((bar>48)&(relief>20)).any(axis=1)
    for line in ink:
        if line.mean()<.88 or np.diff(np.flatnonzero(np.r_[True,line,True])).max()>4:return False
    return _single_stroke(m,x,295,u,215)


def _dim_slot(im,m,r,x,y):
    """Only locate a dim slot. Never name it from fragments under subtitles."""
    from sarkaz import score
    gray=m[y-14:y+14,x-19:x+19]
    patch=im[y-14:y+14,x-19:x+19]
    # Use neutral pixels in this plate only. No inpainting or old frames.
    keep=np.ptp(patch,axis=2)<=18
    if (not .18<=keep.mean()<=.80 or
        min(part.sum() for part in (keep[:14],keep[14:],keep[:,:19],keep[:,19:]))<64):return
    values=gray[keep]
    if values.std()<20 or np.median(values)>148:return
    votes={}
    for k,symbol in r.tokens:
        t=cv.resize(symbol,(38,28),interpolation=cv.INTER_LINEAR)[keep]
        votes[k]=max(votes.get(k,0.),score(values[None],t[None]))
    best=sorted(votes.values(),reverse=True)
    if len(best)<2 or best[0]<.84 or best[0]-best[1]<.20:return
    # Check the two real side marks as well. They must flank this centre.
    for dx in (-64,46):
        if m[y-10:y+11,x+dx:x+dx+16].std()<17:return
        stripe=np.median(m[y-2:y+3,x+dx-7:x+dx+24],axis=0)
        mid=np.median(stripe[11:20])
        if mid<90 or mid-max(np.median(stripe[:5]),np.median(stripe[-5:]))<28:return
    return round(best[0]*100)


def _merchant_panel(m,r,pick,p):
    """A separate merchant icon in the drawer can corroborate a damaged label.
    Never use this alone as a selection, a shop entry or a purchase.
    """
    from sarkaz import score
    x,y,k,ic,tag=p
    if k!=5 or ic<82 or tag<72 or y!=215 or not 360<=x<500:return False
    if max(score(m[y-13:y+14,x-99:x-56],q)for q in pick.w[:3])<.87:return False
    badge=m[y+19:y+39,x-71:x-15]
    if tag/100-max(score(badge,a)for j,b in r.tags.items()if j!=5 for a in b)<.03:return False
    panel=cv.resize(m[105:157,572:638],None,fx=.375,fy=.375,interpolation=cv.INTER_AREA)
    choices=[(score(panel,a),j)for j,a in r.tokens]
    top,kind=max(choices)
    return kind==5 and top>=.81 and top-max(s for s,j in choices if j!=kind)>=.18


def _inner_map(img,r,owner,box,wide=False):
    """Recover a qualified game viewport, not another screenshot of a guessed HUD.
    Never use estimated scale to read money, capacity or idea digits.
    """
    from layout import layout
    from sarkaz import levels,ZONES,NAMES,half
    h,w=img.shape[:2]
    left,top,right,bottom=box
    view=img[top:bottom,left:right]
    crop=cv.resize(view,(854,480),interpolation=cv.INTER_AREA)
    gray=levels(crop)
    tray=np.median(gray[432:469,91:126])
    seam=(gray[432:468,73:101]>120).sum(0).max()
    clipped=terminal=entry=covered_back=False
    if wide:
        pos=_pan_pose(view,r)
        if not pos or not pos[-1] or seam>=29 or tray<46:return
        floor,sx,sy,ty=pos[:4]
        width=round(view.shape[1]*480/view.shape[0])
        s=view.shape[0]/480
        mat=np.float32([[s*sx,0,s*.5*sx-.5],[0,s*sy,s*(ty+.5*sy)-.5]])
        im=cv.warpAffine(view,mat,(round(width/sx),480),flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
        m=levels(im); mode=3020
    else:
        if tray<55 or seam>=32:return
        im=layout(crop,820);m=levels(im)
        floor,q=r.zone(m)
        team,back,idea=r.fields(m)
        if (not floor or q<72 or idea<78 or team<62):
            # In a clipped stream a smaller HUD can align at the bottom
            # while the board itself retains its normal column spacing.
            # Require two bottom controls and both parts of the floor name.
            d,x,y=_pan_anchor(m,r.bank['idea'][0],590,412,652,470,.92,.92)
            if d<.88 or abs(y-443)>3 or seam>=23:return
            t,u,v=_pan_anchor(m,r.bank['hud'][0][:,:32],702,410,817,480,1.82,1.82)
            if t<.82 or abs(u-x-137)>3 or abs(v-y-7)>2:return
            parts=[]
            for sl,l,hx in ((slice(None,19),390,423),(slice(19,None),405,484)):
                order=sorted(((*_pan_anchor(m,b[:,sl],l,0,hx,26,.92,.92),i)
                              for i,b in r.zones.items()),reverse=True)
                score,cx,cy,i=order[0]
                if score-order[1][0]<.095:return
                parts.append(order[0])
            (s1,x1,y1,floor),(s2,x2,y2,other)=parts
            if (floor!=other or not 1<=floor<=5 or s1<.81 or s2<.58 or
                abs(y1-y2)>2 or abs(y1-11)>3 or abs(x2-x1-38)>2):return
            clipped=True
            bottom=top+round((bottom-top)*y/449)
            im=layout(cv.resize(img[top:bottom,left:right],(854,480),interpolation=cv.INTER_AREA),820)
            m=levels(im)
        elif back<58:
            if seam>=23 or q<77 or min(team,idea)<81:return
            terminal=floor in (6,7,8)
            entry=not terminal
        elif seam>=23:
            if q<73 or idea<72 or team<62 or tray<72:return
            if back<72:
                # Moving comments can cover part of Back. Both halves
                # must align with each other and the header, and both
                # footer controls must remain independently legible.
                if (back<65 or min(idea,team)<88 or tray<78):return
                stamp=r.bank['back'][0];mid=stamp.shape[1]//2
                roi=half(m[1:45,7:87])
                for dx,tpl in ((0,stamp[:,:mid]),(mid,stamp[:,mid:])):
                    _,strength,_,(tx,ty0)=cv.minMaxLoc(cv.matchTemplate(roi,tpl,cv.TM_CCOEFF_NORMED))
                    if strength<.74 or abs(tx-dx-3)>1 or abs(ty0-2)>1:return
                covered_back=True
        mode=2900 if clipped else 2820
    if r.pop(m) or r.changed(m)>=56:return
    center=m.shape[1]//2
    if r.test(half(m[176:242,center-36:center+34]),'key')>=.48:return
    raw=r.places(m,r.peeks(m))
    framed=(not wide and not clipped and not terminal and not entry and not covered_back
            and seam>=23 and q>=73 and min(idea,team)>=88)
    fragment=False
    if framed and len(raw)==3 and [t[1]for t in raw]==[215,295,215]:
        x=raw[0][0]
        if (x==raw[1][0] and x>=76 and 282<=raw[2][0]-x<=294 and raw[2][2]==5
            and min(min(t[3:])for t in raw)>=81):
            measured=_dim_slot(im,m,r,x,135)
            if measured:
                raw.insert(0,[x,135,0,measured,0])
                fragment=True
    if len(raw)<(2 if terminal else 4) or len(raw)>16:return
    cols=sorted({p[0]for p in raw})
    if (len(cols)<2 or any(not 282<=b-a<=294 for a,b in zip(cols,cols[1:]))
        or any(a<32 or a+35>=m.shape[1] for a in cols)):return
    if wide and len(cols)<3:return
    if clipped:
        # The header can mask the top half of a tile. Position only:
        # require two agreeing icon crops AND connected road evidence.
        for x in cols:
            ys=[p[1]for p in raw if p[0]==x]
            if ys not in ([175,255,335],[95,175,255,335]):continue
            v=[_pan_icon(r,m,x,95,j)for j in (7,10)]
            if (all(len(a)>1 and a[0][0]>=88 and a[0][0]-a[1][0]>=20 for a in v)
                and v[0][0][1]==v[1][0][1]):
                if len(ys)==3:raw.append([x,95,0,90,0])
                else:
                    for cell in raw:
                        if (cell[0]==x and cell[1]==95 and cell[4]<40
                            and cell[2]==v[0][0][1]):cell[2:]=[0,90,0]
        raw.sort()
    for x in cols:
        yy=[p[1]for p in raw if p[0]==x]
        if not 1<=len(yy)<=4 or yy!=[255-40*len(yy)+80*i for i in range(len(yy))]:return
    focus=owner.pick.outline(m,dict(nodes=raw))
    fan=(framed and len(cols)==2 and [p[1]for p in raw]==[135,215,295,215]
         and raw[2][0]==raw[0][0] and raw[3][2]==5)
    moving=(fan and len(focus)==1 and focus[0][0]==3 and min(focus[0][1:])>=87
            and 500<=cols[1]<=540 and min(raw[3][3:])>=90)
    if focus:
        if (len(focus)!=1 or min(focus[0][1:])<65 or max(focus[0][1:])<88
            or raw[focus[0][0]][2]!=5 or not (moving or 360<=raw[focus[0][0]][0]<500)):return
    edges,vertical,at,cost=r.graph(im,m,raw)
    if (entry or terminal) and (cost or at>=0 or focus):return
    if focus and (at<0 or not cost or focus[0][0]==at):return
    if not wide and (clipped or seam>=23) and (not cost or at<0):return
    if wide and cost:return
    if covered_back:
        if (at<0 or len(cost)!=1 or len(cols)<2 or
            r.vertical(m,raw[at][0],min(raw[at][1],raw[cost[0]][1]))!=2):return
    if cost:original=_price_bank(img[top:bottom,left:right],m,r,820,False)
    for i in cost:
        if i==at or at<0:return
        x,y=raw[i][:2]
        if (raw[at][0]!=x or abs(raw[at][1]-y)!=80 or
            r.test(m[y-12:y+16,x+17:x+72],'price')<.83 or
            original.test(m[y-12:y+16,x+17:x+72],'price')<.82 or
            not any({i,at}=={a,b} for a,b in edges)):return
    points=[(p[0],p[1])for p in raw]
    _frame_roads(im,points,edges)
    panel=False
    if fan and (fragment or moving or (not focus and [2,3]not in edges)):
        if (at!=1 or cost!=[2] or [0,3]not in edges or [1,3]not in edges
            or not _fan_strokes(im,m,cols[0],cols[1])):return
        if moving:
            if fragment or [2,3]not in edges or r.vertical(m,cols[0],215)!=2:return
        else:
            if not _merchant_panel(m,r,owner.pick,raw[3]):return
            panel=True
            if [2,3]not in edges:edges.append([2,3])
    if fragment and not panel:return
    if focus and len(cols)==2 and len(raw)==4 and focus[0][0]==3:
        # A price mask on the origin can move the visible mouth outward.
        # Keep the arm only if the complete white stroke reaches the shop.
        if ([p[1]for p in raw]==[135,215,295,215]and at==1 and cost==[2]
            and [2,3]not in edges and [1,3]in edges and [0,3]in edges
            and _single_stroke(m,cols[0],295,cols[1],215)):edges.append([2,3])
    touched={i for e in edges if raw[e[0]][0]!=raw[e[1]][0]for i in e}
    if len(touched)!=len(raw):return
    if any(not any(raw[i][0]==x and raw[j][0]==u for i,j in edges)
           for x,u in zip(cols,cols[1:])):return
    if terminal:
        if len(raw)!=2 or raw[-1][2]!=14 or len(edges)!=1:return
        x,y=points[-1]
        b,g,red=np.median(im[y-20:y+25,x-35:x+35],axis=(0,1))
        if red<max(b,g)+30:return
    unclear=[];nodes=[]
    for j,(px,py,k,ic,tag)in enumerate(raw):
        icon=_pan_icon(r,m,px,py,0)
        if len(icon)<2 or ic<70:return
        val,kind=icon[0]
        if px<69:
            if not wide or ic<87 or val<88 or val-icon[1][0]<15:return
            # 'OPS.' alone is shared by both kinds of combat. Do not
            # classify a clipped caption unless the icon and red bar agree.
            b,g,red=np.median(im[py+22:py+34,px:px+60],axis=(0,1))
            low=_pan_icon(r,m,px,py,7)
            k=2 if (kind==2 and red>max(g,b)+32 and low and low[0][1]==2
                and low[0][0]>=89 and (m[py+19:py+39,px: px+57]>165).sum()>45)else 0
        elif tag<45:
            if k and (ic<83 or val<79):return
            k=0
        elif ((tag<78 and not (panel and j==3)) or val<70 or k!=kind or val-icon[1][0]<9
              or m[py-15:py+15,px-13:px+13].std()<20):return
        elif ic<81 and (tag<94 or k in (1,2,14)):return
        if not k:unclear.append(j)
        xx=px*sx/width if wide else (px-17)/820
        yy=(py*sy+ty)/480 if wide else py/480
        nodes.append(dict(col=cols.index(px),row=(py-95)//40,type=NAMES[k]if k else '未知',
                         x=round((left+xx*(right-left))/w,6),y=round((top+yy*(bottom-top))/h,6),
                         current=j==at))
    if (len(nodes)-len(unclear)<(2 if terminal else 3) or at in unclear or any(i in unclear for i in cost)
        or not any(i not in unclear and j not in unclear and raw[i][0]!=raw[j][0]for i,j in edges)):return
    data=dict(Meter=dict(Ideas=None,Weight=None,Capacity=None),Prices=cost,
              Selected=focus[0][0]if focus else -1,Unclear=unclear,UiMode=mode,Changed=False)
    note=ZONES[floor]+'  ·  '+str(len(nodes))+' 格  ·  '+str(len(edges))+' 条线'
    if at<0:note+='  ·  需定位'
    out=dict(ok=True,auto=True,floor=floor,template='sarkaz',nodes=nodes,edges=edges,
             MindMap=data,message=note,source='窗口识别')
    if _map(out,floor):return out

def _stream_detail(src,r,scan,box):
    owner=getattr(scan,'__self__',None)
    if not hasattr(owner,'pick'):return
    x,y,u,v=box
    # A widescreen client may be embedded in a 16:9 streaming canvas.
    # Measure both inner black rails. Never squeeze the viewport to fit.
    band=src[y:v,x+12:u-12:max(1,(u-x)//128)]
    ink=(cv.cvtColor(band,cv.COLOR_BGR2GRAY)>13).mean(1)
    active=np.flatnonzero(ink[2:-2]>.18)+2
    if len(active)<380:return
    a,b=int(active[0]),int(active[-1])+1
    if (a>=30 and len(ink)-b>=30 and abs(a+b-len(ink))<=6 and
        2.04<=(u-x)/(b-a)<=2.42 and min(ink[a:a+4])>.34 and min(ink[b-4:b])>.34):
        return _inner_map(src,r,owner,(x,y+a,u,y+b),True)
    if a<8 and b>len(ink)-8:return _inner_map(src,r,owner,box)

def _frame_story(src,r,scan,rim=None):
    # Only a previously failed map can use this branch. The frame passed
    # to scan is a view of original pixels, never a synthetic HUD.
    box=rim or _frame_box(src)
    top_only=box is None
    box=box or _topcap(src)
    if not box:return
    left,top,right,bottom=box
    view=src[top:bottom,left:right]
    from layout import layout
    from sarkaz import levels
    value=scan(view)
    if not value.get('ok') or not value.get('auto'):return
    data=value.get('MindMap')or{}
    mode=data.get('UiMode')
    if mode not in (0,90,820):return
    # Native graph may infer a vertical connection solely from a price.
    # Never erase that price and preserve the uncorroborated route.
    priced=data.get('Prices')or[]
    if priced and (rim is None or mode!=820):return
    im=layout(cv.resize(view,(854,480),interpolation=cv.INTER_AREA),mode)
    m=levels(im)
    floor,quality=r.zone(m)
    if not floor or floor!=value.get('floor') or quality<70 or min(r.fields(m))<54:return
    if rim is not None:
        if quality<76 or min(r.fields(m))<62 or np.count_nonzero(m[409:,570:675]>180)<30:return
    elif (np.count_nonzero(m[:44,:75]>180)<58 or np.count_nonzero(m[409:,570:675]>180)<32):
        if (min(r.fields(m))<62 or quality<78 or np.count_nonzero(m[72:380,200:720]>180)<3500
            or np.count_nonzero(m[:44,:75]>180)+np.count_nonzero(m[409:,570:675]>180)<56):return
    cap_view=view if top_only and mode==820 else None
    if priced:
        # Conserve the paid destination and endpoint or reject the crop.
        # A relabelled node must never turn an observed charge into a free move.
        order=tuple((n['x'],n['y'])for n in value['nodes'])
        at=[j for j,n in enumerate(value['nodes'])if n.get('current')]
        if len(at)!=1 or len(priced)>2:return
        for j in priced:
            if not 0<=j<len(order) or j==at[0]:return
            x,y=order[j];u,v=order[at[0]]
            if abs(x-u)>.01 or abs(abs(v-y)*480-80)>3:return
            a,b=round(17+820*x),round(480*y)
            if not (25<a<763 and 32<b<411) or r.test(m[b-12:b+16,a+17:a+72],'price')<.82:return
    if not _frame_clean(value,im,m,mode,r,cap_view):return
    if priced:
        if order!=tuple((n['x'],n['y'])for n in value['nodes']):return
        if any(not any(set(e)=={j,at[0]}for e in value['edges'])for j in priced):return
    nodes=value.get('nodes',[])
    if mode==820:
        unclear=set(data.get('Unclear')or [])
        for i,n in enumerate(nodes):
            if n.get('type')not in ('作战','紧急作战'):continue
            n['type']='未知' if i in unclear else _frame_fight(r,m,n,rim is not None)
            if n['type']=='未知':unclear.add(i)
        data['Unclear']=sorted(unclear)
    if not _map(value,floor):
        # The native single-stop side area has no supporting roads.
        # Demand an independently visible focus plus the unambiguous glyph.
        if (floor not in (6,7,8) or len(nodes)!=1 or data.get('Unclear')
            or value.get('edges') or data.get('Selected')!=0
            or not nodes[0].get('type') or nodes[0]['type']=='未知'):return
    h,w=src.shape[:2]
    for n in nodes:
        n['x']=round((left+n['x']*(right-left))/w,6)
        n['y']=round((top+n['y']*(bottom-top))/h,6)
    # These are scaled hit points, never a license to infer a charge.
    meter=data.get('Meter')or{}
    if (mode==820 and meter.get('Weight')is None and meter.get('Capacity')is None
        and meter.get('Ideas')is not None and len(nodes)>=2):
        pair=_frame_load(im,r)
        if pair:meter['Weight'],meter['Capacity']=pair
    data['UiMode']=2000+mode
    return _guard_capacity(view,value,r,im)

def _frame_roads(im,points,edges):
    """Check estimates against separate, connected strokes across the open gap.
    Preserve the legacy vote on faint roads. Do not bridge two branches.
    """
    columns=sorted({x for x,y in points})
    for a,b in zip(columns,columns[1:]):
        if not 281<=b-a<=294:continue
        left=[i for i,(x,y) in enumerate(points) if x==a]
        right=[i for i,(x,y) in enumerate(points) if x==b]
        strip=im[56:374,a+76:b-76].max(2)
        def trace(threshold):
            n,labs,stats,_=cv.connectedComponentsWithStats((strip>threshold).astype(np.uint8),8)
            links=set()
            for k in range(1,n):
                x,y,w,h,area=stats[k]
                if x or w<strip.shape[1] or not 1.3*w<=area<=8*w:continue
                ly=np.where(labs[:,:4]==k)[0];ry=np.where(labs[:,-4:]==k)[0]
                if len(ly)<4 or len(ry)<4 or max(np.ptp(ly),np.ptp(ry))>13:continue
                lp=56+np.median(ly);rp=56+np.median(ry)
                u=[i for i in left if abs(lp-points[i][1])<19]
                v=[i for i in right if abs(rp-points[i][1])<19]
                if len(u)==len(v)==1:links.add((u[0],v[0]))
            return links
        same=trace(121)&trace(164)
        if not same:continue
        def crosses(i,j,p,q):
            return (points[i][1]-points[p][1])*(points[j][1]-points[q][1])<0
        if any(crosses(i,j,p,q)for i,j in same for p,q in same):continue
        # When distinct strokes account for every origin and destination,
        # two converging paths cannot validate a third jumping between them.
        if ({i for i,j in same}==set(left) and {j for i,j in same}==set(right)):
            edges[:]=[[i,j]for i,j in edges if (i not in left or j not in right or
                    (i,j) in same or abs(points[i][1]-points[j][1])<120)]
        for i,j in sorted(same):
            if [i,j]in edges:continue
            if any(crosses(i,j,p,q)for p,q in edges if p in left and q in right):continue
            edges.append([i,j])

def _topcap_red(view,rows,links):
    # A thin red stroke can lose its last bright pixel during downsampling.
    # Test the original game pixels. No closing, interpolation or gap repair.
    if (len(rows)!=5 or sorted(links)!=[[1,4],[2,4],[3,4]]
        or [n['type'] for n in rows]!=['命运所指']*4+['险路恶敌']
        or [i for i,n in enumerate(rows) if n.get('current')]!=[0]):return
    h,w=view.shape[:2];sx=w/820;sy=h/480
    x,y=rows[0]['x']*w,rows[0]['y']*h
    z,u=rows[4]['x']*w,rows[4]['y']*h
    if (not 281<=((z-x)/sx)<=294 or abs((u-y)/sy-120)>1 or
        any(abs(n['x']*w-x)>sx or abs((n['y']*h-y)/sy-80*i)>1
            for i,n in enumerate(rows[:4]))):return
    # Include both plate shoulders and reject any clipped stroke.
    l,r=round(x+63*sx),round(z-69*sx)
    t,b=round(y-14*sy),round(u-7*sy)
    if not (0<=l<r<=w and 0<=t<b<=h):return
    blue,green,red=cv.split(view[t:b,l:r].astype(np.int16))
    tint=(red-green>65)&(red-blue>46)
    # The dimmer outer tip must also be a single component. Even a tiny
    # separate fragment at a shoulder vetoes the rescue.
    for threshold in (128,164):
        mask=((red>=threshold)&tint).astype(np.uint8)
        count,lab,stats,_=cv.connectedComponentsWithStats(mask,connectivity=4)
        if count!=2:return
    k=1;a,v,n,d,_=stats[k]
    if not (0<a<a+n<r-l and 0<v<v+d<b-t):return
    if abs((l+a-x)/sx-70)>3 or abs((z-l-a-n)/sx-77)>3:return
    ink=lab[:,a:a+n]==k
    lo=ink.argmax(0);hi=len(ink)-1-ink[::-1].argmax(0)
    thick=hi-lo+1
    if (np.any(thick!=ink.sum(0)) or thick.min()<2 or thick.max()>9*sy or
        not 1.5*sy<=np.median(thick)<=5*sy):return
    mid=t+.5*(lo+hi)
    if abs(mid[0]-y)>3*sy or abs(mid[-1]-u+14*sy)>3*sy:return
    step=np.diff(mid)
    if step.min()<-1 or step.max()>4 or max(np.ptp(mid[:8]),np.ptp(mid[-8:]))>3*sy:return
    # Both shoulders must be flat, with the bend between them.
    rise=mid[-1]-mid[0]
    if (rise<=0 or mid[n//4]-mid[0]>.18*rise or mid[-1]-mid[3*n//4]>.18*rise
        or not .30*rise<mid[n//2]-mid[0]<.80*rise):return
    links.append([0,4])

def _frame_clean(value,im,m,mode,r,cap_view=None):
    from sarkaz import ZONES
    meta=value['MindMap'];old=value['nodes']
    spots=[(round(n['x']*820+17 if mode==820 else n['x']*854),round(n['y']*480))for n in old]
    raw=r.places(m,r.peeks(m))
    scores={(x,y):(k,ic,tag)for x,y,k,ic,tag in raw}
    if any(p not in scores for p in spots):return False
    sel=meta.get('Selected',-1)
    panel=0<=sel<len(spots) and 220<=spots[sel][0]<=355
    keep={}
    for x in sorted({k[0]for k in spots}):
        col=[i for i,p in enumerate(spots)if p[0]==x]
        n=len(col)
        if n>4 or [spots[i][1]for i in col]!=[255-40*n+80*j for j in range(n)]:continue
        if max(scores[spots[i]][2]for i in col)<52:continue
        # A drawer can leave text-like remnants in a darkened next lane.
        if panel and x>=485 and any((m[y+19:y+39,x+10:x+55]>160).sum()<10 for u,y in spots if u==x):continue
        for i in col:keep[i]=len(keep)
    if not keep or (sel>=0 and sel not in keep):return False
    if any(n.get('current')and i not in keep for i,n in enumerate(old)):return False
    rows=[old[i]for i in keep]
    pts=[spots[i]for i in keep]
    base=rows[0]['col']
    for n in rows:n['col']-=base
    if max(n['col']for n in rows)+1!=len({n['col']for n in rows}):return False
    links=[[keep[i],keep[j]]for i,j in value['edges']if i in keep and j in keep]
    _frame_roads(im,pts,links)
    if (cap_view is not None and len(old)==5 and sel<0 and not meta.get('Changed')
        and not {0,4}.intersection(meta.get('Unclear') or [])):
        _topcap_red(cap_view,rows,links)
    value['nodes']=rows;value['edges']=links
    meta['Selected']=keep.get(sel,-1)
    meta['Unclear']=[keep[i] for i in meta.get('Unclear',[])if i in keep]
    if mode==820:_frame_extend(im,m,r,raw,value)
    value['message']=ZONES[value['floor']]+'  ·  '+str(len(rows))+' 格  ·  '+str(len(value['edges']))+' 条线'
    if not any(n.get('current')for n in rows):value['message']+='  ·  需定位'
    return True

def _frame_fight(r,m,n,rim=False):
    # layout(...,820) adds 17 black pixels on each side. Real letters can
    # start part-way through the template. Never match against that rim.
    from sarkaz import NAMES,score
    x=round(17+820*n['x']);y=round(480*n['y'])
    cut=max(0,17-(x-68))
    if cut>16 or x+24>837 or y<20 or y+39>m.shape[0]:return '未知'
    # A translucent drawer can leave a legible word but erase the arrow.
    # Normalised correlation alone also scores almost colourless shadows.
    icon=m[y-15:y+15,x-16:x+16]
    pale=icon.std()<16
    if pale and (not rim or cut or icon.std()<9 or icon.mean()<106 or
        np.count_nonzero(m[y+19:y+39,x+2:x+65]>145)<40):return '未知'
    icons=_pan_icon(r,m,x,y,0)
    if len(icons)<2:return '未知'
    strength,k=icons[0];gap=strength-icons[1][0]
    if k not in (1,2) or strength<76 or gap<10:return '未知'
    def caption(skip):
        # Match the surviving part and its expected ending at the icon,
        # not a free-floating "OPS." displaced horizontally by one word.
        tile=m[y+19:y+39,x-68+skip:x-19]
        def match(j):return max(score(tile,p[:,skip:]) for p in r.tags[j])
        best=match(k)
        return best,best-match(3-k)
    whole,margin=caption(cut)
    if pale and (strength<90 or gap<18 or whole<.93 or margin<.15):return '未知'
    if whole<.80 or margin<.10:return '未知'
    # A shifted word can also end in OPS. Suppress the horizontal band
    # and require a better fit to these letter strokes than to the other
    # caption with the two word endings aligned (7 px apart).
    def strokes(a):
        b=a.astype(np.float32)
        return b-b.mean(axis=1,keepdims=True)
    def ink(kind,shift):
        lo=max(0,cut-shift);hi=min(43,43-shift)
        tile=strokes(m[y+19:y+39,x-68+lo+shift:x-62+hi+shift])
        return max(score(tile,strokes(p[:,lo:hi])) for p in r.tags[kind])
    if ink(k,0)-ink(3-k,7 if k==2 else -7)<.04:return '未知'
    if not cut:
        # Do not flip an unobstructed reading on a disagreement.
        if n['type']==NAMES[k]:return n['type']
        return '未知'
    if strength>=87 and gap>=16 and whole>=.90 and margin>=.16:
        tail,lead=caption(20)
        if tail>=.90 and lead>=.18:return NAMES[k]
    return '未知'

def _frame_load(im,r):
    # The white cursor can join the left edge of a turquoise number.
    # Reject intrusions into the separator, a damaged leading glyph, or
    # competing readings. The right-hand capacity is never recolored.
    from digits import signal,segments,read_number
    cut=im[434:455,480:566]
    raw=signal(cut)
    tint=cut[:,:,1].astype(np.int16)-cut[:,:,2]
    tip=(raw[:,:38]>=222)&(tint[:,:38]<65)
    if not 2<=tip.sum()<=100:return
    votes=set();counts=[]
    for gap in (96,104):
        channel=raw.copy()
        area=channel[:,:40]
        area[tint[:,:40]<gap]=int(np.median(area))
        count=0
        for lim in (135,141,147,153,159,165):
            p=segments(channel,lim,10,18)
            q=read_number(p,r.digits,True)
            if not q:continue
            txt,acc=q;votes.add(txt)
            if len(votes)!=1:return
            first=p[0][0]
            # A cursor can touch the margin but cannot explain missing ink.
            if (acc<.80 or first<10 or len(txt.split('/')[0])!=2 or
                np.max(np.nonzero(tip)[1])>first+4 or
                not 40<=p[2][0]<=43):continue
            count+=1
        counts.append(count)
    if min(counts)<3 or len(votes)!=1:return
    weight,cap=map(int,votes.pop().split('/'))
    if 1<=cap<=99 and 10<=weight<=99:return weight,cap

def _frame_extend(im,m,r,raw,value):
    # A shoulder column can be part of the moving viewport while its
    # nameplate is still clipped. Never add a guessed off-screen cell.
    from sarkaz import NAMES
    nodes=value['nodes'];meta=value['MindMap']
    if (len(nodes)<4 or meta.get('Changed') or meta.get('Unclear') or meta['Selected']>=0
        or max(n['col']for n in nodes)<1 or any(n['current']for n in nodes)):return
    pts=[(round(n['x']*820+17),round(n['y']*480))for n in nodes]
    left=min(p[0]for p in pts);right=max(p[0]for p in pts)
    margin={x for x,y,*_ in raw if 42<=x<69 and 281<=left-x<=294
            or 786<=x<=821 and 281<=x-right<=294}
    if len(margin)!=1:return
    x=next(iter(margin));lane=[v for v in raw if v[0]==x]
    n=len(lane)
    if not 2<=n<=4 or [v[1]for v in lane]!=[255-40*n+80*j for j in range(n)]:return
    fresh=[]
    for _,y,k,ic,tag in lane:
        if k not in r.tags or ic<81 or x>right and tag<87:return
        if x<left and (ic<87 or (m[y+19:y+39,x+10:x+55]>130).sum()<75):return
        if m[y-15:y+15,x-13:x+13].std()<15:return
        signs=[_pan_icon(r,m,x,y,j) for j in (0,7)]
        if any(len(s)<2 or s[0][0]<81 or s[0][0]-s[1][0]<12 for s in signs):return
        if any(s[0][1]!=k and not (k in (1,2) and s[0][1]in(1,2)) for s in signs):return
        if signs[0][0][1]!=signs[1][0][1]:return
        typ=NAMES[k]
        # The caption may have gone missing. Carry the geometry only in
        # that case; the crossed-arrow silhouette is not enough for a rank.
        if x<left and k in (1,2):typ='未知'
        fresh.append(dict(col=0 if x<left else nodes[-1]['col']+1,row=round((y-95)/40),
                          x=round((x-17)/820,6),y=round(y/480,6),type=typ,current=False))
    if all(a['type']=='未知'for a in fresh):return
    adjacent=left if x<left else right
    extra=[(x,v[1])for v in lane]
    neighbors=[i for i,p in enumerate(pts)if p[0]==adjacent]
    zone=[pts[i]for i in neighbors]+extra
    inc=[]
    _frame_roads(im,zone,inc)
    c=len(neighbors)
    if not all(any(k in pair for pair in inc)for k in range(c,len(zone))):return
    if x<left:
        ids=[i+n for i in neighbors]+list(range(n))
        for p in nodes:p['col']+=1
        nodes[:0]=fresh;meta['Unclear']=[i for i,a in enumerate(fresh)if a['type']=='未知']
        value['edges']=[[u+n,v+n]for u,v in value['edges']]
    else:
        ids=neighbors+list(range(len(nodes),len(nodes)+n))
        nodes.extend(fresh)
    for j in range(n-1):
        if _pan_dots(m,x,lane[j][1]):inc.append([c+j,c+j+1])
    value['edges'].extend([[ids[i],ids[j]]for i,j in inc])

def _narrow_view(src):
    # Distinguish a 16:10 viewport from a 16:9 panel with dark scenery.
    # Ignore the top/bottom sixth (watermark / ticker). Both physical
    # seams must coincide with the expected cut, over many scan lines.
    h,w=src.shape[:2]
    if abs(w/h-1.6)<.004:return 0,w
    if abs(w/h-16/9)>.01:return
    left=round((w-h*1.6)/2)
    right=w-left
    if left<12:return
    mid=src[h//6:5*h//6:max(1,h//92)]
    for a in (mid,mid[:,::-1]):
        edge=a[:,:left+11].max(2)
        if ((edge[:,:left-3]>13).mean()>.013 or
            (edge[:,left+3:left+10]>11).mean()<.52):return
        peak=(edge>11).mean(axis=0)
        if abs(int(np.argmax(peak>.45))-left)>3:return
    return left,right

def _narrow_story(src,r,scan):
    cuts=_narrow_view(src)
    if not cuts:return
    from sarkaz import levels,NAMES
    from digits import read_meter
    from layout import layout
    h,w=src.shape[:2];left,right=cuts
    view=src[:,left:right]
    hud=layout(cv.resize(view,(854,480),interpolation=cv.INTER_AREA),820)
    grey=levels(hud)
    f,score=r.zone(grey)
    if not f or score<70 or min(r.fields(grey))<58 or r.pop(grey):return
    if np.count_nonzero(grey[409:,570:675]>180)<32:return
    # The mid-map scales with available width. The title and resource
    # controls remain edge-anchored. Do not read them from the map warp.
    sy=(right-left)/h*9/16
    ty=(1-sy)*240+.5
    im=cv.warpAffine(hud,np.float32([[1,0,0],[0,sy,ty]]),(854,480),
                     flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
    m=levels(im)
    if r.pop(m) or np.count_nonzero(m[75:380,80:777]>180)<980:return
    raw=r.places(m,r.peeks(m))
    if len(raw)<2:return
    # Require actual glyphs at the expected pitches. No guess based on
    # aspect ratio alone, no guessed toll, no invented transition.
    strong=[i for i in raw if i[3]>=76 and i[4]>=73]
    if len(strong)<2 or len({p[1]for p in strong})<2:return
    # Recompute the route using visible line evidence alone. Price chips
    # are not route proofs at a new scale. Never mutate the live reader.
    probe=copy(r)
    probe.test=lambda a,k: -1 if k=='price' else r.test(a,k)
    graph,vertical,at,prices=probe.graph(im,m,raw)
    if prices or any(e[2]==3 for e in vertical):return
    actor=getattr(scan,'__self__',None)
    hit=actor.pick.outline(m,dict(nodes=raw,edges=graph,zone=f,hud=r.fields(grey),at=at))
    selected=hit[0][0]if len(hit)==1 and min(hit[0][1:])>=65 else -1
    panel=selected>=0 and 220<=raw[selected][0]<=355
    keep=r.visible(im,raw,graph,panel,820)
    if len(keep)<2 or at>=0 and at not in keep:return
    nodes=[];unclear=[]
    first=min(raw[k][0]for k in keep)
    for k,j in keep.items():
        x,y,key,conf,tag=raw[k]
        typ=NAMES[key]if key and conf>=65 and tag>=50 else '未知'
        item=dict(col=round((x-first)/287.5),row=round((y-95)/40),
                  x=round((x-17)/820,6),y=round(y/480,6),type=typ,current=k==at)
        if typ in ('作战','紧急作战'):item['type']=_frame_fight(r,m,item)
        if item['type']=='未知':unclear.append(j)
        nodes.append(item)
    links=[[keep[i],keep[j]]for i,j in graph if i in keep and j in keep]
    data=dict(Unclear=unclear,Selected=keep.get(selected,-1),Prices=[],UiMode=3620,
              Changed=r.changed(grey)>=60)
    out=dict(ok=True,auto=True,floor=f,template='sarkaz',nodes=nodes,edges=links,
             MindMap=data,source='窗口识别')
    if not _frame_clean(out,im,m,820,r)or not _map(out,f):return
    idea,load,cap=read_meter(hud,r.digits)
    if idea<0 or idea>99:idea=None
    if not (0<=load<=999 and 1<=cap<=999):load=cap=None
    data['Meter']=dict(Ideas=idea,Weight=load,Capacity=cap)
    for node in out['nodes']:
        node['x']=round((left+node['x']*(right-left))/w,6)
        node['y']=round((node['y']*480*sy+ty)/480,6)
    return _guard_capacity(view,out,r,hud)

def _narrow_caption(src,result,r):
    # A partially clipped prefix may still correlate with the other OPS
    # caption. Scope this review to the 820 layout at its left margin.
    # Never promote an unknown/unread result, or change the route.
    mind=result.get('MindMap')or{}
    if mind.get('UiMode')!=820 or not result.get('auto'):return result
    ids=[(i,n)for i,n in enumerate(result['nodes'])if
         n['type']in ('作战','紧急作战') and 69<=round(n['x']*820+17)<85
         and i not in mind.get('Unclear',[])]
    if not ids:return result
    from live import crop
    from sarkaz import levels,NAMES
    from layout import layout
    game=crop(src)
    if game is None:return result
    m=levels(layout(cv.resize(game,(854,480),interpolation=cv.INTER_AREA),820))
    changes={};unclear=set(mind.get('Unclear',[]))
    for i,n in ids:
        x=round(n['x']*820+17);y=round(n['y']*480)
        if not 95<=y<=335:continue
        # Preserve a reading if both the icon and existing OCR agree.
        # A conflicting silhouette alone cannot identify another fight.
        icons=_pan_icon(r,m,x,y,0)
        if len(icons)<2:continue
        best,k=icons[0]
        if k not in (1,2) or best<85 or best-icons[1][0]<14 or NAMES[k]==n['type']:continue
        typ=_frame_fight(r,m,n)
        if typ!=NAMES[k]:
            typ='未知'
            unclear.add(i)
        changes[i]=typ
    if not changes:return result
    return dict(result,MindMap=dict(mind,Unclear=sorted(unclear)),
                nodes=[dict(n,type=changes[i]) if i in changes else n
                       for i,n in enumerate(result['nodes'])])

def _topcap(src):
    # Top window chrome with a flush bottom. Both narrow dark rails must
    # have a sustained vertical seam. The header must also have a clear
    # baseline at the independently predicted 16:9 game boundary.
    h,w=src.shape[:2]
    if h<410 or not 1.64<w/h<1.94:return
    lo=max(8,w//100);hi=int(.063*w)
    band=src[h//5:-h//5:max(1,h//100)]
    def rail(a):
        v=a[:,:hi+1]
        energy=np.minimum(cv.absdiff(v[:,lo:hi],v[:,lo-1:hi-1]).max(2),45).mean(0)
        offset=int(energy.argmax())+lo
        ink=v[:,:offset-3].max(2)
        if energy[offset-lo]<3.1 or (ink>12).mean()>.008:return None
        return offset
    l=rail(band);r=rail(band[:,::-1])
    if l is None or r is None or abs(l-r)>max(3,round(.002*w)):return
    width=w-l-r;top=h-round(width*9/16)
    if not .025*h<=top<=.104*h or width<660:return
    radius=max(3,round(.006*h))
    m=cv.cvtColor(src[:top+radius+1],cv.COLOR_BGR2GRAY)
    stripe=m[top-radius-1:,w//6:3*w//4]
    power=np.minimum(cv.absdiff(stripe[1:],stripe[:-1]),48).mean(1)
    j=int(power.argmax())
    if power[j]<5:return
    t=top-radius+j
    if abs(width/(h-t)-16/9)>.014:return
    if np.std(m[1:6,w//3:w*2//3])>9:return
    return l,t,w-r,h

def _guard_capacity(src,value,r,im=None):
    """Veto a detached or off-centre one-digit limit. Never guess either value."""
    data=value.get('MindMap')or{}
    meter=data.get('Meter')or{}
    cap=meter.get('Capacity')
    if data.get('UiMode')not in (820,2820,3620)or cap is None or not 1<=cap<=9:
        return value
    from digits import signal,segments,read_number
    if im is None:
        from live import crop
        from layout import layout
        view=crop(src)
        if view is not None:
            im=layout(cv.resize(view,(854,480),interpolation=cv.INTER_AREA),820)
    if im is not None:
        raw=signal(im[434:455,480:566])
        text=str(meter.get('Weight'))+'/'+str(cap)
        agree=0
        for level in (156,146,166,137,178):
            parts=segments(raw,level,10,18)
            hit=read_number(parts,r.digits,True)
            if not hit:continue
            if hit[0]!=text:break
            # Missing tens leave a gap after the slash. A lost final
            # narrow stroke can keep the gap but move the span left.
            center=(parts[0][0]+parts[-1][1])*.5
            gap=parts[-1][0]-parts[-2][1]
            if gap>4 or center<41.5:break
            agree+=1
        else:
            if agree>=2:return value
    return dict(value,MindMap=dict(data,Meter=dict(meter,Weight=None,Capacity=None)))

def _compressed(m,r,cells,idx,opposite):
    from sarkaz import NAMES
    by_col={};current_x=target_x=None
    for i,x,y,n in cells:
        k=opposite if i==idx else NAMES.index(n['type'])
        templates=r.bank.get('node_'+str(k))
        if templates is None:continue
        roi=cv.resize(m[y-30:y+30,x-24:x+24],(24,30),interpolation=cv.INTER_AREA)
        best=-1.
        for p in templates:
            if p.shape!=(14,19):continue
            _,s,_,(a,b)=cv.minMaxLoc(cv.matchTemplate(roi,p,cv.TM_CCOEFF_NORMED))
            if s>best:best=s;dx=2*a+19-24;dy=2*b+14-30
        if best<.83 or abs(dx)>3:continue
        # The two glyphs must have matching measured centres. The
        # reader's shared column coordinate alone can hide a displaced glyph.
        if i==idx:target_x=x+dx
        if n.get('current'):
            if abs(dx)>1:return []
            current_x=x+dx
        # A reliable glyph at the wrong phase vetoes this interpretation.
        if abs(dy-((240-y)*.10+.5))>2.5:return []
        by_col.setdefault(n['col'],[]).append((i,y,y+dy))
    if current_x is not None and (target_x is None or abs(target_x-current_x)>2):return []
    seen_target=False;proof=[]
    for col,raw in by_col.items():
        pairs=[]
        for i,x,a in raw:
            for j,y,b in raw:
                if y-x<80:continue
                step,pitch=y-x,b-a
                if abs(pitch-.90*step)>2.5 or step-pitch<6:return []
                if idx in (i,j):seen_target=True
                pairs.append((step,pitch))
        if pairs:proof.append((col,max(pairs)))
    return proof if seen_target and len(proof)>=2 else []

def _verify_pitch(src,result,r):
    from sarkaz import NAMES,score
    meta=result.get('MindMap')or{}
    if (not result.get('auto')or not result.get('ok')or meta.get('UiMode')!=820
        or meta.get('Selected',-1)!=-1 or meta.get('Changed') or len(result.get('nodes',()))<4):return result
    unclear=set(meta.get('Unclear',[]))
    cells=[];counts={};peer=None
    for i,n in enumerate(result['nodes']):
        if i in unclear or n['type']not in NAMES[1:]:continue
        x=round(n['x']*820+17);y=round(n['y']*480)
        if not (88<=x<786 and 95<=y<=335):continue
        if n.get('current'):
            peer=(i,x,y,n)
            continue
        cells.append((i,x,y,n))
        c=n['col'];counts[c]=counts.get(c,0)+1
    # Reserve a single same-column peer for geometry only. Never put a
    # current cell in the list of review targets or in unrelated columns.
    if (peer and counts.get(peer[3]['col'])==1
            and sum(bool(p.get('current'))for p in result['nodes'])==1):
        counts[peer[3]['col']]=2
    else:peer=None
    if sum(v>=2 for v in counts.values())<2:return result
    if not any(n['type'] in NAMES[1:3] and counts[n['col']]>=2 and abs((240-y)*.1+.5)>4
               for _,x,y,n in cells):return result
    # Only for the successful first-pass 820 view. Rebuild the exact
    # frame that Reader.analyze saw; never reuse a popup or a prior scan.
    from live import crop
    from layout import layout
    from sarkaz import levels
    view=crop(src)
    if view is None:return result
    m=levels(layout(cv.resize(view,(854,480),interpolation=cv.INTER_AREA),820))
    changes=set();aligned=None
    for i,x,y,n in cells:
        if (n['type']not in NAMES[1:3]or counts[n['col']]<2
            or abs((240-y)*.1+.5)<=4):continue
        assigned=NAMES.index(n['type']);opposite=3-assigned
        v=max(score(m[y+19:y+39,x-71:x-15],p)for p in r.tags[assigned])
        if v>=.65:continue
        # The uncorrected peak only requests a geometry check. Never classify
        # or suppress solely on the icon of an already distorted frame.
        raw=_pan_icon(r,m,x,y,0)
        if len(raw)<2 or raw[0][1]!=opposite or raw[0][0]<85:continue
        anchors=cells
        if peer and n['col']==peer[3]['col']:
            _,px,py,p=peer
            if abs(py-y)!=80 or abs(px-x)>3:continue
            key=NAMES.index(p['type'])
            icons=_pan_icon(r,m,px,py,0)
            if (len(icons)<2 or icons[0][1]!=key or icons[0][0]<87 or
                icons[0][0]-icons[1][0]<12):continue
            labels=r.tags.get(key)
            if labels is None or not len(labels)or max(
                    score(m[py+19:py+39,px-68:px-19],t) for t in labels)<.86:continue
            # _compressed re-localises this icon, checks pitch and phase
            # and still requires a full second column. No synthetic row.
            anchors=cells+[peer]
        proof=_compressed(m,r,anchors,i,opposite)
        if not proof:continue
        if aligned is None:
            aligned=cv.warpAffine(m,np.float32([[1,0,0],[0,.90,24.5]]),(854,480),
                                 flags=cv.INTER_LINEAR|cv.WARP_INVERSE_MAP)
        votes=_pan_icon(r,aligned,x,y,0)
        if (len(votes)<2 or votes[0][1]!=opposite or votes[0][0]<87
            or votes[0][0]-votes[1][0]<16):continue
        text=aligned[y+19:y+39,x-68:x-19]
        a=max(score(text,p)for p in r.tags[opposite])
        b=max(score(text,p)for p in r.tags[assigned])
        if a<.90 or a-b<.16:continue
        # Independent anchored OCR and stroke check on the proposed opposite
        # type. Use the conflict as a veto only. No new label is emitted.
        if _frame_fight(r,aligned,dict(n,type=NAMES[opposite]))==NAMES[opposite]:
            changes.add(i)
    if not changes:return result
    return dict(result,MindMap=dict(meta,Unclear=sorted(unclear|changes)),
                nodes=[dict(n,type='未知')if i in changes else n for i,n in enumerate(result['nodes'])])
