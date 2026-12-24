using System;
using System.IO;
using Screen=System.Windows.Forms.Screen;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using static WeiWen.LabMaterials;
using static WeiWen.LabUI;
namespace WeiWen {
internal sealed partial class LabApp {
    TextBlock countdown,noticeClock;
    FrameworkElement priorSheet;
    string priorTitle;
    void ShowQuiz(){
        TaskPage("闭卷测验",LabForms.Quiz(r.Unit(),r.Answers,r.Index,Choose,Navigate,()=>SubmitQuiz()));
    }
    FrameworkElement TaskContent(string title,FrameworkElement content,bool allowPause=true){
        var label=s.N>0&&s.Stage!="survey"&&s.Stage!="interview"?"第 "+s.N+" / 4 节":"微课学习";
        countdown=Txt("",18,Teal,true);
        var top=Ends(Row(Logo(label,false),Space(Txt(" / ",19,"C6C3D0"),15,0,15),Txt(title,20,Charcoal,true)),
            Row(countdown,Space(LearnerBar(allowPause),18)));
        var card=Box(content,Light,30,19,Line);
        card.Width=1002;card.Height=634;
        return Frame(Space(Col(top,Space(card,0,17)),33,18,33),1068,728);
    }
    void TaskPage(string title,FrameworkElement content){
        sheet.Title="THERMIND · "+title;sheet.Content=TaskContent(title,content);sheet.Show();if(!invisible&&!inlinePanel)sheet.Activate();Lift(floatWin);Refresh();
    }
    FrameworkElement Message(string header,string desc,FrameworkElement action=null,bool reserve=false){
        noticeClock=Txt("",38,Teal,true);
        var band=Col(Align(noticeClock),Align(Txt(header,26,Charcoal,true,14)),Align(Txt(desc,17,Mauve,false,13)),action==null?null:Space(Align(action),0,30));
        band.Width=reserve?570:790;return Space(Align(band),0,0,reserve?310:0);
    }
    void Route(){
        if(testing)return;
        noticeClock=countdown=null;
        buddy.CloseMenu();
        if(InVideo){
            sheet.Hide();
            player.Show();if(!invisible&&!inlinePanel)player.Activate();
            if(!player.Ready){
                loading=true;player.Load(r.Unit(),Path.Combine(baseDir,Videos[r.Unit()]),r.Pos);
                if(s.Stage=="example")player.UnlockExample();
                if(paused)return;
            }else StartPlayback();
            if(CanExplain)SetWav();
        }else{
            player.Pause();player.ControlsEnabled=false;player.Hide();
            if(s.Stage!="t1"&&s.Stage!="waitX"){player.Unload();loading=false;}
            string title=StageName(s.Stage);
            switch(s.Stage){
              case "consent":TaskPage(title,LabForms.Consent(Accept,()=>Leave(false,true),s.Trial));break;
              case "profile":TaskPage("学习背景",LabForms.Profile(s.Background,ProfileDone));break;
              case "practice":TaskPage(title,LabForms.Practice(Practice,StartRound));Practice();break;
              case "t1":case "t2":TaskPage("预计得分",LabForms.Prediction(Predict));break;
              case "quiz":ShowQuiz();break;
              case "review":
                TaskPage("本节回顾",Message("请回想一下刚才学到的内容","倒计时结束后，请预估自己的测验成绩。",null,false));
                if(CanExplain)SetWav();break;
              case "brief":
                if(r.BriefDone||r.Shown<0)BriefWaiting();
                else TaskPage("本节体验",LabForms.Ratings(true,r.Ratings,()=>{SaveBrief();BriefWaiting();}));break;
              case "break":TaskPage(title,Message("休息两分钟","请暂时放松一下，期间请勿查阅学习材料或讨论答案。"));break;
              case "survey":TaskPage("整体体验",LabForms.Ratings(false,s.Overall,EndSurvey));break;
              case "interview":TaskPage("交流与结束说明",Message("四节微课都已完成，谢谢你！","请和实验员聊一聊这次学习的感受。"));break;
              case "waitX":case "waitZ":TaskPage(title,Message("请稍候","即将进入下一步。"));break;
            }
        }

        ShowBuddy();Refresh();
    }
    void BriefWaiting(){TaskPage("本节完成",Message("本节学习已完成","作答已保存，请稍候。"));}
    void Refresh(){
        if(!Active||testing)return;
        if(!paused&&countdown!=null){
            string t=s.Limit==0?"":Clock(Math.Ceiling(Remaining));
            countdown.Text=s.Overtime?"请完成预测":noticeClock!=null?"":t;
            if(noticeClock!=null)noticeClock.Text=t;
        }
        if(PanelVisible)RefreshBoard();
        UpdateMenuTime();
    }
    void PauseRun(string why){
        if(!Active||paused||testing)return;
        paused=true;priorTitle=sheet.Title;priorSheet=sheet.Content as FrameworkElement;
        pauseReason=why;
        canResume=s.Trial||why=="申请暂停"||why=="最小化学习窗口"||why=="申请退出";
        if(holding||buddy.IsSpeaking)buddy.StopTalk();
        buddy.CloseMenu();buddy.SetPassive(true);
        player.Pause();player.ControlsEnabled=false;
        if(InVideo)r.Pos=player.Position;
        player.Hide();sheet.Show();if(!invisible&&!inlinePanel)sheet.Activate();Log("暂停实验",why);Save();
        PausePage(why);
        Lift(floatWin);
    }
    void PausePage(string why){
        exitScreen=false;
        var t=Col(Align(Txt("学习已暂停",27,Charcoal,true)),
            Align(Txt(canResume?"计时已停止，继续后会回到刚才的位置。":"计时已停止，请联系实验员继续。",17,Mauve,false,12)),
            Space(Align(Row(canResume?Btn("继续学习",Resume,150,Accent):null,
                Space(Soft("退出学习",RequestExit,135,46),12))),0,27),
            SingleDemo?Space(Align(Txt("试跑期间，点击右上角的「实验员面板」可查看实时进度。",15,Mauve)),0,24):null);
        t.Width=570;
        Overlay("学习暂停",t);Refresh();
    }
    void Resume(){
        if(!paused||!Active||quitting)return;
        if(displayLost){
            var scr=Screen.AllScreens.FirstOrDefault(x=>!x.Primary&&x.DeviceName==screenName);
            if(scr!=null){HideInlinePanel();dual=true;side=Area(scr);player.SetTrial(false);ShowPanel();}
            displayLost=false;
        }
        if(hostDialog!=null)hostDialog.Visibility=Visibility.Collapsed;
        RestoreWindow(sheet);RestoreWindow(player);
        buddy.CloseMenu();paused=exitScreen=false;Log("继续实验");lastTick=Now;
        if(InVideo||s.Stage=="review")Route();
        else{
            sheet.Title=priorTitle;sheet.Content=priorSheet;sheet.Show();if(!invisible&&!inlinePanel)sheet.Activate();

            ShowBuddy();
        }
        priorSheet=null;Refresh();
    }
    void Leave(bool complete,bool learner=false){
        if(!Active)return;
        if(!testing){
            if(learner){QuitStudy(false);return;}
            if(!paused)PauseRun("交还设备");
        }
        FinalizeRun(complete);
    }
    void FinalizeRun(bool complete){
        if(!String.IsNullOrWhiteSpace(s.Draft))Note(s.Draft);
        Log(complete?"访谈与结束说明完成":"中止实验");Save();db.Finish(complete?"finished":"aborted");ended=true;
        if(testing)return;
        Keys(false);HideInlinePanel();ResetBuddy();player.Unload();player.Hide();sheet.Hide();console.Hide();
        sheet.Content=console.Content=priorSheet=null;
        var id=s.Id;ReturnToDesk();
        s=null;paused=dual=exitScreen=false;ShowBuddy();
        History(id);home.Show();if(!invisible)home.Activate();
    }
}
}
