"""Local Sui map reader. Return only observed information or explicit estimates."""
from pathlib import Path
import sys,json,os
D=Path(__file__).resolve().parent
sys.path[:0]=[str(D),str(D.parent/'sarkaz')]
for k in ('OPENBLAS_NUM_THREADS','OMP_NUM_THREADS','MKL_NUM_THREADS'):os.environ[k]='1'
import numpy as np,cv2 as cv
from reader import Sui,SKY,NAMES,ZONES,X,Y,levels
from predict import conditional,eligible
from meter import Meter
from viewport import Alignment
cv.setNumThreads(1)
def fail(msg):return dict(ok=False,message=msg,template='sui')
def strong(v,strict=False):
 i,k,c,g,l,b,ink=v
 return (k==11 and c>=64 and g>=19 or k==10 and c>=74 and g>=15 or
    0<k<10 and c>=76 and g>=16 and k==l and (b>=63 or not strict and c>=86 and g>=30 and b>=55))
def card(k,h=0):
 return SKY[k] if h==1 else NAMES[k]
def build(kind,u,meters,mode,model,live=True):
 # Return only what is seen in one image. A single image is a preview.
 floor=u['z'];candidates=[];current=-1;nodes=[];joins=[];paid=[];lit=[]
 mapvars=dict(Mode=mode or 854,Hope=meters[1][0],Life=meters[0][0])
 def node(row,col,x,y,name,here=False):
  if mode==820:x=427+(x-427)*854/820
  nodes.append(dict(row=row,col=col,x=min(1,max(0,x/854)),y=y/480,type=name,current=bool(here)))
 if kind=='sky':
  cells={v[0]:v[1]for v in u['sky']if strong(v)}
  # A pale unrevealed plate may lose one point of margin on resampling.
  # Permit a display-only plate with two independent adjacent strong lines.
  original=set(cells)
  for i,k,c,g,*_ in u['sky']:
   if k==10 and c>=76 and g>=14 and i not in original and sum(
       i in (x,y) and x+y-i in original and t>=90 and p>=18 for x,y,t,p in u.get('ink',[]))>=2:cells[i]=10
  origins=[i for i,k in cells.items()if k==11]
  if len(cells)<12 or len(origins)!=1 or origins[0]not in ((17,)if floor==9 else(15,17,19)):
   return fail('请收起详情，等画面停稳并露出残识起点')
  keys=sorted(cells)
  pos={v:q for q,v in enumerate(keys)}
  state={m[0]:m[6] for m in u['sky']}
  open_cells=[]
  for i in keys:
   y,x=divmod(i,7);k=cells[i]
   node(y,x,X[x],Y[y],card(k,1),False)
   # Only an explicit colored title is an open-looking cell. Grey cues
   # may be disabled, obscured or spent. None proves the operator has visited.
   if k not in (10,11) and state[i]>=58:open_cells.append(pos[i])
  lit=[[pos[a],pos[b]]for a,b,c in u['edges']if c>=75 and a in pos and b in pos]
  lines=[(i,j)for i,j,t,p in u.get('ink',[])if t>=78 and p>=10 and i in pos and j in pos]
  joins=sorted(map(list,set((pos[i],pos[j])for i,j in lines).union(map(tuple,lit))))
  if len(joins)<6:return fail('残识连线不足，暂不推断路线')
  mapvars.update(Candle=u['ap'],Lit=lit,Bright=open_cells,Origin=pos[origins[0]])
  # A partially obscured caption may be shown for navigation only.
  # No such point is fed into inference, placement evidence or reveal labels.
  certain={v[0]:v[1]for v in u['sky']if strong(v,True)}
  mapvars['Weak']=[pos[i]for i in keys if i not in certain]
  cut=dict(o=origins[0],hidden=[i for i,k in certain.items()if k==10],
           visible=[[i,k]for i,k in certain.items()if k!=10],
           joins=[(i,j)for i,j in lines if i in certain and j in certain])
  mapvars['Eligible']=eligible(floor,cut)
  marks=conditional(model,floor,cut)
  mapvars['Forecast']=[dict(Index=pos[i],Name=SKY[k],Score=c)for i,(k,c)in marks.items()]
 else:
  raw=u['nodes'];coords=sorted(set(t[0]for t in raw))
  if len(raw)<2 or len(coords)<2 or not u['edges']:return fail('请让画面露出相邻两列及中间连线')
  if not any(k>=75 and s>=61 for x,y,typ,k,s in raw):return fail('节点名称不清')
  current=u['at']
  for j,(x,y,k,sc,tag)in enumerate(raw):
   name=card(k)if sc>=76 and tag>=56 else '未知'
   node((y-95)//40,coords.index(x),x,y,name,current==j)
  joins=[[i,j]for i,j,sc in u['edges']]
  for i,j,k in u['vert']:
   joins.append([i,j])
   if k==3:paid.append([i,j])
  mapvars.update(Paid=paid,Prices=u['cost'],Notice=u['refresh']>=70)
  if len(coords)<2 or sum(n['type']!='未知'for n in nodes)<2:return fail('请等地图停止滑动')
 return dict(template='sui',ok=True,auto=bool(live),nodes=nodes,edges=joins,floor=floor,source='界园读图',
        Garden=mapvars,rewrite=bool(mapvars.get('Notice')),message=ZONES[floor]+'   ·   '+str(len(nodes))+' 格')
class Live:
 def __init__(self):
  self.reader=Sui();self.meter=Meter()
  file=D.parents[1]/'data/sui/opening.json'
  self.model=json.loads(file.read_text('utf8')) if file.is_file() else {}
 def scan(self,a):
  if a is None:return fail('没有图像')
  h,w=a.shape[:2]
  if w<660 or h<370 or w*h>26000000 or abs(w/h-16/9)>.027:return fail('请使用 16∶9 完整游戏窗口')
  a=cv.resize(a,(854,480),interpolation=cv.INTER_AREA)
  s=self.reader;m=levels(a)
  c=Alignment();c.mode=c.trial(s,a)
  if c.mode!=90 and not s.field(m):return fail('未看到完整界园地图栏')
  z,score=s.zone(m)
  if c.mode!=90 and z in (9,10)and s.sc(m[94:118,767:837],'fire')<.58:return fail('请合上残识菜单')
  choices=[]
  for mode in ([c.mode]if c.mode else[854,820]):
   c.mode=mode
   b=c.prepare(s,a,1)
   k,v=s.probe(b)
   if k not in ('map','sky'):continue
   z,score=s.zone(levels(b))
   if score<67 or not z:continue
   val=build(k,v,self.meter.read(b),mode,self.model)
   if val['ok']:choices.append(val)
  if len(choices)==1:return choices[0]
  if not choices:return fail('未确认界园路线，请收起挡住节点的面板')
  if choices[0]['floor']!=choices[1]['floor']:return fail('两种缩放读数不同，请回到完整地图')
  a,b=sorted(choices,key=lambda c:-len(c['nodes']))
  if len(a['nodes'])<len(b['nodes'])+2:return fail('缩放未确认，暂不记录')
  return a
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
        value=fail('读取界园地图失败 · '+type(error).__name__)
    sys.stdout.buffer.write((json.dumps(value,ensure_ascii=False,allow_nan=False)+'\n').encode('utf-8'))



