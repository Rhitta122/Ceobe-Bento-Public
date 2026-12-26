"""BlackFlow. Preserve the original fixed-size scanner on supported views.
Try geometry registration on complete maps, never turn a failed read into a graph.
"""
import json
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
import wide
from wide import base,cv,np

def visible_signs(source,board):
    """Check existing icons at alternative scales when the label was not readable.
    Never replace a fog icon with the presumed identity of a map terminal."""
    h,w=source.shape[:2]
    pitch=float(board.get('pitch',101))*h/720
    wanted=[n for n in board['nodes'] if n['type']=='未知' and not n['current']]
    if len(wanted)>16:return
    with np.load(base.ROOT/'detectors.npz',allow_pickle=False) as data:
        symbols={k:data[k] for k in data.files if not k.startswith('MapZoom') and k!='current_marker'}
    isolated_terminals(source,board,pitch,symbols)
    names=base.load_json(base.ROOT/'labels.json')
    size=int(1.03*pitch)
    for point in wanted:
        x,y=point['x']*w,point['y']*h
        if min(x,y,w-x,h-y)<=size/2:continue
        extra=wide.residual_symbol(source,x,y,pitch,symbols)
        if extra:
            point['type']=names[extra]
            continue
        sample=cv.cvtColor(cv.getRectSubPix(source,(size,size),(x,y)),cv.COLOR_BGR2GRAY)
        scales=[cv.resize(sample,(sz,sz)) for sz in (94,100,106,112,118,124,130)]
        scores=sorted([(max(base.peak(view,kernel)[0] for view in scales),names[key])
                       for key,kernel in symbols.items()],reverse=True)
        if len(scores)>=2 and scores[0][0]>=.87 and scores[0][0]-scores[1][0]>=.045:
            point['type']=scores[0][1]

def fixed_symbols(source,board,line):
    """Read residual symbols on a registered 101 px grid; never infer links."""
    h,w=source.shape[:2]
    nodes=board['nodes']
    count=sum(n['type']=='未知' for n in nodes)
    if not nodes or count>16:return
    pitch=h*101/720
    with np.load(base.ROOT/'detectors.npz',allow_pickle=False) as data:
        kernels={k:data[k] for k in data.files if not k.startswith('MapZoom') and k!='current_marker'}
    y,x=np.mgrid[-50:51,-50:51]
    radius=np.hypot(y,x)
    for n in nodes:
        if n['type']!='未知':continue
        x,y=n['x']*w,n['y']*h
        if min(x,y,w-x,h-y)<pitch/2:continue
        square=cv.getRectSubPix(source,(round(pitch),)*2,(x,y))
        patch=cv.resize(cv.cvtColor(square,cv.COLOR_BGR2GRAY),(101,101))
        score=cv.matchTemplate(patch[35:66,35:66],kernels['empty'],cv.TM_CCOEFF_NORMED)
        _,best,_,(dx,dy)=cv.minMaxLoc(score)
        if best>=.50 and abs(dx-6)<=4 and abs(dy-6)<=5 and (
            patch[radius<10].std()>20 and patch[(radius>12)&(radius<20)].std()<12 or
            n['current'] and best>.52 and cv.matchTemplate(cv.resize(patch,(95,95))[33:62,33:62],
                kernels['empty'],cv.TM_CCOEFF_NORMED).max()>.53):
            n['type']='空节点'
            continue
        if n['current']:continue
        extra=wide.residual_symbol(source,x,y,pitch,kernels)
        if extra:
            n['type']='险路尽头' if extra=='final' else '未知的凶戾'
            continue
        # Faded red elite glyphs resemble normal battles. Check the colour
        # separately and require the complete symbol to beat all other icons.
        c=cv.getRectSubPix(source,(round(pitch*.37),round(pitch*.30)),(x,y-pitch*.06))
        if c[:,:,2].mean()-c[:,:,0].mean()<15:continue
        hits=sorted([(float(cv.matchTemplate(patch[19:71,18:82],t,cv.TM_CCOEFF_NORMED).max()),k)
                     for k,t in kernels.items() if t.shape==(40,50)],reverse=True)
        if hits[0][1]=='battle_elite' and hits[0][0]>.755 and hits[0][0]-hits[1][0]>.026:
            n['type']='紧急作战'
    isolated_terminals(source,board,pitch,kernels,line)


def isolated_terminals(source,board,pitch,kernels,line=()):
    h,w=source.shape[:2]
    nodes=board['nodes']
    # Unconnected terminals are often missing from the corridor graph.
    # Search only intersections of actually measured rows and columns.
    # Neither the layout nor a partial OCR word can add a road.
    at={(n['row'],n['col']) for n in nodes}
    xs={n['col']:n['x'] for n in nodes}
    ys={n['row']:n['y'] for n in nodes}
    for i,y in sorted(ys.items()):
        for j,x in sorted(xs.items()):
            if (i,j) in at:continue
            word=any(k=='尽头' and abs(tx-x*1280)<=20 and abs(ty-y*720-38)<=10 for tx,ty,k in line)
            found=wide.residual_symbol(source,x*w,y*h,pitch,kernels,terminal_only=True)
            if not found and word:
                # Keep the earlier independent text + full-symbol check.
                p=cv.getRectSubPix(source,(round(pitch),)*2,(x*w,y*h))
                a=cv.resize(cv.cvtColor(p,cv.COLOR_BGR2GRAY),(102,102))
                hits=sorted([(float(cv.matchTemplate(a[11:91,11:91],t,cv.TM_CCOEFF_NORMED).max()),k)
                             for k,t in kernels.items() if t.shape==(66,67)],reverse=True)
                found=hits[0][1]=='final' and hits[0][0]>.92 and hits[0][0]-hits[1][0]>.052
            if found:
                board['message']=board['message'].replace(f"{len(nodes)} 格",f"{len(nodes)+1} 格")
                nodes.append(dict(row=i,col=j,x=x,y=y,type="险路尽头",current=False))

def scan(path,hint,words=None):
    if hint not in range(6):
        return base.fail("地图识别目前支持第一至第五层。")
    if not Path(path).is_file() or Path(path).stat().st_size>64*1024**2:
        return base.fail("图片不存在或超过 64 MB。")
    if words and Path(words).stat().st_size>4*1024**2:
        return base.fail("文字标记过多，请重读。")
    source=cv.imdecode(np.fromfile(path,np.uint8),cv.IMREAD_COLOR)
    if source is None:return base.fail("无法读取地图图片。")
    return scan_frame(source,hint,words)

def cropped_island(board,title):
    """A clipped left column may hide the layout origin. For replay only:
    require a unique shifted template, header, marker and separated right grid.
    The template is an alignment check. It never supplies an edge or cell.
    """
    if (title not in (3,4,5) or not board.get('ok') or board.get('auto') or board.get('template')
            or board.get('markerScore',0)<.80 or board.get('zoomScore',0)<.80 or 'pitch' in board):return
    coords=[(v['row'],v['col']) for v in board['nodes']]
    at=[i for i,v in enumerate(board['nodes']) if v['current']]
    if len(at)!=1 or min(v['x'] for v in board['nodes'])>.125:return
    roads={(coords[i],coords[j])for i,j in board['edges']}
    shifted={((r,c+1),(y,x+1)) for (r,c),(y,x) in roads}
    layout=base.identify_layout(shifted,title)
    if not layout:return
    gap=layout['columns']-1
    cols={c for r,c in coords}
    if (coords[at[0]][1]>=gap or gap in cols or gap-1 not in cols or gap+1 not in cols or
            sum(c>gap for r,c in coords)<4 or sum(min(u[1],v[1])>gap for u,v in roads)<3):return
    return dict(board,ok=False,auto=False,source='局部回看',template=layout['id'],
                message='独立区域 · 仅补入已见格线，不跨空列规划。')

def scan_frame(source,hint,words,predict=None):
    if hint not in range(6):return base.fail("地图识别目前支持第一至第五层。")
    h,w=source.shape[:2]
    line=base.read_words(words,w,h)
    title=base.read_floor(line)
    if title>5:return base.fail("第六层及特殊区域暂不支持全图识别。")
    if title and hint and title!=hint:return base.fail("所选楼层与画面标题不符，请切换到自动识别。")
    if any(any(tag in text for tag in ('本局参谋','小刻的肉鸽便当','核对余额','预览浮栏'))for _,_,text in line):
        return base.fail("跳过助手自身画面。")
    fixed=h>=450 and abs(w/h/(16/9)-1)<=.018
    main=base.scan_frame(source,hint,words,predict) if fixed else None
    if not main or not main['auto']:
        other=wide.scan_image(source,hint,words,predict=predict)
        if not main or other['auto'] or other['ok'] or not main['ok']:
            main=other
    if fixed and title and not main['auto']:
        partial=cropped_island(main,title)
        if partial:return partial
    if main['ok'] and main['auto'] and main.get('template'):
        if 'pitch' in main:visible_signs(source,main)
        elif fixed:fixed_symbols(source,main,line)
        # Meter recognition is independently optional. No candidates on a partial map.
        try:
            import field_values
            values=field_values.suggestions(source)
            if values:main['meters']=values
        except (ValueError,KeyError,TypeError,IndexError,OSError,ImportError,cv.error):
            pass
    if not main['ok'] and main.get('source')!='局部回看' and len(line)>=2:
        # A selected node can occlude the map's right side. Check that
        # crop before reading a normal zoom grid through the detail pane.
        partial=wide.inset_fragment(source,line,hint,predict)
        if partial:return partial
        partial=wide.zoom_fragment(source,line,predict)
        if partial:return partial
    return main

if __name__=='__main__':
    try:
        result=scan(sys.argv[1],int(sys.argv[2]),sys.argv[3] if len(sys.argv)>3 else None)
    except (IndexError,ValueError,KeyError,TypeError):
        result=base.fail("地图文件、楼层或文字数据格式错误。")
    except FileNotFoundError:
        result=base.fail("缺少本地图片或地图识别资源。")
    except Exception as err:
        result=base.fail("地图识别失败，请检查应用资源和图片格式。"+type(err).__name__)
    sys.stdout.buffer.write((json.dumps(result,allow_nan=False,ensure_ascii=False)+"\n").encode('utf8'))
