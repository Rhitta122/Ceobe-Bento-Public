namespace Tide;

public sealed partial class Shell
{
    static void CheckGardenCharge(Action<bool,string> check){
        var f=IceReach.Info!;
        var available=f.actors.Where(k=>k.Value.skills.Length>0).ToArray();
        var missing=available.Where(k=>GardenCharge.Index(k.Key)==null).Select(k=>k.Key).ToArray();
        check(available.Length==431&&missing.Length==0,"技力表与本局干员名录一致，缺 "+missing.Length+" "+string.Join("/",missing.Take(6)));
        check(GardenCharge.Index("夜刀")==null&&GardenCharge.Index("未识别")==null,"不为无技能或缺失干员补表");
        int total=0,multi=0,passive=0;bool valid=true;var counts=new HashSet<(string,int)>();
        foreach(var item in available)foreach(var s in item.Value.skills){
            counts.Add((item.Key,s.slot));
            if(s.type=="PASSIVE")passive++;
            for(int i=1;i<=s.levels.Length;i++){
                total++;
                var d=s.At(i);
                int hold=s.Stocks(i)*d.need;
                if(d.initial>d.need)multi++;
                valid&=GardenCharge.Gap(s,i,hold+1)==null&&GardenCharge.Gap(s,i,-1)==null&&GardenCharge.Gap(s,0)==null;
                valid&=GardenCharge.Numbers(s,i).Length>0;
                if(s.type=="PASSIVE")valid&=GardenCharge.Gap(s,i)==null&&GardenCharge.Need(s,i,"1")=="";
                else valid&=hold>=d.initial&&GardenCharge.Gap(s,i)==Math.Max(d.need-d.initial,0)
                    &&GardenCharge.Gap(s,i,d.need)==0&&GardenCharge.Gap(s,i,d.need-1)==1&&GardenCharge.Gap(s,i,0)==d.need;
                for(int j=0;j<3;j++){
                    bool preview=s.rank>j||i>(j==2?10:j==1?7:4);
                    valid&=GardenCharge.Eligibility(s,i,j,true).Contains("仅查表")==preview;
                }
            }
        }
        check(total==9779&&counts.Count==983&&passive==49&&multi==38&&valid,"983 个技能，9779 个技能等级，含 49 个被动与 38 条初始超单次消耗");
        check(GardenLibrary.All.SelectMany(z=>z.Crew).All(m=>counts.Contains((m.Name,m.Number))),"全部 111 个公开阵表位置可查初始值");
        IceReach.Skill Skill(string who,int slot)=>GardenCharge.Index(who)!.skills.Single(s=>s.slot==slot);
        int? Gap(string who,int slot,int grade)=>GardenCharge.Gap(Skill(who,slot),grade);
        check(Gap("电弧",2,7)==20&&Gap("电弧",3,7)==25&&Gap("电弧",2,10)==9&&Gap("电弧",3,10)==10,"电弧分技能分练度");
        check(Gap("圣聆初雪",3,7)==18&&Gap("圣聆初雪",3,8)==17&&Gap("圣聆初雪",3,10)==8,"圣聆初雪专一按国服 36/53");
        int enhanced=0,repeats=0,validLevels=0,full=0;
        foreach(var item in available)foreach(var s in item.Value.skills){
            bool isBoost=SkillReserve.Boost(s.id);
            if(isBoost)enhanced++;
            else if(s.stocks?.Max()>1)repeats++;
            for(int i=1;i<=s.levels.Length;i++){
                int uses=s.Stocks(i);var d=s.At(i);
                if(uses<2)continue;
                string desc=GardenCharge.Numbers(s,i),note=GardenCharge.Tip(s);
                int cap=uses*d.need;
                if(GardenCharge.Gap(s,i,cap+1)!=null||!desc.Contains(isBoost?"蓄力 "+cap:uses+" 次上限 "+cap)||
                    SkillReserve.Progress(s,i,double.NaN)!=""||SkillReserve.Progress(s,i,cap+1)!=""||
                    SkillReserve.Progress(s,i,-1)!=""||!GardenCharge.Need(s,i,(cap+1).ToString()).Contains("超出"))
                    throw new InvalidDataException("存量边界 "+s.id);
                for(int sp=0;sp<=cap;sp++){
                    string data=GardenCharge.Need(s,i,sp.ToString());
                    if(isBoost?(data.Contains("已蓄满")!=(sp==cap)||sp<cap&&!data.Contains($"蓄满还差 {cap-sp}")||!note.Contains("消耗全部")):
                        (!data.Contains($"折合 {sp/d.need}/{uses} 次")||data.Contains("已蓄满")))
                        throw new InvalidDataException("存量换算 "+s.id+" "+sp);
                    validLevels++;
                }
                full++;
            }
        }
        check(enhanced==10&&repeats==87&&full==681,$"10 个蓄力强化与 87 个可充能技能，核对 {full} 档，逐点试算 {validLevels} 次");
        var cost=Skill("卡涅利安",2);
        check(GardenCharge.Need(cost,7,"29").Contains("蓄满还差 21")&&GardenCharge.Tip(cost).Contains("束缚")&&GardenCharge.Need(cost,7,"50").Contains("已蓄满"),"卡涅利安 · 普通可开与束缚分开");
        check(GardenCharge.Tip(Skill("薇薇安娜",1)).Contains("自动触发")&&GardenCharge.Tip(Skill("斥罪",1)).Contains("晕眩"),"自动型强化不提示手动留技");
        check(GardenCharge.Tip(Skill("焰狐龙梓兰",3)).Contains("3 秒")&&!SkillReserve.Boost(Skill("焰狐龙梓兰",3).id)&&
            GardenCharge.Tip(Skill("焰狐龙梓兰",1)).Contains("自动释放")&&GardenCharge.Tip(Skill("焰狐龙梓兰",2)).Contains("立即释放"),"蓄力动作、满层自动和落地触发分开");
        check(GardenCharge.Tip(Skill("重岳",1)).Contains("所有充能")&&GardenCharge.Tip(Skill("丰川祥子",1)).Contains("自动释放")&&
            GardenCharge.Tip(Skill("塔露拉",2)).Contains("受到攻击"),"满层消耗、满层自动与受击触发分开");
        check(GardenCharge.Need(Skill("圣聆初雪",1),7,"19").Contains("1/2 次，再存一次差 5")&&
            GardenCharge.Need(Skill("司霆惊蛰",1),7,"").Contains("1/3 次"),"可用次数按单次消耗整除，初始值可能超过一次");
        check(new[]{"温米","龙舌兰"}.All(n=>GardenCharge.Numbers(Skill(n,2),7).Contains("普通 15 秒 / 蓄满 30 秒")),"蓄满延长实际持续，不能只展示基础时长");
        var charge=Skill("灵知",2);
        check(GardenCharge.Need(charge,7,"7").Contains("还差 7")&&GardenCharge.Need(charge,7,"14").Contains("已蓄满")&&GardenCharge.Need(charge,10,"14").Contains("超出"),"普通可用不等于蓄满");
        check(GardenCharge.Need(charge,10,"-1").Contains("非负")&&GardenCharge.Need(charge,10,"5.9").Contains("非负"),"不接受负数与小数覆盖画面整数");
        check(GardenCharge.Numbers(Skill("傀影",2),10).Contains("被动")&&GardenCharge.Numbers(Skill("空弦",3),7).Contains("攻击回复")&&
          GardenCharge.Numbers(Skill("望",3),7).Contains("弹药制"),"被动、攻回、弹药分开");
        check(GardenCharge.Eligibility(charge,7,2,false).Contains("仅查表")&&GardenCharge.Eligibility(charge,7,-1,true).Contains("待核"),"名单不可用和精英未知时不承诺技能");
    }
}
