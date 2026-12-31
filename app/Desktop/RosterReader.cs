namespace Tide;

// OCR only nominates names. Only a player confirmation may alter the run.
internal static partial class RosterReader {
    internal const string HireView="应急雇佣";
    internal const string HireNotice="一战协助提示";

    // Only nominate the current contact sheet. A gold selection edge is not a
    // receipt, the refresh button is not the card price, and notices can stack.
    static Result? ReadHire(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<600||height<320||width/(double)height is <1.50 or >1.94)
            return null;
        var labels=words.Where(t=>t.x>=0&&t.y>=0&&t.w>0&&t.h>0&&
                t.x+t.w<=width+1&&t.y+t.h<=height+1)
            .Select(t=>(s:Clean(t.text),x:(t.x+t.w*.5)/width,y:(t.y+t.h*.5)/height,
                 right:(t.x+t.w)/width,h:t.h/height)).ToArray();
        bool heading=labels.Any(t=>t.y is >=.065 and <=.145&&t.x is >=.42 and <=.86&&
            t.s.Contains("应急雇佣")&&t.s.Contains("干员"));
        if(heading&&labels.All(t=>!t.s.Contains("招募券")&&!t.s.Contains("确认招募")&&
           !t.s.Contains("放弃招募")&&!t.s.Contains("开始行动")&&!t.s.Contains("留存这张"))){
            var tags=labels.Where(t=>t.y is >=.118 and <.73&&t.h is >=.010 and <=.035&&
                 (t.x is >=.41 and <=.53 or >=.675 and <=.79)&&t.s.Contains("名同类")).ToArray();
            bool action=labels.Any(t=>t.y is >=.79 and <.901&&t.x is >=.61 and <.91&&
                 t.s.TrimStart('。','．','·','.').StartsWith("雇佣",StringComparison.Ordinal))||
                labels.Any(t=>t.y is >=.16 and <.33&&t.x is >=.24 and <=.417&&t.s=="刷新");
            if(action&&tags.Any(a=>tags.Any(z=>a.x<.54&&z.x>.66&&Math.Abs(a.y-z.y)<.024))){
                var list=new List<string>();
                foreach(var tag in tags.OrderBy(t=>Math.Round(t.y*10)).ThenBy(t=>t.x)){
                    // A card label sits below and to the right of its own class count.
                    var names=labels.Where(t=>t.h is >=.013 and <=.042&&t.y-tag.y is >=.023 and <=.076&&
                          t.right-tag.x is >=.121 and <=.218&&Math.Abs(t.right-(tag.x<.54 ? .647 : .918))<=.041)
                        .Select(t=>HireLabel(t.s))
                        .Where(n=>BossGuide.Actors.ContainsKey(n)).Distinct().ToArray();
                    if(names.Length==1&&!list.Contains(names[0]))list.Add(names[0]);
                }
                var seats=labels.Where(t=>t.y is >=.78 and <.9&&t.x is >=.73 and <.89&&
                        t.s.Length==4&&t.s.StartsWith("剩余",StringComparison.Ordinal)&&
                        t.s[2] is >= '1' and <= '3'&&t.s[3]=='次')
                    .Select(t=>t.s[2]-'0').Distinct().ToArray();
                return new Result(HireView,list.Count<=8?list.ToArray():Array.Empty<string>(),false){
                    HireSeats=seats.Length==1?seats[0]:null};
            }
        }
        // A toast can survive on top of a new screen. Give ordinary pages
        // precedence. A partial notification can veto an arrival, never add it.
        if(labels.Any(t=>t.s.Contains("招募券")||t.s.Contains("确认招募")||t.s.Contains("放弃招募")||
           t.s.Contains("已招募干员")||t.s.Contains("开始行动")||t.s.Contains("留存这张")||
           t.s.Contains("进阶")||t.s is "招募" or "招募指令" or "已编队"))return null;
        var side=labels.Where(t=>t.x>=.824&&t.right>=.888&&t.y is >.045 and <.435&&t.h is >=.012 and <=.070).ToArray();
        bool warning=false;
        foreach(var line in side.OrderByDescending(t=>t.y)){
            bool good=line.s.Contains("协助一场作战后离");
            if(!good&&!(line.s.Contains("协助")&&line.s.Contains("场作")&&line.s.Contains("后离开")))continue;
            var above=side.Where(t=>line.y-t.y is >=.018 and <=.066&&Math.Abs(line.x-t.x)<=.082&&
                                    t.s.IndexOf("加入",StringComparison.Ordinal)>0).ToArray();
            if(!good&&above.Length==0)continue;
            warning=true;
            if(good&&above.Length==1){
                var s=above[0].s;string name=s[..s.IndexOf("加入",StringComparison.Ordinal)];
                if(BossGuide.Actors.ContainsKey(name)&&name.Length>=2)
                    return new Result(HireNotice,Array.Empty<string>(),false){HireName=name};
            }
        }
        return warning?new Result(HireNotice,Array.Empty<string>(),false):null;
    }

    // Read the small name strips together, anchored to the green coins printed
    // on this frame. A scroll can hide the top class-count captions. Absence of
    // a caption does not propagate a name from another frame or column.
    static async Task<Result> HireStrips(BitmapSource image,Box[] words,Result entry){
        int width=image.PixelWidth,height=image.PixelHeight;
        if(entry.Names.Length is <2 or >=8||width/(double)height is <1.585 or >1.615)return entry;
        const int w=1152,h=720,cols=3,cw=332,ch=80;
        var resized=new TransformedBitmap(image,new ScaleTransform((double)w/width,(double)h/height));
        var source=new FormatConvertedBitmap(resized,PixelFormats.Bgra32,null,0);
        var pixels=new byte[w*h*4];source.CopyPixels(pixels,w*4,0);
        var grid=new List<(int x,int y)>();
        foreach(int coin in new[]{678,990}){
            // An undiscounted price shifts the icon right. Its position
            // identifies a card, never the actual cost or a free hire.
            int count=0,sum=0,first=0,last=0;
            for(int y=142;y<=590;y++){
                int row=0;
                for(int x=coin-12;x<=coin+31;x++){
                    int p=(y*w+x)*4,r=pixels[p+2],g=pixels[p+1],b=pixels[p];
                    if(g>139&&b>96&&g>r+60&&b>r+22)row++;
                }
                if(row>=3){
                    if(count==0)first=y;
                    last=y;sum+=y*row;count+=row;
                }
                if(y-last<=2||count==0)continue;
                if(count is >=113 and <=352&&last-first is >=13 and <=23){
                    int cy=(sum+count/2)/count;
                    if(Enumerable.Range(0,4).Any(i=>cy-i*121.5 is >=166 and <=208))
                        grid.Add((coin+67,cy-56));
                }
                sum=count=0;
            }
        }
        if(grid.Count is <3 or >8||!grid.Any(a=>grid.Any(b=>a.x<b.x&&Math.Abs(a.y-b.y)<5)))return entry;
        var ordered=grid.OrderBy(t=>t.y).ThenBy(t=>t.x).ToArray();
        double shift=ordered[0].y;
        if(ordered.Any(t=>Math.Abs(t.y-shift-121.5*Math.Round((t.y-shift)/121.5))>4))return entry;
        ordered=ordered.OrderBy(t=>Math.Round((t.y-shift)/121.5)).ThenBy(t=>t.x).ToArray();
        var names=new string[ordered.Length];
        var gaps=new List<int>();
        for(int i=0;i<ordered.Length;i++){
            var (x,y)=ordered[i];
            var direct=words.Where(t=>t.h*h/height is >=9 and <31&&Math.Abs((t.y+t.h*.5)*h/height-y)<10&&
                        Math.Abs((t.x+t.w)*w/width-x)<7)
                .Select(t=>HireLabel(t.text)).Where(BossGuide.Actors.ContainsKey).Distinct().ToArray();
            if(direct.Length>1)continue;
            if(direct.Length==1){
                if(direct[0].Length>=2||entry.Names.Contains(direct[0]))names[i]=direct[0];
            }else gaps.Add(i);
        }
        if(!entry.Names.All(names.Contains)||names.Where(n=>n!=null).Distinct().Count()!=names.Count(n=>n!=null))
            return entry;
        if(gaps.Count>0){
            int sw=cw*cols,sh=gaps.Count*ch;
            var sheet=new byte[sw*sh];Array.Fill(sheet,(byte)255);
            for(int j=0;j<gaps.Count;j++){
                var (x,y)=ordered[gaps[j]];
                for(int dy=-11;dy<12;dy++)for(int dx=-121;dx<4;dx++){
                    int pixel=((y+dy)*w+x+dx)*4;
                    int ink=Math.Min(pixels[pixel],Math.Min(pixels[pixel+1],pixels[pixel+2]));
                    for(int k=0;k<cols;k++)if(ink>=126+32*k){
                        int dst=(j*ch+16+2*(dy+11))*sw+k*cw+40+2*(dx+121);
                        sheet[dst]=sheet[dst+1]=sheet[dst+sw]=sheet[dst+sw+1]=0;
                    }
                }
            }
            var bitmap=BitmapSource.Create(sw,sh,96,96,PixelFormats.Gray8,null,sheet,sw);bitmap.Freeze();
            var retry=await LocalVision.Read(bitmap).ConfigureAwait(false);
            for(int j=0;j<gaps.Count;j++){
                var candidates=retry.Where(t=>(int)((t.y+t.h*.5)/ch)==j)
                    .GroupBy(t=>(int)((t.x+t.w*.5)/cw))
                    .Where(g=>Math.Abs(g.Max(t=>t.x+t.w)-(g.Key*cw+282))<11)
                    .Select(g=>HireLabel(string.Concat(g.OrderBy(t=>t.x).Select(t=>t.text))))
                    .Where(n=>n.Length>=2&&BossGuide.Actors.ContainsKey(n)).GroupBy(n=>n).ToArray();
                if(candidates.Length==1&&candidates[0].Count()>=2&&!names.Contains(candidates[0].Key))
                    names[gaps[j]]=candidates[0].Key;
            }
        }
        var kept=names.Where(n=>!string.IsNullOrEmpty(n)).ToArray();
        return kept.Length>entry.Names.Length?entry with{Names=kept}:entry;
    }
    static string HireLabel(string label){
        var name=Clean(label);
        return name.StartsWith("预备干员",StringComparison.Ordinal)?
            name.Replace('·','-').Replace('．','-').Replace('.','-'):name;
    }

    internal const string LoadingView="作战载入";
    internal const string AssistantView="助手界面";
    internal record Result(string Source,string[] Names,bool Eligible) {
        [System.Text.Json.Serialization.JsonIgnore]
        internal VoucherLevels.Seen[] ReviewCards{get;init;}=Array.Empty<VoucherLevels.Seen>();
        internal int UnnamedFree{get;init;}
        internal string FreeSpots{get;init;}="";
        internal int[] CheckFreeRows{get;init;}=Array.Empty<int>();
        internal string[] VisiblePromotions{get;init;}=Array.Empty<string>();
        internal int UnreadPromotions{get;init;}
        internal string[] SupplementaryHints{get;init;}=Array.Empty<string>();
        internal IReadOnlyDictionary<string,int> Training{get;init;}=new Dictionary<string,int>();
        internal int? HireSeats{get;init;}
        internal string? HireName{get;init;}
        internal bool Contact=>Source is HireView or HireNotice;
        internal string ContactSummary=>Source==HireView?
            "应急雇佣 · "+(Names.Length==0?"名单待核":Names.Length+" 名候选")+"。在本局参谋的招募页核对剩余次数和锭价。":
            (HireName==null?"应急雇佣提示":HireName+" · 应急雇佣")+"，仅协助一战，未记为长期入队。";
        internal OpeningHand? Opening{get;init;}
        public int? Expected{get;init;}
        public int? Strips{get;init;}
        internal SquadEvidence.Sample? Panel{get;init;}
        internal SquadGrid.Stamp? Mark{get;init;}
        internal TicketEvidence.Focus? Selected{get;init;}
        internal SquadEvidence.Label[] Positions{get;init;}=Array.Empty<SquadEvidence.Label>();
        internal SquadEvidence.Verdict? Review{get;init;}
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        public string[] Details{get;init;}=Array.Empty<string>();
#endif
    }
    internal static string FullLabel(string read,int count,SquadLabels.Vote vote){
        if(vote.Name=="")return read;
        if(read=="")return vote.Score>=.57&&vote.Gap>=.09?vote.Name:"";
        // A fragmented strip can OCR as a different legitimate operator
        // (e.g. the two surviving characters of 纯烬艾雅法拉 read as 艾拉).
        if(vote.Name.Length>read.Length&&vote.Score>=.57){
            if(vote.Name.EndsWith(read,StringComparison.Ordinal))
                return vote.Score>=.75&&vote.Gap>=.17?vote.Name:"";
            if(count<=1&&vote.Name.Length>=read.Length+2&&vote.Score>=.83&&vote.Gap>=.25)
                return vote.Name;
        }
        return read;
    }
    static int? RosterCount(Box[] words,int width,int height){
        foreach(var b in words){
            if(b.x<width*.075||b.x>width*.235||b.y<height*.90||b.y>height*.99)continue;
            var parts=Clean(b.text).Replace('／','/').Split('/');
            if(parts.Length==2&&int.TryParse(parts[0],out int count)&&int.TryParse(parts[1],out int max)&&
                count>0&&max>=count&&max<=13)return count;
        }
        return null;
    }
    static string Clean(string text)=>text.Trim(' ','·','\n','\t','，',':','：').Replace(" ","").Replace('•','·').Replace('－','-');
    internal const string RecapView="探索回顾";
    internal const string RecapNotice="正在查看探索记录，招募记录不算当前券面。";

    // The credits contain names and repeated past actions in a narrow central
    // column. The separate score table instead counts battles and recruits.
    // Neither a single past-tense word nor a centered name proves a recap.
    static bool IsRecap((string name,double x,double y,double h)[] boxes){
        if(Catalog.Topic!="blackflow"||!boxes.Any(z=>z.name.Contains("招募")))return false;
        if(boxes.Any(b=>b.name is "放弃" or "进阶" or "希望" or "取消" or "开始行动" or "临时招募" or "确认留存"||
            b.name.Contains("确认招募")||b.name.Contains("放弃招募")||b.name.Contains("留存这张")||
            b.name.Contains("希望不足")||b.name.Contains("招募券")&&
            !(b.name.StartsWith("获得",StringComparison.Ordinal)&&b.name.EndsWith("招募券",StringComparison.Ordinal)&&
                Math.Abs(b.x-.5)<=.054&&b.h is >=.009 and <=.040)))return false;
        if(boxes.Any(z=>z.x is >=.23 and <=.31&&z.y is >=.42 and <=.49&&z.name=="普通战斗次数"&&
           boxes.Any(k=>Math.Abs(k.x-z.x)<.018&&k.y-z.y is >=.061 and <=.10&&k.name=="招募干员次数")&&
           boxes.Any(k=>Math.Abs(k.x-z.x)<.035&&z.y-k.y is >=.055 and <=.10&&k.name=="通过步数")&&
           boxes.Any(k=>Math.Abs(k.x-z.x)<.035&&z.y-k.y is >=.129 and <=.18&&k.name=="通过层数")))return true;
        var center=boxes.Where(b=>Math.Abs(b.x-.5)<=.054&&b.h is >=.009 and <=.040).ToArray();
        if(!center.Any(b=>b.name.Contains("招募")))return false;
        bool Row(string word)=>center.Any(b=>b.name.Contains(word));
        if(Row("保密等级")&&Row("获得了")&&Row("难度")&&Row("选择了"))return true;
        if(!Row("通过了")||!Row("获得了")||!(Row("消耗了")||Row("进入了")||Row("前往了")))return false;
        var log=center.Where(b=>b.name.Contains("通过了")||b.name.Contains("获得了")||
            b.name.Contains("消耗了")||b.name.Contains("招募")).ToArray();
        return log.Length>=4&&log.Max(b=>b.y)-log.Min(b=>b.y)>.14;
    }

    internal static Result Identify(Box[] words,int width,int height,bool manual){
        if(width<100||height<100)return new("",Array.Empty<string>(),false);
        var boxes=words.Where(w=>w.w>0&&w.h>0&&w.x>=0&&w.y>=0&&w.x+w.w<=width+1&&w.y+w.h<=height+1)
            .Select(w=>(name:Clean(w.text),x:(w.x+w.w*.5)/width,y:(w.y+w.h*.5)/height,h:w.h/height)).ToArray();
        bool Found(string needle)=>boxes.Any(b=>b.name.Contains(needle));
        // The coach itself lists operators beside “加入编队” or “移出编队”.
        // A full window and a clipped advice panel have different landmarks.
        if(Found("本局参谋")||Found("核对干员和阶段")||Found("填入候选")||Found("参谋设置")||
            Found("本局设置")&&(Found("返回地图")||Found("下一张券"))||Found("补位收益")&&Found("加入本局"))
            return new(AssistantView,Array.Empty<string>(),false);
        bool tools=Found("呼出浮栏")||Found("选择窗口")||Found("读取窗口");
        bool rosterTools=Found("识别名单")||Found("记为已招")||Found("看抓位");
        bool advice=Found("按本局可用")||Found("登记进阶")||Found("登记首招")||Found("试排编队")||Found("优先进阶");
        bool rosterActions=Found("加入编队")||Found("移出编队")||Found("本局已招")||Found("本局干员");
        if((tools&&(Found("潮迹")||Found(Shell.AppName)||Found("Tab游戏内呼出")))||
           (rosterTools&&rosterActions)||
           (advice&&(Found("核对券面")||Found("识别券面")||Found("录入券面"))))
            return new(AssistantView,Array.Empty<string>(),false);
        if(Catalog.Topic=="blackflow"&&boxes.Any(b=>b.name.Contains("应急雇佣")||b.name.Contains("协助"))&&
            ReadHire(words,width,height) is {} contact)return contact;
        if(OpeningHand.Title(words,width,height) is {} start)
            return new(OpeningHand.Source,Array.Empty<string>(),false){Opening=start};
        if(IsRecap(boxes))return new(RecapView,Array.Empty<string>(),false);
        bool offers=boxes.Any(z=>z.name.Replace("已招募干员","").Contains("招募"))||Found("进阶")||Found("招募券")||Found("放弃招募")||Found("确认招募")||Found("招募指令")||Found("可招募")||Found("临时招募")||Found("可进阶");
        bool squad=boxes.Any(b=>b.name.Contains("编队")&&!b.name.Contains("加入编队")&&
            !b.name.Contains("移出编队")&&!b.name.Contains("试排编队")&&!b.name.Contains("已编队")&&
            !b.name.Contains("，编队"))||Found("开始行动")||Found("已招募干员");
        bool arrival=Found("干员加入")||Found("新干员")||Found("获得干员");
        var candidates=boxes.Where(b=>b.h is >=.010 and <=.104&&b.y>.11&&b.x>.03&&b.x<.98)
            .OrderBy(b=>b.y).ThenBy(b=>b.x).Select(b=>b.name.TrimStart('=','一','－','·','•','、'))
            .Where(x=>BossGuide.Actors.ContainsKey(x)).Distinct().Take(20).ToArray();
        // A loading tip can mention recruiting. Require both central title
        // rows in order, and no independent evidence of a voucher or roster.
        if(offers&&!squad&&!arrival&&candidates.Length==0&&
           boxes.Any(b=>b.y>.88&&b.x is >.18 and <.82&&b.name.Contains("招募")&&b.name.Length>=8)&&
           !boxes.Any(b=>b.y<=.88&&b.name.Contains("招募")||b.name.Contains("进阶")||
               b.name.Contains("招募券")||b.name.Contains("确认招募")||b.name.Contains("放弃招募"))&&
           boxes.Any(b=>b.name=="OPERATION"&&b.x is >=.43 and <=.57&&b.y is >=.3 and <=.53&&
               boxes.Any(z=>z.name.StartsWith("ISW-",StringComparison.Ordinal)&&z.name.Length>4&&
                   Math.Abs(z.x-b.x)<=.045&&z.y-b.y is >=.04 and <=.18&&z.h>b.h)))
            return new(LoadingView,Array.Empty<string>(),false);
        if(offers)return new("招募列表",candidates,false);
        if(squad&&candidates.Length>=2)return new("编队",candidates,true){Expected=RosterCount(words,width,height)};
        if(arrival&&candidates.Length==1)return new("入队",candidates,true);
        return new("画面待核",manual?candidates:Array.Empty<string>(),false);
    }
    // The official PC squad screen compresses each name into a narrow dark
    // strip. Windows OCR generally misses the strips on a whole frame.
    // Re-read just these strips in a single in-memory contrast sheet.
    // "Submitting feedback" adds a translucent footer after a lineup is
    // confirmed. Measure the step in two adjacent empty gutters before
    // correcting the middle column's fifth label and its trailing edge.
    // This operates on a private 1600x900 OCR plane, never on the source.
    internal static bool RestoreFooter(byte[] gray){
        const int w=1600;
        if(gray.Length!=w*900)return false;
        int Patch(int x,int y){
            int sum=0;
            for(int j=y;j<y+6;j++)for(int i=x;i<x+14;i++)sum+=gray[j*w+i];
            return sum/84;
        }
        int a=Patch(1006,749),b=Patch(1031,749),p=Patch(1006,766),q=Patch(1031,766);
        if(a<174||b<174||Math.Abs(a-b)>14||Math.Abs(p-q)>14||
           p<62||q<62||a-p<36||b-q<36||Math.Abs(Patch(1006,777)-p)>16)return false;
        double gain=Math.Min(2.75,(a+b)/(double)(p+q));
        for(int y=784;y<831;y++)for(int x=807;x<1054;x++)
            gray[y*w+x]=(byte)Math.Min(255,Math.Round(gain*gray[y*w+x]));
        return true;
    }
    internal static async Task<Result> ReadFrame(BitmapSource image,Box[] words,bool manual){
        var stamp=SquadGrid.Mark(image);
        // A centred wide recording has the same five-row badge as the
        // compact ticket, with a different horizontal origin. Remove just
        // that box before any name votes. A real matching card stays visible.
        if(Catalog.Topic=="blackflow"){
            var revised=WithoutWideBadge(words,image.PixelWidth,image.PixelHeight);
            if(!ReferenceEquals(revised,words)&&Identify(words,image.PixelWidth,image.PixelHeight,manual) is {Source:"招募列表",Eligible:false}&&
               Identify(revised,image.PixelWidth,image.PixelHeight,manual) is {Source:"招募列表",Eligible:false})
                words=revised;
        }
        var value=await ReadPanel(image,words,manual).ConfigureAwait(false);
        if(manual&&value.Source=="招募列表"){
            try{value=await ReadFittedTicket(image,words,value).ConfigureAwait(false);}
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){/* Keep direct candidates. */}
        }
        if(Catalog.Topic=="blackflow"&&value.Source=="招募列表"&&!value.Eligible){
            try{
                value=await VoucherLevels.Read(image,words,value).ConfigureAwait(false);
                value=await VoucherLevels.Review(image,words,value).ConfigureAwait(false);
            }
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){/* No level on a failed visual check. */}
        }
        if(value.Source=="编队"&&value.Panel is {} squad){
            try{value=value with{Panel=squad with{Marks=SquadPhase.Inspect(image,squad)}};}
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){/* Name review remains available. */}
        }
        return value with{Mark=stamp};
    }
    internal static Box[] WithoutWideBadge(Box[] words,int width,int height)
    {
        if(height<330||width/(double)height is <1.65 or >2.10)return words;
        int panelWidth=(int)Math.Round(height*1.6);
        double left=(width-panelWidth)*.5;
        if(panelWidth<600||!words.Any(b=>b.x>=left&&b.x<left+.11*panelWidth&&Clean(b.text)=="技能")||
            !words.Any(b=>b.x>left+panelWidth*.26&&b.y>.10*height&&b.y<.82*height&&Clean(b.text) is "招募" or "进阶"))return words;
        var mapped=words.Select(t=>t with{x=t.x-left}).ToArray();
        var keep=WithoutSkillBadges(mapped,panelWidth,height);
        if(ReferenceEquals(keep,mapped))return words;
        var present=keep.ToHashSet();
        return words.Where((t,i)=>present.Contains(mapped[i])).ToArray();
    }
    // A lock badge belongs to the details pane, not the neighboring ticket.
    // Remove only that individual OCR box, never the same name on a card.
    static Box[] WithoutSkillBadges(Box[] words,int width,int height){
        if(width<600||height<330||width/(double)height is <1.55 or >=1.65)return words;
        bool Label(Box b,string text,double xmin,double xmax,double ymin,double ymax){
            double x=(b.x+b.w*.5)/width,y=(b.y+b.h*.5)/height;
            return b.h>0&&b.w>0&&b.x>=0&&b.y>=0&&b.x+b.w<=width+1&&b.y+b.h<=height+1&&
                   x>=xmin&&x<=xmax&&y>=ymin&&y<=ymax&&b.text.Replace(" ","")==text;
        }
        if(!words.Any(b=>Label(b,"技能",.025,.105,.29,.43))||
           !words.Any(b=>Label(b,"分支+",.124,.233,.29,.43)))return words;
        bool Badge(Box b){
            if(b.w<.016*height||b.w>.05*height||b.h<.016*height||b.h>.05*height||
               b.w/b.h is <.8 or >1.25||b.x<.026*width||b.x+b.w>.10*width||
               b.y<height*.45||b.y+b.h>.904*height||b.text.Trim().Length!=1)return false;
            return words.Any(t=>Label(t,"进阶后解锁",.10,.203,.45,.91)&&t.x>=b.x+b.w&&
               t.x-b.x-b.w<=height*.055&&Math.Abs((t.y+t.h*.5)-(b.y+b.h*.5))<=.5*b.h);
        }
        return words.Any(Badge)?words.Where(t=>!Badge(t)).ToArray():words;
    }

    // Temporary hires also carry a blue 招募 tag on the swap list. A skill
    // column or the five-row grid alone is shared with real vouchers.
    internal const string SwapView="编队换人";
    static bool SwapPanel(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Catalog.Topic!="blackflow"||w<600||h<330||w/(double)h is <1.55 or >=1.65)return false;
        bool Tab(Box b,string text,double left,double right)=>
            Clean(b.text)==text&&(b.x+b.w*.5)/w>=left&&(b.x+b.w*.5)/w<=right&&
            (b.y+b.h*.5)/h is >=.30 and <=.43;
        bool tabs=words.Any(b=>Tab(b,"技能",.03,.12))&&words.Any(b=>Tab(b,"分支+",.124,.233));
        var tags=words.Where(b=>Clean(b.text).Contains("招募")).ToArray();
        if(tags.Any(b=>!Clean(b.text).EndsWith("招募",StringComparison.Ordinal)||
           b.w<=0||b.h<=0||b.h>=.016*h||b.w>.048*w||b.x<=.26*w||
           (b.x+b.w)/w is <=.30 or >=.988||(b.y+b.h*.5)/h is <=.15 or >=.82))return false;
        if(words.Length==0||words.Any(b=>Clean(b.text) is "放弃" or "进阶" or "希望不足" or "确认留存" or "留存这张招募券" or "取消" or "希望"))return false;
        var view=image.Format==PixelFormats.Bgra32?image:new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        double Ratio(double x,double y,double endX,double endY,Func<int,int,int,bool> match){
            int l=(int)Math.Round(w*x),t=(int)Math.Round(h*y);
            int dx=(int)Math.Round(w*endX)-l,dy=(int)Math.Round(h*endY)-t;
            var box=new System.Windows.Int32Rect(l,t,dx,dy);
            byte[] crop=new byte[dx*dy*4];
            view.CopyPixels(box,crop,dx*4,0);
            int hits=0;
            for(int p=0;p<crop.Length;p+=4)if(match(crop[p+2],crop[p+1],crop[p]))hits++;
            return hits/(double)(dx*dy);
        }
        static bool Cyan(int r,int g,int b)=>b>115&&g>90&&r*1.6<g;
        static bool Red(int r,int g,int b)=>r>100&&r>1.7*g&&r>1.6*b;
        // Red exit and gold hope are voucher controls, even with squad tags.
        if(Ratio(.002,.007,.05,.053,Red)>.01||
           Ratio(.29,.011,.38,.066,(r,g,b)=>r>160&&g>115&&b<85)>.01)return false;
        bool confirm=Ratio(.85,.916,.982,.986,(r,g,b)=>r<80&&g>92&&b>108)>=.38;
        bool white=Ratio(.71,.916,.846,.985,(r,g,b)=>r>182&&g>182&&b>182)>.005;
        bool NeutralBack()=>Ratio(.012,.012,.110,.066,(r,g,b)=>r>35&&r<105&&Math.Abs(r-g)<14&&Math.Abs(g-b)<14)>=.83&&
                           Ratio(.012,.012,.110,.066,(r,g,b)=>Math.Min(r,Math.Min(g,b))>166)>=.009;
        // While dragging the columns the blue badge can slide toward the
        // detail pane. Some temporary members instead have a red badge
        // with a white "clear selection" control below. Require the plain
        // confirm button, back arrow and an isolated band on a card row.
        bool Footer(Box b,double lo,double hi)=>
            (b.x+b.w*.5)/w>=lo&&(b.x+b.w*.5)/w<=hi&&(b.y+b.h*.5)/h is >.916 and <.984&&
            b.h/h is >=.016 and <.060;
        bool EnhancedBadge(Box b){
            double x=(b.x+b.w)/w,y=(b.y+b.h*.5)/h;
            if(Math.Abs(y-(.117+.154*Math.Round((y-.117)/.154)))>.010)return false;
            bool Stripe(Func<int,int,int,bool> color)=>Ratio(x-.041,y-.010,x+.003,y+.010,color)>=.46&&
                Ratio(x-.041,y-.023,x+.003,y-.014,color)<=.10&&Ratio(x-.041,y+.014,x+.003,y+.023,color)<=.10;
            return white?x>.335&&Stripe(Red):Stripe(Cyan);
        }
        if(tabs&&confirm&&tags.Length>0&&
           words.Any(b=>Footer(b,.88,.966)&&Clean(b.text).TrimStart('．','。','.')=="确认")&&
           (!white||words.Any(b=>Footer(b,.71,.822)&&Clean(b.text).EndsWith("清空选择",StringComparison.Ordinal)))&&
           NeutralBack()&&tags.All(EnhancedBadge))return true;
        // All other evidence keeps the stricter original column and
        // contrast checks, including a blank secondary control area.
        if(white)return false;
        foreach(var tag in tags){
            double x=(tag.x+tag.w)/w,y=(tag.y+tag.h*.5)/h;
            if(x<=.335||Ratio(x-.041,y-.010,x+.003,y+.010,(r,g,b)=>b>115&&g>100&&r*1.6<g)<.18)return false;
        }
        if(tabs&&confirm&&tags.Length>0)return true;
        if(!tabs&&!confirm||!NeutralBack())return false;
        int needed=tags.Length>0?2:3;
        foreach(double center in new[]{.45,.724}){
            int matches=0;
            for(int row=0;row<5;row++){
                double y=.117+row*.154;
                if(Ratio(center-.029,y-.008,center+.029,y+.008,Cyan)<.46||
                   Ratio(center-.029,y-.018,center+.029,y-.011,Cyan)>.10||
                   Ratio(center-.029,y+.011,center+.029,y+.018,Cyan)>.10)continue;
                if(++matches>=needed)return true;
            }
        }
        return false;
    }

    static async Task<Result> ReadPanel(BitmapSource image,Box[] words,bool manual){
        int width=image.PixelWidth,height=image.PixelHeight;
        var baseRead=Identify(words,width,height,manual);
        if(baseRead.Source==HireView){
            try{return await HireStrips(image,words,baseRead).ConfigureAwait(false);}
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){return baseRead;}
        }
        if(baseRead.Contact||baseRead.Source is AssistantView or LoadingView or RecapView)return baseRead;
        if(words.Length==0&&await OpeningHand.WideBlank(image).ConfigureAwait(false) is {} restored)
            baseRead=new Result(OpeningHand.Source,Array.Empty<string>(),false){Opening=restored};
        else if(OpeningHand.Framed(image,words) is {} centered){
            image=centered.View;words=centered.Words;
            baseRead=new Result(OpeningHand.Source,Array.Empty<string>(),false){Opening=centered.Hand};
        }
        if(baseRead.Opening is {} opening){
            try{
                return baseRead with{Opening=await opening.Read(image,words).ConfigureAwait(false)};
            }catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){
                // Keep the page boundary even when a supplement fails.
                return baseRead;
            }
        }
        // A reserve-voucher modal can split the word 希望 into an operator name.
        // Require its central title and a separate lower control. Keep the empty
        // ticket signal so a previous selection cannot become arrival evidence.
        if(baseRead.Source=="招募列表"&&words.Any(t=>t.x+t.w*.5>=width*.32&&t.x+t.w*.5<=width*.70&&
           t.y+t.h*.5>=height*.09&&t.y+t.h*.5<=height*.30&&Clean(t.text)=="留存这张招募券")&&
           words.Any(t=>t.x+t.w*.5>=width*.45&&t.x+t.w*.5<=width*.76&&
           t.y+t.h*.5>=height*.55&&t.y+t.h*.5<=height*.90&&
           (Clean(t.text).StartsWith("已留存",StringComparison.Ordinal)||Clean(t.text)=="确认留存")))
            return new Result("招募列表",Array.Empty<string>(),false);
        if((baseRead.Source is "招募列表" or "画面待核")&&SwapPanel(image,words))
            return new Result(SwapView,Array.Empty<string>(),false);
        var stamp=SquadGrid.Mark(image);
        if(baseRead.Source!="招募列表"&&SquadGrid.Dialog(words))
            return new Result("编队待核",Array.Empty<string>(),false){
                Panel=new(stamp.Serial,stamp.Time,default,Array.Empty<string>(),Popup:true)};
        // This dense five-row layout does not share landmarks with a four-row coupon.
        // The list and selection use separate evidence. Neither one creates a receipt.
        if(baseRead.Source=="招募列表"&&!baseRead.Eligible&&width>=600&&height>=330&&width/(double)height is >=1.55 and <1.65)
        {
            var ticketWords=WithoutSkillBadges(words,width,height);
            if(!ReferenceEquals(ticketWords,words)){
                // Keep this a preview, even if a future page classifier changes.
                var revised=Identify(ticketWords,width,height,manual);
                if(revised.Source==baseRead.Source&&!revised.Eligible){
                    words=ticketWords;
                    baseRead=revised;
                }
            }
            var fit=baseRead;
            try {
                fit=await CompactTicket.Read(image,words,baseRead).ConfigureAwait(false);
                fit=await CompactTicketEdge.Retain(image,words,baseRead,fit).ConfigureAwait(false);
                var focus=fit.Selected??await CompactFocus.Read(image,words).ConfigureAwait(false);
                return focus==null?fit:fit with{Selected=focus};
            }
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){return fit;}
        }
        if(width>=960&&height>=590&&width/(double)height is >=1.55 and <1.65&&
           baseRead.Source is ("编队" or "画面待核")){
            try {
                var squad=await ReadNativeSquad(image,words,stamp,baseRead).ConfigureAwait(false);
                if(squad!=null)return squad;
            }catch(Exception error)when(error is not (OutOfMemoryException or OperationCanceledException)){}
        }
        if(baseRead.Source=="画面待核"&&width>=600&&height>=330&&width/(double)height is >=1.55 and <1.65){
            try {return await ArrivalReader.ReadCompact(image).ConfigureAwait(false)??baseRead;}
            catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){return baseRead;}
        }
        if(width<600||height<330||width/(double)height is <1.65 or >1.91)return baseRead;
        async Task<Result> Offer(Result before){
            var selection=TicketFocus.Read(image,words);
            var card=manual?await ReadTicket(image,before).ConfigureAwait(false):before;
            return card with{Selected=await selection.ConfigureAwait(false)};
        }
        if(baseRead.Source=="招募列表")return await Offer(baseRead).ConfigureAwait(false);
        var thumb=new TransformedBitmap(image,new ScaleTransform(160d/width,90d/height));
        var bg=new FormatConvertedBitmap(thumb,PixelFormats.Bgra32,null,0);var colors=new byte[160*90*4];bg.CopyPixels(colors,640,0);
        int paper=0,orange=0,blue=0,confirm=0,left=0;
        for(int y=0;y<90;y++)for(int x=0;x<160;x++){
            int at=4*(160*y+x),b=colors[at],g=colors[at+1],r=colors[at+2];
            if(y<76&&(x is 3 or 53 or 103 or 153)&&b>155&&g>155&&r>155)paper++;
            if(y>=80&&x>=121&&r>150&&r>b+40&&g>b+9)orange++;
            if(y<10&&x>=101&&g>75&&b>r+45)blue++;
            if(y>=82&&y<=86&&x>=135&&x<156&&b>105&&g>67&&r<80&&b>r+57)confirm++;
            if(x<=37&&y>11&&y<79&&Math.Min(r,Math.Min(b,g))>180)left++;
        }
        if(confirm>32&&left>1070){
            var menu=new Result("招募列表",baseRead.Names,false);
            return await Offer(menu).ConfigureAwait(false);
        }
        bool inset=InsetPage(colors,width,height,out bool transition);
        if(transition&&baseRead.Source=="编队"&&image.IsFrozen)
            return new Result("编队待核",Array.Empty<string>(),false){
                Panel=new(stamp.Serial,stamp.Time,default,Array.Empty<string>(),Transitional:true)};
        if(inset&&image.IsFrozen&&!SquadGrid.Dialog(words)){
            var primary=paper<133?await ArrivalReader.Read(image,colors).ConfigureAwait(false)??baseRead:
                await ReadOrdinary(image,words,width,height,baseRead,stamp).ConfigureAwait(false);
            try{
                return await ReadInset(image,words,stamp,primary).ConfigureAwait(false)??primary;
            }catch(Exception ex)when(ex is not (OutOfMemoryException or OperationCanceledException)){return primary;}
        }
        if(paper<133||orange<12&&blue<5)
            return await ArrivalReader.Read(image,colors).ConfigureAwait(false)??baseRead;
        return await ReadOrdinary(image,words,width,height,baseRead,stamp).ConfigureAwait(false);
    }
    static async Task<Result> ReadOrdinary(BitmapSource image,Box[] words,int width,int height,Result baseRead,SquadGrid.Stamp stamp){
        const int w=1600,h=900;
        var rescaled=new TransformedBitmap(image,new ScaleTransform((double)w/width,(double)h/height));
        var plane=new FormatConvertedBitmap(rescaled,PixelFormats.Gray8,null,0);
        var gray=new byte[w*h];plane.CopyPixels(gray,w,0);
        // Read WPF pixels on the owning thread. Only detached buffers may
        // cross the asynchronous Windows OCR continuation.
        SquadEvidence.Sample? probe=null;
        byte[] compact=Array.Empty<byte>();
        try{probe=SquadGrid.Read(image,stamp,out compact);}
        catch(Exception error)when(error is not OutOfMemoryException){}
        var legacy=await ReadStrips(gray,words,width,height,baseRead).ConfigureAwait(false);
        if(probe==null||legacy.Source is not ("编队" or "画面待核"))return legacy;
        try{
            if(probe.Popup)return new Result("编队待核",Array.Empty<string>(),false){Panel=probe};
            probe=probe with{Observed=legacy.Positions};
            var before=legacy.Source=="编队"?legacy.Names:Array.Empty<string>();
            int count=probe.Cells.Count;
            // Do not pay for an additional OCR pass on an already complete list,
            // an unfamiliar layout, a dimmed panel or a conflicting count.
            int? total=legacy.Expected??RosterCount(words,width,height);
            if(probe.Cells.Sure&&!probe.Wide&&!probe.Mask&&count>=3&&before.Length<count&&
                (total==null||total==count)&&!(legacy.Strips>count)){
                var added=await ReadStrips(SquadGrid.Align(gray),words,width,height,
                    new("画面待核",Array.Empty<string>(),false)).ConfigureAwait(false);
                if(added.Source=="编队"&&added.Eligible&&added.Names.Length<=count)
                    probe=probe with{Aligned=SquadLabels.Independent(added.Names),
                        Observed=legacy.Positions.Concat(added.Positions).Distinct().ToArray()};
                if(before.Length>=2||probe.Aligned.Length>=2){
                    try{probe=probe with{Glyphs=await SquadGlyph.Read(compact,probe).ConfigureAwait(false)};}
                    catch(Exception error)when(error is not OutOfMemoryException){}
                }
            }
            if(legacy.Source=="编队")return legacy with{Panel=probe};
            if(probe.Aligned.Length>=2)return new Result("编队",Array.Empty<string>(),false){Panel=probe,Expected=total};
        }catch(Exception error)when(error is not OutOfMemoryException){
            // Any failure in the optional pass leaves the primary OCR available.
        }
        return legacy;
    }
    static Task<Result> ReadStrips(byte[] gray,Box[] words,int width,int height,Result baseRead)=>
        ReadLayout(gray,words,width,height,baseRead,false);
    static async Task<Result> ReadLayout(byte[] gray,Box[] words,int width,int height,Result baseRead,bool centered)
    {
        const int w=1600,h=900;
        bool shaded=RestoreFooter(gray);
        var samples=new List<(int x,int y,int width)>();
        // Name strips at the right end of each operator card. Search by
        // contrast rather than assuming a fixed number of unlocked slots.
        foreach(int x in new[]{347,825,1337}){
            const int wide=145;
            var mask=new int[h];var light=new int[h];
            for(int y=71;y<h-24;y++){
                for(int u=x;u<x+wide;u++){
                    byte z=gray[y*w+u];
                    if(z<99)mask[y]++;
                    if(z>141)light[y]++;
                }
            }
            var chosen=new List<int>();
            for(int y=75;y<h-52;y++){
                if(mask[y]<56||light[y+17]<68||light[y+25]<68)continue;
                if(mask[y-8]<52||mask[y-14]<47||mask[y+1]<54)continue;
                int edge=y;
                while(edge<h-43&&mask[edge+1]>56&&edge-y<20)edge++;
                int cy=edge-13;
                if(light.Skip(cy-10).Take(22).Sum()<54||chosen.Any(c=>Math.Abs(cy-c)<85))continue;
                chosen.Add(cy);samples.Add((x,cy-13,wide));y=edge+30;
            }
        }
        if(samples.Count>18)return baseRead;
        // The bottom row can meet a grey footer, hiding the usual white
        // edge. Use the stagger only after two other strips agree with it.
        if(samples.Count(s=>Math.Abs(s.y-(s.x==825?178:260)-154.4*Math.Round((s.y-(s.x==825?178:260))/154.4))<=3)>=2){
            var aligned=new List<(int x,int y,int width)>();
            foreach(int x in new[]{347,825,1337}){
                for(int i=0;i<(x==825?5:4);i++){
                    int y=(x==825?178:260)+(int)Math.Round(i*154.4);
                    int dark=0,ink=0;
                    for(int v=2;v<22;v++)for(int u=0;u<145;u++){
                        int z=gray[(y+v)*w+x+u];
                        if(z<98)dark++;
                        else if(z>147)ink++;
                    }
                    if(dark>895&&ink>43)aligned.Add((x,y,145));
                }
            }
            if(aligned.Count>=2)samples=aligned;
        }
        // A second PC layout leaves a narrow margin around the entire
        // squad. Test both grids against the *bottom edges* of the printed
        // strips, independent of the operators. A tie keeps the default.
        var compact=new List<(int x,int y,int width)>();
        int normalFit=0,compactFit=0;
        int Contrast(int x,int y){
            int hits=0;
            for(int u=5;u<137;u++){
                int end=(y+26)*w+x+u;
                if(gray[end-4*w]<110&&gray[end+5*w]>117)hits++;
            }
            return hits;
        }
        foreach(int x in new[]{347,825,1337})for(int i=0;i<(x==825?5:4);i++){
            int y=(x==825?178:260)+(int)Math.Round(i*154.4);
            int ax=x==347?357:x==825?825:1323;
            int ay=(int)Math.Round(450+(y-450)*.970);
            if(Contrast(x,y)>59)normalFit++;
            if(Contrast(ax,ay)>59)compactFit++;
            int ink=0,dark=0;
            for(int v=2;v<22;v++)for(int u=0;u<142;u++){
                int z=gray[(ay+v)*w+ax+u];
                if(z<98)dark++;
                else if(z>147)ink++;
            }
            if(dark>895&&ink>43)compact.Add((ax,ay,142));
        }
        int right=0;
        for(int i=0;i<4;i++){
            int y=260+(int)Math.Round(i*154.4);
            int edge=0;
            for(int v=5;v<21;v++){
                int last=(y+v)*w+1475;
                if(gray[last-5]<100&&gray[last+9]>130)edge++;
            }
            if(edge>10)right++;
        }
        bool inset=compact.Count>=3&&(right>=2||compactFit>=3&&compactFit>=normalFit+2);
        if(inset)samples=compact;
        // Another viewport keeps the playfield full width while the cards
        // use 90 percent spacing. Require multiple bottom edges on distinct
        // columns and several dark-to-light transitions at the right border.
        var small=new List<(int x,int y,int width)>();
        int smallFit=0,ends=0;
        foreach(int x in new[]{389,820,1281})for(int i=0;i<(x==820?5:4);i++){
            int bottom=(x==820?229:303)+i*139;
            int black=0,white=0,edge=0;
            for(int v=bottom-20;v<bottom-3;v++){
                if(gray[v*w+x+137]<105&&gray[v*w+x+150]>125)edge++;
                for(int u=x;u<x+132;u++){
                    int shade=gray[v*w+u];
                    if(shade<98)black++;
                    else if(shade>147)white++;
                }
            }
            if(black<710||white<35)continue;
            if(edge>11)ends++;
            if(Contrast(x,bottom-26)>59)smallFit++;
            small.Add((x,bottom-24,132));
        }
        bool narrow=smallFit>=3&&smallFit>=Math.Max(normalFit,compactFit)+1&&ends>=3&&small.Select(a=>a.x).Distinct().Count()>=2;
        if(narrow)samples=small;
        // Widescreen squad strips can use the standard row spacing while
        // the two outside columns spread towards the screen edges. Look for
        // the actual end of the right column, before reading any names.
        bool outerLayout=false;
        if(!narrow&&!inset&&normalFit>=3){
            var outer=new List<(int x,int y,int width)>();
            int lastEdges=0;
            foreach(int x in new[]{323,824,1362})for(int i=0;i<(x==824?5:4);i++){
                int y=(x==824?181:263)+(int)Math.Round(i*154.4);
                int black=0,white=0,edge=0;
                for(int row=y+2;row<y+23;row++){
                    if(x==1362&&gray[row*w+1518]<102&&gray[row*w+1534]>123)edge++;
                    for(int u=x;u<x+151;u++){
                        int grayness=gray[row*w+u];
                        if(grayness<98)black++;
                        else if(grayness>147)white++;
                    }
                }
                if(black<935||white<40)continue;
                if(edge>=14)lastEdges++;
                outer.Add((x,y,151));
            }
            outerLayout=lastEdges>=2&&outer.Select(a=>a.x).Distinct().Count()>=2;
            if(outerLayout)samples=outer;
        }
        // Match the actual end of a name bar. A 16:9 capture may keep
        // the full stage but push the left column 20 pixels to the left.
        // A squad with only three cards has no right column to vote for it.
        if(!narrow){
            var aligned=new List<(int x,int y,int width)>();
            foreach(int center in new[]{502,991,1498})for(int i=0;i<(center==991?5:4);i++){
                int y=(center==991?178:260)+(int)Math.Round(i*154.4);
                int best=0,rightEnd=0;
                for(int x=center-37;x<=center+40;x++){
                    int count=0;
                    for(int v=2;v<20;v++){
                        int p=(y+v)*w+x;
                        if(gray[p-7]<105&&gray[p-16]<105&&gray[p+11]>128&&gray[p+17]>135)count++;
                        if(gray[p-3]<112&&gray[p+5]>120)count++;
                    }
                    if(count>best){best=count;rightEnd=x;}
                }
                if(best<24)continue;
                int ink=0,dark=0;
                for(int v=1;v<22;v++)for(int x=rightEnd-162;x<rightEnd-18;x++){
                    int value=gray[(y+v)*w+x];
                    if(value>=125)ink++;if(value<103)dark++;
                }
                if(dark>880&&ink>38)aligned.Add((rightEnd-163,y-1,148));
            }
            // A dim footer can imitate the margins of an inset. Require two
            // repeated edges outside the compact right border to override it.
            bool wideEdge=aligned.Count(a=>a.x>=1347)>=2;
            if((!inset||wideEdge)&&aligned.Count>=2&&aligned.Count>=samples.Count-1&&
               aligned.Any(a=>aligned.Count(z=>Math.Abs(a.x-z.x)<6)>=2)){
                inset=false;samples=aligned;normalFit=Math.Max(normalFit,samples.Count);
            }
        }
        if(samples.Count<2)return baseRead;
        for(int i=0;i<samples.Count;i++){
            var s=samples[i];
            samples[i]=(s.x,s.y,InkSpan(gray,w,s.x,s.y,s.width));
        }
        const int cols=4,cw=272,ch=64;
        int aw=cw*cols,ah=ch*samples.Count;
        var buf=new byte[aw*ah];Array.Fill(buf,(byte)255);
        int[] cuts={105,132,156,177};
        for(int i=0;i<samples.Count;i++){
            var region=samples[i];
            for(int v=0;v<cols;v++){
                for(int y=0;y<(narrow?38:44);y++)for(int x=0;x<region.width*1.65;x++){
                    int src=(region.y+(int)(y/1.65))*w+region.x+(int)(x/1.65);
                    if(gray[src]>cuts[v])buf[(i*ch+8+y)*aw+v*cw+8+x]=0;
                }
            }
        }
        var canvas=BitmapSource.Create(aw,ah,96,96,PixelFormats.Gray8,null,buf,aw);canvas.Freeze();
        var reading=await LocalVision.Read(canvas).ConfigureAwait(false);
        var found=new List<string>();
        var positions=new List<SquadEvidence.Label>();
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        var details=new List<string>{$"layout {normalFit}/{compactFit} {inset} {right} {smallFit} {ends} {narrow} {outerLayout}"};
#endif
        for(int i=0;i<samples.Count;i++){
            var raw=reading.Where(b=>(int)((b.y+b.h/2)/ch)==i).GroupBy(b=>(int)((b.x+b.w/2)/cw))
                .Select(g=>Clean(string.Concat(g.OrderBy(b=>b.x).Select(b=>b.text))).TrimStart('=','一','－','·','•')).ToArray();
            var row=raw.Where(BossGuide.Actors.ContainsKey).GroupBy(n=>n).OrderByDescending(g=>g.Count()).ToArray();
            string read="";
            if(row.Length>0&&(row.Length==1||row[0].Count()>row[1].Count())&&(row[0].Count()>=2||row[0].Key.Length>=2))
                read=row[0].Key;
            var r=samples[i];
            // The spinning diamond can touch the bottom-left corner.
            bool underBanner=shaded&&r.y is >=792 and <=800&&r.x is >=810 and <=833&&r.width>=15;
            int leftCut=underBanner?3:0,bandHeight=underBanner?20:narrow?23:26;
            int start=r.x+leftCut,span=r.width-leftCut;
            var vote=await SquadLabels.Compare(gray,w,start,r.y,span,bandHeight).ConfigureAwait(false);
            if(read=="")vote=await FinePrint(gray,w,start,r.y,span,bandHeight,vote);
            read=FullLabel(read,read==""?0:row[0].Count(),vote);
            if(read=="阿米娅"&&vote.Name==read&&vote.Score>=.62&&vote.Gap>=.09){
                string option=AmiyaForm(gray,w,r.x,r.y,narrow?.9:inset?.97:1);
                if(BossGuide.Actors.ContainsKey(option))read=option;
            }
            if(read!=""){
                found.Add(read);
                positions.Add(new(centered?InsetSlot(r.x,r.y):SquadGlyph.Slot(r.x,r.y),read));
            }
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
            details.Add($"{r.x},{r.y}/{r.width} {string.Join('/',raw)} >{vote.Name} {vote.Score} {vote.Gap} {vote.Runner}");
#endif
        }
        var names=found.Distinct().ToArray();
        var result=names.Length>=2?new Result("编队",names,true){
            Positions=positions.ToArray(),
            Expected=RosterCount(words,width,height),
            Strips=samples.Count<=13&&(inset||narrow||normalFit>=3)?samples.Count:null
        }:baseRead;
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        return result with{Details=details.ToArray()};
#else
        return result;
#endif
    }

    // All three Amiya forms have the same printed name. Read a suggestion
    // from the class mark only on a fitted squad row. The medic mark has
    // strokes in both directions, the guard mark is a narrow diagonal.
    // The caster's third skill occupies a space left blank by both others.
    internal static string AmiyaForm(byte[] image,int stride,int left,int top,double scale){
        int cx=left-(int)Math.Round(231*scale),cy=top-(int)Math.Round(88*scale);
        int r=(int)Math.Round(19*scale);
        if(stride<=0||scale is <.85 or >1.05||cx<r||cy<r||
           left+154>stride||top+1>image.Length/stride)return "阿米娅";
        int dark=0,total=0;
        for(int dy=-51;dy<-24;dy++)for(int dx=107;dx<144;dx++){
            int p=(top+(int)Math.Round(dy*scale))*stride+left+(int)Math.Round(dx*scale);
            if(image[p]<93)dark++;
            total++;
        }
        if(dark<total*.85)return "阿米娅";
        double n=0,u=0,v=0,uu=0,vv=0,uv=0;
        for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++){
            if(image[(cy+j)*stride+cx+i]<152)continue;
            n++;u+=i;v+=j;uu+=i*i;vv+=j*j;uv+=i*j;
        }
        double size=n/(scale*scale);
        if(size is <114 or >562||Math.Abs(u)>n*6||Math.Abs(v)>n*6)return "阿米娅";
        double gap=Math.Sqrt((uu-u*u/n)*(vv-v*v/n));
        if(gap<100)return "阿米娅";
        double corr=(uv-u*v/n)/gap;
        if(size>=286&&Math.Abs(corr)<.27)return "医疗阿米娅";
        if(size<=330&&corr>.91)return "近卫阿米娅";
        return "阿米娅";
    }
    // An isolated cursor, star or skill graphic above the end of the
    // actual name should not be glued to the last glyph. Cut only after a
    // long empty interval in the printed midline, never between characters.
    static int InkSpan(byte[] g,int stride,int x,int y,int width){
        int last=-1;
        for(int u=0;u<width;u++){
            int hits=0;
            for(int v=3;v<=19;v++)if(g[(y+v)*stride+x+u]>=123)hits++;
            if(hits<2)continue;
            if(last>=13&&u-last>=12)return Math.Min(width,last+5);
            last=u;
        }
        return last>=13?Math.Min(width,last+5):width;
    }
    // At low scale, captures blur the inner strokes of one- and two-glyph
    // names. Vote again on mild local contrast in the lettering band.
    // Never break a tie in favour of a different name.
    static async Task<SquadLabels.Vote> FinePrint(byte[] pixels,int stride,int x,int y,int width,int height,SquadLabels.Vote basic){
        if(basic.Score<.55||basic.Gap>=.12||basic.Name.Length>4||
           width<8||height<10||x<2||x+width+2>stride||y<2||y+height+2>pixels.Length/stride)return basic;
        var ink=new byte[width*height];
        for(int j=0;j<height;j++)for(int i=0;i<width;i++){
            int p=(y+j)*stride+x+i;
            int other=pixels[p-1]+pixels[p+1]+pixels[p-stride]+pixels[p+stride];
            int wide=pixels[p-2]+pixels[p+2]+pixels[p-2*stride]+pixels[p+2*stride];
            int z=pixels[p];
            ink[j*width+i]=(byte)Math.Clamp(3*z-(other+wide)/4,0,255);
        }
        var finer=await SquadLabels.Compare(ink,width,0,1,width,height-2).ConfigureAwait(false);
        if(finer.Name!=basic.Name||finer.Score<.62||finer.Gap<=basic.Gap)return basic;
        if(finer.Score>=.74&&finer.Gap is >=.06 and <.105&&basic.Score>=.69){
            // Compare a narrower text band. Both preceding readings must
            // agree on the name. No relaxed acceptance threshold here.
            var cropped=await SquadLabels.Compare(ink,width,0,2,width,height-5).ConfigureAwait(false);
            if(cropped.Name==finer.Name&&cropped.Score>=.70&&cropped.Gap>finer.Gap)return cropped;
        }
        return finer;
    }
    static async Task<string[]> TicketWords(byte[] g,int w,List<(int x,int y,int width)> bars,List<string>? details){
        if(bars.Count<2)return Array.Empty<string>();
        const int cw=296,ch=68;
        int[] cut={101,123,145,169};
        int width=cw*cut.Length,height=ch*bars.Count;
        var outp=new byte[width*height];Array.Fill(outp,(byte)255);
        for(int n=0;n<bars.Count;n++){
            var (x,y,len)=bars[n];
            for(int i=0;i<cut.Length;i++)for(int v=0;v<46;v++)for(int u=0;u<len*1.80;u++)
                if(g[(y+(int)(v/1.92))*w+x+(int)(u/1.80)]>=cut[i])
                    outp[(n*ch+8+v)*width+i*cw+8+u]=0;
        }
        var picture=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,outp,width);picture.Freeze();
        var words=await LocalVision.Read(picture).ConfigureAwait(false);
        var hits=new List<string>();
        for(int n=0;n<bars.Count;n++){
            var (x,y,len)=bars[n];
            var lines=words.Where(b=>(int)((b.y+b.h/2)/ch)==n)
                .GroupBy(b=>(int)((b.x+b.w/2)/cw))
                .Select(group=>Clean(string.Concat(group.OrderBy(b=>b.x).Select(b=>b.text))).TrimStart('=','一','－','·','•'))
                .Where(BossGuide.Actors.ContainsKey).GroupBy(s=>s).OrderByDescending(k=>k.Count()).ToArray();
            var vote=await SquadLabels.Compare(g,w,x,y,len,24).ConfigureAwait(false);
            vote=await FinePrint(g,w,x,y,len,24,vote);
            bool unambiguous=lines.Length>0&&(lines.Length==1||lines[0].Count()>lines[1].Count());
            string read=unambiguous&&lines[0].Count()>=2?lines[0].Key:"";
            if(vote.Score>=.61&&vote.Gap>=.105)read=FullLabel(read,read==""?0:lines[0].Count(),vote);
            else if(unambiguous&&vote.Name==lines[0].Key&&vote.Score>=.44)read=vote.Name;
            if(read!="")hits.Add(read);
#if TIDE_ROSTER_DIAGNOSTICS
            var wordsHere=words.Where(b=>(int)((b.y+b.h/2)/ch)==n).Select(b=>b.text);
            details?.Add($"{x},{y}/{len} {string.Join('/',wordsHere)} >{vote.Name} {vote.Score} {vote.Gap} {vote.Runner}");
#endif
        }
        return hits.Distinct().ToArray();
    }
    // A voucher may be horizontally scrolled. Locate the right edge of
    // each dark card independently and never treat visible offers as hires.
    static async Task<Result> ReadTicket(BitmapSource image,Result fallback){
        const int w=1600,h=900;
        var scale=new ScaleTransform((double)w/image.PixelWidth,(double)h/image.PixelHeight);
        var resized=new TransformedBitmap(image,scale);
        var plane=new FormatConvertedBitmap(resized,PixelFormats.Gray8,null,0);
        var g=new byte[w*h];plane.CopyPixels(g,w,0);
        var boxes=new List<(int x,int y)>();
        foreach(int y in new[]{232,402,574,744}){
            var dark=new int[w];var light=new int[w];
            for(int x=535;x<w;x++)for(int j=-7;j<=5;j++){
                byte z=g[(y+j)*w+x];
                if(z<90)dark[x]++;
                if(z>137)light[x]++;
            }
            int start=0;
            for(int x=590;x<w-22;x++){
                bool edge=light[x+12]>=11&&dark[x-12]>=10&&light[x+21]>=11&&dark[x-18]>=10;
                if(edge){if(start==0)start=x;continue;}
                if(start==0)continue;
                if(x-start is >=15 and <=26)boxes.Add(((start+x-1)/2,y));
                start=0;
            }
        }
        if(boxes.Count is <2 or >18)return fallback;
        // A scroll can put the third column's right edge just outside the
        // window while all of its names are still visible. Only extend a
        // repeated row pitch, and require an intact dark strip and end gap.
        var extend=new List<(int x,int y)>();
        foreach(var row in boxes.GroupBy(q=>q.y)){
            var line=row.OrderBy(q=>q.x).ToArray();
            if(line.Length<2)continue;
            int x=line[^1].x,gap=x-line[^2].x,end=x+gap,y=row.Key;
            if((Math.Abs(gap-467)>6&&Math.Abs(gap-490)>6)||end<w-20||end>w+13)continue;
            if(boxes.Count(p=>Math.Abs(x-p.x)<7)<2)continue;
            int ink=0,dark=0,tail=0;
            for(int i=y-10;i<=y+7;i++)for(int u=end-162;u<end-14;u++){
                int value=g[i*w+u];
                // Selection puts a translucent blue veil over the letters.
                if(value>123)ink++;
                if(value<110)dark++;
                if(u>end-23&&value>122)tail++;
            }
            if(ink>47&&dark>820&&tail<=5)extend.Add((end,y));
        }
        if(extend.Count>=2)boxes.AddRange(extend);
        var bars=new List<(int x,int y,int width)>();
        int anchor=boxes.Min(b=>b.x);
        foreach(var card in boxes.OrderBy(b=>(b.x-anchor+32)/64).ThenBy(b=>b.y)){
            if(!boxes.Any(other=>Math.Abs(other.x-card.x)<7&&other.y!=card.y||
                Math.Abs(Math.Abs(other.x-card.x)-467)<7||Math.Abs(Math.Abs(other.x-card.x)-490)<7))continue;
            int left=card.x-164,top=card.y-13;
            bars.Add((left,top,InkSpan(g,w,left,top,150)));
        }
        List<string>? details=null;
#if TIDE_ROSTER_DIAGNOSTICS
        details=new();
#endif
        var hits=await TicketWords(g,w,bars,details).ConfigureAwait(false);
        var result=new Result("招募列表",hits.Concat(fallback.Names).Distinct().Take(20).ToArray(),false);
#if TIDE_ROSTER_DIAGNOSTICS
        return result with{Details=details.ToArray()};
#else
        return result;
#endif
    }
}
