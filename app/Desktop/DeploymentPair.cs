// SPDX-License-Identifier: AGPL-3.0-only
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Keep field slots separate from squad capacity and from tiles. All DP
    // here is a same-instant budget. No income, refunds or future casts.
    internal enum TowerMastery { Inactive, Discount, FreeSlot }
    internal sealed record CallUnit(string Owner,string Token,string Tile,int OwnerCost,int Base,int Slots,int Discount,
        string Effect,bool Recheck,bool CheckCamera=false)
    {
        internal bool CheckOwner {get;init;}
        internal bool CheckRig {get;init;}
        internal string OwnerChange {get;init;}="";
        // Sui's combat mastery I belongs to this run, not to the operator's
        // Elite tier alone. Only the three Radian tokens are selected by it.
        // Ask about the unlocked effect instead of counting all visited areas.
        internal int? GardenOperatorElite {get;init;}
        internal bool CheckTower=>GardenOperatorElite.HasValue;
        internal bool SlotUnknown=>GardenOperatorElite==2&&Slots>0;
        internal CallUnit AtMastery(TowerMastery? effect)
        {
            if(!CheckTower||effect==null)return this;
            bool spare=effect==TowerMastery.FreeSlot;
            if(spare&&!SlotUnknown)return this;
            int cut=Discount+(effect==TowerMastery.Inactive?0:9);
            return this with {
                GardenOperatorElite=null, Discount=cut, Slots=spare?0:Slots,
                Recheck=Recheck||cut>=Base,
                Effect=string.Join("、",new[]{Effect,spare?"精通减 9 费且免位":
                    effect==TowerMastery.Discount?"精通减 9 费":"未计精通"}.Where(t=>t!=""))
            };
        }
        internal bool ConfirmPrice=>Recheck||CheckTower;
        internal int Estimate=>Math.Max(0,Base-Discount);
        internal string Summary=>Token+" · "+Tile+" · "+(CheckTower?"核对界园战斗精通Ⅰ":Recheck?"按手牌核价":Discount==0?"基础 "+Base+" 费":
            "仅计减费 "+Base+" → "+Estimate+" 费")+" · "+(Slots==0?"不占部署数":SlotUnknown?"免位待核":CheckCamera?"首车看模组":CheckRig?"部署位待核":"另占 1 位")+
            (Effect==""?"":"。"+Effect);
        internal sealed record Balance(int Cost,int Places,int Left,int Spare,bool Estimated)
        {
            internal bool Fits=>Left>=0&&Spare>=0;
            internal string Detail=>(Estimated?"估算":"手填实价")+"  "+Cost+" 费 / "+Places+" 位    "+
                (Left>=0?"余 "+Left+" 费":"差 "+(-Left)+" 费")+" · "+
                (Spare>=0?"余 "+Spare+" 位":"差 "+(-Spare)+" 位");
        }
        internal Balance? Test(int? cash,int? vacant,bool ownerHere,int? printed,int? actualOwner,bool? freeFirst=null)
        {
            if(cash is not (>=0 and <=999)||vacant is not (>=0 and <=99)||
               printed is <0 or >999||!ownerHere&&actualOwner is (<0 or >999)||
               SlotUnknown||ConfirmPrice&&printed==null||CheckOwner&&!ownerHere&&actualOwner==null||(CheckCamera||CheckRig)&&freeFirst==null)return null;
            int charge=(printed??Estimate)+(ownerHere?0:actualOwner??OwnerCost);
            int slots=((CheckCamera||CheckRig)&&freeFirst==true?0:Slots)+(ownerHere?0:1);
            return new(charge,slots,cash.Value-charge,vacant.Value-slots,printed==null||!ownerHere&&actualOwner==null);
        }
    }

    // Match legacy name-only entries only against a unique relic in the
    // active theme. A conflicting id, a transaction preview or a spent
    // item cannot grant us a discount from another adventure.
    static bool FieldRelic(Run r,string key,string name)
    {
        if(!r.Bag.Any(v=>v.type=="收藏品"&&!v.used&&v.Layers is not <=0&&v.name==name&&
            (v.id==key||string.IsNullOrEmpty(v.id))))return false;
        var local=Catalog.Items.Where(z=>z.name==name&&z.type=="收藏品").Take(2).ToArray();
        return local.Length==1&&local[0].id==key;
    }
    internal static string OpenerRelic(Run r)=>Theme switch{
        3 when FieldRelic(r,"rogue_3_relic_book_3","钝爪-拾柴")=>"钝爪-拾柴",
        4 when FieldRelic(r,"rogue_4_relic_book_1","钝爪-掠食")=>"钝爪-掠食",
        5 when FieldRelic(r,"rogue_5_relic_legacy_48","钝爪-掠食")=>"钝爪-掠食",
        6 when FieldRelic(r,"rogue_6_relic_book_1","钝爪-先机")=>"钝爪-先机",
        _=>""
    };

    internal static CallUnit? CallFor(Run r,string name,int grade,int? slot)
    {
        if(r.Done||grade is <0 or >2||slot is not >0||!People.Value.TryGetValue(name,out var who)||
           grade>=who.cost.Length||slot>who.skills.Length||who.skills[slot.Value-1].phase>grade||
           LockRisk(r,name,!BG.Members(r).Contains(name)))return null;
        var (token,cost,tile)=who.skills[slot.Value-1].key switch{
            "skchr_mcnist_1" or "skchr_mcnist_2" or "skchr_mcnist_3" when Black&&grade>=1=>("结构性原理",10,"近战格"),
            "skchr_phatm2_2"=>("本能的召唤",5,"近战格"),
            "skchr_radian_1"=>("戴乌",18,"近战格"),
            "skchr_radian_2"=>("赛柯",16,"近战格"),
            "skchr_radian_3"=>("桑特拉",16,"远程格"),
            "skchr_folivo_1" or "skchr_folivo_2"=>("移动摄影器",5,"近战格"),
            "skchr_deepcl_1" or "skchr_deepcl_2"=>("触手",5,"近战格"),
            _=>("",0,"")
        };
        if(token=="")return null;
        bool cat=token=="本能的召唤";
        string key=Theme switch{3=>"rogue_3_relic_legacy_175",4=>"rogue_4_relic_legacy_186",
            5=>"rogue_5_relic_legacy_46",6=>"rogue_6_relic_legacy_134",_=>""};
        bool book=key!=""&&FieldRelic(r,key,"散轶诗简");
        bool tie=Catalog.Sui&&FieldRelic(r,"rogue_5_relic_fight_3","束伥索");
        bool bill=Catalog.Sui&&FieldRelic(r,"rogue_5_relic_fight_10","伥物房账簿");
        int off=(book&&Black?5:0)+(tie?5:0)+(bill?10:0);
        // Multiple selectors and the zero-cost floor need the displayed
        // card. A zero slot token still needs a tile, a ready owner and DP.
        var costs=EntryCosts.For(r);
        var owner=costs.At(name,who.cost[grade]);
        bool recheck=off>=cost||tie&&bill||costs.Sand;
        var effects=new List<string>();
        if(book)effects.Add("散轶诗简"+(cat?"（原本不占位）":"免部署位")+(Black?" 减 5 费":""));
        if(tie)effects.Add("束伥索减 5 费");
        if(bill)effects.Add("伥物房账簿减 10 费");
        if(Black&&recheck&&off<cost)effects.Add("费用按本次牌面复核");
        // The namesake part in the expedition does not unlock a combat token.
        // The printed price already includes any relic discount.
        bool rig=token=="结构性原理";
        if(rig){
            recheck=true;
            effects.Add("基础 10 费，挡 3，持续 "+(grade==2?30:20)+" 秒，独立再部署");
        }
        bool first=token=="移动摄影器"&&grade==2&&!book;
        if(first)effects.Add("专业级改良镜头只免首辆在场车，最后一辆退场不返位");
        if(token=="移动摄影器"&&slot==2)effects.Add("二技能结束车会晕 5 秒，提前接防");
        if(token=="触手"&&grade==2){
            effects.Add("触手基础 5 费，减费模组另减 2。手填最终费用");
            recheck=true;
        }
        return new(name,token,tile,owner.First??owner.Base,cost,cat||book?0:1,off,string.Join("、",effects),recheck,first){
            GardenOperatorElite=Catalog.Sui&&name=="电弧"&&grade>=1?grade:null,
            CheckRig=rig&&!book,CheckOwner=rig||owner.First==null,OwnerChange=owner.Changed?owner.Text:""
        };
    }
}
