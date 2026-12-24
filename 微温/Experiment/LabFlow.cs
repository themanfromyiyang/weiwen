using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using static WeiWen.LabMaterials;
using static WeiWen.LabUI;

namespace WeiWen {
internal sealed class LabState {
    public string Id,Name,Stage="consent",Draft="";
    public bool Trial,Auto,Record,Accepted,Overtime;
    public int Plan,N;
    public double Elapsed,At,Limit;
    public LabRound R=new LabRound();
    public Dictionary<string,string> Background=new Dictionary<string,string>(), Overall=new Dictionary<string,string>();
    public string[] Summary=new string[4];
}
internal sealed class LabRound {
    public string Code="A0",Trigger="",Fault="";
    public int T1=-1,T2=-1,Index,Pauses,Rewinds,Views,Presses;
    public bool Sent,Skipped,Done,Left,Delayed,UserPaused,BriefDone,Invalid,VideoSkipped;
    public int VideoJumps;
    public double ForwardSeconds;
    public double Pos,Watch,Replay,PauseTime,BudgetUsed,TailBudget,TailTalk,FirstPress=-1,FirstTailPress=-1,FirstVoice=-1,FirstView=-1,Shown=-1,Eligible=-1,LastRelease=-1,LastVoice=-1,LastSeek,T1Time,T2Time,QuizTime;
    public int[] Answers={-1,-1,-1,-1,-1,-1},Changes=new int[6];
    public double[] ItemTime=new double[6];
    public Dictionary<string,string> Ratings=new Dictionary<string,string>();
    public int Unit()=>Code[0]-'A';
    public char Timing()=>Code[1];
    public int Kind()=>Code.Length==3?Code[2]-'0':0;
    public string Invitation()=>Kind()==0?"":LabMaterials.Prompts[Unit()][Kind()-1];
    public string State()=>Timing()=='0'?"C0":Eligible<0?"N":Shown<0?"F":Skipped?"S":Done?(Delayed?"D":"R"):"I";
    public double TimeLeft()=>Math.Max(0,(Timing()=='0'?30:60)-BudgetUsed);
    public int[] Points(){
        var q=Quiz[Unit()];return q.Select((z,i)=>Answers[i]==z.Answer?z.Points:0).ToArray();
    }
    public bool IsY(string cause,double before,double after){
        return Timing()=='Y'&&T1>=0&&!Sent&&Eligible<0&&before>=90&&before<174.2&&
          (cause=="pause"||(cause=="rewind"&&before>after));
    }
}
internal sealed partial class LabApp {
    readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Queue<string> timeline=new Queue<string>();
    LabState s;
    LabRound r=>s.R;
    LabStore db;
    string root,baseDir;
    double lastTick,lastSave,lastConsole;
    bool paused,holding,restorePlay,loading,changing,ended,testing=false;
    bool Active=>s!=null&&!ended;
    bool InVideo=>s.Stage=="core"||s.Stage=="example";
    bool CanExplain=>s.N>0&&r.Timing()!='0'&&(InVideo||s.Stage=="review");
    double Remaining=>Math.Max(0,s.Limit-s.At);
    bool ReadyToSend=>Active&&!paused&&!loading&&r.Eligible>=0&&!r.Sent&&
        ((s.Stage=="waitX"&&r.Timing()=='X')||(s.Stage=="waitZ"&&r.Timing()=='Z')||(s.Stage=="example"&&r.Timing()=='Y'&&r.Pos<174.2));
    double Now=>clock.Elapsed.TotalSeconds;
    static string F(double d)=>d<0?"NA":d.ToString("0.000",CultureInfo.InvariantCulture);
    static string Str(object v)=>v is bool?((bool)v?"1":"0"):v is double?F((double)v):Convert.ToString(v,CultureInfo.InvariantCulture);
    static Dictionary<string,string> Fields(params object[] a){
        var d=new Dictionary<string,string>();for(int i=0;i<a.Length;i+=2)d[(string)a[i]]=Str(a[i+1]);return d;
    }
    void Save(){if(!Active)return;db.Checkpoint(serializer.Serialize(s));lastSave=Now;}
    void Log(string name,string value=""){
        if(!Active)return;
        db.Log(s.N,s.Elapsed,r.Pos,name,value);
        timeline.Enqueue(Clock(s.Elapsed)+"    "+name+"  "+value);
        while(timeline.Count>5)timeline.Dequeue();
    }
    void Put(string table,params object[] fields){db.Put(table,s.N.ToString(),Fields(fields));}
    static string UnitCode(string c)=>ChineseUnits[c[0]-'A']+c.Substring(1);
    void Begin(string id,int plan,bool trial,bool auto){
        var run=db.Create(id,plan,trial);
        s=new LabState{Id=run,Plan=plan,Name=id,Trial=trial,Auto=trial&&auto};
        ended=false;paused=false;timeline.Clear();lastTick=Now;
        Save();Log("新建场次",trial?"模拟":"正式");
        db.Put("participants","profile",Fields("anonymous",id,"plan","P"+plan.ToString("00"),"rehearsal",trial,"protocol","4.2","prompt_version","3.1","quiz_version","4.1","manual",!s.Auto,"buddy_presence","always","survey_wording","prompt_timing"));
        Prepare();if(!testing)player.ResetVolume();Enter("consent");
    }
    void RestoreRun(string id){
        string snapshot=db.Restore(id);
        if(string.IsNullOrEmpty(snapshot))throw new InvalidDataException("此场没有可恢复的进度。");
        var saved=serializer.Deserialize<LabState>(snapshot);
        if(saved.Id!=id||saved.Plan<1||saved.Plan>12||saved.N<0||saved.N>4)throw new InvalidDataException("进度与场次不符。");
        s=saved;ended=false;paused=false;timeline.Clear();lastTick=Now;
        Log("恢复场次","中断时间未计入");
        Prepare();Restage(); Save();
    }
    void Enter(string stage,double limit=0){
        // A single-screen dashboard must not cover a required timed response.
        if(!testing&&inlinePanel&&(stage=="t1"||stage=="t2"||stage=="quiz"||stage=="brief"||stage=="survey"))HideInlinePanel();
        s.Stage=stage;s.At=0;s.Limit=limit;s.Overtime=false;
        Log("进入",StageName(stage));Save();Route();lastTick=Now;
    }
    void Accept(bool audio){
        if(s.Stage!="consent")return;
        s.Accepted=true;s.Record=audio&&!s.Trial;
        db.Put("participants","profile",Fields("consent",true,"wav_opt_in",s.Record,"consent_utc",DateTime.UtcNow.ToString("o")));
        Log("知情同意",s.Record?"允许讲解录音":"不保存录音");Enter("profile");
    }
    void ProfileDone(){
        db.Put("participants","profile",s.Background);Enter("practice");
    }
    void StartRound(){
        if(s.N>=4)return;
        if(s.Draft!=""){Note(s.Draft);if(!testing&&draft!=null)draft.Clear();}
        ResetBuddy();s.N++;s.R=new LabRound{Code=Plan[s.Plan-1][s.N-1]};
        Put("rounds","round",s.N,"code",r.Code,"title",Titles[r.Unit()],"timing",r.Timing(),"kind",r.Kind(),"prompt",r.Invitation(),"operator_video_jumps",0,"operator_forward_s",0,"operator_video_skip",false,"planned_budget_s",r.Timing()=='0'?30:60);
        Log("开始学习",UnitCode(r.Code)+" · "+Titles[r.Unit()]);
        Enter("core");
    }
    void OnPlayer(string key,double a,double b){
        if(!Active||changing)return;
        if(key=="exit"){RequestExit();return;}
        if(key=="panel"){TogglePanel();return;}
        if(key=="pause_run"){PauseRun("申请暂停");return;}
        if(key=="fault"){loading=false;MarkFault(player.Error);PauseRun("视频播放异常");return;}
        if(key=="ready"){loading=false;lastTick=Now;Log("视频就绪");StartPlayback();return;}
        if(!InVideo||paused||loading)return;
        r.Pos=b;
        if(key=="boundary"&&s.Stage=="core"){
            r.Pos=90;Log("原理段结束");Enter("t1",15);return;
        }
        if(key=="ended"&&s.Stage=="example"){
            VideoEnd();return;
        }
        if(key=="pause"){r.Pauses++;r.UserPaused=true;Log("自主暂停",F(a));}
        if(key=="play"){r.UserPaused=false;Log("自主继续",F(b));}
        if(key=="volume"){r.Pos=player.Position;Log("音量调整",F(a)+" → "+F(b));}
        if(key=="seek"||key=="rewind"){
            Log(key=="rewind"?"自主回看":"向前定位",F(a)+" → "+F(b));
            if(key=="rewind"){r.Rewinds++;r.Replay+=Math.Max(0,a-b);}
            r.LastSeek=s.Elapsed;
        }
        if(s.Stage=="example"&&r.IsY(key,a,b)){
            Eligible(key=="pause"?"首次自主暂停":"首次主动回看");
            if(s.Auto)SendNow();
        }
        Save();
    }
    void StartExample(){
        if(r.VideoSkipped)VideoEnd();
        else Enter("example");
    }
    void VideoEnd(){
        r.Pos=180;
        Log(r.VideoSkipped?"已跳过剩余视频":"整段结束");
        if(r.Timing()=='Z'){
            Eligible(r.VideoSkipped?"实验员跳至片尾":"视频结束");
            Enter("waitZ");if(s.Auto)SendNow();
        }else Review();
    }
    void Predict(int value){
        if(!Active||paused||value<0||value>100)return;
        if(s.Stage=="t1"){
            r.T1=value;r.T1Time=s.At;Log("提交 T1");Put("rounds","T1",value,"T1_s",s.At);
            if(r.Timing()=='X'){
                Eligible("T1 已提交");Enter("waitX");if(s.Auto)SendNow();
            }else StartExample();
        }else if(s.Stage=="t2"){
            r.T2=value;r.T2Time=s.At;Log("提交 T2");Put("rounds","T2",value,"T2_s",s.At);Enter("quiz",180);
        }
    }
    void Eligible(string why){r.Eligible=s.Elapsed;r.Trigger=why;Log("可触发",why);}
    void SendNow(){
        if(!ReadyToSend)return;
        r.Sent=true;Log("发出邀请",r.Code);
        if(s.Stage=="waitX")StartExample();
        else if(s.Stage=="waitZ")Review();
        if(!testing)buddy.Invite(r.Kind(),r.Invitation());
        Save();
    }
    void Miss(){
        if(!ReadyToSend)return;
        MarkFault("实验员标记漏发");r.Sent=true;
        if(s.Stage=="waitX")StartExample();else if(s.Stage=="waitZ")Review();Save();
    }
    void MarkFault(string why){r.Fault+=(r.Fault==""?"":" / ")+why;Log("异常",why);Save();}
    void Review(){
        r.TailBudget=r.TimeLeft();
        if(r.TailBudget<=.01)CloseReview();else Enter("review",r.TailBudget);
    }
    void CloseReview(){
        if(!testing)buddy.StopTalk();
        SaveBehaviors();ResetBuddy();Enter("t2",15);
    }
    void SaveBehaviors(){
        var row=Fields("status",r.State(),"response_basis",r.FirstVoice>=0?"sound_detected":r.Presses==0?"none":r.Done?"observe_manually":"no_sound","shown",r.Shown>=0,"trigger",r.Trigger,"event_s",r.Eligible,"shown_s",r.Shown,"first_view_s",r.FirstView,"first_press_s",r.FirstPress,"voice_detected_s",r.FirstVoice,"last_release_s",r.LastRelease,
          "views",r.Views,"presses",r.Presses,"skipped",r.Skipped,"delayed",r.Delayed,"talk_s",r.BudgetUsed+r.TailTalk,"video_talk_s",r.BudgetUsed,"tail_talk_s",r.TailTalk,
          "review_s",Math.Max(0,r.TailBudget-r.TailTalk),"tail_before_talk_s",r.TailTalk>0?Math.Max(0,r.FirstTailPress):0,"tail_silent_after_s",r.TailTalk>0?Math.Max(0,s.Elapsed-r.LastRelease):r.TailBudget,"tail_budget_s",r.TailBudget,"pause_count",r.Pauses,"pause_s",r.PauseTime,"rewind_count",r.Rewinds,
          "rewind_distance_s",r.Replay,"watch_s",r.Watch,"extra_s",Math.Max(0,r.Watch-180)+r.PauseTime,"fault",r.Fault,
          "first_press_latency_s",r.FirstPress<0||r.Shown<0?-1:r.FirstPress-r.Shown,"first_voice_latency_s",r.FirstVoice<0||r.Shown<0?-1:r.FirstVoice-r.Shown);
        db.Put("rounds",s.N.ToString(),row);
        db.Put("responses",s.N.ToString(),row);
    }

    void OnBuddy(string key,string detail){
        if(!Active||changing||s.Stage=="practice"||!CanExplain||s.N==0||paused&&key!="release"&&key!="audio"&&key!="voice"&&key!="fault")return;
        if(key=="shown"&&r.Shown>=0){Log("恢复既有气泡");return;}
        switch(key){
          case "shown":r.Shown=s.Elapsed;break;
          case "expand":r.Views++;if(r.FirstView<0)r.FirstView=s.Elapsed;break;
          case "collapse":if(r.FirstView>=0&&!holding&&!r.Done)r.Left=true;break;
          case "press":
            if(paused||holding||r.Done)return;
            holding=true;r.Presses++;if(s.Stage=="review"&&r.FirstTailPress<0)r.FirstTailPress=s.At;if(r.FirstPress<0){r.FirstPress=s.Elapsed;r.Delayed=r.Left;}
            restorePlay=InVideo&&!r.UserPaused;
            if(!testing&&InVideo){player.ControlsEnabled=false;player.Pause();r.Pos=player.Position;}
            break;
          case "voice":if(r.FirstVoice<0)r.FirstVoice=s.Elapsed;break;
          case "release":
            holding=false;r.LastRelease=s.Elapsed;r.Done=detail!="silent";
            if(!testing&&InVideo&&!paused){player.ControlsEnabled=true;if(restorePlay)player.Play();}
            if(!testing&&!invisible&&InVideo&&!paused&&player.IsVisible)player.Activate();
            restorePlay=false;break;
          case "skip":r.Skipped=true;if(!testing&&!invisible&&InVideo&&!paused&&player.IsVisible)player.Activate();break;
          case "fault":MarkFault(detail);return;
          case "audio":detail=Path.GetFileName(detail);Put("responses","wav_"+r.Presses,detail);break;
        }
        Log("气泡 · "+key,detail);Save();
    }
    void Navigate(int index){
        if(s.Stage!="quiz"||paused||index<0||index>5)return;
        r.Index=index;Log("切换题目","Q"+(index+1));Save();if(!testing)ShowQuiz();
    }
    void Choose(int i,int answer){
        if(s.Stage!="quiz"||paused||i<0||i>5||answer<0||answer>=Quiz[r.Unit()][i].Options.Length)return;
        if(r.Answers[i]>=0&&r.Answers[i]!=answer)r.Changes[i]++;
        r.Answers[i]=answer;Log("选择","Q"+(i+1)+" / "+(answer+1));Save();
    }
    void SubmitQuiz(bool timed=false){
        if(s.Stage!="quiz"||paused)return;
        r.QuizTime=s.At;
        var points=r.Points();int total=points.Sum();
        for(int i=0;i<6;i++){
            var q=Quiz[r.Unit()][i];int a=r.Answers[i];
            db.Put("answers",s.N+"-"+(i+1),Fields("round",s.N,"code",r.Code,"item",i+1,"text",q.Text,"answer",a<0?"":q.Options[a],
              "answer_number",a<0?"NA":(a+1).ToString(),"correct_answer",q.Options[q.Answer],"correct",r.Invalid?"NA":Str(a==q.Answer),"points",r.Invalid?"NA":Str(points[i]),"max_points",q.Points,"changes",r.Changes[i],"seconds",r.ItemTime[i]));
        }
        string Score(int v)=>r.Invalid?"NA":v.ToString();
        Put("rounds","A",Score(total),"abs_error",Score(Math.Abs(r.T2-total)),"bias",Score(r.T2-total),"adjustment",r.T2-r.T1,
            "concept",Score(points[0]+points[1]),"causal",Score(points[2]+points[3]),"transfer",Score(points[4]+points[5]),
            "fault",r.Fault,"quiz_s",s.At,"timeout",timed,"invalid_quiz",r.Invalid);
        s.Summary[s.N-1]=UnitCode(r.Code)+"    "+Titles[r.Unit()]+"     "+r.T1+" → "+r.T2+"    ·    "+r.State();
        Log(timed?"测验到时交卷":"测验交卷");
        if(r.Shown<0)r.BriefDone=true;
        Enter("brief",30);
    }
    void SaveBrief(){
        r.BriefDone=true;
        db.Put("surveys","brief"+s.N,Fields("round",s.N,"code",r.Code,"brief1",r.Ratings.TryGetValue("brief1",out var a)?a:"NA","brief2",r.Ratings.TryGetValue("brief2",out var b)?b:"NA","shown",r.Shown>=0));
        Log("轮末简评",r.Shown<0?"不适用":"已存档");Save();
    }
    void EndBrief(){
        if(!r.BriefDone)Log("简评到时","缺失项保留 NA");
        SaveBrief();
        if(s.N==2)Enter("break",120);else if(s.N==4)Enter("survey");else StartRound();
    }
    void EndSurvey(){
        db.Put("surveys","overall",s.Overall);Log("整体问卷完成");Enter("interview");
    }
    void Note(string text){
        if(!Active||String.IsNullOrWhiteSpace(text))return;
        db.Put("notes",Guid.NewGuid().ToString("N"),Fields("round",s.N,"stage",s.Stage,"at_s",s.Elapsed,"text",text.Trim()));
        Log("已保存观察记录");s.Draft="";Save();
    }
    void Step(double dt){
        if(!Active||paused||loading||changing)return;
        s.Elapsed+=dt;s.At+=dt;
        if(InVideo){
            if(!testing)r.Pos=player.Position;
            if(holding)r.BudgetUsed=Math.Min(60,r.BudgetUsed+dt);
            else if(r.UserPaused)r.PauseTime+=dt;
            else r.Watch+=dt;
            if(r.BudgetUsed>=60&&!testing&&(holding||buddy.HasInvite)){
                buddy.StopTalk();buddy.Reset();Log("讲解额度用尽");Save();
            }
        }
        if(s.Stage=="review"&&holding)r.TailTalk+=Math.Min(dt,Math.Max(0,s.Limit-s.At+dt));
        if(s.Stage=="quiz")r.ItemTime[r.Index]+=Math.Min(dt,Math.Max(0,s.Limit-s.At+dt));
        if(s.Limit>0&&s.At>=s.Limit){
            switch(s.Stage){
              case "quiz":SubmitQuiz(true);break;
              case "review":CloseReview();break;
              case "brief":EndBrief();break;
              case "break":StartRound();break;
              case "t1":case "t2":if(!s.Overtime&&s.At>s.Limit+.001){s.Overtime=true;Log("预测超过 15 秒","等待独立提交");Save();}break;
            }
        }
    }
    void Tick(){
        var t=Now;var dt=t-lastTick;lastTick=t;
        if(!Active)return;
        if(dt>4&&!paused){PauseRun("检测到系统挂起或长时间卡顿");return;}
        Step(dt);
        if(!paused&&t-lastSave>=1)Save();
        if(t-lastConsole>.15){lastConsole=t;Refresh();}
    }
    enum VideoStep { Forward, Boundary, Skip }
    bool CanAdminVideo=>Active&&InVideo&&!testing&&PanelVisible&&!holding&&!loading&&!changing&&player.Ready&&
        !exitScreen&&hostDialog?.Visibility!=System.Windows.Visibility.Visible;
    void AdminVideo(VideoStep step){
        if(!CanAdminVideo)return;
        bool core=s.Stage=="core",skip=step==VideoStep.Skip;
        double from=player.Position,limit=core?90:180;
        double target=skip?180:step==VideoStep.Boundary?limit:Math.Min(limit,from+15);
        var name=skip?"实验员跳过视频":step==VideoStep.Boundary?"实验员跳至节点":"实验员快进";
        r.Pos=from;r.VideoJumps++;r.ForwardSeconds+=Math.Max(0,target-from);r.VideoSkipped=skip;
        Log(name,F(from)+" → "+F(target));
        Put("rounds","operator_video_jumps",r.VideoJumps,"operator_forward_s",r.ForwardSeconds,"operator_video_skip",r.VideoSkipped);
        if(target<limit){
            player.MoveForOperator(target);r.Pos=player.Position;Save();RefreshBoard();return;
        }
        // Advance the protocol even if playback itself was paused. Never synthesize learner events.
        bool frozen=paused;
        string why=pauseReason;
        bool resumeAllowed=canResume;
        player.Pause();r.UserPaused=false;
        if(frozen)paused=false;
        if(core){
            if(skip)player.Unload();else player.MoveForOperator(90);
            r.Pos=90;Enter("t1",15);
        }else VideoEnd();
        if(frozen){
            PauseRun(why);canResume=resumeAllowed;
        }
        Save();Refresh();
    }
    void Fast(){
        if(!Active||!s.Trial||paused||loading)return;
        Log("模拟快进",s.Stage);
        if(InVideo){if(!holding){player.DemoJump();r.UserPaused=false;player.Play();}}
        else if(s.Stage=="review"||s.Stage=="brief"||s.Stage=="break"||s.Stage=="quiz"){
            s.At=s.Limit;Step(0);
        }
    }
    static string StageName(string stage){
        switch(stage){
         case "consent":return "参与说明";case "profile":return "学习情况";case "practice":return "操作练习";
         case "core":return "核心原理";case "example":return "案例演示";case "review":return "自主回顾";
         case "t1":case "t2":return "成绩预测";case "quiz":return "闭卷测验";case "brief":return "本节回顾";
         case "break":return "课间休息";case "survey":return "学习体验";case "interview":return "交流与结束说明";
         case "waitX":case "waitZ":return "准备继续";default:return stage;
        }
    }
}
}
