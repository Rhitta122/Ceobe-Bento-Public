namespace Tide;

// Vector drawings on a 32-unit square. No capture, route or hit-test coordinates here.
internal static class Cartography
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Geometry> paths = new();
    internal static Geometry PathOf(string data)=>paths.GetOrAdd(data,s=>{
        var figure=Geometry.Parse(s);figure.Freeze();return figure;
    });
    internal static Pen N(string color,double width=1)=>new(C(color),width){
        StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
    internal static void Symbol(DrawingContext g,string type,Point at,double size,string ice,string gold,bool garden=false){
        double s=size/32;
        g.PushTransform(new MatrixTransform(s,0,0,s,at.X-size/2,at.Y-size/2));
        void F(string p,bool trim=false)=>g.DrawGeometry(C(trim?gold:ice),null,PathOf(p));
        void L(string p,bool trim=false,double t=2.2)=>g.DrawGeometry(null,N(trim?gold:ice,t),PathOf(p));
        void Dot(double x,double y,double r,bool trim=true)=>g.DrawEllipse(C(trim?gold:ice),null,new(x,y),r,r);
        switch(type){
            case "未知":case "未明":case "待核":case "凶戾的预感":case "诡秘的预感":
                L("M10,10 C10,1 25,2 22,11 C21,15 15,15 15,20",false,3.2);
                F("M15,23 L18,26 15,29 12,26Z",true);
                if(type=="凶戾的预感")F("M3,4 L7,13 5,21 1,11Z M29,4 L25,13 27,21 31,11Z",true);
                if(type=="诡秘的预感")L("M3,14 L1,16 8,23 M29,14 L31,16 24,23",true);
                break;
            case "起点":
                F("M16,2 L20,12 29,16 20,20 16,30 12,20 3,16 12,12Z M16,10 L12,16 16,22 20,16Z");
                L("M4,11 Q6,6 11,4 M21,4 Q26,6 28,11 M28,21 Q26,26 21,28 M11,28 Q6,26 4,21",true,1.7);Dot(16,16,2);break;
            case "作战": case "紧急作战": case "祸乱": case "狭路相逢":
                F("M3,3 L10,6 24,21 21,24 6,10Z M29,3 L26,10 20,16 17,13 23,6Z M12,17 L15,20 10,25 7,22Z");
                L("M4,19 L13,28 M19,28 L28,19 M8,24 L4,28 M24,24 L28,28",true,2.8);
                if(type=="紧急作战"||type=="祸乱")F("M16,1 L20,5 16,12 12,5Z M16,22 L20,26 16,31 12,26Z",true);
                if(type=="狭路相逢")L("M12,3 L16,7 20,3 M13,29 L16,26 19,29",true);
                break;
            case "诡意行商": case "易与":case "故肆": case "秘境行商":
                if(garden){
                    F("M1,12 Q8,12 12,5 L20,5 Q24,12 31,12 Q24,17 16,13 Q8,17 1,12Z");
                    L("M4,7 Q16,10 28,7 M16,2 V6 M11,18 H21 M12,21 V27 M20,21 V27",true,1.8);
                    L("M7,15 V27 M25,15 V27 M3,28 H29",false,2.4);
                    if(type=="故肆")L("M2,17 V22 M30,17 V22",true,2.6);
                }else{
                    F("M6,4 H26 L31,13 Q30,19 24,15 Q20,19 16,15 Q12,19 8,15 Q2,19 1,13Z M10,6 L7,12 H11 L13,6Z M19,6 L21,12 H25 L22,6Z");
                    L("M5,18 V27 H27 V18 M10,22 H15",false,2.5);F("M19,19 H24 V26 H19Z",true);
                }break;
            case "传说": case "命运所指":
                L("M2,7 Q9,5 16,11 Q23,5 30,7 V26 Q23,23 16,29 Q9,23 2,26Z M16,11 V28",false,2.5);
                L("M6,13 L11,15 M6,18 L11,20 M26,13 L21,15 M26,18 L21,20",true,1.8);
                F("M16,0 L17,3 21,4 17,5 16,8 15,5 11,4 15,3Z",true);break;
            case "拾遗":
                F("M2,12 H30 V16 H2Z M4,18 H14 V28 H4Z M18,18 H28 V28 H18Z");
                L("M16,11 C-1,10 9,-4 16,11 C23,-4 33,10 16,11 M16,12 V28",true,2.5);break;
            case "杂疑":
                L("M3,10 L6,6 H26 L29,10 V26 H3Z M3,15 H12 M20,15 H29 M9,8 V25 M23,8 V25");
                F("M13,13 H19 V20 H13Z",true);break;
            case "抉择":
                L("M16,29 V21 C16,15 6,18 6,9 M16,21 C16,15 26,18 26,9",false,3);
                F("M1,10 L6,3 11,10Z M21,10 L26,3 31,10Z M16,5 L19,10 16,14 13,10Z",true);break;
            case "筹谋":
                L("M16,3 A13,13 0 1 0 16,29 A13,13 0 1 0 16,3Z M12,12 H20 V20 H12Z",false,2.6);
                L("M16,5 V8 M16,24 V27 M5,16 H8 M24,16 H27",true);break;
            case "常乐":
                F("M16,25 Q2,25 1,10 Q11,11 16,25 Q21,11 31,10 Q30,25 16,25Z");
                F("M16,3 Q24,12 16,21 Q8,12 16,3Z",true); L("M8,28 H24",true);break;
            case "失与得":
                L("M16,4 V25 M9,28 H23 M3,10 L29,6 M6,10 L1,19 H11 L6,10 M26,7 L21,16 H31 L26,7",false,2);
                F("M1,19 Q6,28 11,19Z M21,16 Q26,25 31,16Z M16,1 L20,5 16,9 12,5Z",true);break;
            case "先行一步":
                F("M9,4 L20,4 31,16 20,28 9,28 20,16Z");
                F("M0,7 L6,7 14,16 6,25 0,25 8,16Z",true);break;
            case "安全的角落":
                L("M1,16 L16,3 31,16 M5,14 V28 H27 V14",false,2.7);
                F("M14,12 H18 V16 H22 V20 H18 V24 H14 V20 H10 V16 H14Z",true);break;
            case "思维边界":
                L("M1,16 L16,2 31,16 16,30Z M6,16 H10 M22,16 H26");F("M16,8 L21,16 16,24 11,16Z",true);break;
            case "得偿所愿":
                F("M16,1 L20,12 31,16 20,20 16,31 12,20 1,16 12,12Z M16,10 L12,16 16,22 20,16Z");
                L("M4,10 L10,4 M22,28 L28,22",true,2.3); Dot(16,16,1.7);break;
            case "去伪存真":
                L("M3,4 H29 L20,16 V24 L12,29 V16Z",false,2.5);L("M9,10 H23 M14,16 H18",true);break;
            case "兴致盎然":
                L("M3,7 L24,2 29,24 8,29Z",false,2.5);Dot(10,11,2.5);Dot(16,16,2.5);Dot(22,21,2.5);break;
            case "树篱之途":
                F("M16,2 L25,14 H21 L29,24 H3 L11,14 H7Z");L("M16,16 V29 M11,29 H21",true,2.6);break;
            case "险路恶敌":
                F("M1,3 L10,10 16,6 22,10 31,3 26,21 16,30 6,21Z M6,13 L9,19 14,20 13,17Z M26,13 L23,19 18,20 19,17Z");
                F("M16,0 L19,4 16,10 13,4Z",true);break;
            case "迷雾重重":
                L("M2,10 H19 A4,4 0 1 0 15,6 M7,16 H29 M2,22 H20 A4,4 0 1 1 16,26",false,2.7);break;
            case "指点迷津":
                F("M16,2 Q16,11 24,14 L25,9 C35,30 5,38 5,21 Q5,15 10,11 L10,17 Q16,10 16,2Z M16,14 Q9,23 16,27 Q23,23 16,14Z");
                Dot(16,22,2);break;
            case "误入奇境":
                L("M3,27 V15 A13,13 0 0 1 29,15 V27 M1,27 H9 M23,27 H31 M8,24 V15 A8,8 0 0 1 24,15 V24");
                F("M16,10 L18,16 23,18 18,20 16,26 14,20 9,18 14,16Z",true);break;
            case "不期而遇":
                for(int i=0;i<4;i++){
                    F("M16,1 L20,6 16,12 12,6Z");F("M5,5 L11,7 12,12 7,11Z",true);
                    g.PushTransform(new RotateTransform(90,16,16));
                }
                for(int i=0;i<4;i++)g.Pop();Dot(16,16,3.3);break;
            default:
                L("M16,2 L30,16 16,30 2,16Z",false,2.2);F("M16,7 L19,13 25,16 19,19 16,25 13,19 7,16 13,13Z",true);break;
        }
        g.Pop();
    }
}
