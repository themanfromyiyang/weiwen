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
    Button reviewNext;
    FrameworkElement priorSheet;
    string priorTitle;
    void ShowQuiz(){
        TaskPage("闭卷测验",LabForms.Quiz(r.Unit(),r.Answers,r.Index,Choose,Navigate,()=>SubmitQuiz()));
    }
    FrameworkElement TaskContent(string title,FrameworkElement content,bool allowPause=true){
        var label=s.N>0&&s.Stage!="survey"&&s.Stage!="interview"?"第 "+s.N+" / 4 节":"微课学习";
        var top=Ends(Row(Logo(label,false),Space(Txt(" / ",19,"C6C3D0"),15,0,15),Txt(title,20,Charcoal,true)),
            LearnerBar(allowPause));
        var card=Box(content,Light,30,19,Line);
        var layout=new DockPanel();
        DockPanel.SetDock(top,Dock.Top);
        layout.Children.Add(top);
        layout.Children.Add(Space(card,0,17));
        return Frame(Space(layout,33,18,33,21),1068,728);
    }
    void TaskPage(string title,FrameworkElement content){
        sheet.Title="THERMIND · "+title;sheet.Content=TaskContent(title,content);sheet.Show();if(!invisible&&!inlinePanel)sheet.Activate();Lift(floatWin);Refresh();
    }
    FrameworkElement Message(string header,string desc,FrameworkElement action=null,bool reserve=false){
        var band=Col(Align(Txt(header,26,Charcoal,true)),Align(Txt(desc,17,Mauve,false,13)),action==null?null:Space(Align(action),0,30));
        band.Width=reserve?570:790;return Space(Align(band),0,0,reserve?310:0);
    }
    void Route(){
        if(testing)return;
        reviewNext=null;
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
                TaskPage("本节回顾",ReviewMessage());
                if(CanExplain)SetWav();break;
              case "brief":TaskPage(title,LabForms.Ratings(true,r.Ratings,FinishSection));break;
              case "complete":case "break":TaskPage(title,RestMessage());break;
              case "survey":TaskPage("整体体验",LabForms.Ratings(false,s.Overall,EndSurvey));break;
              case "interview":InterviewPage();break;
              case "waitX":case "waitZ":TaskPage(title,Message("请稍候","即将进入下一步。"));break;
            }
        }

        ShowBuddy();Refresh();
    }
    FrameworkElement ReviewMessage(){
        var round=r;
        reviewNext=Btn("下一步",()=>{if(Active&&round==r)CloseReview();},180,Charcoal,Light,50,18);
        reviewNext.IsEnabled=CanFinishReview;
        return Message("请回想一下刚才学到的内容","准备好后，点击「下一步」预估自己的测验成绩。",reviewNext);
    }
    FrameworkElement RestMessage(){
        var round=r;
        bool onBreak=s.Stage=="break",last=s.N==4;
        string hint=onBreak?"前两节的作答已保存。请休息一下，准备好后再开始第三节。":
            last?"四节课的作答都已保存。接下来，请填写整体体验问卷。":
            "作答已保存。准备好后，就可以开始"+Ordinal[s.N]+"了。";
        var start=Btn(last?"下一步":"直接开始",()=>StartAfterRest(round),180,Charcoal,Light,50,18);
        return Message(onBreak?"课间休息":"本节学习已完成",hint,start);
    }
    void Refresh(){
        if(!Active||testing)return;
        if(reviewNext!=null)reviewNext.IsEnabled=CanFinishReview;
        RefreshInterview();
        if(PanelVisible)RefreshBoard();
        UpdateMenuTime();
    }
    void PauseRun(string why){
        if(!Active||paused||testing)return;
        paused=true;StopInterview();priorTitle=sheet.Title;priorSheet=sheet.Content as FrameworkElement;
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
            var plan=Selection();
            if(work!=Area(plan.Study)||side!=Area(plan.Desk)){SetAreas(plan);Arrange();}
            if(plan.Dual&&plan.Key==preferred){HideInlinePanel();dual=true;player.SetTrial(false);ShowPanel();}
            displayLost=false;
        }
        if(hostDialog!=null)hostDialog.Visibility=Visibility.Collapsed;
        RestoreWindow(sheet);RestoreWindow(player);
        buddy.CloseMenu();paused=exitScreen=false;Log("继续实验");lastTick=Now;
        if(InVideo||s.Stage=="review"||s.Stage=="interview")Route();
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
        StopInterview();
        if(complete&&!testing&&BlockIncompleteRecording())return;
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
