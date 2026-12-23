using I=Tide.IceIntel;
namespace Tide;

// Only explicitly classified effects may follow an enemy. A damage radius about a
// selected target has a different origin from a search radius about the attacker.
internal sealed class IceThreat {
    internal enum Mode { Shot,Cold,Slow,Protect,IceBomb,Death,Reveal,Shell,Bomb,Chain,Pool,Burst,Link,Aura }
    internal record Field(Mode Kind,string Title,double Range,string Note,double Splash=0,int Capacity=1,string OnPoint=""){
        public bool TakesPoint=>Kind is Mode.IceBomb or Mode.Shell or Mode.Bomb or Mode.Chain or Mode.Pool;
        public string Tint=>Kind switch{Mode.Cold or Mode.Slow=>"#90D5FF",Mode.Protect or Mode.Link=>"#F5C968",Mode.Reveal=>"#D5AEFF",_=>"#FF917A"};
    }
    internal static Field? Pick(I.Foe u){
        var basic=u.normal is {mode:"RANGED" or "ALL"}&&u.local.radius is >0 and <20?u.local.radius:null;
        double? R(string name)=>u.Known.FirstOrDefault(x=>x.name==name)?.radius;
        if(u.id=="enemy_2056_smedzi"&&basic==3.5)
            return new(Mode.Shot,"普攻与闪现选格",3.5,"停稳后可同时普攻两人。闪现后另选苗圃，已有苗圃上的我方受普攻翻倍。");
        if(u.id=="enemy_2055_smlead"&&R("寒冷光环")==2&&R("转态寒冷")==2)
            return new(Mode.Cold,"寒冷光环",2,"每 5 秒附加 4.5 秒寒冷，进出冲刺各施加 5 秒。留意高台和阻挡位是否一起受影响。");
        if(u.id=="enemy_1042_frostd"&&R("减速光环")==2.5)
            return new(Mode.Slow,"减攻速光环",2.5,"无普攻。范围内我方攻速降低 50%，尽量在覆盖主力前截下。");
        if(u.id=="enemy_1017_defdrn"&&R("防御光环")==2.5)
            return new(Mode.Protect,"防御光环",2.5,"其他敌人的防御提高 600。看它和地面敌人何时分开。");
        if(u.id=="enemy_1355_mrfly_2"&&R("法抗光环")==2.5)
            return new(Mode.Protect,"法抗光环",2.5,"其他敌人的法抗提高 30。法伤主力留意重叠路段。");
        if(u.id=="enemy_1070_iced"&&R("冰爆弹")==2.5)
            return new(Mode.IceBomb,"冰爆弹选人",2.5,"初始冷却 5 秒，只发一次。非飞行主目标和周围八格都会受影响。");
        if(u.id is "enemy_1112_emppnt" or "enemy_1112_emppnt_2"&&basic==2&&R("延迟炮击")==1.2)
            return new(Mode.Shell,"远程选人",2,"延迟炮击约 3 秒后落在锁定时的位置。按原格分散，撤人后别立刻补原位。",1.2);
        if(u.id=="enemy_1020_obsv"&&R("反隐")==3.3)
            return new(Mode.Reveal,"反隐",3.3,"留意依赖隐匿的干员和装置。另看实际状态。");
        if(u.id is "enemy_1021_bslime" or "enemy_1021_bslime_2" or "enemy_1067_snslime" or "enemy_1067_snslime_2" or "enemy_1352_eslime"&&
            R("死亡爆炸") is double boom&&boom is 1.25 or 1.65)
            return new(Mode.Death,"假设在此死亡",boom,"只看死亡爆炸的参考位置。"+u.Known.First(x=>x.name=="死亡爆炸").detail);
        string Info(string name)=>u.Known.First(s=>s.name==name).detail;
        if(u.id=="enemy_1040_bombd"&&R("投弹")==2)
            return new(Mode.Bomb,"投弹选人",2,Info("投弹")+" 别在主力旁接弹。");
        if(u.id is "enemy_1272_nhtank" or "enemy_1272_nhtank_2"&&basic==2.2&&R("秽蚀轰击")==2.2&&R("污染秽蚀")==1.7)
            return new(Mode.Pool,"秽蚀轰击选人",2.2,"只选低地非飞行目标，在目标处留下 10 秒污染。",1.7,OnPoint:Info("污染秽蚀"));
        if(u.id is "enemy_2050_smsha" or "enemy_2051_smsha2"&&basic==3.5&&R("弹射") is double step&&step is 1.6 or 2.1)
            return new(Mode.Chain,"首个目标",3.5,Info("弹射")+" 点格试排连续目标，不推定索敌顺序。",step,step==1.6?3:4);
        if(u.id=="enemy_1164_bmbmot"&&R("自爆")==1.25)
            return new(Mode.Death,"假设在此死亡",1.25,"死亡 1 秒后自爆。"+Info("自爆"));
        if(u.id is "enemy_1267_nhpbr" or "enemy_1267_nhpbr_2"&&R("污染秽蚀")==2)
            return new(Mode.Death,"假设死亡污染",2,"若在此击倒，污染持续 8 秒。"+Info("污染秽蚀"));
        if(u.id=="enemy_1266_nhapos"&&R("污染秽蚀")==1.1)
            return new(Mode.Aura,"污染秽蚀",1.1,"以自身为中心。"+Info("污染秽蚀"));
        if(u.id=="enemy_1173_duspfr"&&R("焚毁")==1.5&&R("爆炸")==1.5)
            return new(Mode.Burst,"焚毁与爆炸",1.5,"对非飞行目标持续喷射。未被沉默时吃到致命伤会爆炸，可能连锁引爆同类。");
        if(u.id=="enemy_2003_rockman"&&R("眩晕击")==2.5)
            return new(Mode.Burst,"眩晕击",2.5,"锁定最近的未眩晕目标。"+Info("眩晕击"));
        if(u.id=="enemy_1172_dugago_2"&&R("升空")==1.6)
            return new(Mode.Burst,"仅升空后",1.6,"石像期过后才用远程法术攻击。按假定位置预看，升空后的路线另核。");
        if(u.id=="enemy_1255_lybgpa"&&R("超负载")==.8)
            return new(Mode.Burst,"超负载触发",.8,"需已被阻挡且圈内有非飞行我方单位。锁定原阻挡者，留替补补位。");
        if(u.id=="enemy_1309_mhboar_2"&&R("冲撞")==.5)
            return new(Mode.Burst,"冲撞接触",.5,"仅看经过的低地。需要两阻挡，可用眩晕、冻结、浮空或束缚打断。加速另算。");
        if(u.id is "enemy_1303_mhshep" or "enemy_1303_mhshep_b"&&R("休憩转临战")==1.1)
            return new(Mode.Link,"惊动同伴",1.1,"生命低于 99.9% 时会唤醒圈内角兽和亢角兽。"+Info("休憩转临战"));
        if(u.id=="enemy_1304_mhwolf"&&R("惊群")==.5)
            return new(Mode.Link,"攻击兽群",.5,"能攻击角兽或亢角兽，留意提前引动兽群。");
        if(u.id is "enemy_1311_mhkryk" or "enemy_1311_mhkryk_2"&&R("夺甲")==.8)
            return new(Mode.Link,"尝试夺甲",.8,"仅看硬甲或刚甲爪兽。若已夺甲，绕背输出。");
        if(u.id is "enemy_1169_duphlx" or "enemy_1169_duphlx_2"&&R("方阵")==1.5)
            return new(Mode.Protect,"方阵",1.5,Info("方阵"));
        if(u.id is "enemy_1174_duholy" or "enemy_1174_duholy_2"&&R("伙友联动")==1.1)
            return new(Mode.Slow,"伙友减攻速",1.1,"仅 1.4 格内有伙友影刃或其精英时生效。"+Info("伙友联动"));
        if(u.id is "enemy_1175_dushdo" or "enemy_1175_dushdo_2"&&R("伙友联动")==1.4)
            return new(Mode.Link,"寻找卫队",1.4,"检查伙友卫队及其精英。"+Info("伙友联动"));
        if(u.id is "enemy_1111_ucommd" or "enemy_1111_ucommd_2" or "enemy_1107_uoffcr_2"&&R("额外索敌")==1.2)
            return new(Mode.Link,"额外索敌",1.2,"仅对指定的平民、矿工等护送对象，不代表干员会被远程攻击。");
        if(u.id=="enemy_1085_sotiwz"&&R("献祭")==1.5)
            return new(Mode.Burst,"初始献祭",1.5,"仅对非飞行我方单位。受源石祭坛脉冲影响后再看强化范围。");
        if(basic is double radius&&u.normal is {} shot)
            return new(Mode.Shot,"普攻参考",radius,shot.damage+" · "+(shot.priority??"索敌待核")+"。另看阻挡、状态和攻击前摇。");
        return null;
    }
    static Field? Alternate(I.Foe u){
        double? R(string name)=>u.Known.FirstOrDefault(x=>x.name==name)?.radius;
        if(u.id=="enemy_2007_flwitch"&&R("冰环")==2.6)
            return new(Mode.Cold,"冰环",2.6,"130% 法术溅射，已冻结目标 260%，附加 10 秒寒冷。按技能实际施放位置核对。");
        if(u.id=="enemy_1085_sotiwz"&&u.Known.Any(q=>q.name=="献祭"&&q.radius==2.5&&q.trigger=="接触脉冲后"))
            return new(Mode.Burst,"强化献祭",2.5,"仅假设已受源石祭坛脉冲影响。近战途径法术溅射，不对空。");
        if(u.id is "enemy_1250_lyengs" or "enemy_1250_lyengs_2"&&R("修复")==2.5)
            return new(Mode.Protect,"修复装甲",2.5,"寻找最近的受损且未激活的 R 系列装甲。最多修 10 秒，可用沉默打断。");
        return null;
    }
    readonly Field? initial,extra;
    bool second;
    internal Field? Profile=>second?extra:initial;
    internal Field? Other=>second?initial:extra;
    internal void Swap(){
        if(!Enabled||Other==null)return;
        Clear();second=!second;
    }
    readonly I.StageData z;
    readonly IceMotion clock;
    internal IceThreat(I.StageData stage,IceMotion motion){z=stage;clock=motion;initial=Pick(motion.Foe);extra=Alternate(motion.Foe);}
    internal bool Enabled{get;private set;}
    internal bool Aiming{get;private set;}
    readonly List<int[]> walk=new();
    public IReadOnlyList<int[]> Trace=>walk;
    internal int[]? Probe=>walk.LastOrDefault();
    internal bool More=>Targeted&&walk.Count<Profile!.Capacity;
    double at;
    int order;
    internal Point? Center=>!Enabled||clock.End?null:clock.Position;
    internal bool Tracks=>Enabled&&Profile?.TakesPoint==true;
    internal bool Targeted=>Tracks&&Probe!=null&&!Outdated&&Center!=null;
    bool Outdated=>clock.Playing||clock.Time!=at||clock.Order!=order;
    internal void Clear(){Aiming=false;walk.Clear();at=clock.Time;order=clock.Order;}
    internal void Switch(){Enabled=Profile!=null&&!Enabled;second=false;Clear();}
    internal void Align(){if((Aiming||Probe!=null)&&Outdated)Clear();}
    internal void Choose(){
        if(!Tracks||clock.Playing||Center==null){Clear();return;}
        bool selected=!Aiming;Clear();Aiming=selected;
    }
    internal bool InCircle(int[] p)=>Center is Point where&&p.Length==2&&(IceMotion.Place(p)-where).Length<=Profile!.Range+1e-8;
    bool Deployable(int[] p,IceReach.Study? s){
        var m=z.Terrain;
        if(p.Length!=2||p[0]<0||p[1]<0||p[0]>=m.grid.Length||p[1]>=m.grid[0].Length||z.Banned(p))return false;
        var kind=m.Tile(p);
        if(kind is not ('+' or 'g')&&(kind is not ('H' or 'h')||Profile?.Kind==Mode.Pool))return false;
        return m.devices?.Any(q=>q.SequenceEqual(p))!=true||m.Tree(p)&&s?.Cleared(p)==true;
    }
    internal bool Eligible(int[] p,IceReach.Study? study)=>
        Aiming&&!Outdated&&Center!=null&&(More?Splash(p,study):InCircle(p)&&Deployable(p,study));
    internal bool Target(int[] p,IceReach.Study? s){
        if(!Eligible(p,s))return false;
        walk.Add(p.ToArray());Aiming=More;return true;
    }
    internal bool Splash(int[] p,IceReach.Study? s=null){
        if(!Targeted||p.Length!=2||Profile!.Kind==Mode.Chain&&(!More||!Deployable(p,s)||walk.Any(x=>x.SequenceEqual(p))))return false;
        int dy=p[0]-Probe![0],dx=p[1]-Probe[1];
        return Profile!.Kind is Mode.IceBomb or Mode.Bomb?Math.Max(Math.Abs(dy),Math.Abs(dx))<=1:
              dx*dx+dy*dy<=Profile.Splash*Profile.Splash+1e-8;
    }
    internal string Distance(int[] cell,IceReach.Study? s=null){
        if(Center is not {} pt)return "";
        double d=(IceMotion.Place(cell)-pt).Length;
        return I.Cell(cell)+" 格心距 "+d.ToString("0.##")+(InCircle(cell)?" · 圈内":" · 圈外")+(Splash(cell,s)?Profile?.Kind==Mode.Chain?" · 下一跳范围":Profile?.Kind==Mode.Pool?" · 污染范围":" · 假定溅射内":"");
    }
    internal string Caption(IceReach.Study? study){
        if(!Enabled||Profile==null)return "";
        if(Center==null)return clock.End?"路线已结束，收起范围。":"当前处于离场段，重现后再看范围。";
        var mark=Profile.Title+" "+Profile.Range.ToString("0.###")+" 格";
        var effect=Profile!;
        if(effect.Kind==Mode.Chain&&(Aiming||Targeted)){
            string points=string.Join(" → ",walk.Select(p=>I.Cell(p)));
            string info=walk.Count==0?"点描边格，假设第一目标。":points+"  ·  "+walk.Count+"/"+effect.Capacity+" 人";
            return mark+"  /  弹射 "+effect.Splash.ToString("0.##")+" 格  ·  "+info+
                (More?"，在黄格选下一人。":"")+(Targeted&&!More?"，已达人数上限。":"")+" 仅试排不同目标。";
        }
        if(Aiming)return mark+"  ·  暂停时点描边的可部署"+(effect.Kind==Mode.Pool?"低地":"")+"格，假设该格有一名非飞行干员。再点按钮可取消。";
        if(Targeted){
            string land=effect.Kind switch{
                Mode.Shell=>"原位半径 1.2 格，约 3 秒后炮击。",
                Mode.Pool=>"目标处半径 1.7 格，污染 10 秒。"+effect.OnPoint,
                _=>"黄格为目标与周围八格。"
            };
            return mark+"  ·  假设锁定 "+I.Cell(Probe!)+"，"+land+"换时间点即清除。";
        }
        string who=study?.Tile is {} cell&&!clock.Playing&&effect.Kind is not (Mode.Protect or Mode.Link)?"  ·  "+Distance(cell,study):"";
        return mark+who+"  /  "+effect.Note+" 仅比位置。";
    }
}
