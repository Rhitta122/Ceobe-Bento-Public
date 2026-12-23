namespace Tide;

// Fixed design units match GardenViewport. Keep the whole transparent button clickable.
// The small brass sign is independent of the illuminated path and the step labels.
internal static class GardenEngraving
{
    static Pen P(string c,double n)=>Cartography.N(c,n);
    internal static Image Stamp(string kind,string tone,bool inside,bool waiting,bool marked,bool recommend,bool here,bool active,int h){
        double w=inside?88:176;
        var art=new DrawingGroup();
        using(var g=art.Open()){
            g.DrawRectangle(Brushes.Transparent,null,new(0,0,w,h));
            const string gold="#FFDB8B",milk="#FFFAE3",red="#A22F39";
            string edge=marked||recommend?red:here?"#B76728":"#674E30";
            string fill=marked?red:here?"#056961":active?tone:"#465C58";
            string mist=marked?"#FFEDDF":"#EAF4EFDE";
            void Figure(string data,Brush brush,Pen? line=null)=>g.DrawGeometry(brush,line,Cartography.PathOf(data));
            if(inside){
                Point mid=new(44,21);
                double r=waiting?14:19.5;
                string tag=marked||recommend?red:fill;
                if(!waiting||marked||recommend){
                    g.DrawEllipse(C("#3323241A"),null,new(44,23),r+2,r+2);
                    g.DrawEllipse(C(milk),P(edge,1.35),mid,r+1.5,r+1.5);
                    g.DrawEllipse(ExpeditionSkin.Gradient(waiting?mist:fill,waiting?"#FFDFAC":"#112F31",80),P(gold,1.3),mid,r,r);
                    if(!waiting){
                        foreach(int sign in new[]{-1,1}){
                            g.PushTransform(new MatrixTransform(sign,0,0,1,44,21));
                            Figure("M17,0 L23,-4 28,0 23,4Z",C("#F7D392"),P(edge,1));
                            Figure("M21,0 L23,-2 25,0 23,2Z",C(fill));
                            g.Pop();
                        }
                        foreach(int i in new[]{0,1,2,3})AtlasPlate.Ring(g,mid,r-2.7,"#BDEBC581",1.05,i*Math.PI/2+.24,1.09);
                    }
                }else{
                    g.DrawEllipse(C(mist),P("#916C8880",1.05),mid,r,r);
                    g.DrawEllipse(null,new Pen(C("#B53A5955"),1.25){DashStyle=new DashStyle(new[]{5.0,3.4},0)},mid,r-2.2,r-2.2);
                }
                Cartography.Symbol(g,kind,mid,waiting?20:25,waiting?"#315B58":milk,waiting?"#315B58":gold,true);
                if(waiting&&!marked&&!recommend){
                    Figure("M12,41 H76 L71,51 76,61 H12 L17,51Z",C("#D0FAF6E7"));
                }else{
                    Figure("M0,51 L7,40 H81 L88,51 81,63 H7Z",C("#462A3228"));
                    Figure("M0,50 L7,39 H81 L88,50 81,62 H7Z",C(tag),P("#F6DEAC",1.1));
                    Figure("M3,50 L7,46 10,50 7,54Z M78,50 L81,46 85,50 81,54Z",C(gold));
                    g.DrawLine(P("#95FFDC92",1),new(10,60),new(78,60));
                }
                if(marked||recommend){
                    Figure("M5,13 L16,21 5,29 8,21Z M83,13 L72,21 83,29 80,21Z",C(red),P(milk,1));
                }
            }else{
                var outline=Cartography.PathOf("M0,16 L6,10 6,4 12,4 16,0 H160 L164,4 170,4 170,10 176,16 170,22 170,28 164,28 160,32 H16 L12,28 6,28 6,22Z");
                g.PushTransform(new MatrixTransform(1,0,0,(h-3)/32d,0,1.5));
                var line=P(waiting?"#485F57":gold,marked||recommend?2:1.1);
                if(waiting)line.DashStyle=DashStyles.Dash;
                g.DrawGeometry(waiting?C(mist):ExpeditionSkin.Gradient(fill,"#162F32",57),line,outline);
                if(!waiting){
                    g.DrawGeometry(null,P("#95F5D791",.8),Cartography.PathOf("M14,7 L18,3 H158 L162,7 M14,25 L18,29 H158 L162,25"));
                    Figure("M9,16 L13,12 17,16 13,20Z M159,16 L163,12 167,16 163,20Z",C(gold));
                }
                if(marked||recommend)Figure("M38,31 H138 L145,28 H31Z",C("#FF9471"));
                g.Pop();
                Cartography.Symbol(g,kind,new Point(37,h*.5),h<40?22:28,waiting?"#274441":milk,waiting?"#274441":gold,true);
            }
        }
        art.Freeze();
        return new Image{Source=new DrawingImage(art),Width=w,Height=h,Stretch=Stretch.Fill,IsHitTestVisible=false};
    }

    internal static void Landscape(DrawingContext g,double w,double h){
        // Full-width ink wash, with unscaled sun and blossom silhouettes in the margins.
        g.PushTransform(new ScaleTransform(w/1000,h/430));
        void Ink(string p,string c)=>g.DrawGeometry(C(c),null,Cartography.PathOf(p));
        void Trace(string p,string c,double n)=>g.DrawGeometry(null,P(c,n),Cartography.PathOf(p));
        Ink("M0,200 Q63,145 78,155 L117,124 138,131 171,103 193,119 212,115 245,148 273,153 295,177 335,187 365,206 0,277Z","#19274F50");
        Ink("M526,229 L602,185 619,189 668,154 691,161 742,116 773,137 797,112 848,81 867,86 902,56 922,83 939,76 1000,111 V223Z","#1E29675A");
        Ink("M678,235 L781,182 828,147 851,151 907,122 939,138 971,99 1000,109 V269Z","#17365C54");
        Ink("M0,354 L47,329 76,333 120,309 145,310 209,343 245,335 350,373 471,403 0,430Z","#2D225A55");
        Ink("M536,430 L620,410 731,369 760,375 829,330 854,337 914,302 938,311 1000,253 V430Z","#2D225A55");
        Ink("M0,405 Q48,367 89,383 T185,393 Q225,382 284,416 L399,430 H0Z M650,430 Q752,394 802,393 T944,363 L1000,323 V430Z","#4130544B");
        Trace("M765,132 H853 Q887,132 871,125 Q856,119 858,128 M876,137 H974 M700,145 H816 M19,260 H108 Q131,260 127,252 Q122,244 114,251 M88,267 H185 M909,282 H986","#B0FEF5D6",1.4);
        Trace("M840,105 L871,87 893,86 902,61 M157,125 L171,109 204,128 M50,340 L82,335 120,312 M781,383 L829,333 853,342 913,306","#44537D6A",1.25);
        // Pavilion on a distant promontory.
        Ink("M924,301 L929,294 V279 L916,277 Q934,272 942,263 L945,257 948,263 Q959,272 973,277 L960,279 V295 L965,305Z M933,281 H940 V295 H933Z M946,281 H956 V297 H946Z","#77476258");
        Trace("M918,275 Q934,273 944,260 Q954,273 972,275 M922,301 H970","#8150705E",1.5);
        g.Pop();
        double unit=Math.Min(w/1000,h/430);
        g.PushTransform(new MatrixTransform(unit,0,0,unit,w*.91,h*.19));
        g.DrawEllipse(ExpeditionSkin.Gradient("#BCDA795C","#22E09A6A",90),null,new(),31,31);
        g.DrawEllipse(null,P("#88FFE9B4",1.25),new(),35,35);
        Ink("M-79,6 Q-69,5 -65,10 Q-60,2 -52,2 Q-60,5 -65,14 Q-70,8 -79,6Z M-51,-9 Q-45,-10 -41,-6 Q-38,-13 -30,-14 Q-37,-10 -41,-3Z","#BB304B44");
        g.Pop();
        g.PushTransform(new ScaleTransform(unit*.84,unit*.8));
        Ink("M0,137 Q33,78 43,82 L66,59 103,52 139,17 98,47 71,49 75,24 63,52 39,72 20,72 39,50 42,29 31,52 0,77Z","#A4355048");
        Trace("M3,93 L62,78 91,82 104,72 M45,71 L50,49 68,32 M107,44 L136,40 154,29 M20,85 L19,54 11,43","#9D414E40",2);
        foreach(var b in new[]{new Point(41,43),new(67,31),new(76,51),new(57,75),new(124,38),new(140,20),new(95,80),new(83,86),new(18,57),new(114,50),new(153,29)}){
            g.PushTransform(new TranslateTransform(b.X,b.Y));
            double r=2.8+.25*(b.X%7);
            for(int i=0;i<5;i++){g.DrawEllipse(C(i%2==1?"#D9C45749":"#E1E58978"),null,new(0,r),r*.8,r);g.PushTransform(new RotateTransform(72));}
            for(int i=0;i<5;i++)g.Pop();
            g.DrawEllipse(C("#FFE3A3"),null,new(),1.6,1.6);g.Pop();
        }
        g.Pop();
        g.DrawRectangle(null,P("#B7D2B573",1),new(4,4,w-8,h-8));
        foreach(int x in new[]{1,-1})foreach(int y in new[]{1,-1}){
            g.PushTransform(new MatrixTransform(x,0,0,y,x==1?4:w-4,y==1?4:h-4));
            Trace("M0,26 V0 H27 M4,20 V4 H15 V10 H9 V7 M0,16 H9 V13","#BB875933",1.25);
            g.Pop();
        }
    }
}
