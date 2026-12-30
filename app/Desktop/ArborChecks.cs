namespace Tide;
public sealed partial class Shell
{
    void CheckArbor(Action<bool,string> ok,Action<string,int,int> pageShot,Action<string> tap,string folder){
        if(!(testing&&example&&Catalog.Sui))throw new InvalidOperationException();
        var host=(FrameworkElement)Content;
        void Layout(int w=1366,int h=768){
            host.Measure(new Size(w,h));host.Arrange(new Rect(0,0,w,h));host.UpdateLayout();
        }
        E Field<E>(string name)where E:FrameworkElement{
            Layout();
            return ThemeElements<E>(host).FirstOrDefault(x=>x.Name==name)??throw new InvalidOperationException(name);
        }
        void Click(string name){
            var b=Field<Button>(name);ok(b.IsEnabled&&b.ActualWidth>0&&b.ActualHeight>0,"可用入口 "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Text(string name,string s){Field<TextBox>(name).Text=s;}
        void Shot(string key,int w=1366,int h=768)=>pageShot("arbor-"+key,w,h);
        void Note(string text){Text("TreeMemo",text);Click("TreeStore");ok(arbor?.Original?.Text==text,"手记写入");}
        void Go()=>GardenGo(false,6);
        void Draft(ArborReading? q,BitmapSource? img){
            arbor!.Preview=img;arbor.Proposal=q;arbor.Status="合成练习，尚未保存。";GardenDraw(false);
        }
        var a=new ArborPlace(9,17,9,"易与");
        var b=new ArborPlace(9,17,24,"易与");
        var c=new ArborPlace(10,15,9,"祸乱");
        var d=c with{Origin=17};
        var e=new ArborPlace(9,17,16,"拾遗");
        ok(!ArborPage.Of(run).Any()&&!JsonSerializer.Serialize(run).Contains("\"Arbor\""),"旧档未写入空列");
        ok(!db.Pictures(run.Id).Any(),"旧档无图片");
        Nav(0);VisitGardenDemo(4,false);
        var board=run.Map!;
        ok(ArborPlace.Locate(board,7)==a&&ArborPlace.Locate(board,19)==b&&ArborPlace.Locate(board,11)==e,"是非境同名格");
        var alt=GardenExample(5);
        ok(ArborPlace.Locate(alt,6)==c,"今昔境同格不同境");
        var weak=GardenExample(4);
        weak.Garden!.Weak=new[]{7};
        ok(ArborPlace.Locate(weak,7)==null&&ArborPlace.Locate(weak,-1)==null,"不以轮廓与缺失格开单");
        ok(ArborPlace.Locate(board,12)==null&&ArborPlace.Locate(GardenExample(0),1)==null&&
            !new ArborPlace(9,17,17,"易与").Valid&&!new ArborPlace(10,18,9,"拾遗").Valid,"起点、主图和错误境位拒绝");
        int first=board.nodes.FindIndex(n=>n.type=="未明");
        ok(first<0||ArborPlace.Locate(board,first)==null,"不把推测写成节点");
        gardenNode=7;GardenGo(false,0);Shot("entry",1550,890);
        string before=JsonSerializer.Serialize(run);
        Click("ArborLink");ok(arbor?.Place==a&&gardenTab==6,"路线图直达手记");
        Click("TreeRead");ok(arbor?.Status.Contains("选择窗口")==true&&arbor.Preview==null&&arbor.Proposal==null,"离线练习无取窗，未沿用旧图");
        ok(before==JsonSerializer.Serialize(run),"浏览不改本局");
        Shot("empty",1152,720);
        Text("TreeFee","-1");Click("TreeStore");ok(!ArborPage.Of(run).Any(),"负刷新费不保存");
        Text("TreeFee","");Text("TreePrice2","4");Click("TreeStore");ok(!ArborPage.Of(run).Any(),"缺名称不保存价格");
        Text("TreePrice2","");
        var pixels=new byte[384*216*4];
        for(int i=0;i<pixels.Length;i+=4){
            int x=i/4%384,y=i/4/384;
            pixels[i]=(byte)(60+x/4);pixels[i+1]=(byte)(72+y/2);pixels[i+2]=28;pixels[i+3]=255;
        }
        var sample=BitmapSource.Create(384,216,96,96,PixelFormats.Bgra32,null,pixels,384*4);
        sample.Freeze();
        var sold=new ArborSlot("票券",null,2);
        var sale=new ArborSlot("票券",2,1);
        var q=new ArborReading(2,new ArborSlot?[]{sale,sold,new("束伥索",5,1),new("《雅集》",5,1),new("罗德岛应急救援车",4,1),new("设计师量尺",3,1),null,null});
        ok(ArborPair.Agree(q,q)?.Slots[1]==sold&&ArborPair.Agree(q,null)==null,"两个一致画面才能形成候选");
        var changed=q.Slots.ToArray();changed[1]=sale;
        ok(ArborPair.Agree(q,new(2,changed))==null&&ArborPair.Agree(q,q with{Fee=3})==null,"转场中售罄变化、刷新费不一均暂缓");
        changed[1]=null;var partial=ArborPair.Agree(q,new(null,changed));
        ok(partial!=null&&partial.Slots[1]==null&&partial.Fee==null,"单帧亮起的格子和票数不补");
        changed[0]=sale with{Price=1};
        ok(ArborPair.Agree(q,new(2,changed))==null,"同格异价不可合并");
        changed[0]=new("别的商品",2,1);
        ok(ArborPair.Agree(q,new(2,changed))==null,"同价不同名不可合并");
        // Identical repeated titles and unchanged fees cannot prove identity.
        var cups=new ArborEdit(run,a,null){Fee="2"};
        var row=new ArborSlot?[8];
        for(int j=0;j<3;j++){
            cups.Names[j]="同名票券";cups.Marks[j]=1;
            row[j]=new("同名票券",new[]{12,15,9}[j],1);
        }
        cups.Proposal=new(2,row);cups.Use();
        ok(!cups.Dirty&&cups.Costs.All(x=>x=="")&&cups.Status.Contains("同一页"),"同名同费不同页，需要确认");
        cups.Use(samePage:true);
        ok(cups.Dirty&&cups.Costs.Take(3).SequenceEqual(new[]{"12","15","9"}),"玩家核对同页才按位补价");
        var denied=new ArborEdit(run,a,null){Proposal=new(3,row)};
        row[2]=row[2]! with{State=3};
        ok(ArborPair.Agree(denied.Proposal,denied.Proposal)==null,"成对画面也不能推测已购");
        denied.Use(confirmSold:true,samePage:true);
        ok(!denied.Dirty&&denied.Fee==""&&denied.Names.All(x=>x==""),"伪造已购拒绝整页写入");
        row[2]=row[2]! with{State=1};
        foreach(var priorState in new[]{2,3}){
            denied.Names[2]="同名票券";denied.Marks[2]=priorState;denied.Use(confirmSold:true,samePage:true);
            ok(denied.Fee==""&&!denied.Dirty&&denied.Names[0]==""&&denied.Marks[2]==priorState&&denied.Status.Contains("刷新"),"返架时拒绝混填其他商品和票数");
        }
        Draft(q,sample);
        var beforeSwitch=arbor!;
        var oldKeep=Field<Button>("TreeKeep");
        var oldFill=Field<Button>("TreeFill");
        var oldClose=Field<Button>("TreeDismiss");
        Text("TreeMemo","暂留草稿");
        long windowTicket=arborToken;
        Bind(null);
        ok(arborToken>windowTicket&&arbor==beforeSwitch&&arbor!.Preview==null&&arbor.Proposal==null,"断开窗口清空预览与候选");
        ok(arbor!.Dirty&&arbor.Memo=="暂留草稿"&&Field<TextBox>("TreeMemo").Text==arbor.Memo,"断开窗口不丢手填");
        ok(!ThemeElements<Button>(host).Any(x=>x.Name is "TreeKeep" or "TreeFill"),"断开后收起旧按钮");
        void OldClick(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        OldClick(oldKeep);OldClick(oldFill);
        ok(!arbor.WasStored&&arbor.Fee==""&&arbor.Names.All(x=>x=="")&&db.Pictures(run.Id).Count==0,"断开前的按钮不能填入或留图");
        Text("TreeMemo","");
        Draft(q,sample);
        OldClick(oldKeep);OldClick(oldFill);OldClick(oldClose);
        ok(arbor.Preview==sample&&arbor.Proposal==q&&!arbor.WasStored&&arbor.Fee==""&&db.Pictures(run.Id).Count==0,"上次预览的操作不能作用于新预览");
        Shot("preview",1550,912);
        Click("TreeFill");
        ok(arbor!.Dirty&&arbor.Names[1]=="票券"&&arbor.Marks[0]==1&&arbor.Marks[1]==2&&
            arbor.Costs[1]==""&&arbor.Fee=="2"&&arbor.Marks[6]==0,"同名分格、售罄不推定购买");
        ok(before==JsonSerializer.Serialize(run)&&db.Pictures(run.Id).Count==0,"补空与预览不自动存图、不串入背包");
        Click("TreeDismiss");ok(arbor.Preview==null&&arbor.Proposal==null,"收起即释放预览");
        Note("留两票，下一次回来再决定是否刷新。");
        ok(db.Pictures(run.Id).Count==0,"只存手记不存图");
        var rec=ArborPage.Latest(run,a)!;
        ok(rec.Fee==2&&rec.Slots[0]==sale&&rec.Slots[1]==sold&&rec.Slots.Count(v=>v!=null)==6,"货架落盘");
        Shot("shelf",1366,768);
        var current=arbor!;
        current.Marks[1]=3;current.Dirty=true;GardenDraw(false);
        Note("第 2 格票券确认买到，第 1 格还在。");
        ok(ArborPage.Latest(run,a)!.Slots[1]!.State==3&&!ArborPage.Accepts(run,rec,rec),"手动已购；过期编辑不覆盖新记录");
        var q2=q with{Slots=q.Slots.ToArray()};
        q2.Slots[0]=sold;
        Draft(q2,sample);
        ok(Field<TextBlock>("TreeEditState").Text.Contains("预览待核"),"旧页有新预览时不能提示已保存");
        Shot("same-page",1366,768);
        var savedAtPreview=JsonSerializer.Serialize(run);
        Click("TreeStore");
        ok(arbor!.Proposal!=null&&arbor.Status.Contains("还没有改动")&&JsonSerializer.Serialize(run)==savedAtPreview,"不能把预览当成已存的新记录");
        Click("TreeFill");ok(arbor!.Marks[0]==1&&arbor.Marks[1]==3,"补空保留明确状态");
        Click("TreeCheckSold");ok(arbor!.Marks[0]==2&&arbor.Marks[1]==3&&arbor.Costs[0]=="2","同页核对才更新售罄、保留原价和已购");
        Click("TreeKeep");
        ok(db.Pictures(run.Id).Count==1&&arbor!.WasStored,"主动保存单图");
        ok(!Field<Button>("TreeKeep").IsEnabled,"同一预览不重复留图");
        Click("TreeDismiss");Click("TreeStore");
        var pic=db.Pictures(run.Id).Single();
        ok(pic.Place==a&&pic.Round==1&&db.ReadArborPicture(pic)?.PixelWidth==384&&!JsonSerializer.Serialize(run).Contains(pic.Id),"本机可回看且撤销记录不含图像");
        ok(db.ReadArborPicture(pic with{RunId=run.Id+1})==null&&!db.RemoveArborPicture(pic with{RunId=run.Id+1}),"相册不可跨局取删");
        Click("TreeNewShelf");
        ok(arbor!.Round==2&&arbor.Fee==""&&arbor.Names.All(x=>x=="")&&arbor.Marks.All(x=>x==0)&&arbor.Preview==null,"刷新空页不继承");
        Text("TreeFee","0");ok(Field<TextBlock>("TreeEditState").Text.Contains("未保存"),"编辑时标题明确未保存");
        Text("TreeItem1","票券");Text("TreePrice1","3");
        Note("只作手填演示，确认下一次免费。");
        ok(ArborPage.Latest(run,a)?.Fee==0&&ArborPage.Of(run).Count()==2,"免费与未知分开");
        Draft(q,sample);Click("TreeFill");
        ok(arbor!.Costs[0]=="3"&&arbor.Names[1]==""&&arbor.Fee=="0"&&arbor.Status.Contains("变了"),"跨货架冲突拒绝部分混填");
        Click("TreeDismiss");Shot("round2",1280,720);
        Click("TreeNote9G17P9R1");
        ok(arbor!.Round==1&&arbor.Marks[1]==3&&!ArborActive(arbor,false)&&!ThemeElements<Button>(host).Any(x=>x.Name=="TreeRead"),"旧货架可查不可读新图");
        Click("ArborAdd");Shot("choose",1280,720);
        Click("TreePos16");Click("TreeChoose");
        ok(arbor!.Place==e,"手动选格定位拾遗");
        Note("演示，拾遗里先看右侧选项。");
        Shot("find",1280,720);
        ArborOpen(false,b);
        Note("同境另一家易与，尚未看清报价。");
        ok(ArborPage.Latest(run,b)!.Fee==null,"同名店不沿用票数");
        ArborOpen(false,c);
        Note("今昔境 B3 起点，祸乱里记下敌人。");
        ArborOpen(false,d);
        Note("今昔境 D3 起点，先看两侧。");
        ok(ArborPage.Latest(run,c)!.Text.Contains("B3")&&ArborPage.Latest(run,d)!.Text.Contains("D3"),"同境同名不同起点不串");
        ok(ArborPage.Conflict(run,c with{Kind="易与"})&&!ArborPage.Conflict(run,a),"同一格类型冲突需复核");
        ok(ArborPage.Of(run).Count()==6&&ArborPage.Latest(run,a)?.Fee==0,"三类手记以及两家店分离");
        var safe=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(run))!;
        safe.Garden!.Arbor=null;ok(JsonSerializer.Serialize(safe)==before,"保存手记无其他资源、背包、成交、地图和设置副作用");
        Click("ArborAlbums");ok(Field<Image>("TreePhoto").Source!=null,"相册可回看");
        Shot("album",1230,766);
        Click("ArborAlbums");ok(arbor!.Place==d,"返回编辑原来的手记");
        var retire=arbor!;
        ArborRemove(false,retire,true);
        ok(ArborPage.Latest(run,d)==null&&ArborPage.Latest(run,c)!=null&&db.Pictures(run.Id).Count==1,"只删指定手记");
        Undo();ok(ArborPage.Latest(run,d)!=null&&arbor==null&&db.Pictures(run.Id).Count==1&&!ArborOwn(retire),"撤销不复用过期草稿或图片");
        Go();Shot("list",1366,768);
        Click("TreeNote9G17P9R1");
        ok(arbor!.Place==a&&arbor.Marks[0]==2&&arbor.Marks[1]==3,"恢复后按格位和页读取");
        Note("第 1 格售罄。只确认买到第 2 格。");
        var snap=JsonSerializer.Serialize(run);
        var id=run.Id;
        using(var readback=new Journal(db.Root)){
            ok(snap==JsonSerializer.Serialize(readback.Current)&&readback.Pictures(id).Single()==pic,"重开本局保留手记和留图");
            ok(readback.ReadArborPicture(pic)?.PixelHeight==216,"重开后可解码图片");
        }
        var old=run;
        var stale=arbor!;
        Draft(q,sample);GardenGo(false,0);
        ok(arbor!.Preview==null&&arbor.Proposal==null,"离开手记后清空未存图和候选");
        db.NewRun();undo.Clear();ResetGarden();Go();
        ok(ArborPage.Of(run).Count()==0&&db.Pictures(run.Id).Count==0&&run.Id!=id,"换局后手记和相册不串入");
        ArborStore(false,stale);
        ok(!ArborActive(stale,false)&&!ArborPage.Of(run).Any(),"旧局草稿和异步结果失效");
        bool rejected=false;
        try{db.SaveArborPicture(old,a,1,sample);}catch(InvalidOperationException){rejected=true;}
        ok(rejected,"拒绝旧局图片");
        ArborOpen(false,a);Note("新局同格重新记。");
        ok(ArborPage.Of(run).Count()==1&&ArborPage.Latest(run,a)?.Text=="新局同格重新记。"&&JsonSerializer.Serialize(db.Recent().First())==snap,"新局同格不会覆盖上局");
        gardenHistory=id;Nav(4);
        Shot("archive",1470,930);
        Click("TreeReviewAlbum");
        ok(Field<Image>("TreePhoto").Source!=null,"个人数据可回看上一局");
        ArborDeleteImage(old,pic,false,true,true);
        ok(db.Pictures(id).Count==0&&db.ReadArborPicture(pic)==null&&JsonSerializer.Serialize(db.Recent().First())==snap,"删除图片保留历史手记，删除不进入撤销");
        using(var verify=new Journal(db.Root)){
            ok(verify.Pictures(id).Count==0&&ArborPage.Of(verify.Recent().First()).Count()==6,"重开后删除的图片没有回流");
        }
        Go();run.Done=true;Go();
        ok(!Field<Button>("ArborAdd").IsEnabled&& !ArborActive(arbor!,false),"已结算只读");
    }
}
