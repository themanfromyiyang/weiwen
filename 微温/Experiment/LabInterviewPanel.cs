using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;

namespace WeiWen {
internal sealed partial class LabApp {
    // Only the experimenter's window owns these controls. Page data is a
    // snapshot of this run's four completed rounds, never of a participant name.
    string guideId;
    LabInterviewPage[] guideCache;
    LabInterviewPage[] GuidePages {
        get{
            if(guideId!=s.Id){
                guideCache=s.Trial&&s.InterviewDrill&&s.Plan==1?LabInterviewGuide.P01Drill():LabInterviewGuide.Build(db,s.Id,s.Plan);
                guideId=s.Id;
            }
            return guideCache;
        }
    }
    string CurrentClip=>interviewFile==null?"":Path.GetFileName(interviewFile.Name);
    double ClipOffset{
        get{
            if(interviewFile==null||interviewInput==null||interviewInput.SampleRate<=0)return -1;
            try{return (Math.Max(0,interviewFile.Length-44)+interviewInput.BufferedBytes)/(2d*interviewInput.SampleRate);}
            catch(Exception ex) when(AudioError(ex)){return -1;}
        }
    }
    void LogGuide(string action){
        var page=GuidePages[s.GuideIndex];
        var rounds=page.RoundKey==""?"":" · 参考轮次 "+page.RoundKey;
        var file=CurrentClip==""?"":" · "+CurrentClip+"  "+F(ClipOffset)+" s";
        Log(action,(s.GuideIndex+1)+"  "+page.Title+rounds+file);
    }
    void SaveInterviewDraft(){
        if(!Active||s.Stage!="interview"||string.IsNullOrWhiteSpace(s.Draft))return;
        Note(s.Draft);
        if(guideNote!=null&&interviewTools?.Content!=null){
            guideNote.Clear();noteHint.Text="已保存到本题";
        }
    }

    TextBox guideNote;
    TextBlock noteHint,guideClock,guideStatus,guideLevel,guideTotal;
    Button guidePause,guideNext,guidePrev,guideSkip,guideMark,guideSave;
    FrameworkElement guideTabs;
    void GoGuide(int index,bool skip=false){
        if(!Active||s.Stage!="interview"||paused||index<0||index>=GuidePages.Length||index==s.GuideIndex||
           hostDialog.Visibility==Visibility.Visible)return;
        SaveInterviewDraft();
        if(skip)LogGuide("跳过访谈页");
        s.GuideIndex=index;
        LogGuide("切换访谈页");Save();
        interviewTools.Content=null;
        RefreshGuidePanel();
    }
    void RefreshGuidePanel(){
        if(interviewTools.Content==null)interviewTools.Content=GuidePanel();
        guideClock.Text="本页已用  "+Clock(s.GuideTime[s.GuideIndex]);
        guideClock.Foreground=B(Teal);
        guideTotal.Text="访谈用时  "+Clock(s.At)+"  /  建议 04:00";
        guideStatus.Text=InterviewStatus;
        guideStatus.Foreground=B(interviewInput==null&&!paused?Accent:Teal);
        guideLevel.Text=interviewWarning!=""?"请暂停检查麦克风和磁盘，再继续。":
            paused?"计时已暂停。继续后另存一段录音。":
            interviewInput==null?"未开始录音，请先检查设备。":
            (interviewInput.Meter.Level>.08?"检测到声音":interviewInput.Meter.Heard?"当前音量较低":"等待声音，请核对收音")+"   ·   "+CurrentClip;
        guidePause.Content=paused?"继续实验":"暂停实验";
        guidePrev.IsEnabled=!paused&&s.GuideIndex>0;
        guideTabs.IsEnabled=guideNext.IsEnabled=guideSkip.IsEnabled=guideMark.IsEnabled=!paused;
        guideSave.IsEnabled=!string.IsNullOrWhiteSpace(s.Draft);
    }
    FrameworkElement GuidePanel(){
        int index=s.GuideIndex;
        var page=GuidePages[index];
        bool last=index==GuidePages.Length-1;
        var tabs=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=GuidePages.Length};
        for(int i=0;i<GuidePages.Length;i++){
            int n=i;
            var tab=Btn((i+1).ToString("00")+"    "+InterviewTitles[i],()=>GoGuide(n),0,Light,Charcoal,48,15);
            if(index==i)Mark(tab,true);
            else if(s.GuideTime[i]>0)Mark(tab,false,true);
            tabs.Children.Add(Space(tab,i==0?0:4,0,i==GuidePages.Length-1?0:4));
        }
        guideTabs=tabs;
        guideClock=Txt("",16,Teal,true);
        var heading=Ends(Row(Chip("主试提示",Teal,Green),Space(Txt(page.Title,21,Charcoal,true),12)),guideClock);
        var reference=Box(Col(Txt(s.InterviewDrill?"示例轮次   ·   不朗读   ·   录音与笔记将真实保存":"本场参考   ·   不朗读",14,Teal,true),Txt(page.Context,15,Mauve,false,4)),Paper,13,13);
        reference.Background=LabHeat.Panel;
        var copy=Col(string.IsNullOrWhiteSpace(page.Context)?null:reference,
            Txt("建议朗读",15,Teal,true,15),Txt(page.Script,18,Charcoal,false,6));
        var scroll=Scroll(Space(copy,0,0,8),363);
        if(!string.IsNullOrWhiteSpace(page.Probes)){
            var probes=Txt(page.Probes,16,Mauve,false,9);
            probes.Visibility=Visibility.Collapsed;
            Button expand=null;
            expand=Btn("＋  展开可选追问",()=>{
                bool show=probes.Visibility!=Visibility.Visible;
                probes.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                expand.Content=show?"－  收起可选追问":"＋  展开可选追问";
                scroll.UpdateLayout();
                if(show)scroll.ScrollToVerticalOffset(Math.Max(0,expand.TranslatePoint(new Point(),copy).Y-7));
                else scroll.ScrollToTop();
            },178,Stone,Teal,37,15);
            copy.Children.Add(Space(Align(expand,HorizontalAlignment.Left),0,14));
            copy.Children.Add(probes);
        }
        guidePrev=Soft("上一题",()=>GoGuide(index-1),110,43);
        guideSkip=Soft("跳过本题",()=>GoGuide(index+1,true),120,43);
        if(last||index==0)guideSkip.Visibility=Visibility.Collapsed;
        guideNext=Btn(last?"完成访谈并结束":index==0?"开始提问  →":"下一题  →",()=>{
            if(last)ConfirmEnd();else GoGuide(index+1);
        },last?178:148,Charcoal,Light,43);
        var nav=Ends(guidePrev,Row(guideSkip,Space(guideNext,10)));
        var script=Box(Col(heading,Rule(12,11),scroll,Rule(11,12),nav),Light,20,17,Line);
        guideStatus=Txt("",17,Teal,true);guideLevel=Txt("",14,Mauve,false,4);
        guideTotal=Txt("",15,Charcoal,true,9);
        var mic=Box(Col(guideStatus,guideLevel,guideTotal),Light,17,16,Line);
        guideNote=Input(s.Draft,4000,196);
        guideNote.AcceptsReturn=true;guideNote.TextWrapping=TextWrapping.Wrap;
        guideNote.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;guideNote.VerticalContentAlignment=VerticalAlignment.Top;
        noteHint=Txt("切换题目时自动保存",14,Mauve);
        guideSave=Btn("保存笔记",SaveInterviewDraft,113,Teal,Light,40,15);
        guideNote.TextChanged+=(sender,args)=>{
            if(!Active||s.Stage!="interview"||index!=s.GuideIndex||sender!=guideNote)return;
            string text=guideNote.Text;
            if(string.IsNullOrWhiteSpace(text)){s.DraftClip="";s.DraftOffset=-1;}
            else if(string.IsNullOrWhiteSpace(s.Draft)){
                s.DraftClip=CurrentClip;s.DraftOffset=ClipOffset;
            }
            s.Draft=text;guideSave.IsEnabled=!string.IsNullOrWhiteSpace(text);
            noteHint.Text="切换题目时自动保存";
        };
        guideMark=Soft("标记时间点",()=>{
            LogGuide("访谈标记");
            noteHint.Text="已标记  "+Clock(s.At);
        },135,40);
        var notes=Box(Col(Ends(Txt("访谈笔记",18,Charcoal,true),Chip("第 "+(index+1)+" 页")),
            Txt("记录原话，不提示正误或实际成绩。",14,Mauve,false,6),
            Space(LabHeat.FieldInput(guideNote),0,12),Ends(noteHint,guideSave,11),
            Rule(13,12),Row(guideMark,Space(Soft("标记异常",FaultDialog,126,40),10))),Light,17,16,Line);
        var main=Split(script,Col(mic,Space(notes,0,12)),369,false,14);
        guidePause=Soft("暂停实验",()=>{if(paused)Resume();else PauseRun("主试暂停");},137,44);
        var stop=Btn("完成访谈并结束",ConfirmEnd,180,Charcoal,Light,44,16);
        if(last)stop.Visibility=Visibility.Collapsed;
        var footer=Ends(Row(guidePause,Space(Txt("按实际交流情况手动切换访谈问题。",14,Mauve),13)),
            Row(Soft("保存并离场",Suspend,142,44),Space(stop,last?0:10)),12);
        return Col(Space(tabs,0,10,0,12),main,footer);
    }
}
}
