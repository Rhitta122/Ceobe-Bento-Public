"""Extra evidence for a Sui board. No synthetic cells, prices or observations."""
from copy import copy
import numpy as np
import cv2 as cv

PANEL='界园地图 · 关卡详情挡住相邻列，请收起详情再读'
WAIT='界园地图 · 画面还在切换，请露出左上角返回键并停稳'

def red_arm(im,link,nodes,at):
    """Confirm a red emergency fork lost by the ordinary white ridge test.

    Only consider an existing, borderline response from the current position
    to an explicitly identifiable emergency. Require the same narrow stroke
    on the departure, the bend and the arrival. During animation the endpoint
    can still be a white ridge. Blank space or a red wash never suffice.
    """
    i,j,x,y,u,v=link
    if i!=at or nodes[i][3]<86 or nodes[j][2]!=2 or nodes[j][3]<86 or nodes[j][4]<80:return False
    if not (282<=u-x<=292 and abs(y-v)==40 and x>=0 and u<854 and min(y,v)>25 and max(y,v)<450):return False
    # Sample narrow cross-sections of the path, well clear of labels and arrows.
    s=np.linspace(.06,.94,19,dtype=np.float32)
    xs=(x+66.5+s*(u-x-133)).round().astype(int)
    bend=1/(1+np.exp(-np.float32([7,9,11,13])[:,None]*(s-.5)))
    dy=(1 if v>y else -1)
    start=y+5*dy
    ys=np.rint(start+(v-start)*bend+.6).astype(int)
    b,g,r=np.moveaxis(im[ys[:,None]+np.arange(-10,11)[None,:,None],xs].astype(np.int16),-1,0)
    strength=r-np.maximum(b,g)
    red=strength[:,6:15].max(1)
    sides=np.maximum(strength[:,:4].mean(1),strength[:,-4:].mean(1))
    ink=(red>=85)&(red-sides>=52)&((strength>75).sum(1)<=7)
    light=np.minimum(np.minimum(r,g),b)
    ridge=light[:,6:15].max(1)
    flank=np.maximum(light[:,:4].mean(1),light[:,-4:].mean(1))
    white=(ridge>185)&(ridge-flank>22)
    path=ink|white
    ok=((ink.sum(1)>=11)&(ink[:,:6].sum(1)>=4)&(ink[:,6:12].sum(1)>=5)&
        (path[:,12:].sum(1)>=5)&(path.sum(1)>=16)&(path[:,-3:].sum(1)>=2))
    return bool(ok.any())
def trim(a):
    """Recover a single centered letterbox only. Reject asymmetry and live borders."""
    h,w=a.shape[:2]
    if w<660 or h<370 or w*h>26000000 or not 1.35<=w/h<=2.43:return
    if abs(w/h-16/9)<=.027:return
    axis=1 if w/h>16/9 else 0
    pad=round((w-h*16/9 if axis else h-w*9/16)/2)
    if pad<5:return
    v=a.swapaxes(0,axis)
    # Read a few scan lines before considering the full strip.
    def edge(arr,footer=False):
        # A bottom strip anchored on its centre can retract by several
        # scanlines. Do not move the actual crop past the symmetry axis.
        extra=max(6,round(h*.028)) if footer else 6
        band=arr[:pad+extra+2,:,0:3]
        if (band[:pad-3:3,::9]>23).mean()>.004:return
        light=(band.max(axis=2)>24).mean(axis=1)
        hits=np.flatnonzero(light>.064)
        if not len(hits):return
        x=int(hits[0])
        if not pad-3<=x<=pad+extra or x<3 or light[:min(x-1,pad-2)].max()>.007:return
        return x
    left,right=edge(v),edge(v[::-1],not axis)
    if left is None or right is None:return
    if axis:
        if abs(left-right)>2:return
        size=round((left+right)*.5)
    else:
        # The lower edge of the bag fades into black over the last 3-5 rows.
        # Use the illuminated top edge; never crop into a bright footer.
        if not left-1<=right<=left+max(6,round(h*.028)) or abs(pad-left)>2:return
        if right>left+6:
            # A dark in-game padding strip differs from the empty bars.
            base=np.median(v[-max(1,left-2):,::8,:3])
            inside=np.median(v[-right:-left,::8,:3])
            if not 4<=inside-base<=22:return
        size=left
    out=(a[:,size:w-size] if axis else a[size:h-size,:])
    u,t=out.shape[:2]
    if t<660 or u<370 or abs(t/u-16/9)>.02:return
    return np.ascontiguousarray(out),((size,0) if axis else (0,size))

def drawer(m):
    """Two adjacent square detail controls below the right hand title.
    Look for 4 vertical rails and their two upper edges, including on dark art.
    Text or a red crossed-swords glyph alone cannot pass.
    """
    strip=m[149:329,520:797].astype(np.int16)
    dx=np.abs(np.diff(strip,axis=1))
    dy=np.abs(np.diff(strip,axis=0))
    rails=(dx>19).sum(0)
    tops=(dy>21).astype(np.int32).cumsum(1)
    for z in (1.,.975,.95,.925,.90,.875):
        xs=[int(round(854-(854-x)*z))-520 for x in (569,651,659,741)]
        if min(max(rails[x-2:x+3]) for x in xs)<32*z:continue
        x,y,u,v=xs
        pair=np.minimum(tops[:,y-3]-tops[:,x+2],tops[:,v-3]-tops[:,u+2])
        for k in np.where(pair[:126]>55*z)[0]:
            region=(dx[k+2:k+round(49*z)]>17).sum(0)
            if min(max(region[j-2:j+3]) for j in xs)>27*z:return True
    return False

def fire_confidence(m,r):
    """A shrunken candle *caption* at the top right. Never read its number."""
    best=0.
    for proto in r.bank['fire']:
        for z in (.9,.925,.95,.975,1.):
            w,h=round(proto.shape[1]*z),round(proto.shape[0]*z)
            patch=cv.resize(proto,(w,h),interpolation=cv.INTER_AREA)
            x,y=round(854-74*z),round(101*z)
            score=cv.matchTemplate(m[y-2:y+h+3,x-3:x+w+4],patch,cv.TM_CCOEFF_NORMED)
            best=max(best,cv.minMaxLoc(score)[1])
    return best

def validated_panel(u,m):
    if not u or len(u['nodes'])<3:return False
    nodes=u['nodes']
    cols=sorted(set(n[0] for n in nodes))
    if len(cols)==1:
        if not 215<=cols[0]<=360 or len(nodes)<3 or not drawer(m):return False
        good={i for i,(x,y,k,g,t) in enumerate(nodes) if k and g>=86 and t>=77}
        return len(good)>=3 and any(i in good and j in good and g==1 for i,j,g in u['vert'])
    if len(cols)!=2 or not 282<=cols[1]-cols[0]<=292 or not 510<=cols[1]<=610:return False
    left={i for i,(x,y,k,g,t) in enumerate(nodes) if x==cols[0] and k and g>=86 and t>=77}
    if len(left)<2:return False
    # Require strong visible line evidence, even when one or more endpoints
    # are hidden. A single node with the same label does not identify a map.
    links=[(i,j) for i,j,g in u['edges'] if g>=78 and i in left and
           nodes[j][0]==cols[1] and nodes[j][3]>=52 and nodes[j][4]>=72]
    return len({i for i,_ in links})>=2 and drawer(m)

def _inner(a,original,r,scan):
    import hud_adapt as core
    h,w=a.shape[:2]
    if min(w/660,h/370)<1 or abs(w/h-16/9)>.027:return original
    if original.get('ok'):return original
    if original.get('message') not in ('未看到完整界园地图栏','请合上残识菜单',
            '未确认界园路线，请收起挡住节点的面板'):return original
    frame=cv.resize(a,(854,480),interpolation=cv.INTER_AREA)
    m=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    team,back,cash=core._confidence(m,r,True)
    if back<.56 and max(team,cash)<.62:return original
    zone,q=r.zone(m)
    if q<43:return original
    transforms=core._find(m,r,True) or []
    panel_only=not transforms and min(team,cash)<.66
    if panel_only and not (back>=.62 and drawer(m)):return original
    proof=core._title(m,r,True,zone,q,transforms)
    if not proof:return original
    floor,quality=proof
    if back<.56:
        if (1<=floor<=8 and quality>=77 and (transforms or min(team,cash)>=.8)):
            u=r.ordinary(m,frame,floor)
            if u and len(u['nodes'])>=4 and sum(q>=78 for i,j,q in u['edges'])>=2:
                return dict(ok=False,template='sui',message=WAIT)
        return original
    if floor in (9,10):
        if panel_only:return original
        if quality<78 or r.sc(m[94:118,767:837],'fire')>=.58:return original
        fire=fire_confidence(m,r)
        if fire<.70:return original
        # All grid cells, icons, origins and lines remain on the unmodified
        # board. Only the separately positioned fire label is verified here.
        fixed=copy(r)
        fixed.sc=lambda crop,key:fire if key=='fire' else r.sc(crop,key)
        return core._garden(a,frame,m,fixed,floor,quality) or original
    if not (1<=floor<=8 and quality>=74 and drawer(m)):return original
    u=core._price_bank(a,m,r,854,True).ordinary(m,frame,floor)
    if not validated_panel(u,m):return original
    # Deliberately avoid passing a solitary visible column to late stage OCR.
    # The detail card can say 急 while nearby *other* nodes say 作战.
    return dict(ok=False,template='sui',message=PANEL)

def _counter_hint(plain,out,r):
    # Map fitting proves no resources. Require the entire fixed-position
    # counter on the real client, independently of which map rescue ran.
    g=out['Garden']
    if (out.get('floor') not in (9,10) or g.get('Mode')!=854 or g.get('Weak')
        or out.get('rewrite') or g.get('DeskFit') or plain.shape[0]<480
        or len(out['nodes'])<(28 if out['floor']==9 else 25)):return
    m=cv.cvtColor(cv.resize(plain,(854,480),interpolation=cv.INTER_AREA),cv.COLOR_BGR2GRAY)
    if not any(float(cv.matchTemplate(m[100:112,779:824],p,cv.TM_CCOEFF_NORMED).max())>=.87
               for p in r.bank['fire'] if p.shape==(10,43)):return
    value,quality,margin=r.candle(m)
    if value is None or not 1<=value<=9 or quality<96 or margin<15:return
    # One complete centered numeral. A clipped second digit, pointer or
    # bright overlay anywhere over the whole counter invalidates this hint.
    box=m[66:99,777:831]
    for cut in (160,185):
        yy,xx=np.nonzero(box>cut)
        if len(xx)<75:return
        x0,x1,y0,y1=xx.min()+777,xx.max()+778,yy.min()+66,yy.max()+67
        if not (abs(x0+x1-1608)<=4 and 5<=x1-x0<=19 and 72<=y0<=75 and 95<=y1<=98):return
    return int(value)

MENU='界园地图 · 右侧面板挡住路线，请收起后再读'

def _tilted(m,x,y,v):
    # A moving blue diagonal over the grid can be dark on every scanline.
    # It crosses the expected stem instead of following its centre.
    if v-y!=71 or not 10<x<m.shape[1]-11 or not 0<=y<v<m.shape[0]:return False
    strip=m[y+39:y+49,x-7:x+8].astype(np.int16)
    centre=strip[:,5:10].argmin(1)
    if abs(centre[:2].mean()-centre[-2:].mean())<3:return False
    near=strip[:,3:12].argmin(1)
    shift=int(near[-2:].sum()-near[:2].sum())
    if abs(shift)<7:return False
    direction=np.sign(shift)
    steps=np.diff(near)*direction
    return bool((steps>0).sum()>=4 and (steps<0).sum()<=1)

def _top_shadow(m,x,y,u):
    if u-x not in (89,90) or not 9<=y<100 or not 0<x<u<m.shape[1]:return False
    band=m[y-7:y+8,x+28:u-27].astype(np.float32)
    # Use only the centre, compare with near shoulders and correct the
    # smooth top gradient with equidistant bands. Require both halves.
    value=band[6:8].min(0)
    broad=(band[:3].mean(0)+band[-3:].mean(0))*.5-value
    tight=(band[4]+band[10])*.5-value
    local=(band[3]+band[9])*.5-value
    dark=(broad>=6.5)&(tight>=4)&(local>=3)
    return bool(np.median(broad)>=8 and np.median(tight)>=5 and
                dark.mean()>=.80 and dark[:10].sum()>=7 and dark[-10:].sum()>=7)

def _check_inner_lines(m,out,grid):
    if grid.shape!=(35,2):return
    nodes=out['nodes'];g=out['Garden']
    at={(p['row'],p['col']):i for i,p in enumerate(nodes)}
    if len(at)!=len(nodes):return
    illuminated={tuple(sorted(e)) for e in g.get('Lit',[])}
    keep=[]
    for link in out['edges']:
        a,b=sorted(link)
        p,q=nodes[a],nodes[b]
        delta=q['row']-p['row'];col=p['col']
        if ((a,b) not in illuminated and col==q['col'] and delta==1 and
            0<=p['row']<4 and 0<=col<7):
            t=7*p['row']+col
            x,y=grid[t];u,v=grid[t+7]
            if x==u and _tilted(m,x,y,v):continue
        keep.append(link)
    seen={tuple(sorted(e))for e in keep}
    for col in range(6):
        i=at.get((0,col));j=at.get((0,col+1))
        if i is None or j is None or tuple(sorted((i,j))) in seen:continue
        if nodes[i]['type']!='未明' or nodes[j]['type']!='未明':continue
        x,y=grid[col];u,v=grid[col+1]
        if y==v and _top_shadow(m,x,y,u):keep.append(sorted([i,j]))
    out['edges']=keep

def _ready_panel(m):
    # Right-docked action button. The upper grille, both bright columns
    # and the narrow subtitle must agree at the same offset and scale.
    for z in (1.,.98,.96,.94,.92,.90,.88):
        x,y=round(854-83*z),round(480-146*z)
        a=m[y-5:y+5,x-round(24*z):x+round(24*z)].astype(np.int16)
        peak=(a[:,2:-2]-a[:,:-4]>12)&(a[:,2:-2]-a[:,4:]>12)&(a[:,2:-2]>91)
        if ((peak.sum(1)>=8).sum()<3 or a.max()<122):continue
        lo=y+round(10*z);hi=y+round(55*z)
        sides=[m[lo:hi,x+round(s*z):x+round(t*z)]for s,t in ((-39,-16),(15,39))]
        if min((v.max(1)>161).sum() for v in sides)<19*z:continue
        tag=m[y+round(59*z):y+round(71*z),x-round(26*z):x+round(26*z)].astype(np.int16)
        if (np.ptp(tag,axis=1)>67).sum()>=4:return True
    return False

def _wallet_panel(m):
    # A ticket inventory can obscure several nodes. Confirm a long divider
    # and dark text rows with horizontal separators well inside the panel.
    z=m[93:399,450:505].astype(np.int16)
    dx=np.abs(z[:,3:]-z[:,:-3])
    if (dx>23).sum(0).max()<132:return False
    box=m[144:392,547:809].astype(np.int16)
    if (box<57).mean()<.78 or (box>126).sum()<180:return False
    if (box[:,-110:]>135).sum()>87:return False
    rail=(np.abs(box[2:]-box[:-2])>13).sum(1)
    return bool((rail>145).sum()>=7)

def _panel_lines(m,inner):
    # A 1 px stroke may be split across adjacent columns on rescale.
    # Require the common top and all four sides on both preview buttons.
    strip=m[145:330,512:804].astype(np.int16)
    dx=np.abs(strip[:,2:]-strip[:,:-2])
    dy=np.abs(strip[2:]-strip[:-2])
    horizontal=np.cumsum((dy>15).astype(np.int16),axis=1)
    rails=(563,646,654,739) if inner else (569,651,659,741)
    for f in (1.,.975,.95,.925,.9,.875):
        ends=[round(854-(854-x)*f)-512 for x in rails]
        a,b,c,d=ends
        both=np.minimum(horizontal[:120,b-4]-horizontal[:120,a+3],
                        horizontal[:120,d-4]-horizontal[:120,c+3])
        for y in np.flatnonzero(both>45*f)[:12]:
            sums=(dx[y+3:y+round(50*f)]>14).sum(0)
            if min(sums[x-4:x+4].max()for x in ends)>25*f:return True
    return False

def _fork(frame,u,strong,links):
    # The coloured arm can fade under the white ridge threshold after two
    # resamples. Require a sharp red centre, a matching arc on both sides,
    # and another confirmed arm from the same observed player position.
    from reader import hues
    n=u['nodes'];i=u.get('at',-1)
    if not 0<=i<len(n):return
    x,y=n[i][:2]
    # A partial caption is only tolerable at the left frame edge where
    # the actor, the departure icon and the other arm are all confirmed.
    if i not in strong:
        if not 40<=x<67 or n[i][3]<92 or n[i][4]!=0:return
        links=[(a,b) for a,b,s in u['edges'] if a==i and b in strong and s>=90]
    if not any(a==i for a,b in links):return
    picks=[]
    for j in sorted(strong):
        z,v=n[j][:2]
        if n[j][2]!=2 or not 282<=z-x<=292 or abs(v-y)!=40:continue
        if not any(a==i and (n[b][1]-y)*(v-y)<0 for a,b in links):continue
        if any((b==j and a!=i) or (n[a][0]==x and n[b][0]==z and
                         (n[a][1]-y)*(n[b][1]-v)<0) for a,b,s in u['edges']):continue
        link=i,j,x,y,z,v
        if red_arm(frame,link,n,i) and hues(frame,[link])[0]>=.9:
            picks.append((i,j))
    if len(picks)==1:return picks[0]

def _append_fork(out,u,fork):
    if not fork:return True
    i,j=fork
    n=out['nodes']
    if (len(n)!=len(u['nodes']) or not n[i]['current'] or n[j]['type']!='紧急作战'
        or any(abs(p['x']*854-q[0])>1 or abs(p['y']*480-q[1])>1
               for p,q in zip(n,u['nodes']))):return False
    if [i,j] not in out['edges']:out['edges'].append([i,j])
    return True

def _dim_branch(m,x,y,v):
    # On the upper gradient, require an unbroken, narrow dark stroke
    # with one common centre and separate support from both shoulders.
    if v-y!=71 or not 10<=x<m.shape[1]-10 or not 1<=y<v<m.shape[0]:return False
    a=m[y+39:v-22,x-7:x+8].astype(np.float32)
    left=a[:,:3].mean(1);right=a[:,-3:].mean(1)
    mid=a[:,5:10].min(1)
    near=np.minimum(a[:,4],a[:,10])-mid
    centre=a[:,5:10].argmin(1)
    shadow=(left+right)*.5-mid
    return bool(np.ptp(centre)<=1 and np.all(near>=4) and np.median(near)>=12 and
                np.median(shadow)>=12 and np.median(np.minimum(left,right)-mid)>=8 and
                np.count_nonzero(shadow>=8)>=7)

def _top_ink(m,out,grid):
    # Read only a local grey edge. It never becomes a labelled path or a forecast.
    if grid.shape!=(35,2) or len(out['nodes'])<22 or len(out['edges'])<14:return
    coords={(v['row'],v['col']):i for i,v in enumerate(out['nodes'])}
    seen={tuple(sorted(e))for e in out['edges']}
    for col in range(7):
        i,j=coords.get((0,col)),coords.get((1,col))
        if i is None or j is None or tuple(sorted((i,j))) in seen:continue
        if out['nodes'][i]['type']!='未明' or out['nodes'][j]['type']=='未明':continue
        x,y=grid[col];u,v=grid[col+7]
        if x==u and _dim_branch(m,x,y,v):out['edges'].append(sorted([i,j]))

def _stretched(src,original,r,scan,*,proof=None):
    """A captioned window can be wider than its nominal client. Accept
    independent title and HUD matches plus the ordinary map proof. Do not
    normalize the raw image for word boxes, resources, or route learning."""
    import hud_adapt as core
    panel_only=proof is not None
    h,w=src.shape[:2]
    if (w<784 or h<432 or w*h>26000000 or not 1.53<=w/h<=2.03
        or original.get('message')!='请使用 16∶9 完整游戏窗口'):return original
    # The centered black-bar reader has priority. Do not stretch a partly
    # letterboxed stream, a border or a capture missing one side into a board.
    dim=False
    for side in (src[1:5,::7],src[-round(h*.021):-round(h*.01):2,::7],
                 src[::7,3:7],src[::7,-7:-3]):
        value=side.max(axis=2)
        if (value>25).mean()>=.075:continue
        # Some floors fade into the dark HUD. Evolving content is still
        # present across the edge. Reject flat borders or isolated highlights.
        if panel_only or (value>10).mean()<.22 or value.std()<4.5 or np.median(value)<6:return original
        dim=True
    frame=cv.resize(src,(854,480),interpolation=cv.INTER_AREA)
    from viewport import Alignment
    raw=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    alignment=Alignment()
    detector=alignment.trial(r,frame)
    mode=detector or 854
    alignment.mode=mode
    # Confirm the game layout independently of the outer window. The 820
    # grid moves relative to the HUD. Do not move the panel with that grid.
    field=alignment.prepare(r,frame,1) if mode in (820,90) else frame
    m=cv.cvtColor(field,cv.COLOR_BGR2GRAY) if field is not frame else raw
    hud=m if mode==90 else raw
    team,back,cash=core._confidence(hud,r,True)
    # Keep stage OCR from mixing a panel name with another node's kind.
    if max(team,cash)<.76 or min(team,cash)<.53:return original
    floor,quality=r.zone(m)
    duplicate=False
    if not 1<=floor<=10:return original
    if field is not frame:
        prev,q=r.zone(raw)
        if prev and prev!=floor and q>=72:return original
        duplicate=(not panel_only and mode==820 and prev==floor and q>=65 and
                   min(team,back,cash)>=.86)
    if (dim and not duplicate) or (quality<72 and not (duplicate and quality>=68 and floor<=8)):
        return original
    fork=None
    if floor<=8:
        u=r.ordinary(m,field,floor)
        if not u:return original
        strong={i for i,(_,_,_,q,a) in enumerate(u['nodes']) if q>=78 and a>=57}
        if len(strong)>=2 and (_ready_panel(raw) or _wallet_panel(raw)):
            return dict(ok=False,template='sui',message=MENU)
        if len(strong)>=2 and _panel_lines(raw,False):
            return dict(ok=False,template='sui',message=MENU)
        if len(strong)>=2 and drawer(raw):
            return dict(ok=False,template='sui',message=PANEL)
        cols={u['nodes'][i][0] for i in strong}
        links=[(i,j) for i,j,p in u['edges'] if i in strong and j in strong and p>=71]
        if len(strong)<4 or not 2<=len(cols)<=3 or not links:return original
        if mode==854:fork=_fork(field,u,strong,links)
        if len(links)<2 and not fork:return original
        if not any(281<=u['nodes'][j][0]-u['nodes'][i][0]<=293 for i,j in links):return original
    else:
        calibrated=mode in (820,90) and quality>=84 and min(team,back,cash)>=.8
        fire=r.sc(m[94:118,767:837],'fire')
        deep=(fire<(.58 if calibrated else .68))
        if deep and not (duplicate and q>=73 and quality>=76 and fire>=.62):return original
        # Tree-hole details may contain a single action instead of combat buttons.
        single=(not panel_only and (m[140:290,654:815]<70).mean()>.75 and
                (m[170:320,105:423]>130).mean()>.6 and
                (m[333:400,709:821]>174).sum()>140)
        blocked=_ready_panel(raw) or _wallet_panel(raw)
        if single or blocked or _panel_lines(raw,True):
            kind,info=r.probe(field)
            if kind=='sky' and len(info.get('sky',[]))>=12:
                return dict(ok=False,template='sui',message=MENU if blocked else PANEL)
    if back<.64 or not r.field(hud) or hud[8:38,12:46].std()<25:
        return dict(ok=False,template='sui',message=WAIT) if floor<=8 else original
    if min(team,cash)<.62 or not 1.58<=w/h<=1.97:return original
    if panel_only:
        if floor<=8 and fork:proof.update(floor=floor,u=u,fork=fork)
        if floor>8 and mode==854:proof.update(floor=floor,m=m)
        return original
    if detector is None:
        # The native reader still arbitrates both layouts when pitch
        # is ambiguous. Do not decide using the first successful crop.
        out=scan(frame)
    else:
        # The fixed layout has already established both fields and the
        # exact ordinary graph above. Retain the native entry checks from
        # Live.scan and Sui.probe; never reuse a graph from another frame.
        if mode!=90 and (prev if field is not frame else floor) in (9,10):
            if r.sc(raw[94:118,767:837],'fire')<.58:return original
        if field is not frame and not r.field(m):return original
        from live import build
        info=u if floor<=8 else r.readsky(m,field,floor)
        if not info:return original
        # Display-only: do not compute a second HUD estimate or forecast
        # that would be discarded below. Use the original physical image
        # for the separate, two-frame HUD check.
        out=build('map' if floor<=8 else 'sky',info,[(None,),(None,)],mode,{})
    g=out.get('Garden') or {}
    if (not core._map(out,floor) or out.get('rewrite') or g.get('DeskFit') or g.get('Weak')
        or g.get('Mode')!=mode or g.get('Notice') or not out.get('edges')):return original
    if floor>8 and (len(out['nodes'])<22 or len(out['edges'])<14):return original
    if floor>8 and deep:
        # Two matching titles, three independent HUD anchors and a large
        # connected field compensate for a dim fire icon. Discard a closing
        # drawer even when the centre of the board already looks unobscured.
        if (len(out['nodes'])<29 or len(out['edges'])<21 or
            len(g.get('Bright',[]))<6 or (m[140:290,654:815]<70).mean()>.36):
            return original
    if floor<=8 and not _append_fork(out,u,fork):return original
    if floor>8 and mode==854:_top_ink(m,out,r.grid)
    if floor>8 and mode==820:
        _check_inner_lines(m,out,r.grid)
        if len(out['edges'])<(21 if deep else 14):return original
    # This is the full physical client. No black bars to undo. Keep the
    # original pixels for the separate HUD reader and its two-frame check.
    g.update(HudFit=True,Eligible=False,
             Anchor=False,Forecast=[],Candle=None,Life=None,Hope=None)
    out['message']+=' · 已适配客户区比例'
    return out


def _paid_pair(pane,u,r):
    """Verify a dim current-frame outline between two opposite paid moves.
    Multi-window shift alone and a pair of prices establish neither move."""
    if u['at']>=0 or u.get('focus') or len(u.get('cost',()))!=2:return u
    first,last=sorted(u['cost'],key=lambda j:u['nodes'][j][1])
    raw=u['nodes'];x,above=raw[first][:2];end,below=raw[last][:2]
    if x!=end or below-above!=160 or x<36 or x+69>854:return u
    y=above+80
    mid=[i for i,v in enumerate(raw)if v[0]==x and v[1]==y]
    if len(mid)!=1:return u
    middle=mid[0]
    # Several strong lit frames also leave 'at' unset. A competing
    # position must veto recovery, even if both prices happen to match.
    if any(r.start(pane,[v])==0 for i,v in enumerate(raw) if i!=middle):return u
    if any(raw[k][3]<82 or raw[k][4]<72 for k in (first,middle,last)):return u
    if any(middle in pair[:2] for pair in u['vert']):return u
    m=cv.cvtColor(pane,cv.COLOR_BGR2GRAY)
    if min(r.sc(m[t-30:t-1,x+11:x+69],'three')for t in (above,below))<.84:return u
    # The opposing white pennants have a dark notch, bright shaft and
    # dark space behind the tip. A white label or price tag is insufficient.
    def pennant(a):
        if a.shape!=(24,11):return False
        for start in range(6,10):
            cap=a[start:start+3]
            if ((cap[:,2:4]>160).sum()>=3 and (cap[:,6:8]>160).sum()>=3 and
                np.median(cap[:,4:6])<92 and (a[start+4:start+8,3:7]>170).sum()>=13 and
                np.median(a[start+12:start+14,2:7])<125):return True
        return False
    if not (pennant(m[y-56:y-32,x-5:x+6])and pennant(m[y+43:y+67,x-5:x+6][::-1])):return u
    # Two corners of the same cyan frame must be independently present.
    b,g,red=pane[y-32:y-18,x-35:x+36].astype(np.int16).transpose(2,0,1)
    line=np.minimum(b,g)
    for side in (-1,1):
        cols=35+side*np.arange(7,25)
        strength=line[2:6,cols].max(0)
        contrast=strength-np.maximum(line[0,cols],line[7,cols])
        if ((contrast>22)&(strength>72)&((line-red)[2:6,cols].max(0)>21)).sum()<15:return u
        rim=35+side*np.arange(26,32)
        post=line[6:,rim].max(1)
        if ((post>74)&(post-line[6:,35+side*23]>19)&(post-line[6:,35+side*34]>19)&
            ((line-red)[6:,rim].max(1)>22)).sum()<6:return u
    return dict(u,at=middle,vert=u['vert']+[[first,middle,3],[middle,last,3]])


def _wide_field(src,original,r):
    """Fit the HUD, title and playfield independently on a genuine wide
    client. A viewport preview never supplies observations or forecasts."""
    h,w=src.shape[:2]
    if (h<376 or w<814 or w*h>26000000 or not 2.04<=w/h<=2.4
            or original.get('message')!='请使用 16∶9 完整游戏窗口'):return original
    import hud_adapt as core
    from live import build
    # The full height is the calibration for the
    # command icons, and the map has a separate horizontal plate pitch.
    dw=round(w*480/h)
    hud=cv.resize(cv.cvtColor(src,cv.COLOR_BGR2GRAY),(dw,480),interpolation=cv.INTER_LINEAR)
    rhs=hud[:,-854:]
    top=rhs.copy()
    top[:46,:190]=hud[:46,:190]
    team,back,cash=core._confidence(top,r,True)
    if min(team,cash)<.76 or back<.63 or not r.field(top):return original
    # The fifth floor has a very dim sky. Its header still crosses the
    # centre and the top border retains texture on either side of it.
    if min(src[::7,::7].reshape(-1,3).max(0))<40:return original
    ceiling=hud[:5,::5]
    if ceiling.std()<3 or ((ceiling>18).mean()<.08 and not (
            min(team,cash)>=.85 and back>=.7 and (ceiling>10).mean()>.5 and
            np.median(ceiling)>10 and ceiling.std()>15)):return original
    for edge in (hud[-8:-4,::5],hud[::4,1:5],hud[::4,-5:-1]):
        if (edge>18).mean()<.08 or edge.std()<3:return original
    width=round(dw*820/854);gap=width-854;mid=gap//2
    wide=cv.resize(src,(width,480),interpolation=cv.INTER_LINEAR)
    m=cv.cvtColor(wide,cv.COLOR_BGR2GRAY)
    z,quality=r.zone(m[:,mid:mid+854])
    if not z or quality<66:return original
    short,q=r.zone(hud[:,(dw-854)//2:(dw-854)//2+854])
    if short and short!=z:return original
    if quality<73 and (q<58 or min(team,cash)<.84):return original
    # Buttons and side sheets follow the right edge, not the field centre.
    rail=m[:,-854:]
    paired=_panel_lines(rail,True) or _panel_lines(rail,False)
    hidden=paired or _ready_panel(rhs) or _wallet_panel(rhs) or drawer(rhs)
    blocked=dict(ok=False,template='sui',message='界园地图 · 关卡详情已展开，请收起后再读路线' if paired else MENU)
    meters=[(None,),(None,)]
    if z>8:
        if quality<77 or r.sc(rail[94:118,767:837],'fire')<.76:return original
        if hidden:return blocked
        # The bottom of the white sheet is visible for several frames
        # during a right-side panel dissolve. Wait for a clear full grid.
        if (rail[324:403,714:828]>142).mean()<.69:return original
        # The finite grid can shift by a few pixels at rest. One shared
        # displacement must account for multiple icons including the origin.
        options=[]
        for x0 in range(mid-10,mid+11,2):
            p=r.vote(m[:,x0:x0+854],'icons',r.skypix,r.skycats).max(1)
            if (p>.71).sum()>=20:options.append((float(np.maximum(0,p-.62).sum()),x0))
        if not options:return original
        start=max(options)[1]
        frame=wide[:,start:start+854].copy()
        frame[53:141,744:]=wide[53:141,-110:]
        gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
        info=r.readsky(gray,frame,z)
        if not info:return original
        out=build('sky',info,meters,854,{})
        if (not out.get('ok') or out['Garden'].get('Weak') or len(out['nodes'])<22 or
                len(out['edges'])<14):return original
        _check_inner_lines(gray,out,r.grid)
        if len(out['edges'])<14:return original
    else:
        # A single board supports three columns. Overlapping views can
        # each expose a different subset. Keep one coherent view; do not
        # invent a fourth column or a bridge between disjoint pieces.
        best=None
        for x0 in (mid,0,gap):
            pane=wide[:,x0:x0+854]
            u=r.ordinary(m[:,x0:x0+854],pane,z)
            if not u:continue
            raw=u['nodes']
            hard={i for i,(_,_,_,p,q)in enumerate(raw)if p>=78 and q>=57}
            if len(hard)>=2 and hidden:return blocked
            if u['refresh']>=70:continue
            # A late one-lane corridor has no parallel branches. Require
            # the current marker, both full links and all three labels.
            if len(hard)<4:
                if not (z>=6 and quality>=79 and min(team,cash)>=.85 and
                        len(raw)==3 and u['at']==0 and len(u['edges'])==2 and
                        all(row[1]==215 and row[4]>=84 for row in raw) and
                        min(v[3]for v in raw[:2])>=90 and
                        all(281<=b[0]-a[0]<=293 for a,b in zip(raw,raw[1:])) and
                        {(i,j)for i,j,c in u['edges'] if c>=92}=={(0,1),(1,2)}):
                    continue
                # The final plate can have a different icon. An uncertain
                # type remains unknown even with a clear 'through' line.
                if best is None:best=((False,0,0,0,0),x0,u)
                continue
            cols=sorted({raw[i][0] for i in hard})
            if not 2<=len(cols)<=3 or any(not 281<=b-a<=293 for a,b in zip(cols,cols[1:])):continue
            pairs=[(i,j) for i,j,c in u['edges'] if i in hard and j in hard and c>=70]
            if len(pairs)<2 or len({raw[i][0] for i,j in pairs})!=len(cols)-1:continue
            score=(u['at']>=0,len(hard),len(pairs),len(raw),len(u['edges']))
            if best is None or score>best[0]:best=(score,x0,u)
        if best is None:return original
        _,start,info=best
        info=_paid_pair(wide[:,start:start+854],info,r)
        out=build('map',info,meters,854,{})
        if not out.get('ok'):return original
    if not core._map(out,z):return original
    for node in out['nodes']:
        node['x']=(854*node['x']+start)/width
    out['Garden'].update(Mode=820,HudFit=True,Eligible=False,
                         Anchor=False,Forecast=[],Candle=None,Life=None,Hope=None)
    out['message']+=' · 宽屏可见区域'
    return out

def guarded(src,original,r,scan):
    import hud_adapt as core
    if src is None or original.get('ok') or original.get('nodes') or original.get('Garden'):return original
    h,w=src.shape[:2]
    plain=src;dx=dy=0
    if abs(w/h-16/9)>.027:
        item=trim(src)
        if not item:
            if w/h>=2.04:return _wide_field(src,original,r)
            return _stretched(src,original,r,scan)
        plain,(dx,dy)=item
        # Centered bars need the opposite pair of edges to be intact.
        ends=(plain[5:12,::9],plain[-12:-5,::9]) if dx else (plain[::9,5:12],plain[::9,-12:-5])
        if any((s.max(axis=2)>25).mean()<.015 for s in ends):return original
        proof={}
        safety=_stretched(plain,original,r,scan,proof=proof)
        if safety.get('message') in (PANEL,WAIT,MENU):return safety
        raw=scan(plain)
    else:raw=original
    out=core.rescue(plain,raw,r,scan,True)
    if not out.get('ok'):out=_inner(plain,out,r,scan)
    if out.get('message') in (PANEL,WAIT):return out
    if not out.get('ok'):return original
    if out['floor'] not in range(1,11) or not core._map(out,out['floor']):return original
    g=out['Garden']
    if dx or dy:
        if g.get('DeskFit') or out.get('rewrite'):return original
        if (proof.get('floor')==out['floor'] and g.get('Mode')==854 and
            not g.get('Weak') and not g.get('Notice')):
            if out['floor']<=8:
                _append_fork(out,proof['u'],proof['fork'])
            else:_top_ink(proof['m'],out,r.grid)
        for n in out['nodes']:
            n['x']=(dx+plain.shape[1]*n['x'])/w
            n['y']=(dy+plain.shape[0]*n['y'])/h
        out['message']+=' · 已去除黑边'
        g['VerifiedViewport']=[w,h,dx,dy]
    g.update(Framed=bool(dx or dy),HudFit=True,Eligible=False,Anchor=False,
             Forecast=[],Candle=None,Hope=None,Life=None)
    if out['floor'] in (9,10):
        try:
            hint=_counter_hint(plain,out,r)
            if hint is not None:out['CounterHint']=hint
        except (ValueError,TypeError,KeyError,IndexError,cv.error):
            pass
    return out

def _brackets(m,x,y):
    # The selected glyph has matching white chevrons on BOTH sides.
    # A bright patch over one junction is not sufficient.
    if x<56 or x+56>=m.shape[1] or y<16 or y+16>=m.shape[0]:return False
    samples=[]
    for sign in (-1,1):
        a=m[y-12:y+13,x+sign*np.arange(30,54)].astype(np.int16)
        central=a[11:14].max(0)
        peak=(central>=205)&(central-np.maximum(a[:2].mean(0),a[-2:].mean(0))>=28)
        starts=np.where(np.diff(np.r_[0,peak,0])==1)[0]
        if len(starts)<2 or peak.sum()<5 or peak.sum()>18:return False
        if not (peak[:13].any() and peak[12:].any()):return False
        samples.append(peak)
    left,right=samples
    return np.count_nonzero(left & np.maximum.reduce([right,np.r_[False,right[:-1]],np.r_[right[1:],False]]))>=4

def _shoulders(m,x,y,u):
    # Ignore the chevrons in the middle. A matching, narrow dark line must
    # survive at each unmasked end. Never extrapolate from one side alone.
    sign=1 if u>x else -1
    if abs(u-x) not in (89,90):return False
    def ridge(ix):
        v=m[y-7:y+8,ix].astype(np.float32)
        broad=np.minimum(v[:4].mean(0),v[-4:].mean(0))-v[7]
        tight=np.minimum(v[3:5].mean(0),v[10:12].mean(0))-v[7]
        return (broad>=8)&(tight>=6)&(v[7]+4<=v[5])&(v[7]+4<=v[10])
    far=ridge(u-sign*np.arange(25,36))
    near=ridge(x+sign*np.arange(27,33))
    return bool(far.sum()>=9 and far[:3].sum()>=2 and far[-3:].sum()>=2 and
                near.sum()>=3 and (near[1:]&near[:-1]).any())

def fill_grid(src,board,grid):
    """Check grey paths after normal eligibility, pricing and prediction.
    Do not add a cell, change a lit path, or infer a grey link from adjacency.
    """
    if not board.get('ok') or board.get('floor') not in (9,10):return board
    g=board.get('Garden') or {}
    if g.get('Mode')!=854 or g.get('DeskFit') or g.get('Weak') or board.get('rewrite'):return board
    if g.get('Framed'):
        h,w=src.shape[:2];ww,hh,x,y=g['VerifiedViewport']
        if (ww,hh)!=(w,h) or x<0 or y<0:return board
        src=src[y:h-y,x:w-x]
    nodes=board['nodes']
    coords={(n['row'],n['col']):i for i,n in enumerate(nodes)}
    seen={tuple(sorted(e))for e in board['edges']}
    candidates=[]
    for i in g.get('Bright',[]):
        n=nodes[i];row=n['row'];col=n['col']
        if not (0<=row<5 and 0<=col<7):return board
        for d in (-1,1):
            j=coords.get((row,col+d))
            if j is not None and nodes[j]['type']=='未明' and tuple(sorted((i,j))) not in seen:
                candidates.append((i,j,row,col,d))
    if not candidates or grid.shape!=(35,2):return board
    frame=cv.resize(src,(854,480),interpolation=cv.INTER_AREA)
    m=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
    additions=[]
    picked=set()
    for i,j,row,col,d in candidates:
        x,y=grid[row*7+col];u,v=grid[row*7+col+d]
        if y!=v or not 20<=y<460 or not 50<=u<804:continue
        if _brackets(m,x,y) and _shoulders(m,x,y,u):
            picked.add(i);additions.append(sorted([i,j]))
    if len(picked)!=1:return board
    return dict(board,edges=sorted(board['edges']+additions))
