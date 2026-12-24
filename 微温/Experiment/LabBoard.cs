using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;

namespace WeiWen {
internal sealed partial class LabApp {
    TextBlock phase,stamp,videoPos,exposure,trigger,logs,hostTitle,hostHelp,hostQ,hostHint;
    Button send,rest,halt,mark,errorBtn,early,forward,skipVideo;
    Border[] steps;
    TextBox draft;
    Border hostDialog;
    Grid board;
    void Board(){
        hostTitle=Txt("",21,Charcoal,true);stamp=Txt("",20,Charcoal,true);
        var header=Ends(Row(Logo("THERMIND",true),Space(Chip("绿野仙踪控制台",Teal,Green),12),
              Space(Chip(s.Trial?"模拟试跑":"正式实验",s.Trial?Mauve:Accent,s.Trial?Stone:Rose),8)),
              Row(Txt(s.Name+"    /    "+PlanName(s.Plan),16,Mauve,true),Space(stamp,23),Space(Btn("收起面板   Shift + E",DismissPanel,184,Light,Teal,39,15),18)));
        var strip=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Rows=1};steps=new Border[4];
        for(int i=0;i<4;i++){
            var c=Plan[s.Plan-1][i];var body=Col(Ends(Txt(Ordinal[i]+"    "+UnitCode(c),15,Charcoal,true),Txt(When(c[1]),14,PhaseColor(c[1]),true)),
                Txt(Titles[c[0]-'A'],16,Charcoal,true,5));
            steps[i]=Space(Box(body,Light,15,14,Line),i==0?0:5,0,i==3?0:5);
            strip.Children.Add(steps[i]);
        }
        phase=Txt("",16,Teal,true);videoPos=Txt("",15,Mauve,false,10);exposure=Txt("",15,Mauve,false,7);
        hostQ=Txt("",18,Charcoal,true,7);trigger=Txt("",15,Accent,true,11);hostHint=Txt("",15,Mauve,false,5);
        send=Btn("发送邀请    F9",SendNow,202,Accent);
        mark=Soft("记录时间点",()=>{Log("观察标记");RefreshBoard();},138);
        errorBtn=Soft("标记异常",FaultDialog,136);
        forward=Btn("快进 15 秒",()=>AdminVideo(VideoStep.Forward),129,Green,Teal,44,15);
        early=Soft("跳至节点",()=>{if(InVideo)AdminVideo(VideoStep.Boundary);else Fast();},134,44);
        skipVideo=Btn("跳过视频",()=>AdminVideo(VideoStep.Skip),124,Rose,Accent,44,15);
        forward.ToolTip="前进 15 秒，最多到本段结束。";
        skipVideo.ToolTip="跳过本节所有剩余视频，保留成绩预测、讲解、回顾与测验。";
        var buttons=Row(send,Space(mark,10),Space(errorBtn,10));
        var info=Col(Ends(hostTitle,phase),videoPos,exposure,Rule(14,10),hostHint,hostQ,trigger);
        var left=new Grid{Height=281};left.Children.Add(info);left.Children.Add(Align(buttons,HorizontalAlignment.Left,VerticalAlignment.Bottom));
        logs=Txt("",14,Charcoal,false,8);logs.LineHeight=21;
        var logBox=Box(Col(Txt("最近事件",17,Charcoal,true),logs),Light,17,16,Line);logBox.Height=184;
        var col1=Col(Box(left,Light,19,16,Line),Space(logBox,0,12));
        hostHelp=Txt("",15,Mauve,false,3);hostHelp.VerticalAlignment=VerticalAlignment.Top;
        draft=Input(s.Draft,4000,117);draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;
        draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;draft.VerticalContentAlignment=VerticalAlignment.Top;
        draft.TextChanged+=(a,e)=>{s.Draft=draft.Text;};
        var notes=Col(Txt("主试提示",18,Charcoal,true),Scroll(hostHelp,171),Rule(13,11),Txt("观察与访谈记录",17,Charcoal,true),Space(draft,0,10),
            Ends(Txt("记录原话，不提示正误",14,Mauve),Btn("保存笔记",()=>{Note(draft.Text);draft.Clear();},125,Teal,Light,40,15),10));
        var split=Split(col1,Box(notes,Light,21,16,Line),412,false,15);
        rest=Soft("暂停实验",()=>{if(paused)Resume();else PauseRun("主试暂停");},155,44);
        halt=Btn("结束场次",ConfirmEnd,154,Charcoal,Light,44,16);
        var footer=Ends(Row(rest,Space(forward,10),Space(early,10),Space(skipVideo,10)),
            Row(Soft("保存并离场",Suspend,146,44),Space(halt,12)),14);
        board=new Grid();board.Children.Add(Space(Col(header,Space(strip,0,9,0,13),split,footer),24,12,24));
        hostDialog=Box(null,"A832294A",0,0);hostDialog.Visibility=Visibility.Collapsed;board.Children.Add(hostDialog);
        console.Content=Frame(board,1160,760);RefreshBoard();
    }
    void Dialog(string name,FrameworkElement desc,params FrameworkElement[] buttons){
        var row=Row(Soft("取消",()=>hostDialog.Visibility=Visibility.Collapsed,100));
        foreach(var b in buttons)row.Children.Add(Space(b,10));
        var c=Col(Txt(name,22,Charcoal,true),Space(desc,0,18,0,26),row);c.Width=620;
        hostDialog.Child=Align(Box(c,Light,28));hostDialog.Visibility=Visibility.Visible;
    }
    void FaultDialog(){
        var i=Input("",240);var invalid=Check("设备故障导致本轮测验缺失，整卷记为 NA",r.Invalid);
        invalid.IsEnabled=s.Stage=="quiz";
        var miss=Soft("标为漏发并继续",()=>{Miss();hostDialog.Visibility=Visibility.Collapsed;},170);
        miss.IsEnabled=ReadyToSend;
        Dialog("标记实验异常",Col(Txt("请写明时间点、受影响的环节和原因。",16,Mauve),Space(i,0,12),invalid),
            miss,Btn("保存标记",()=>{
                if(i.Text.Trim().Length==0&&!invalid.IsChecked.Value)return;
                if(s.Stage=="quiz")r.Invalid=invalid.IsChecked==true;
                MarkFault(i.Text.Trim());var savedDraft=s.Draft;Note("异常  "+i.Text.Trim());s.Draft=savedDraft;hostDialog.Visibility=Visibility.Collapsed;
            },140));
    }
    void Suspend(){
        PauseRun("准备离场");
        Dialog("保存并离场",Txt("请先收回设备。当前进度会保留在本机，下次可在历史记录中恢复。",17,Mauve),
           Btn("已收回设备，保存进度",()=>{
               Save();Keys(false);var id=s.Id;ended=true;HideInlinePanel();ResetBuddy();sheet.Hide();console.Hide();player.Unload();s=null;
               ReturnToDesk();
               ShowBuddy();
               paused=dual=false;History(id);home.Show();if(!invisible)home.Activate();
           }));
    }
    void ConfirmEnd(){
        bool finish=s.Stage=="interview";
        PauseRun("主试核对场次");
        Dialog(finish?"完成访谈与结束说明":"中止本次实验",Txt(finish?
            "请向参与者说明本次的固定提问和后台触发方式。确认已收回设备后再打开主试记录。":
            "本次尚未完成。中止将保留记录、释放正式序列并停止本场，无法再恢复。如需稍后继续，请用「保存并离场」。",17,Mauve),
            Btn(finish?"已完成说明，结束并存档":"已收回设备，确认中止",()=>Leave(finish),245,finish?Teal:Accent));
    }
    void RefreshBoard(){
        if(!Active||board==null)return;
        for(int i=0;i<4;i++){
            steps[i].Background=s.N==i+1?LabHeat.Header:B(s.N>i+1?Green:Light);
            steps[i].BorderBrush=B(s.N==i+1?"DD9EA8":Line);
        }
        stamp.Text=Clock(s.Elapsed);
        bool activeUnit=s.N>0&&s.Stage!="break"&&s.Stage!="survey"&&s.Stage!="interview";
        string label=s.Stage=="t1"?"第一次预测 T1":s.Stage=="t2"?"第二次预测 T2":StageName(s.Stage);
        hostTitle.Text=label+(s.Limit>0?"     "+Clock(Math.Ceiling(Remaining)):"");
        phase.Text=paused?"已暂停":loading?"加载中":holding?"讲解中":s.Auto?"模拟自动触发":"主试手动触发";
        videoPos.Text=activeUnit?"视频   "+Clock(r.Pos)+" / 03:00      自主暂停 "+r.Pauses+" 次      回看 "+r.Rewinds+" 次  ·  "+r.Replay.ToString("0.0")+" 秒":
            "本场编号 "+s.Name+"    ·    "+(dual?"扩展屏控制":"单屏控制");
        exposure.Text=activeUnit?"按住 "+(r.BudgetUsed+r.TailTalk).ToString("0.0")+" 秒     讲解与回顾余额 "+(s.Stage=="review"?Remaining:s.Stage=="t2"||s.Stage=="quiz"||s.Stage=="brief"?0:r.TimeLeft()).ToString("0.0")+" 秒     展开 "+r.Views+" 次":
            s.Record&&!s.Trial?"已同意讲解录音，练习不保存":"只做音量检测，不保存录音";
        hostHint.Text=!activeUnit?"当前任务":r.Kind()==0?"自主学习对照":When(r.Timing())+"   /   "+Kinds[r.Kind()-1]+"    ·    "+r.Code[0]+r.Code[2];
        hostQ.Text=activeUnit?(r.Kind()==0?"搭子常驻，不发送邀请。片尾自主回顾 30 秒。":r.Invitation()):s.Stage=="interview"?"请根据实际经历访谈，并说明人工触发方式。":"请参与者独立完成当前环节。";
        trigger.Text=ReadyToSend?r.Trigger+"，可发送":paused?"已冻结计时":!activeUnit||r.Kind()==0?"":r.Skipped?"已跳过":r.Done?"已结束回应":r.Shown>=0?"已展示，等待回应":r.Sent?"本轮已处理":r.Eligible>=0?"窗口已关闭":"等待指定事件";
        send.IsEnabled=ReadyToSend;rest.Content=paused?"继续实验":"暂停实验";forward.IsEnabled=skipVideo.IsEnabled=CanAdminVideo;
        early.Content=InVideo?(s.Stage=="core"?"跳至 90 秒":"跳至片尾"):"跳至节点";
        early.IsEnabled=InVideo?CanAdminVideo:s.Trial&&!paused&&(s.Stage=="review"||s.Stage=="brief"||s.Stage=="break"||s.Stage=="quiz");
        early.ToolTip=InVideo?"仅跳至当前段落末尾。":"仅模拟试跑可跳过当前限时环节。";
        halt.Content=s.Stage=="interview"?"完成访谈并结束":"中止场次";
        var history=timeline.Select(z=>z.Replace("\n"," ").Replace("\r"," ")).Select(z=>z.Length>44?z.Substring(0,43)+"…":z);
        logs.Text=string.Join("\n",history);
        string h=s.Stage=="interview"?string.Join("\n",s.Summary)+"\n\n"+string.Join("\n\n",Interview):
            s.Stage=="consent"?"先说明访问范围、保留期限与撤回方式。录音单独授权。不要提前说明对预测变化的预期。":
            s.Stage=="profile"?"请参与者按实际经验独立填写，六个主题均需评估。":s.Stage=="survey"?"请独立填写整体问卷，未经历的项目可选不适用。":s.Stage=="practice"?"请参与者移到气泡上，按住说话再松开，练习移开、跳过和预测。记录练习中的设备问题。":
            s.Stage=="quiz"?"限时三分钟。正常漏答计零，设备故障请在交卷前标记。访谈完成前不反馈正误或分数。":
            s.Stage=="brief"?"仅实际展示邀请的轮次进行两项简评，到时自动存档。第二轮后休息两分钟。":
            r.Timing()=='Y'?"提交 T1 后，首次在案例段自主暂停或回看才可发送。鸣谢从 02:54.2 开始，不再触发。无合格行为时不补发。":
            r.Timing()=='X'?(r.VideoSkipped?"提交第一次预测后，按 F9 发送固定邀请，随即进入回顾。":"第一次预测提交后，按 F9 发送固定邀请，随即播放示例。"):
            r.Timing()=='Z'?"到达片尾后，按 F9 发送固定邀请。读题、等待和讲解共用片尾 60 秒。":"保持安静，不提醒暂停，不提示作答。";
        if(InVideo)h+="\n\n快进与跳过会单独记录。跳过整段视频仍需完成两次预测。";
        if(r.VideoSkipped&&activeUnit)h="已跳过本节剩余视频。\n"+h;
        if(r.Fault!="")h="异常记录  "+r.Fault+"\n\n"+h;
        if(hostHelp.Text!=h)hostHelp.Text=h;
    }
}
}
