// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Bento.Strategy;
using static Bento.Strategy.RelicLadder;
namespace Bento.Kitchen;

internal sealed partial class RelicWorkspace
{
    // View-local only. Do not persist a player assumption across run snapshots.
    bool showLadder;
    Band? gradeFilter;
    int offset;
    int? hopeGap;
    Line[]? previewRows;
    const int PageSize=8;

    Brush Tone(Band b)=>b switch{
        Band.T0=>s.Hot,Band.T1=>s.Ink,Band.T2=>s.Text,Band.Risk=>s.Danger,_=>s.Low
    };
    static string Short(Band b)=>b switch{
        Band.Check=>"待核",Band.Risk=>"风险",Band.Blocked=>"暂缓",_=>b.ToString()
    };
    void Mode(bool all){
        showLadder=all;gradeFilter=null;offset=0;Message("");Details();
    }
    UIElement LadderTools(){
        var gap=Input(hopeGap?.ToString()??"","招募还差的希望",3);
        gap.Width=56;gap.Margin=new(0,0,6,5);
        return Wrap(Key("本次比较",()=>Mode(false),!showLadder,"本次比较"),
            Key("全图鉴梯度",()=>Mode(true),showLadder,"全图鉴梯度"),
            Text("    招募还差希望   ",12,s.Low,false,6),gap,
            Key("试算",()=>{
                var v=Number(gap,"希望缺口");
                hopeGap=v>0?v:null;previewRows=null;Mode(showLadder);
            },false,"按希望缺口试算"),
            Key("清除",()=>{hopeGap=null;previewRows=null;Mode(showLadder);},false,"重置希望缺口"));
    }
    UIElement LadderSummary(Line[] all){
        var panel=Stack(Text("T0  结局、保命或击杀     T1  补短板或强化主力     T2  有收益     T3  暂不契合",12,s.Low));
        if(hopeGap!=null){
            var stamp=Text("本页按还差 "+hopeGap+" 希望试算，不改实际资源。",12,s.Hot);
            stamp.Uid="藏品 · 梯度试算说明";panel.Children.Add(stamp);
        }
        if(!showLadder)return panel;
        var tabs=Wrap(Key("全部 "+all.Length,()=>{gradeFilter=null;offset=0;Details();},gradeFilter==null,"梯度 全部"));
        foreach(var b in Enum.GetValues<Band>()){
            int count=all.Count(x=>x.Grade==b);
            if(count>0)tabs.Children.Add(Key(Short(b)+" "+count,()=>{gradeFilter=b;offset=0;Details();},
                gradeFilter==b,"梯度 "+Short(b)));
        }
        panel.Children.Add(tabs);return panel;
    }
    UIElement BrowseLadder(StackPanel panel){
        panel.Children.Add(Text("按免费获得试算，排除已持有与初始项。未核对解锁和掉落。商店请回到本次比较填实价。",13,s.Low));
        var all=previewRows??=RelicLadder.Catalog(data,hopeGap,growth,forecast);
        panel.Children.Add(LadderSummary(all));
        var rows=all.Where(x=>gradeFilter==null||x.Grade==gradeFilter).ToArray();
        if(rows.Length==0){panel.Children.Add(Text("当前没有可列出的藏品。",14,s.Low));return panel;}
        if(offset>=rows.Length)offset=0;
        WrapPanel Pager(){
            var range=Text((offset+1)+"–"+Math.Min(rows.Length,offset+PageSize)+" / "+rows.Length+"    ",13,s.Low,false,6);
            range.Uid="藏品 · 梯度范围";
            var pager=Wrap(range);
            if(offset>0)pager.Children.Add(Key("上一页",()=>{offset=Math.Max(0,offset-PageSize);Details();}));
            if(offset+PageSize<rows.Length)pager.Children.Add(Key("下一页",()=>{offset+=PageSize;Details();}));
            return pager;
        }
        panel.Children.Add(Pager());
        foreach(var row in rows.Skip(offset).Take(PageSize)){
            var i=row.Pick.Entry.Candidate.Item;
            var people=row.Pick.People.Where(l=>l.Contributes).OrderByDescending(l=>l.Place=="主力").ToArray();
            string names=string.Join("、",people.Take(3).Select(l=>l.Name));
            var info=Stack(Text(row.Label+"    /    "+i.Name,16,Tone(row.Grade),true),Text(row.Reason,13,s.Text));
            Tide.PickArt.Lead(info,Tide.PickArt.Relic(i,52),2);
            if(row.Grade is Band.Check or Band.Risk&&i.Text.Length>0)info.Children.Add(Text(i.Text,13,s.Low));
            if(people.Length>0)info.Children.Add(Tide.PickArt.People(people.Select(p=>p.Name),Text((row.Grade==Band.Check?"待核对象  ":"匹配  ")+names+
                (people.Length>3?" 等 "+people.Length+" 人":""),12,s.Low)));
            if(row.Pick.Notices.Length>0)info.Children.Add(Text(row.Pick.Notices[0],12,s.Hot));
            info.Children.Add(Wrap(Key("看效果",()=>{showLadder=false;Go(0,"",i.Id);},false,"梯度详情 "+i.Id),
                Key("去比较",()=>{showLadder=false;Go(1,"",i.Id);},false,"梯度试算 "+i.Id)));
            panel.Children.Add(Card(info,Tone(row.Grade)));
        }
        return panel;
    }
}
