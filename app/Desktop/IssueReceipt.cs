// SPDX-License-Identifier: AGPL-3.0-only
using System.Text.RegularExpressions;
using System.Threading;
namespace Tide;

public sealed partial class Shell
{
    // One receipt per profile. A zero ticket means sent, outcome unknown. No URL,
    // user name, authorization, draft, exception or attachment is persisted.
    const string ReceiptKey="feedback.receipt.v1";
    bool receiptLoaded,receiptUnsaved;
    void RememberIssue(){
        receiptLoaded=true;
        string stamp=feedbackReceipt is {} t?reportId+"/"+t.Number:uncertainPost?reportId+"/0":"";
        try{db.Set(ReceiptKey,stamp);receiptUnsaved=false;}catch(Exception){receiptUnsaved=true;}
    }
    void ReadIssue(){
        if(receiptLoaded)return;
        try{
            var s=db.Setting(ReceiptKey);
            receiptLoaded=true;
            if(!Regex.IsMatch(s,@"\A[a-f0-9]{12}/(0|[1-9][0-9]{0,9})\z")||!int.TryParse(s[13..],out int n))return;
            reportId=s[..12];uncertainPost=n==0;
            feedbackReceipt=n==0?null:new IssueTransport.Ticket(n);
        }catch(Exception){receiptUnsaved=true;}
    }
    void MarkIssued(string id,IssueTransport.Ticket? ticket,bool unclear){
        if(id!=reportId)return;
        feedbackReceipt=ticket;uncertainPost=unclear&&ticket==null;
        if(ticket!=null){ClearAttachments();issueTitle=issueSteps="";}
        RememberIssue();
    }
    bool ShowIssueResult(StackPanel host,Action compose){
        ReadIssue();
        if(!uncertainPost&&feedbackReceipt==null)return false;
        string id=reportId;
        var ticket=feedbackReceipt;
        var color=ticket==null?Amber:Mint;
        string title=ticket==null?"提交结果待确认":"提交成功    ·    工单 #"+ticket.Number;
        var heading=WrapText(title,21,color,M(0,0,0,6));heading.Uid="工单 · 状态";
        var notice=WrapText(ticket==null?
            "没有收到完整回执。GitHub 可能已创建工单，请先查编号，避免重复提交。":
            "GitHub 已在公开反馈仓库创建工单。可在工单里查看处理进度或补充说明。",14,Ink,M(0,0,0,6));
        var code=WrapText("反馈编号    "+id+"     /     "+IssueTransport.Repo,13,Sub,M(0,2,0,8));
        var hint=WrapText("",13,Sub,M(0,5,0,2));
        var actions=new WrapPanel();
        Button Add(string name,Action click,bool primary=false){
            var btn=Named(B(name,click,primary?Skin.Banner:Slate,primary?Skin.InkOnAccent:Ink,34,null,11),name);
            btn.Margin=M(0,0,8,4);actions.Children.Add(btn);return btn;
        }
        void Copy(string s){
            if(testing)return;
            try{Clipboard.SetText(s);hint.Text="已复制。";}catch(Exception){hint.Text=s;}
        }
        if(ticket!=null){
            Add("查看工单 #"+ticket.Number,()=>OpenFeedbackPage(ticket.Url,hint),true).IsEnabled=PostingAllowed;
            Add("复制工单链接",()=>Copy(ticket.Url));
            Add("写新反馈",()=>{NewFeedback();compose();});
        }else{
            Add("核对回执",()=>_ = Lookup(),true).IsEnabled=PostingAllowed;
            Add("去 GitHub 核对",()=>OpenFeedbackPage(IssueTransport.Issues+"?q="+Uri.EscapeDataString("is:issue in:body "+id),hint)).IsEnabled=PostingAllowed;
            Add("复制反馈编号",()=>Copy(id));
            Add("已核实未提交",()=>{
                if(feedbackStop!=null||id!=reportId||!uncertainPost)return;
                if(!testing&&MessageBox.Show(deskWindow??this,"搜索结果可能有延迟。确认仓库里没有这份工单？返回编辑后仍需你手动确认提交。","核对提交结果",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                MarkIssued(id,null,false);compose();
            });
            Add("另写一条",()=>{
                if(feedbackStop!=null||id!=reportId||!uncertainPost)return;
                if(!testing&&MessageBox.Show(deskWindow??this,"请先复制编号。当前回执和草稿将被清除，不会撤销已发出的请求。","另写反馈",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                NewFeedback();compose();
            });
            hint.Text="点击核对只向 GitHub 查询此公开编号，不会重发报告。搜索收录可能有延迟。";
            async Task Lookup(){
                if(!PostingAllowed||feedbackStop!=null||!uncertainPost||id!=reportId||!actions.IsLoaded)return;
                using var stop=new CancellationTokenSource();
                feedbackStop=stop;actions.IsEnabled=false;hint.Text="正在按编号查询 GitHub…";
                bool Current()=>PostingAllowed&&actions.IsLoaded&&id==reportId&&uncertainPost&&optionsSection==8;
                void Cancel(object sender,RoutedEventArgs e)=>stop.Cancel();
                actions.Unloaded+=Cancel;
                try{
                    using var api=new IssueTransport(Current);
                    var found=await api.Find(id,stop.Token);
                    if(!Current()||stop.IsCancellationRequested)return;
                    if(found!=null){MarkIssued(id,found,false);compose();}
                    else hint.Text="暂未找到唯一匹配的工单。收录可能有延迟，请稍后核对，先不要重发。";
                }catch(Exception){hint.Text="暂时无法核对。编号已保留，没有重新提交。";}
                finally{
                    actions.Unloaded-=Cancel;
                    if(feedbackStop==stop)feedbackStop=null;
                    actions.IsEnabled=true;
                }
            }
        }
        heading.Loaded+=(_,_)=>heading.BringIntoView();
        var block=V(heading,notice,code,actions,hint);
        if(!PostingAllowed)block.Children.Add(WrapText("当前模式不访问 GitHub，可以复制编号或链接。",12,Sub));
        block.Children.Add(WrapText(receiptUnsaved?"本机未能保存最新状态，请先复制编号或链接。":"本机只保留这次回执的编号。开始新反馈后清除。",12,Sub,M(0,6)));
        host.Children.Add(Boxed(block,Skin.Tile,0,14,M(0,8,0,8),color));return true;
    }
}
