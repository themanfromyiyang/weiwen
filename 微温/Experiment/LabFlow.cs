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
    public string MaterialSet,Id,Name,Stage="consent",Draft="";
    public bool InterviewConsent,InterviewStopped,InterviewDrill;
    public int GuideIndex;
    public double[] GuideTime=new double[5];
    public string DraftClip="";
    public double DraftOffset=-1;
    public bool Trial,Auto,Record,Accepted,ManualSteps;
    public int Plan,N;
    public double Elapsed,At;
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
    public double Pos,Watch,Replay,PauseTime,BudgetUsed,TailTalk,FirstPress=-1,FirstTailPress=-1,FirstVoice=-1,FirstView=-1,Shown=-1,SentAt=-1,Eligible=-1,LastRelease=-1,LastVoice=-1,LastSeek,T1Time,T2Time,QuizTime;
    public int[] Answers={-1,-1,-1,-1,-1,-1},Changes=new int[6];
    public double[] ItemTime=new double[6];
    public Dictionary<string,string> Ratings=new Dictionary<string,string>();
    public int Unit()=>Code[0]-'A';
    public char Timing()=>Code[1];
    public int Kind()=>Code.Length==3?Code[2]-'0':0;
    public string Invitation()=>Kind()==0?"":LabMaterials.Prompts[Unit()][Kind()-1];
    public string State()=>Timing()=='0'?"C0":Eligible<0?"N":Shown<0?"F":Skipped?"S":Done?(Delayed?"D":"R"):"I";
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
    // A pending bubble needs a moment to appear. A failed display must never trap the learner.
    bool CanFinishReview=>Active&&s.Stage=="review"&&!paused&&!quitting&&!holding&&!changing&&
        buddy?.IsSpeaking!=true&&(!r.Sent||r.Shown>=0||r.Fault!=""||s.Elapsed-r.SentAt>=3);
    bool ReadyToSend=>Active&&!s.Auto&&!paused&&!loading&&r.Eligible>=0&&!r.Sent&&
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
        s=new LabState{MaterialSet=MaterialVersion,Id=run,Plan=plan,Name=id,Trial=trial,Auto=!trial||auto,ManualSteps=true};
        ended=false;paused=false;timeline.Clear();lastTick=Now;
        Save();Log("新建场次",trial?"模拟":"正式");
        db.Put("participants","profile",Fields("anonymous",id,"plan","P"+plan.ToString("00"),"rehearsal",trial,"protocol","4.4","timing_mode","self_paced","material_version",MaterialVersion,"prompt_version",PromptVersion,"quiz_version",QuizVersion,"manual",!s.Auto,"buddy_presence","always","survey_wording","prompt_timing"));
        Prepare();if(!testing)player.ResetVolume();Enter("consent");
    }
    void RestoreRun(string id,bool drill=false){
        string snapshot=db.Restore(id);
        if(string.IsNullOrEmpty(snapshot))throw new InvalidDataException("此场没有可恢复的进度。");
        var saved=serializer.Deserialize<LabState>(snapshot);
        if(saved.Id!=id||saved.Plan<1||saved.Plan>12||saved.N<0||saved.N>4)throw new InvalidDataException("进度与场次不符。");
        if(saved.MaterialSet!=MaterialVersion)
            throw new InvalidDataException("材料版本不符。请用原版程序和视频恢复此场，避免混用题目。");
        if(saved.InterviewStopped || (saved.Stage!="consent" && !(saved.Accepted && saved.Record && saved.InterviewConsent)))
            throw new InvalidDataException("此场未取得两项录音同意，或已停止录音。请保留原记录，另开场次。");
        if(drill&&(!CanDrillFrom(saved)||!db.List().Any(x=>x.Id==id&&x.Rehearsal&&x.Plan==1)))
            throw new InvalidDataException("仅限已经同意录音且尚未提交首次估分的 P01 模拟场次。");
        s=saved;ended=false;paused=false;timeline.Clear();lastTick=Now;
        Log("恢复场次","中断时间未计入");
        // Keep the original profile and flag any mid-session change in protocol.
        if(!s.Trial&&!s.Auto){
            s.Auto=true;
            Log("恢复后改为自动发送","保留原始场次版本与历史记录");
            db.Put("participants","profile",Fields("auto_from_s",s.Elapsed));
        }
        if(!s.ManualSteps){
            s.ManualSteps=true;
            // Old snapshots used "brief" for both the rating form and the saved waiting page.
            if(s.Stage=="brief"&&(r.BriefDone||r.Shown<0)){
                if(r.Shown<0)WriteBrief();
                s.Stage=s.N==2?"break":"complete";
            }
            Log("恢复后改为手动推进","保留已用时间和作答");
            db.Put("participants","profile",Fields("resume_timing_mode","self_paced","timing_from_s",s.Elapsed));
        }
        Prepare();
        if(drill){
            EnterInterviewDrill();
            if(!testing&&!PanelVisible)ShowPanel(true);
            return;
        }
        if(s.Auto&&(s.Stage=="waitX"||s.Stage=="waitZ")&&!r.Sent&&r.Eligible>=0)
            DispatchInvitation();
        else Restage();
        Save();
    }
    void Enter(string stage){
        // A stale exception form must not mark a different phase or invalidate a later quiz.
        if(!testing&&hostDialog?.Visibility==System.Windows.Visibility.Visible){
            hostDialog.Visibility=System.Windows.Visibility.Collapsed;
            hostDialog.Child=null;
            Log("阶段切换","已关闭未提交的异常标记");
        }
        // A single-screen dashboard must not cover a required response.
        if(!testing&&inlinePanel&&(stage=="review"||stage=="complete"||stage=="break"||stage=="t1"||stage=="t2"||stage=="quiz"||stage=="brief"||stage=="survey"))HideInlinePanel();
        s.Stage=stage;s.At=0;
        Log("进入",StageName(stage));Save();Route();lastTick=Now;
    }
    void Accept(bool audio,bool interview){
        if(!Active||paused||s.Stage!="consent"||!audio||!interview)return;
        s.Accepted=true;s.Record=audio;s.InterviewConsent=interview;
        db.Put("participants","profile",Fields("consent",true,"recording_required",true,"wav_opt_in",s.Record,"interview_wav_opt_in",s.InterviewConsent,"consent_utc",DateTime.UtcNow.ToString("o")));
        Log("知情同意",ConsentSummary);Enter("profile");
    }
    void ProfileDone(){
        db.Put("participants","profile",s.Background);Enter("practice");
    }
    void StartRound(){
        if(s.N>=4)return;
        if(s.Draft!=""){Note(s.Draft);if(!testing&&draft!=null)draft.Clear();}
        ResetBuddy();s.N++;s.R=new LabRound{Code=Plan[s.Plan-1][s.N-1]};
        Put("rounds","round",s.N,"code",r.Code,"material_version",MaterialVersion,"title",Titles[r.Unit()],"timing",r.Timing(),"kind",r.Kind(),"prompt",r.Invitation(),"operator_video_jumps",0,"operator_forward_s",0,"operator_video_skip",false,"planned_budget_s","NA","timing_mode","self_paced");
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
            r.Pos=90;Log("原理段结束");Enter("t1");return;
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
        }else Review();
    }
    void Predict(int value){
        if(!Active||paused||value<0||value>100)return;
        if(s.Stage=="t1"){
            r.T1=value;r.T1Time=s.At;Log("提交 T1");Put("rounds","T1",value,"T1_s",s.At);
            if(r.Timing()=='X'){
                Eligible("T1 已提交");
            }else StartExample();
        }else if(s.Stage=="t2"){
            r.T2=value;r.T2Time=s.At;Log("提交 T2");Put("rounds","T2",value,"T2_s",s.At);Enter("quiz");
        }
    }
    void Eligible(string why){
        if(r.Eligible>=0||r.Sent||r.Timing()=='0')return;
        r.Eligible=s.Elapsed;r.Trigger=why;Log("可触发",why);
        if(s.Auto)DispatchInvitation();
        else if(r.Timing()=='X')Enter("waitX");
        else if(r.Timing()=='Z')Enter("waitZ");
    }
    // Only a manual rehearsal accepts a button or keyboard command.
    void SendNow(){
        if(ReadyToSend)DispatchInvitation();
    }
    void DispatchInvitation(){
        if(r.Sent||r.Eligible<0||r.Timing()=='0')return;
        r.Sent=true;r.SentAt=s.Elapsed;
        Log("发出邀请",r.Code+(s.Auto?" · 系统自动":" · 模拟手动"));
        if(r.Timing()=='X')StartExample();
        else if(r.Timing()=='Z')Review();
        if(!testing)buddy.Invite(r.Kind(),r.Invitation());
        Save();
    }
    void Miss(){
        if(!ReadyToSend)return;
        MarkFault("实验员标记漏发");r.Sent=true;
        if(s.Stage=="waitX")StartExample();else if(s.Stage=="waitZ")Review();Save();
    }
    void MarkFault(string why){r.Fault+=(r.Fault==""?"":" / ")+why;Log("异常",why);Save();}
    void Review()=>Enter("review");
    void CloseReview(){
        if(!CanFinishReview)return;
        if(s.Auto&&r.Eligible>=0&&r.Shown<0)
            MarkFault(r.Sent?"已发送，未检测到气泡展示":"已满足条件，未发送");
        Log("下一步","片尾回顾 · "+F(s.At)+" 秒");
        SaveBehaviors();ResetBuddy();Enter("t2");
    }
    void SaveBehaviors(){
        var row=Fields("round",s.N,"code",r.Code,"status",r.State(),"response_basis",r.FirstVoice>=0?"sound_detected":r.Presses==0?"none":r.Done?"observe_manually":"no_sound","shown",r.Shown>=0,"trigger",r.Trigger,"event_s",r.Eligible,"sent_s",r.SentAt,"shown_s",r.Shown,"first_view_s",r.FirstView,"first_press_s",r.FirstPress,"voice_detected_s",r.FirstVoice,"last_release_s",r.LastRelease,
          "views",r.Views,"presses",r.Presses,"skipped",r.Skipped,"delayed",r.Delayed,"talk_s",r.BudgetUsed+r.TailTalk,"video_talk_s",r.BudgetUsed,"tail_talk_s",r.TailTalk,
          "review_s",Math.Max(0,s.At-r.TailTalk),"tail_before_talk_s",r.FirstTailPress,"tail_silent_after_s",r.FirstTailPress>=0&&r.LastRelease>=0?Math.Max(0,s.Elapsed-r.LastRelease):-1d,"tail_budget_s","NA","tail_elapsed_s",s.At,"pause_count",r.Pauses,"pause_s",r.PauseTime,"rewind_count",r.Rewinds,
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
    void SubmitQuiz(){
        if(s.Stage!="quiz"||paused)return;
        r.QuizTime=s.At;
        var points=r.Points();int total=points.Sum();
        for(int i=0;i<6;i++){
            var q=Quiz[r.Unit()][i];int a=r.Answers[i];
            db.Put("answers",s.N+"-"+(i+1),Fields("round",s.N,"code",r.Code,"item",i+1,"quiz_version",QuizVersion,"text",q.Text,"answer",a<0?"":q.Options[a],
              "answer_number",a<0?"NA":(a+1).ToString(),"correct_answer",q.Options[q.Answer],"correct",r.Invalid?"NA":Str(a==q.Answer),"points",r.Invalid?"NA":Str(points[i]),"max_points",q.Points,"changes",r.Changes[i],"seconds",r.ItemTime[i]));
        }
        string Score(int v)=>r.Invalid?"NA":v.ToString();
        Put("rounds","A",Score(total),"abs_error",Score(Math.Abs(r.T2-total)),"bias",Score(r.T2-total),"adjustment",r.T2-r.T1,
            "concept",Score(points[0]+points[1]),"causal",Score(points[2]+points[3]),"transfer",Score(points[4]+points[5]),
            "fault",r.Fault,"quiz_s",s.At,"timeout",false,"invalid_quiz",r.Invalid);
        s.Summary[s.N-1]=UnitCode(r.Code)+"    "+Titles[r.Unit()]+"     "+r.T1+" → "+r.T2+"    ·    "+r.State();
        Log("测验交卷");
        if(r.Shown>=0)Enter("brief");
        else FinishSection();
    }
    void WriteBrief(){
        r.BriefDone=true;
        db.Put("surveys","brief"+s.N,Fields("round",s.N,"code",r.Code,"brief1",r.Ratings.TryGetValue("brief1",out var a)?a:"NA","brief2",r.Ratings.TryGetValue("brief2",out var b)?b:"NA","shown",r.Shown>=0));
        Log("轮末简评",r.Shown<0?"不适用":"已存档");
    }
    void FinishSection(){
        if(!Active||paused||quitting||r.BriefDone||(s.Stage!="brief"&&!(s.Stage=="quiz"&&r.Shown<0)))return;
        WriteBrief();
        // Combine the second completion page with the break, so only one click is needed.
        Enter(s.N==2?"break":"complete");
    }
    void StartAfterRest(LabRound round){
        if(!Active||paused||quitting||loading||changing||holding||r!=round||
           (s.Stage!="complete"&&s.Stage!="break"))return;
        Log(s.N==4?"下一步":"直接开始",StageName(s.Stage)+" · "+F(s.At)+" 秒");
        if(s.N==4)Enter("survey");else StartRound();
    }
    static bool CanDrillFrom(LabState v)=>v.Trial&&v.Plan==1&&v.Accepted&&v.Record&&v.InterviewConsent&&!v.InterviewStopped&&
        ((v.N==0&&(v.Stage=="profile"||v.Stage=="practice"))||
         (v.N==1&&v.R.T1<0&&(v.Stage=="core"||v.Stage=="t1")));
    bool CanInterviewDrill=>Active&&s.Stage=="profile"&&CanDrillFrom(s);
    void StartInterviewDrill(){
        if(!CanInterviewDrill||paused||!PanelVisible||hostDialog.Visibility==System.Windows.Visibility.Visible)return;
        EnterInterviewDrill();
    }
    void EnterInterviewDrill(){
        if(!CanDrillFrom(s))return;
        if(!string.IsNullOrWhiteSpace(s.Draft))Note(s.Draft);
        s.Draft="";s.InterviewDrill=true;
        db.Put("participants","profile",Fields("interview_guide","2.0","interview_drill",true));
        Log("模拟直达访谈","参考轮次仅用于演示，未提交预测、答卷和问卷");
        Enter("interview");
    }
    void EndSurvey(){
        if(!Active||paused||s.Stage!="survey")return;
        if(!string.IsNullOrWhiteSpace(s.Draft))Note(s.Draft);
        s.Draft="";
        db.Put("participants","profile",Fields("interview_guide","2.0"));
        db.Put("surveys","overall",s.Overall);Log("整体问卷完成");Enter("interview");
    }
    void Note(string text,bool clearDraft=true){
        if(!Active||String.IsNullOrWhiteSpace(text))return;
        var row=Fields("round",s.N,"stage",s.Stage,"at_s",s.Elapsed,"text",text.Trim());
        if(s.Stage=="interview"){
            var page=GuidePages[s.GuideIndex];
            if(s.InterviewDrill)row["interview_drill"]="1";
            row["guide_step"]=(s.GuideIndex+1).ToString();
            row["guide_title"]=page.Title;
            row["guide_rounds"]=page.RoundKey;
            row["round"]=s.InterviewDrill||page.RoundKey.Contains(",")?"":page.RoundKey;
            row["audio_file"]=clearDraft&&s.DraftClip!=""?s.DraftClip:CurrentClip;
            row["audio_s"]=F(clearDraft&&s.DraftClip!=""?s.DraftOffset:ClipOffset);
        }
        db.Put("notes",Guid.NewGuid().ToString("N"),row);
        Log("已保存观察记录",s.Stage=="interview"?row["guide_title"]:"");
        if(clearDraft){s.Draft="";s.DraftClip="";s.DraftOffset=-1;}
        Save();
    }
    void Step(double dt){
        if(!Active||paused||loading||changing)return;
        s.Elapsed+=dt;s.At+=dt;
        if(s.Stage=="interview")s.GuideTime[s.GuideIndex]+=dt;
        if(InVideo){
            if(!testing)r.Pos=player.Position;
            if(holding)r.BudgetUsed+=dt;
            else if(r.UserPaused)r.PauseTime+=dt;
            else r.Watch+=dt;
        }
        // Elapsed time is a measurement. Only explicit actions advance learner tasks.
        if(s.Stage=="review"&&holding)r.TailTalk+=dt;
        if(s.Stage=="quiz")r.ItemTime[r.Index]+=dt;
    }
    void Tick(){
        var t=Now;var dt=t-lastTick;lastTick=t;
        if(!Active)return;
        if(dt>4&&!paused){PauseRun("检测到系统挂起或长时间卡顿");return;}
        PollInterview();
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
            r.Pos=90;Enter("t1");
        }else VideoEnd();
        if(frozen){
            PauseRun(why);canResume=resumeAllowed;
        }
        Save();Refresh();
    }
    bool CanFast=>Active&&s.Trial&&!paused&&!holding&&!loading&&!changing&&
        (InVideo||s.Stage=="quiz"||s.Stage=="complete"||s.Stage=="brief"||s.Stage=="break"||CanFinishReview);
    void Fast(){
        if(!CanFast)return;
        Log("模拟快进",s.Stage);
        if(InVideo){player.DemoJump();r.UserPaused=false;player.Play();}
        else if(s.Stage=="review")CloseReview();
        else if(s.Stage=="quiz")SubmitQuiz();
        else if(s.Stage=="brief")FinishSection();
        else StartAfterRest(r);
    }
    static string StageName(string stage){
        switch(stage){
         case "consent":return "参与说明";case "profile":return "学习情况";case "practice":return "操作练习";
         case "core":return "核心原理";case "example":return "案例演示";case "review":return "自主回顾";
         case "t1":case "t2":return "成绩预测";case "quiz":return "闭卷测验";case "brief":return "本节体验";case "complete":return "本节完成";
         case "break":return "课间休息";case "survey":return "学习体验";case "interview":return "交流与结束说明";
         case "waitX":case "waitZ":return "准备继续";default:return stage;
        }
    }
}
}
