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
    if not wanted or not 1<=len(wanted)<=16:return
    with np.load(base.ROOT/'detectors.npz',allow_pickle=False) as data:
        symbols={k:data[k] for k in data.files if not k.startswith('MapZoom') and k!='current_marker'}
    names=base.load_json(base.ROOT/'labels.json')
    size=int(1.03*pitch)
    for point in wanted:
        x,y=point['x']*w,point['y']*h
        if min(x,y,w-x,h-y)<=size/2:continue
        sample=cv.cvtColor(cv.getRectSubPix(source,(size,size),(x,y)),cv.COLOR_BGR2GRAY)
        scales=[cv.resize(sample,(sz,sz)) for sz in (94,100,106,112,118,124,130)]
        scores=sorted([(max(base.peak(view,kernel)[0] for view in scales),names[key])
                       for key,kernel in symbols.items()],reverse=True)
        if len(scores)>=2 and scores[0][0]>=.87 and scores[0][0]-scores[1][0]>=.045:
            point['type']=scores[0][1]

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
    if main['ok'] and main['auto'] and main.get('template'):
        if 'pitch' in main:visible_signs(source,main)
        # Meter recognition is independently optional. No candidates on a partial map.
        try:
            import field_values
            values=field_values.suggestions(source)
            if values:main['meters']=values
        except (ValueError,KeyError,TypeError,IndexError,OSError,ImportError,cv.error):
            pass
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
