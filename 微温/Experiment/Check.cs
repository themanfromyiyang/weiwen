using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using static WeiWen.LabMaterials;
namespace WeiWen {
internal static class LabCheck {
    [STAThread] static int Main(string[] args){
        if(args.Length==2&&args[0]=="--checkpoint-worker"&&Guid.TryParseExact(args[1],"N",out var token)){
            var isolated=Path.GetFullPath(Path.Combine("build","LabQA",token.ToString("N"),"interrupt"));
            if(Directory.Exists(isolated))return 2;
            new LabApp().CheckpointWorker(isolated);
            return 3;
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        int result=1;
        app.Startup+=async(a,e)=>{
            var lab=new LabApp();
            try{await lab.Exercise(args.Contains("--smoke"));result=0;Console.WriteLine("PASS");}
            catch(Exception ex){Console.WriteLine(ex);}finally{lab.StopCheck();app.Shutdown();}
        };
        app.Run();return result;
    }
}
internal sealed partial class LabApp {
    internal void StopCheck(){leaving=true;player?.AllowClose();}
    static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Snap(FrameworkElement e,string name,int w=1160,int h=760){
        e.Measure(new Size(w,h));e.Arrange(new Rect(0,0,w,h));e.UpdateLayout();
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(e);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var f=File.Create("build/Lab-"+name+".png"))png.Save(f);
    }
    static async Task Until(Func<bool> ok,string info,int ms=5500){
        var watch=Stopwatch.StartNew();while(!ok()&&watch.ElapsedMilliseconds<ms)await Task.Delay(25);Assert(ok(),info);
    }
    static IEnumerable<T> Descendants<T>(DependencyObject parent) where T:DependencyObject {
        if(parent is T hit)yield return hit;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            foreach(var child in Descendants<T>(VisualTreeHelper.GetChild(parent,i)))yield return child;
    }
    // A subprocess exits without disposing SQLite or running the UI shutdown handler.
    internal void CheckpointWorker(string dir){
        testing=true;db=new LabStore(dir);
        Begin("QA_Restart",1,false,false);Accept(true,true);ProfileDone();StartRound();
        Step(90);OnPlayer("boundary",90,90);Predict(86);
        Step(90);OnPlayer("ended",180,180);Step(30);CloseReview();Predict(62);
        Choose(0,1);Step(37);Navigate(1);Choose(1,0);
        Environment.Exit(23);
    }
    void CheckMaterialSet(){
        string[] names={"滚动快门与运动畸变","热管与两相传热","互电容与多点触控","按压式洗手液瓶","机器学习中的过拟合","不倒翁"};
        Assert(Titles.SequenceEqual(names),"M2 order");
        var topics=new[]{"曝光","热管","电极","泵","拟合","重力"};
        for(int u=0;u<names.Length;u++){
            Assert(Quiz[u].Any(q=>q.Text.Contains(topics[u])),"paper topic "+names[u]);
            Assert(Path.GetFileName(Videos[u])==ChineseUnits[u]+"_"+names[u]+".mp4","media name");
            for(int k=1;k<=4;k++)foreach(char timing in "XYZ"){
                var round=new LabRound{Code="ABCDEF"[u].ToString()+timing+k};
                Assert(round.Invitation()==LabMaterials.Prompts[u][k-1],"prompt mapping");
                round.Answers=Quiz[u].Select(q=>q.Answer).ToArray();
                Assert(round.Points().SequenceEqual(new[]{10,10,20,20,20,20}),"points "+names[u]);
            }
        }
        using(var store=new LabStore(Path.Combine(root,"legacy"))){
            db=store;
            var id=db.Create("Legacy",1,true);
            db.Put("participants","profile",Fields("quiz_version","4.1"));
            db.Checkpoint(serializer.Serialize(new LabState{Id=id,Plan=1,Trial=true}));
            bool rejected=false;
            try{RestoreRun(id);}catch(InvalidDataException){rejected=true;}
            Assert(rejected && db.EventsFor(id).Length==0 && db.List().Single().Status=="active","cross-version recovery");
            var view=LabUI.Frame(LabHistory.Build(db,x=>{},()=>{},id),1160,760);
            view.Measure(new Size(1160,760));view.Arrange(new Rect(0,0,1160,760));view.UpdateLayout();
            Assert(!Descendants<Button>(view).Any(x=>x.Content as string=="恢复进度") &&
                Descendants<TextBlock>(view).Any(x=>x.Text.Contains("空调恒温控制")),"legacy preview");
        }
        Console.WriteLine("M2 topics / 72 invitation combinations / 36 keys / prior records OK");
    }
    void CheckInterrupted(){
        var psi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
            "--checkpoint-worker "+Path.GetFileName(root)){UseShellExecute=false,CreateNoWindow=true};
        using(var p=Process.Start(psi))Assert(p.WaitForExit(30000)&&p.ExitCode==23,"checkpoint worker");
        var folder=Path.Combine(root,"interrupt");
        using(var reopened=new LabStore(folder)){
            db=reopened;var run=db.List().Single();
            RestoreRun(run.Id);
            Assert(s.Stage=="quiz"&&s.At==37&&r.Index==1&&r.Answers.SequenceEqual(new[]{1,0,-1,-1,-1,-1}),"quiz checkpoint after exit");
            Assert(r.T1==86&&r.T2==62&&s.Record&&s.InterviewConsent&&!s.Trial&&s.Accepted,"restore predictions and consent");
            Step(243);
            Assert(s.Stage=="quiz"&&s.At==280&&db.RowsFor(s.Id,"answers").Length==0,"no automatic submission after restart");
            SubmitQuiz();
            Assert(s.Stage=="complete"&&db.RowsFor(s.Id,"answers").Length==6&&db.RowsFor(s.Id,"rounds").Single()["A"]=="0","resume no duplicates");
            Leave(false);
        }
        Console.WriteLine("Unexpected process exit / WAL restart / manual submit OK");
    }
    void CheckResponsive(){
        var frame=TaskContent("闭卷测验",LabForms.Quiz(0,r.Answers,2,Choose,Navigate,()=>SubmitQuiz()));
        foreach(var size in new[]{new Size(720,460),new Size(1366,730),new Size(940,1100),new Size(2560,1370)}){
            frame.Measure(size);frame.Arrange(new Rect(size));frame.UpdateLayout();
            Rect Bounds(FrameworkElement e)=>e.TransformToAncestor(frame).TransformBounds(new Rect(e.RenderSize));
            var bg=Bounds((FrameworkElement)VisualTreeHelper.GetChild(frame,0));
            Assert(Math.Abs(bg.Width-size.Width)<1&&Math.Abs(bg.Height-size.Height)<1,"frame fills client");
            var buttons=Descendants<Button>(frame).Where(e=>e.Visibility==Visibility.Visible).ToArray();
            var answer=buttons.First(e=>e.Content.ToString().StartsWith("A "));
            Assert(Bounds(answer).Width>.85*size.Width,"responsive answer width");
            foreach(var button in buttons){
                var b=Bounds(button);
                Assert(b.Left>=-1&&b.Right<=size.Width+1&&b.Bottom<=size.Height+1&&b.Top>=-1,"quiz buttons fit");
            }
        }
        Snap(frame,"quiz-wide",1366,730);
        Console.WriteLine("Adaptive quiz and transitions / narrow, wide, portrait, 2560 OK");
    }
    void CheckDirectStart(){
        using(var isolated=new LabStore(Path.Combine(root,"direct-start"))){
            db=isolated;
            Button WaitButton(string preview){
                bool review=s.Stage=="review";
                var view=TaskContent(review?"本节回顾":StageName(s.Stage),review?ReviewMessage():RestMessage());
                view.Measure(new Size(740,510));view.Arrange(new Rect(0,0,740,510));view.UpdateLayout();
                string label=review||s.N==4?"下一步":"直接开始";
                var b=Descendants<Button>(view).Single(x=>x.Content as string==label);
                var box=b.TransformToAncestor(view).TransformBounds(new Rect(b.RenderSize));
                Assert(b.IsEnabled&&box.Width>100&&box.Bottom<=510&&box.Top>=0&&box.Right<=740,"next button fits");
                Assert(!Descendants<TextBlock>(view).Any(x=>x.Text.Contains("倒计时")||x.Text.Contains("00:")),"no countdown");
                Snap(view,preview,1068,728);
                return b;
            }
            void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
            foreach(bool trialMode in new[]{false,true}){
                Begin("direct",1,trialMode,true);Accept(true,true);ProfileDone();StartRound();
                string id=s.Id;
                for(int n=1;n<=4;n++){
                    Assert(s.N==n&&s.Stage=="core","one lesson per click");
                    OnPlayer("boundary",90,90);Step(35);Assert(s.Stage=="t1","manual T1");Predict(83);
                    if(n==2){
                        OnBuddy("shown","");OnBuddy("press","");Step(65);OnBuddy("release","voice");
                        Assert(r.BudgetUsed==65,"actual video speech time");
                    }
                    OnPlayer("ended",180,180);
                    if(n==3){
                        CloseReview();Assert(s.Stage=="review","wait for Z display");
                        OnBuddy("shown","");OnBuddy("press","");Step(72);CloseReview();
                        Assert(holding&&s.Stage=="review"&&r.TailTalk==72,"protect active speech");OnBuddy("release","voice");
                    }
                    Step(88);Assert(s.Stage=="review","no auto review end");
                    var review=WaitButton("review-manual");
                    paused=true;Click(review);paused=false;Assert(s.Stage=="review","protected while paused");
                    Click(review);Click(review);
                    Step(25);Assert(s.Stage=="t2","manual T2");Predict(74);
                    for(int j=0;j<6;j++){Navigate(j);Step(36);Choose(j,Quiz[r.Unit()][j].Answer);}
                    Assert(s.Stage=="quiz"&&s.At==216&&r.ItemTime.All(t=>t==36),"manual quiz / real time");
                    SubmitQuiz();SubmitQuiz();
                    if(r.Shown>=0){
                        StartAfterRest(r);Step(42);Assert(!r.BriefDone&&s.Stage=="brief","protect ratings");
                        r.Ratings["brief1"]="6";r.Ratings["brief2"]="2";FinishSection();
                    }
                    string expected=n==2?"break":"complete";
                    Step(127);Save();Assert(s.Stage==expected,"manual rest");
                    var stale=WaitButton("old-rest");
                    RestoreRun(id);Click(stale);
                    Assert(s.Stage==expected&&s.At==127,"wait recovery and stale button");
                    var btn=WaitButton(n==1?"done-wide":n==2?"break-wide":n==4?"done-final":"done-third");
                    paused=true;Click(btn);paused=false;Assert(s.Stage==expected,"pause protected");
                    double elapsed=s.Elapsed;
                    Click(btn);Click(btn);
                    Assert(s.Elapsed==elapsed&&s.Stage==(n==4?"survey":"core"),"no synthetic wait or extra advance");
                    Assert(db.EventsFor(id).Count(e=>e[3]=="直接开始"||e[3]=="下一步")==2*n,"single advance per click");
                }
                var rows=db.RowsFor(id,"surveys");
                Assert(rows.Length==4&&rows.Single(z=>z["row_key"]=="brief2")["brief1"]=="6","saved ratings kept");
                Assert(db.RowsFor(id,"answers").Length==24&&db.RowsFor(id,"rounds").All(z=>z["A"]=="100"&&z["timeout"]=="0"&&z["review_s"]=="88.000"&&z["quiz_s"]=="216.000"),"scores and actual durations");
                Leave(false);
            }
        }
        Console.WriteLine("Manual steps / long speech / ratings / double click / pause / rest restore / survey OK");
    }
    void CheckKeyboard(){
        var operatorKey=(IntPtr)77;
        void KeyInput(int code,bool up=false,int device=77){
            PadKey(new NativeKey{Device=(IntPtr)device,VirtualKey=(ushort)code,Flags=(ushort)(up?1:0)},ModifierKeys.None);
        }
        using(var kdb=new LabStore(Path.Combine(root,"keyboard"))){
            db=kdb;
            Begin("pad",4,true,false);Accept(true,true);ProfileDone();StartRound();
            OnPlayer("boundary",90,90);Predict(51);
            Assert(ReadyToSend,"X waiting");
            pad=operatorKey;
            KeyInput(120,false,99);KeyInput(120,true,99);
            Assert(!r.Sent,"other keyboard");
            KeyInput(120);KeyInput(120,true);Assert(r.Sent,"bound F9");
            int CountMarks()=>kdb.EventsFor(s.Id).Count(row=>row.Contains("观察标记"));
            KeyInput(122);Assert(CountMarks()==1,"F11 must work immediately after F9");
            KeyInput(122);Assert(CountMarks()==1,"key auto-repeat");
            KeyInput(122,true);KeyInput(122);KeyInput(122,true);Assert(CountMarks()==2,"second distinct key press");
            Leave(false);
            Begin("formal",9,false,false);Accept(true,true);ProfileDone();StartRound();
            OnPlayer("boundary",90,90);Predict(51);pad=operatorKey;
            KeyInput(120);KeyInput(120,true);Assert(s.Auto&&!r.Sent,"formal F9 ignored");
            KeyInput(123);KeyInput(123,true);Assert(r.VideoJumps==0&&s.Stage=="example","no formal F12");
            PadRemoved((IntPtr)99);Assert(pad==operatorKey,"ignore unrelated disconnect");
            PadRemoved(operatorKey);KeyInput(122);Assert(pad==IntPtr.Zero&&CountMarks()==0,"disconnect");
            Leave(false);
            Begin("legacy",4,false,false);Accept(true,true);ProfileDone();StartRound();
            s.Auto=false;OnPlayer("boundary",90,90);Predict(55);
            Assert(s.Stage=="waitX","original manual snapshot");
            RestoreRun(s.Id);Assert(s.Auto&&r.Sent&&s.Stage=="example","resume old X");
            RestoreRun(s.Id);Assert(kdb.EventsFor(s.Id).Count(e=>e.Contains("发出邀请"))==1,"no duplicate on restore");
            Leave(false);
            Begin("legacySim",1,true,true);Accept(true,true);ProfileDone();StartRound();
            s.N=3;s.R=new LabRound{Code="CZ2",Pos=16.2};s.Stage="core";
            string savedId=s.Id;
            void Legacy(string stage,double at,double limit){
                s.Stage=stage;s.At=at;
                var old=serializer.Deserialize<Dictionary<string,object>>(serializer.Serialize(s));
                old.Remove("ManualSteps");old["Limit"]=limit;old["ShortTransitions"]=true;old["Overtime"]=true;
                db.Checkpoint(serializer.Serialize(old));RestoreRun(savedId);
            }
            Legacy("core",16,0);
            Assert(s.ManualSteps&&s.N==3&&r.Pos==16.2&&s.Auto&&s.Trial,"legacy P01 resume");
            s.N=2;Legacy("break",41,60);Step(105);
            Assert(s.Stage=="break"&&s.At==146,"legacy rest remains manual");
            s.N=1;r.BriefDone=true;Legacy("brief",7,10);Step(30);
            Assert(s.Stage=="complete"&&s.At==37,"saved legacy rating needs no resubmission");
            r.Shown=2;r.BriefDone=false;r.Ratings["brief1"]="4";Legacy("brief",25,30);Step(50);
            Assert(s.Stage=="brief"&&r.Ratings["brief1"]=="4","unfinished legacy rating retained");
            r.Answers[1]=2;Legacy("quiz",179,180);Step(9);
            Assert(s.Stage=="quiz"&&r.Answers[1]==2&&s.At==188,"legacy answers stay intact");
            Legacy("review",55,60);Step(20);Assert(s.Stage=="review"&&s.At==75,"legacy review remains manual");
            Leave(false);
            Console.WriteLine("Two keyboard IDs / manual rehearsal F9 / formal lockout / F11 / legacy recovery OK");
        }
    }
    void CheckDeletion(){
        var folder=Path.Combine(root,"delete");
        string keep,delete,other,dir;
        using(var sandbox=new LabStore(folder)){
            keep=sandbox.Create("DEMO",1,true);sandbox.Checkpoint("keep");sandbox.Finish("aborted");
            other=sandbox.Create("DEMO",1,true);sandbox.Checkpoint("resume");sandbox.Log(0,0,0,"saved","");
            delete=sandbox.Create("DEMO",1,false);
            foreach(var table in new[]{"participants","rounds","answers","surveys","notes","responses"})
                sandbox.Put(table,"1",Fields("check","QA"));
            sandbox.Log(1,0,0,"event","");sandbox.CodeRound(delete,1,"是","部分正确","否","否","QA");
            sandbox.Checkpoint("done");sandbox.Finish("finished");
            var backupCopy=sandbox.Backup();var csv=sandbox.Export(delete);
            dir=Path.Combine(folder,"recordings",delete);
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir,"2_BX3.wav"),new byte[0]);
            File.WriteAllBytes(Path.Combine(dir,"interview.wav"),new byte[0]);
            File.WriteAllBytes(Path.Combine(dir,"interview_02.wav"),new byte[0]);
            var otherDir=Directory.CreateDirectory(Path.Combine(folder,"recordings",other)).FullName;
            File.WriteAllBytes(Path.Combine(otherDir,"2_BX3.wav"),new byte[0]);
            var ui=LabUI.Frame(LabHistory.Build(sandbox,x=>{},()=>{},delete),1160,760);
            void Layout(){ui.Measure(new Size(1160,760));ui.Arrange(new Rect(0,0,1160,760));ui.UpdateLayout();}
            void Click(string label){
                Layout();
                var btn=Descendants<Button>(ui).SingleOrDefault(b=>b.Content as string==label);
                Assert(btn!=null&&btn.IsEnabled,"Missing history action "+label);
                btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,btn));Layout();
            }
            bool stale=false;
            try{sandbox.DeleteRun(delete,"active");}catch(InvalidOperationException){stale=true;}
            Assert(stale&&sandbox.List().Length==3&&File.Exists(Path.Combine(dir,"2_BX3.wav")),"reject stale selection");
            Click("删除此场");Snap(ui,"delete");
            Click("取消");Assert(sandbox.List().Length==3&&File.Exists(Path.Combine(dir,"2_BX3.wav")),"deletion cancel");
            Click("删除此场");Click("确认删除");
            Assert(!Directory.Exists(dir)&&File.Exists(Path.Combine(otherDir,"2_BX3.wav")),"recording scope");
            Assert(File.Exists(backupCopy)&&File.Exists(Path.Combine(csv,"runs.csv")),"exports retained");
            Assert(sandbox.List().Length==2&&sandbox.UsedPlans().Length==0,"release plan");
            foreach(var table in new[]{"participants","rounds","answers","surveys","notes","responses"})
                Assert(sandbox.RowsFor(delete,table).Length==0,"orphan "+table);
            Assert(sandbox.CodesFor(delete).Length==0&&sandbox.EventsFor(delete).Length==0,"orphan data");
            Assert(sandbox.Restore(other)=="resume","sibling remains");
            Click("删除此场");Click("确认删除");
            Assert(sandbox.List().Single().Id==keep,"delete unfinished");
            Click("删除此场");Click("确认删除");
            Assert(sandbox.List().Length==0&&Descendants<TextBlock>(ui).Any(t=>t.Text.Contains("还没有实验记录")),"delete last");
        }
        using(var reopened=new LabStore(folder)){
            Assert(reopened.List().Length==0,"restart deleted history");
            reopened.Create("DEMO",1,false);
        }
        Console.WriteLine("History / cancel / 3 statuses / cascade / WAV isolation / restart OK");
    }
    internal async Task Exercise(bool smoke){
        root=Path.GetFullPath("build/LabQA/"+Guid.NewGuid().ToString("N"));
        baseDir=Environment.CurrentDirectory;testing=true;
        LabMaterials.Validate();Assert(Missing().Length==0,"media");
        if(Environment.GetCommandLineArgs().Contains("--operator-only")){
            using(db=new LabStore(root)){testing=false;invisible=true;SetupWindows();timer.Stop();await CheckOperator();}
            return;
        }
        CheckGuideData();
        if(Environment.GetCommandLineArgs().Contains("--audio-only")){
            testing=false;invisible=true;SetupWindows();timer.Stop();CheckAudio();return;
        }
        CheckMaterialSet();
        CheckDirectStart();
        CheckDeletion();
        CheckKeyboard();
        CheckInterrupted();
        Console.WriteLine("Isolated QA directory "+root);
        using(db=new LabStore(root)){
            Snap(LabUI.Frame(Dashboard(),1160,760),"home");trial=false;Snap(LabUI.Frame(Dashboard(),1160,760),"formal");
            for(int p=1;p<=12;p++){
                Begin("S"+p.ToString("000"),p,false,false);string id=s.Id;Accept(true,true);ProfileDone();StartRound();
                for(int i=0;i<4;i++){
                    var c=LabMaterials.Plan[p-1][i];
                    Assert(r.Code==c&&s.Stage=="core",c);
                    Assert(!ReadyToSend&&!r.IsY("pause",95,95),"early trigger");
                    Step(90);OnPlayer("boundary",90,90);Assert(s.Stage=="t1","T1");
                    Step(15);Predict(new[]{85,90,80,80}[i]);
                    if(r.Timing()=='X')Assert(s.Auto&&r.Sent&&!ReadyToSend,"auto X");
                    Assert(s.Stage=="example","example");
                    if(r.Timing()=='Y'){
                        Assert(!r.IsY("pause",174.2,174.2)&&!r.IsY("pause",89,89)&&!r.IsY("play",95,95),"Y bounds");
                        if(p!=2){
                            OnPlayer("rewind",125,115);Assert(r.Sent&&!ReadyToSend,"auto Y");
                            if(p==1){
                                console=new Window();Board();Snap((FrameworkElement)console.Content,"board");
                            }
                            SendNow();Step(10);Assert(!r.IsY("pause",115,115),"Y once");
                            Assert(!ReadyToSend,"duplicate");
                        }
                    }
                    if(r.Sent&&!(p==4&&r.Timing()=='Y')){
                        OnBuddy("shown","");OnBuddy("expand","");
                        if(p==3)OnBuddy("skip","");
                        else if(p!=6){
                            if(p==5){OnBuddy("collapse","");OnBuddy("expand","");}
                            OnBuddy("press","");OnBuddy("voice","");Step(35);OnBuddy("release","voice");
                        }
                    }
                    Step(90);OnPlayer("ended",180,180);
                    if(r.Timing()=='Z'){
                        Assert(r.Sent&&!ReadyToSend&&s.Stage=="review","auto Z");OnBuddy("shown","");Step(5);OnBuddy("press","");Step(30);OnBuddy("release","voice");
                    }
                    Assert(s.Stage=="review","review");
                    if(p==1&&i==3)Assert(r.Watch==190&&r.Rewinds==1&&r.BudgetUsed==35,"P01 Y");
                    if(p==2&&r.Timing()=='Y')Assert(r.State()=="N"&&!r.Sent&&r.Eligible<0,"untriggered");
                    if(p==4&&r.Timing()=='Y')Assert(r.State()=="F","missed");
                    if(p==5&&r.Timing()=='Y')Assert(r.State()=="D","delayed");
                    if(p==6&&r.Timing()=='Y')Assert(r.State()=="I","no response");
                    Step(70);Assert(s.Stage=="review","wait for review click");CloseReview();
                    Assert(s.Stage=="t2","T2");Step(15);Predict(new[]{90,75,85,70}[i]);
                    for(int j=0;j<6;j++){
                        Navigate(j);Step(20);
                        var q=Quiz[r.Unit()][j];bool wrong=j==2||j==0&&(i==0||i==2);
                        Choose(j,wrong?(q.Answer+1)%q.Options.Length:q.Answer);
                        if(p==2&&i==3&&j==2){
                            int x=r.Answers[j];Save();RestoreRun(id);
                            Assert(r.Answers[j]==x&&s.Stage=="quiz"&&r.Index==2&&s.At==60,"recovery");
                        }
                    }
                    if(i==1&&p==3)r.Invalid=true;
                    Step(65);Assert(s.Stage=="quiz","no timed submission");SubmitQuiz();
                    if(p==1&&i==0)CheckResponsive();
                    if(r.Shown>=0){
                        Step(45);Assert(s.Stage=="brief"&&!r.BriefDone,"manual rating");
                        r.Ratings["brief1"]="6";r.Ratings["brief2"]="3";FinishSection();
                        if(p==1&&i==1){Step(3);Save();RestoreRun(id);Assert(r.BriefDone&&s.At==3,"restore submitted rating");}
                    }
                    Step(75);Assert(s.Stage==(i==1?"break":"complete"),"manual rest until click");
                    StartAfterRest(r);
                    if(i==1){
                        Assert(s.N==3&&s.Stage=="core","third lesson");
                    }
                }
                Assert(s.Stage=="survey","survey");
                var rounds=db.RowsFor(id,"rounds");Assert(rounds.Length==4&&db.RowsFor(id,"answers").Length==24,"rounds");
                var profile=db.RowsFor(id,"participants").Single(d=>d["row_key"]=="profile");
                Assert(profile["material_version"]==MaterialVersion && profile["quiz_version"]==QuizVersion && profile["prompt_version"]==PromptVersion,"material metadata");
                foreach(var row in rounds){
                    string code=row["code"];int u=code[0]-'A';
                    Assert(row["material_version"]==MaterialVersion && row["title"]==Titles[u] &&
                        row["prompt"]==(code[1]=='0'?"":LabMaterials.Prompts[u][code[2]-'1']),"stored title and prompt");
                }
                foreach(var row in db.RowsFor(id,"answers")){
                    var item=Quiz[row["code"][0]-'A'][int.Parse(row["item"])-1];
                    Assert(row["quiz_version"]==QuizVersion && row["text"]==item.Text && row["correct_answer"]==item.Options[item.Answer],"stored answer key");
                }
                Assert(s.Auto&&db.EventsFor(id).Count(e=>e.Contains("发出邀请"))==(p==2?2:3),"one send per eligible round");
                Assert(rounds.All(d=>d["event_s"]==d["sent_s"]),"send on event");
                Assert(rounds.Where(d=>d["status"]=="F").All(d=>d["fault"].Contains("未检测到")),"missing display flagged");
                if(p==1){
                    Assert(string.Join(",",rounds.Select(d=>d["abs_error"]))=="20,5,15,10","abs");
                    Assert(string.Join(",",rounds.Select(d=>d["bias"]))=="20,-5,15,-10","bias");
                    Assert(string.Join(",",rounds.Select(d=>d["adjustment"]))=="5,-15,5,-10","adjustments");
                    Console.WriteLine("P01 "+string.Join("/",rounds.Select(z=>z["A"]))+" D=10");
                }
                if(p==3)Assert(rounds[1]["A"]=="NA","fault");
                Assert(rounds.Where(z=>z["shown"]=="0").All(z=>z["first_press_latency_s"]=="NA"&&z["first_voice_latency_s"]=="NA"),"missing onset");
                Assert(rounds.Where(z=>z["tail_talk_s"]=="0.000").All(z=>z["tail_before_talk_s"]=="NA"),"no tail response cannot imply zero waiting time");
                Assert(profile["timing_mode"]=="self_paced"&&rounds.All(z=>z["tail_budget_s"]=="NA"&&z["planned_budget_s"]=="NA"&&z["timeout"]=="0"&&z["quiz_s"]=="185.000"),"manual timing metadata");
                if(p==1){
                    Note("模拟访谈，第一行\n第二行");
                    db.CodeRound(id,2,"是","部分正确","是","是","核对");
                }
                for(int j=1;j<=8;j++)s.Overall["survey"+j]="NA";
                EndSurvey();Leave(true);Assert(db.List()[0].Status=="finished","finished");
                if(p==1){
                    string dir=db.Export(id);Assert(Directory.GetFiles(dir,"*.csv").Length==9,"export");
                    Snap(LabUI.Frame(LabHistory.Build(db,x=>{},()=>{},id),1160,760),"history");
                }
            }
            Assert(db.UsedPlans().Length==12,"balance"); Console.WriteLine("12 plans / 48 rounds / 288 answer records verified");
            var combined=db.ExportCohort();
            Assert(File.ReadAllLines(Path.Combine(combined,"rounds.csv")).Length==49,"combined");
            Assert(File.ReadAllLines(Path.Combine(combined,"answers.csv")).Length==289,"export answers");
            var backup=db.Backup(); Assert(new FileInfo(backup).Length>0,"db backup");
            if(smoke)await Smoke();
        }
    }
    void PlayerPreview(Window page,string name){
        page.UpdateLayout();floatWin.UpdateLayout();
        var work=page==home?Rect.Union(this.work,side):this.work;
        var bmp=new RenderTargetBitmap((int)work.Width,(int)work.Height,96,96,PixelFormats.Pbgra32);
        var surface=new DrawingVisual();
        using(var d=surface.RenderOpen()){
            d.DrawRectangle(new LinearGradientBrush(Ink.C("F4F3F9"),Ink.C("E6E8F1"),65),null,new Rect(0,0,work.Width,work.Height));
            foreach(Window w in new[]{page,floatWin,menu}.Where(v=>v.IsVisible)){
                if(w==menu)Console.WriteLine("Menu position {0}, {1}, width {2}, height {3}",w.Left-work.X,w.Top-work.Y,w.Width,w.Height);
                var p=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);
                p.Render(w);d.DrawImage(p,new Rect(w.Left-work.X,w.Top-work.Y,w.Width,w.Height));
            }
        }
        bmp.Render(surface);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("build/Lab-"+name+".png"))png.Save(f);
    }
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtrW(IntPtr h, int index);
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr h,uint msg, IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Desktop.WinRect b);
    static Rect FrameBounds(Window w)=>new Rect(w.Left,w.Top,w.Width,w.Height);
    static void AssertSameFrame(Window w,Rect wanted,string name){
        var b=FrameBounds(w);
        Assert((wanted.Location-b.Location).Length<2&&Math.Abs(wanted.Height-b.Height)<2&&Math.Abs(wanted.Width-b.Width)<2,name+" "+wanted+" / "+b);
    }
    static Rect MoveAndResize(Window w){
        Assert(w.IsVisible&&w.ResizeMode==ResizeMode.CanResize&&!w.Topmost,"standard resizable window "+w.Title);
        var hwnd=new WindowInteropHelper(w).Handle;
        long style=GetWindowLongPtrW(hwnd,-16).ToInt64();
        Assert((style&0xcf0000)==0xcf0000,"caption / system menu / thick frame / min and max buttons "+w.Title);
        Assert(GetWindowRect(hwnd,out var box),"native bounds");
        int Hit(int x,int y)=>SendMessageW(hwnd,0x84,IntPtr.Zero,new IntPtr(unchecked((y<<16)|(x&65535)))).ToInt32();
        bool caption=false,edge=false;
        for(int j=1;j<=68;j++){
            caption|=Hit((box.Left+box.Right)/2,box.Top+j)==2;
            edge|=Hit(box.Left+j,(box.Top+box.Bottom)/2)==10;
        }
        Assert(caption&&edge,"native caption drag / left resize hit area "+w.Title+" "+caption+" "+edge);
        var changed=new Rect(w.Left+24,w.Top+18,Math.Max(w.MinWidth,w.Width-72),Math.Max(w.MinHeight,w.Height-46));
        w.Left=changed.X;w.Top=changed.Y;w.Width=changed.Width;w.Height=changed.Height;w.UpdateLayout();
        AssertSameFrame(w,changed,"free window movement");
        Console.WriteLine("Frame, native drag and resize OK: "+w.Title);
        return FrameBounds(w);
    }
    async Task CheckOperator(){
        var previous=db;
        void Chord(){Assert(HandlePanelKey(Key.E,ModifierKeys.Shift,false),"Shift+E handled");}
        void Click(Button button){
            Assert(button.IsEnabled,"enabled "+button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
        }
        using(var sandbox=new LabStore(Path.Combine(root,"operator"))){
            db=sandbox;
            var other=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(x=>!x.Primary);
            if(other!=null){
                preferred=null;
                Begin("Dual",1,false,false);
                Assert(dual&&console.IsVisible&&!inlinePanel&&sheet.IsVisible,"secondary auto dashboard");
                Assert(Area(System.Windows.Forms.Screen.PrimaryScreen).Contains(FrameBounds(console))&&
                    Area(other).Contains(FrameBounds(sheet))&&Area(other).Contains(buddy.Anchor),"primary for operator, extended for study and buddy");
                Console.WriteLine("Verified "+Selection().Label);
                Console.WriteLine("screen bounds: study {0}, operator {1}, intersection {2}, console {3}",work,side,Rect.Intersect(work,side),FrameBounds(console));
                Assert(!work.IntersectsWith(FrameBounds(console))&&side.Contains(FrameBounds(console)),"secondary placement");
                Assert(side.Contains(FrameBounds(console))&&work.Contains(FrameBounds(player))&&work.Contains(FrameBounds(sheet)),"player and task routes");
                void DragTo(Rect area){
                    var start=buddy.ToDesktop(buddy.Head);
                    var dest=new Point(area.Left+area.Width*.57,area.Top+area.Height*.55);
                    buddy.BeginPointer(ActionId.Move,buddy.Head,start,1);
                    for(int i=1;i<=16;i++)buddy.TrackPointer(start+(dest-start)*(i/16d));
                    buddy.EndPointer(dest);
                    Assert(buddy.CurrentArea==area&&area.Contains(buddy.Anchor),"cross-monitor drop");
                    buddy.ToggleMenu();
                    Assert(menu.IsVisible&&area.Contains(FrameBounds(menu)),"menu follows buddy");
                    buddy.CloseMenu();
                }
                DragTo(side);var mark=buddy.Anchor;
                Accept(true,true);Assert(buddy.Anchor==mark&&work.Contains(FrameBounds(sheet)),"stay after transition");
                DragTo(work);
                Console.WriteLine("Cross-display drag / release / menu / page transition OK");
                var layout=MoveAndResize(console);
                Chord();Assert(!console.IsVisible&&dual&&!paused,"secondary hidden");
                Chord();Assert(console.IsVisible&&dual&&!inlinePanel&&!paused,"secondary shown");
                AssertSameFrame(console,layout,"secondary remembers manual placement");
                console.WindowState=WindowState.Minimized;Assert(!PanelVisible&&!paused,"controller minimize does not pause");
                Chord();Assert(PanelVisible&&dual&&!paused,"restore secondary via shortcut");
                AssertSameFrame(console,layout,"secondary after restore");
                string resumeId=s.Id;var study=work;var desk=side;
                QuitStudy(true);
                RestoreRun(resumeId);
                Assert(s.Stage=="profile"&&dual&&desk.Contains(FrameBounds(console))&&study.Contains(FrameBounds(sheet))
                    &&study.Contains(buddy.Anchor),"restore dual study and operator screens");
                Leave(false,true);
                preferred=DisplayPlans().First(x=>Area(x.Study)==desk&&Area(x.Desk)==study).Key;
                Begin("Reverse",2,false,false);
                Assert(dual&&study.Contains(FrameBounds(console))&&desk.Contains(FrameBounds(sheet))&&desk.Contains(buddy.Anchor),
                    "manual screen reversal");
                Leave(false,true);
                Console.WriteLine("Default / recovery / reverse screens OK (offscreen)");
            }
            preferred="single";
            foreach(int p in new[]{1,3,9,12,5,11}){
                Begin("Admin"+p,p,false,false);
                Assert(!SingleDemo&&!console.IsVisible,"formal starts hidden");
                Assert(!HandlePanelKey(Key.E,ModifierKeys.None,false),"typing E");
                Chord();Assert(console.IsVisible&&inlinePanel&&!paused&&!forward.IsEnabled,"one-key formal entry");
                HandlePanelKey(Key.E,ModifierKeys.Shift,true);Assert(console.IsVisible,"repeat suppressed");Chord();
                Accept(true,true);ProfileDone();StartRound();
                ((MediaElement)typeof(LabPlayer).GetField("media",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(player)).IsMuted=true;
                await Until(()=>player.Playing,"operator movie");
                int unit=r.Unit();
                string Wav()=> (string)typeof(LabBuddy).GetField("wavPath",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(buddy);
                if(CanExplain)Assert(s.Record&&Wav()!=null&&Path.GetDirectoryName(Wav())==Path.Combine(root,"operator","recordings",s.Id),"opt-in path");
                else Assert(s.Record&&Wav()==null,"no WAV in control");
                AdminVideo(VideoStep.Skip);Assert(r.VideoJumps==0,"hidden controls");
                Chord();
                if(unit==0){
                    Snap((FrameworkElement)console.Content,"operator");
                    pad=(IntPtr)77;
                    PadKey(new NativeKey{Device=(IntPtr)78,VirtualKey=121},ModifierKeys.None);
                    Assert(!paused,"participant F10 ignored");
                    var toggle=new NativeKey{Device=pad,VirtualKey=121};
                    PadKey(toggle,ModifierKeys.None);PadKey(toggle,ModifierKeys.None);
                    Assert(paused&&!player.Playing,"operator F10 hold");
                    toggle.Flags=1;PadKey(toggle,ModifierKeys.None);
                    toggle.Flags=0;PadKey(toggle,ModifierKeys.None);
                    Assert(!paused&&player.Playing,"operator F10 resumes");
                    toggle.Flags=1;PadKey(toggle,ModifierKeys.None);pad=IntPtr.Zero;
                }
                double start=player.Position;
                Click(forward);Assert(Math.Abs(player.Position-start-15)<.4,"15s seek");
                await Task.Delay(220);
                Assert(player.Position>start+14.8&&player.Position<start+17,"seek persisted");
                if(unit==1){PauseRun("主试暂停");Click(forward);Assert(paused&&!player.Playing,"seek remains paused");}
                bool skipCore=unit==0||unit==1||unit==4;
                Click(skipCore?skipVideo:early);
                Assert(s.Stage=="t1"&&!console.IsVisible&&r.VideoSkipped==skipCore,"keep T1");
                if(unit==1){Assert(paused,"pause preserved");Chord();Click(rest);Chord();}
                if(unit==0){
                    string saved=s.Id;QuitStudy(true);RestoreRun(saved);
                    Assert(s.Stage=="t1"&&r.VideoSkipped,"skip persisted through restore");
                }
                Predict(84);
                Assert(s.Auto&&send.Visibility==Visibility.Collapsed&&!ReadyToSend,"automatic monitoring");
                if(r.Timing()=='X')Assert(r.Sent&&s.Stage=="review","automatic X after skip");
                if(!skipCore){
                    Assert(s.Stage=="example"&&player.Playing,"second segment");
                    Chord();Click(forward);
                    Assert(r.Pos>=104.9&&r.Eligible<0,"no synthetic learner Y");
                    Click(skipVideo);
                }
                if(r.Timing()=='Z')Assert(r.Sent&&s.Stage=="review","automatic Z on skip");
                if(r.Timing()=='Z'||r.Timing()=='X')await Until(()=>r.Shown>=0,"formal invite display");
                else Assert(!r.Sent,"no invitation from operator control");
                Assert(s.Stage=="review"&&r.VideoSkipped&&!player.Playing,"all remaining video skipped");
                Assert(r.Pauses==0&&r.Rewinds==0&&r.Replay==0,"separate learner events");
                Step(90);Assert(s.Stage=="review","no review timeout");CloseReview();
                Assert(s.Stage=="t2","T2 preserved");Predict(71);Assert(s.Stage=="quiz","quiz preserved");
                var row=db.RowsFor(s.Id,"rounds").Single();
                Assert(row["operator_video_skip"]=="1"&&int.Parse(row["operator_video_jumps"])>=2,"record admin controls");
                Assert(db.EventsFor(s.Id).Any(a=>a.Contains("实验员跳过视频")),"skip event");
                if(unit==0){
                    Chord();FaultDialog();
                    Assert(PanelVisible&&hostDialog.Visibility==Visibility.Visible,"fault open");
                    Step(190);Assert(s.Stage=="quiz","no quiz timeout");SubmitQuiz();
                    Assert((s.Stage=="brief"||s.Stage=="complete")&&hostDialog.Visibility==Visibility.Collapsed,"fault controls must not cross the stage boundary");
                }
                Console.WriteLine("Shift+E / FF / skip / T1 T2 OK: "+Titles[unit]);Leave(false,true);
            }
        }
        db=previous;
    }
    void CheckAudio(){
        // Feed a pre-existing local narration through the PCM buffer. No live
        // microphone, system playback, or participant database in this test.
        string source=Path.GetFullPath("build/SixNarrated/Avoice.wav");
        if(!File.Exists(source)){Console.WriteLine("Local audio fixture absent, skipping PCM test");return;}
        var prior=db;var factory=openInterviewInput;
        var flag=BindingFlags.NonPublic|BindingFlags.Instance;
        var pcmField=typeof(Voice).GetField("pcm",flag);
        byte[] clip=new byte[96000];
        using(var input=File.OpenRead(source)){
            input.Position=44+2*96000;
            Assert(input.Read(clip,0,clip.Length)==clip.Length&&clip.Any(v=>v!=0),"narration fixture");
        }
        void Feed(Voice input){
            var m=(MemoryStream)pcmField.GetValue(input);
            m.Position=m.Length;m.Write(clip,0,clip.Length);input.Meter.Feed(.09,1);
        }
        Voice Recorded(){
            var v=new Voice(true);
            typeof(Voice).GetField("rate",flag).SetValue(v,48000);
            Feed(v);return v;
        }
        void Inspect(string path,int parts){
            byte[] bytes=File.ReadAllBytes(path);
            Assert(bytes.Length==parts*clip.Length+44&&BitConverter.ToInt32(bytes,4)==bytes.Length-8&&
                BitConverter.ToInt32(bytes,40)==bytes.Length-44&&BitConverter.ToInt32(bytes,24)==48000,"WAV header");
            for(int j=0;j<parts;j++)Assert(bytes.Skip(44+j*clip.Length).Take(clip.Length).SequenceEqual(clip),"PCM fidelity");
        }
        using(var isolated=new LabStore(Path.Combine(root,"audio"))){
            db=isolated;preferred="single";int opens=0;
            openInterviewInput=()=>{opens++;return Recorded();};
            foreach(bool trial in new[]{true,false})
            foreach(int mode in new[]{0,1,2,3,5}){
                Begin(trial&&mode==0?"P01-MIC":"Audio"+mode,trial?1:mode+1,trial,true);
                var id=s.Id;string dir=db.RecordingFolder(id);
                var consent=(FrameworkElement)sheet.Content;
                Snap(consent,trial?"consent-trial":"consent",1068,728);
                var boxes=Descendants<CheckBox>(consent).ToArray();
                Assert(boxes.Length==3&&boxes.All(c=>c.IsChecked!=true),"required unchecked consents");
                Assert(boxes.All(b=>b.IsEnabled&&b.Visibility==Visibility.Visible),"trial controls available");
                var next=Descendants<Button>(consent).Single(x=>x.Content as string=="同意并继续");
                int initial=opens;
                Accept(false,true);Accept(true,false);Accept(false,false);
                foreach(int mask in new[]{0,1,2,3,4,5,6,7,6,7,5,7,3,7}){
                    for(int b=0;b<3;b++)boxes[b].IsChecked=(mask&(1<<b))!=0;
                    Assert(next.IsEnabled==(mask==7),"all three required "+mask);
                    if(mask!=7)next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(s.Stage=="consent"&&!s.Accepted&&!s.Record&&!s.InterviewConsent&&opens==initial&&!Directory.Exists(dir),"no consent bypass");
                }
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(s.Stage=="profile"&&s.Accepted&&s.Record&&s.InterviewConsent,"both required");
                Assert(s.Trial==trial&&s.Auto,"preserve allocation");
                if(trial)Assert(db.UsedPlans().Length==0,"recorded rehearsals do not reserve P01");
                Assert(CanInterviewDrill==trial,"shortcut only on P01 rehearsal");
                if(trial&&mode==1){
                    s.N=1;s.Stage="core";s.R=new LabRound{Code="A0",Pos=18};Save();
                    QuitStudy(true);RestoreRun(id,true);
                    Assert(s.InterviewDrill&&s.Stage=="interview"&&s.N==1&&interviewInput!=null&&PanelVisible,"P01 resume directly to interview");
                    ConfirmEnd();Assert(RecordingProblem()=="","recorded drill");Leave(true);
                    Inspect(Path.Combine(dir,"interview.wav"),1);
                    Console.WriteLine("PASS direct resume from first video");continue;
                }
                if(trial&&mode==3){
                    if(!PanelVisible)TogglePanel();Refresh();
                    Assert(early.IsEnabled&&early.Content as string=="直达访谈","shortcut button");
                    early.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(s.InterviewDrill&&s.Stage=="interview"&&s.N==0&&interviewInput!=null&&GuidePages[1].RoundKey=="2","drill started");
                    GoGuide(2);guideNote.Text="收音试跑";SaveInterviewDraft();
                    QuitStudy(true);RestoreRun(id);
                    if(!PanelVisible)TogglePanel();Refresh();
                    Assert(s.InterviewDrill&&s.GuideIndex==2&&interviewInput!=null,"restore drill");
                    ConfirmEnd();Assert(RecordingProblem()=="","drill WAV");Leave(true);
                    Inspect(Path.Combine(dir,"interview.wav"),1);Inspect(Path.Combine(dir,"interview_02.wav"),1);
                    foreach(var table in new[]{"rounds","responses","answers","surveys"})Assert(db.RowsFor(id,table).Length==0,"no synthetic "+table);
                    Assert(db.RowsFor(id,"notes").Single()["interview_drill"]=="1","drill tag");
                    Console.WriteLine("PASS P01 direct rehearsal / consent / isolated notes / real recording path / resume");continue;
                }
                ProfileDone();Assert(!Directory.Exists(dir)&&typeof(LabBuddy).GetField("wavPath",flag).GetValue(buddy)==null,"practice has no files");
                ResetBuddy();s.N=2;s.R=new LabRound{Code="BX3"};Enter("review");
                var name=(string)typeof(LabBuddy).GetField("wavPath",flag).GetValue(buddy);
                Assert((name!=null)==s.Record,"speech only when authorised");
                if(s.Record){
                    OnBuddy("press","");
                    typeof(LabBuddy).GetField("mic",flag).SetValue(buddy,Recorded());
                    buddy.StopTalk();SaveBehaviors();Inspect(Path.Combine(dir,"2_BX3.wav"),1);
                    Assert(db.RowsFor(id,"responses").Single()["wav_1"]=="2_BX3.wav","answer manifest");
                }
                if(mode==0&&trial){
                    for(int n=1;n<=4;n++){
                        string code=Plan[0][n-1];
                        var current=new LabRound{Code=code};
                        db.Put("rounds",n.ToString(),Fields("round",n,"code",code,"prompt",current.Invitation(),
                            "shown",n>1,"trigger",n==4?"首次主动回看":"","status",n==1?"C0":n==3?"D":"R",
                            "T1",new[]{85,90,80,80}[n-1],"T2",new[]{90,75,85,70}[n-1]));
                    }
                }
                s.N=4;Enter("survey");Assert(interviewInput==null,"no audio during survey");
                int before=opens;
                if(mode==5)openInterviewInput=()=>null;
                EndSurvey();
                if(mode==5){
                    Assert(interviewInput==null&&interviewWarning.Contains("麦克风")&&recordingNotice.Text.Contains("异常"),"mic failure");
                    ConfirmEnd();
                    Assert(Active&&paused&&RecordingProblem()!=""&&hostDialog.Visibility==Visibility.Visible,"block missing interview");
                    openInterviewInput=()=>{opens++;return Recorded();};Resume();
                    Assert(interviewInput!=null,"retry audio on resume");
                    ConfirmEnd();Assert(RecordingProblem()=="","successful retry");Leave(true);continue;
                }
                Assert(interviewInput!=null&&opens==before+1,"automatic interview");
                Assert(recordingNotice.Text.Contains("录音中"),"visible recording notice");
                Snap((FrameworkElement)sheet.Content,"interview",1068,728);
                bool guideTest=trial&&mode==0;
                if(guideTest){
                    if(!PanelVisible)TogglePanel();Refresh();
                    void ClickGuide(string name){
                        interviewTools.UpdateLayout();
                        Descendants<Button>(interviewTools).Single(b=>(string)b.Content==name&&b.IsVisible&&b.IsEnabled)
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    void Preview(string name){Snap((FrameworkElement)console.Content,"guide-"+name);}
                    Preview("open");
                    Assert(!Descendants<TextBlock>(sheet).Any(t=>t.Text.Contains("主试提示"))&&guidePrev.IsEnabled==false,"operator only");
                    ClickGuide("开始提问  →");Step(10);Refresh();
                    Assert(s.GuideIndex==1&&guideClock.Text.Contains("00:10"),"elapsed interview step time");
                    Preview("adjustment");ClickGuide("＋  展开可选追问");Preview("probes");
                    guideNote.Text="访谈估分";ClickGuide("标记时间点");ClickGuide("下一题  →");Preview("question");
                    var saved=db.RowsFor(id,"notes").Single(d=>d["text"]=="访谈估分");
                    Assert(saved["guide_step"]=="2"&&saved["guide_rounds"]=="2"&&saved["audio_file"]=="interview.wav","guide note saved");
                    Assert(s.Draft==""&&guideNote.Text=="","clean new page");
                    ClickGuide("跳过本题");Preview("timing");ClickGuide("上一题");ClickGuide("下一题  →");
                    Step(56);Refresh();Assert(s.GuideIndex==3&&guideClock.Text.Contains("已用"),"guide does not auto advance");
                    guideNote.Text="跨片段草稿";
                    DismissPanel();TogglePanel();
                    Assert(guideNote.Text=="跨片段草稿"&&s.GuideIndex==3,"reopen panel");
                }
                Feed(interviewInput);lastFlush=Now-2;Tick();Assert(interviewInput.BufferedBytes==0,"periodic flush");
                PauseRun("主试暂停");Assert(interviewInput==null,"pause releases microphone");
                if(guideTest){
                    var seconds=s.GuideTime[3];Step(5);GoGuide(0);
                    Assert(seconds==s.GuideTime[3]&&s.GuideIndex==3,"pause freezes guide");
                }
                Inspect(Path.Combine(dir,"interview.wav"),2);
                Resume();Assert(interviewInput!=null,"resume starts new take");
                if(mode==2){
                    StopByParticipant();
                    Assert(interviewInput==null&&!Active&&db.List().Single(x=>x.Id==id).Status=="aborted","stop and withdraw");
                    continue;
                }else{
                    QuitStudy(true);RestoreRun(id);Assert(interviewInput!=null,"new take after restore");
                    if(!PanelVisible)TogglePanel();Refresh();Snap((FrameworkElement)console.Content,"interview-board");
                    if(guideTest){
                        Assert(s.GuideIndex==3&&guideNote.Text=="跨片段草稿"&&s.GuideTime[3]>=56,"restore page, time and draft");
                        SaveInterviewDraft();GoGuide(4);guideNote.Text="补问";
                        Snap((FrameworkElement)console.Content,"guide-control");
                    }
                    ConfirmEnd();Assert(interviewInput==null,"recording off before debrief");
                    if(guideTest){
                        Snap((FrameworkElement)console.Content,"guide-end");
                        var saved=db.RowsFor(id,"notes");
                        Assert(saved.Single(d=>d["text"]=="跨片段草稿")["audio_file"]=="interview.wav"&&
                            saved.Single(d=>d["text"]=="补问")["audio_file"]=="interview_03.wav","correct segment");
                        Assert(db.EventsFor(id).Any(row=>row.Contains("跳过访谈页"))&&db.EventsFor(id).Any(row=>row.Contains("访谈标记")),"skip and marker");
                        Assert(File.ReadAllText(Path.Combine(db.Export(id),"notes.csv")).Contains("audio_s"),"note CSV");
                        Console.WriteLine("Operator guide / controls / notes / audio offsets / restoration / debrief OK");
                    }
                    Inspect(Path.Combine(dir,"interview_03.wav"),1);
                    Assert(RecordingProblem()=="","complete audio");
                    if(mode==1){
                        var answer=Path.Combine(dir,"2_BX3.wav");
                        File.Move(answer,answer+".test");
                        Leave(true);
                        Assert(Active&&RecordingProblem()!="","block missing answer");
                        File.Move(answer+".test",answer);
                    }
                }
                Leave(true);Inspect(Path.Combine(dir,"interview_02.wav"),1);
                Assert(db.RowsFor(id,"participants").Single()["interview_02_wav"]=="interview_02.wav","interview manifest");
                Assert(File.ReadAllText(Path.Combine(db.Export(id),"participants.csv")).Contains("interview_02.wav"),"interview CSV");
                Console.WriteLine("WAV verified "+(trial?"trial ":"formal ")+dir);
            }
            var formal=File.ReadAllText(Path.Combine(db.ExportCohort(),"runs.csv"));
            Assert(db.List().Where(x=>x.Rehearsal).Count()==5&&db.List().Where(x=>x.Rehearsal).All(x=>!formal.Contains(x.Id)),
                "recorded rehearsals excluded from formal export");
        }
        db=prior;openInterviewInput=factory;
        Console.WriteLine("PASS audio / mandatory consent / trial / stop / resume / failure / byte-exact PCM");
    }

    async Task Smoke(){
        openInterviewInput=()=>null;
        testing=false;invisible=true;SetupWindows();timer.Stop();
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        void Mute(){((MediaElement)typeof(LabPlayer).GetField("media",flags).GetValue(player)).IsMuted=true;}
        void Fire(string method,params object[] a){typeof(LabPlayer).GetMethod(method,flags).Invoke(player,a);}
        void Park(Window w){w.ShowActivated=false;w.Left=work.Left;w.Top=work.Top;w.Topmost=false;}
        Park(home);Park(player);Park(sheet);Park(console);Park(floatWin);
        // Exercise window lifecycle without placing any test surfaces on the actual desktop.
        demoPlan=1;trial=true;
        PlaceDesk();ResetLocation();Home();home.Show();ShowBuddy();await Task.Delay(550);
        Assert(side.Contains(FrameBounds(home))&&work.Contains(buddy.Anchor),"dashboard and buddy on their assigned displays");
        Assert(home.IsVisible&&floatWin.IsVisible&&buddy.Passive,"panel and desktop pet");
        PlayerPreview(home,"launch");
        var pt=buddy.Head;var initial=buddy.Anchor;var cursor=buddy.ToDesktop(pt);
        Assert(buddy.At(pt)==ActionId.Move,"head");
        buddy.BeginPointer(ActionId.Move,pt,cursor,1);
        for(int j=1;j<=15;j++){buddy.TrackPointer(cursor+new Vector(-j*18,-j*10));await Task.Delay(17);}
        Assert(buddy.Moving,"body grabbed");buddy.EndPointer(cursor+new Vector(-270,-150));
        Assert(!buddy.Moving&&!buddy.MenuOpen&&(buddy.Anchor-initial).Length>30,"drag persisted without opening menu");
        await Task.Delay(550);
        Point FindHit(ActionId id){
            for(int y=90;y<562;y+=3)for(int x=160;x<826;x+=3)if(buddy.At(new Point(x,y))==id)return new Point(x,y);
            throw new Exception("not hittable "+id);
        }
        var p=FindHit(ActionId.ArmL);
        buddy.BeginPointer(ActionId.ArmL,p,cursor,1);buddy.TrackPointer(cursor+new Vector(16,-29));
        Assert(buddy.Moving,"limb grab");buddy.EndPointer(cursor+new Vector(16,-29));
        Assert(!buddy.MenuOpen&&!buddy.Moving,"limb release");
        ResetLocation();await Task.Delay(440);
        buddy.BeginPointer(ActionId.Move,buddy.Head,cursor,1);buddy.EndPointer(cursor);await Task.Delay(970);
        Assert(buddy.MenuOpen,"tap opens");
        PlayerPreview(home,"menu");
        Assert(menu.IsVisible&&menu.Left>=work.Left-1&&menu.Top>=work.Top-1&&menu.Left+menu.Width<=work.Right+1&&menu.Top+menu.Height<=work.Bottom+1,"startup quick panel");
        buddy.ToggleMenu();Assert(!menu.IsVisible,"collapse shortcuts");
        Console.WriteLine("Startup / body drag / limb / task menu OK");
        var deskPos=MoveAndResize(home);Home();AssertSameFrame(home,deskPos,"home keeps bounds");
        preferred="single";Begin("Trial",1,true,true);
        var formPos=MoveAndResize(sheet);
        Rect moviePos=Rect.Empty;
        Assert(!home.IsVisible&&floatWin.IsVisible&&buddy.Passive,"consent visible");
        TogglePanel();Assert(console.IsVisible&&inlinePanel&&!paused,"live demo operator console");
        var panelPos=MoveAndResize(console);
        TogglePanel();Assert(!console.IsVisible&&!paused,"close console");
        TogglePanel();AssertSameFrame(console,panelPos,"single panel after reopening");
        console.Close();await Until(()=>!console.IsVisible,"hide console by title bar");Assert(!paused&&Active,"console close did not end run");
        MinimizeStudy();Assert(sheet.WindowState==WindowState.Minimized&&paused&&floatWin.IsVisible,"minimize sheet");
        FocusStudy();Assert(sheet.WindowState==WindowState.Normal&&paused,"restore sheet");Resume();
        sheet.Close();await Until(()=>exitScreen&&paused,"window close confirmation");Assert(exitScreen&&paused,"close prompt");Snap((FrameworkElement)sheet.Content,"exit",1068,728);
        PausePage(pauseReason);Resume();Assert(!paused&&s.Stage=="consent","back from exit");
        Accept(true,true);Assert(s.Record&&s.InterviewConsent,"trial requires both");ProfileDone();await Task.Delay(1050);Assert(buddy.HasInvite,"practice bubble");
        StartRound();Mute();await Until(()=>player.Playing,"lesson launch");
        for(int i=0;i<4;i++){
            if(i!=0){Mute();await Until(()=>player.Playing,"video open");}
            Assert(floatWin.IsVisible&&buddy.Passive==(i==0),"visibility");
            if(i==0){
                moviePos=MoveAndResize(player);
                var at=buddy.Anchor;buddy.MoveTo(at+new Vector(-48,-10));var mark=buddy.Anchor;
                var before=s.Elapsed;MinimizeStudy();
                Assert(paused&&!player.Playing&&sheet.WindowState==WindowState.Minimized&&floatWin.IsVisible,"minimize video");
                Step(3);Assert(s.Elapsed==before&&r.Pauses==0&&r.Eligible<0,"minimize not a Y pause");
                FocusStudy();Snap((FrameworkElement)sheet.Content,"paused",1068,728);
                BackToStudy();
                Assert(!paused&&player.Playing&&buddy.Anchor==mark,"resume and keep dragged position");
                buddy.MoveTo(at);buddy.ToggleMenu();await Task.Delay(200);Assert(menu.IsVisible,"in-lesson menu");PlayerPreview(player,"quick");buddy.CloseMenu();TogglePanel();Assert(inlinePanel&&player.Playing,"live console over video");
                Snap((FrameworkElement)console.Content,"trial");TogglePanel();
                player.WindowState=WindowState.Minimized;await Until(()=>paused&&!player.Playing,"taskbar minimize");
                BackToStudy();Assert(player.Playing&&player.WindowState==WindowState.Normal,"taskbar restore");
                AssertSameFrame(player,moviePos,"player taskbar restore");
            }
            bool full=i==0&&Environment.GetCommandLineArgs().Contains("--full");
            if(full){var t=Stopwatch.StartNew();await Until(()=>s.Stage=="t1","uncut T1",100000);Console.WriteLine("Actual first segment "+t.Elapsed.TotalSeconds);Assert(Math.Abs(t.Elapsed.TotalSeconds-90)<1.2,"duration before T1");}
            if(!full)Fast();await Until(()=>s.Stage=="t1","T1 boundary");
            if(i==0){Snap((FrameworkElement)sheet.Content,"prediction",1068,728);PauseRun("test pause");TogglePanel();Assert(inlinePanel&&paused,"paused demo panel");TogglePanel();Resume();}
            AssertSameFrame(sheet,formPos,"T1 retains window bounds");
            Predict(83);
            if(i==1)Assert(r.Sent&&!ReadyToSend,"auto X");
            AssertSameFrame(player,moviePos,"video after T1");
            Assert(player.Playing,"example plays");await Task.Delay(180);
            if(i==3){
                Fire("UserToggle");Assert(r.Sent&&!ReadyToSend&&!player.Playing,"auto Y from manual pause");await Until(()=>r.Shown>=0,"Y shown");
                OnBuddy("press","");Step(3);OnBuddy("release","voice");Assert(!player.Playing,"stay paused");
                Fire("UserToggle");Assert(player.Playing,"manual continue");
            }
            if(i==1){
                await Task.Delay(930);Assert(r.Shown>=0,"visible X");PlayerPreview(player,"player");
                OnBuddy("press","");Assert(!player.Playing,"talk pause");Step(35);OnBuddy("release","voice");Assert(player.Playing,"resume after talk");
                PauseRun("demo pause");Assert(!player.Playing,"paused");Resume();Assert(player.Playing,"resumed");
            }
            if(full){var t=Stopwatch.StartNew();await Until(()=>s.Stage=="review","uncut end",100000);Console.WriteLine("Actual second segment "+t.Elapsed.TotalSeconds);Assert(Math.Abs(t.Elapsed.TotalSeconds-90)<1.3,"duration after T1");}
            if(!full)Fast();await Until(()=>s.Stage=="review"||s.Stage=="waitZ","end");
            if(i==2){Assert(r.Sent&&!ReadyToSend,"auto Z");await Task.Delay(950);Assert(r.Shown>=0,"tail invite");}
            void ClickStep(string label){
                Refresh();sheet.UpdateLayout();
                var b=Descendants<Button>(sheet).Single(x=>x.Content as string==label);
                Assert(b.IsEnabled,label+" enabled");b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
            }
            Step(90);Assert(s.Stage=="review","manual tail");
            ClickStep("下一步");Assert(s.Stage=="t2","click to estimate");
            Predict(65);Assert(s.Stage=="quiz"&&!player.IsVisible&&floatWin.IsVisible&&buddy.Passive&&!buddy.HasInvite,"closed book");
            // Exercise the visible options, including the form's own selection and confirmation state.
            for(int j=0;j<6;j++){
                if(j>0)ClickStep("下一题");
                var q=Quiz[r.Unit()][j];
                ClickStep((q.Options.Length>2?"A     ":"")+q.Options[0]);
                Assert(r.Answers[j]==0,"option saved from WPF");
            }
            AssertSameFrame(sheet,formPos,"quiz retains window bounds");
            Step(190);ClickStep("交卷");
            if(s.Stage=="brief"){
                r.Ratings["brief1"]="5";r.Ratings["brief2"]="6";Route();ClickStep("下一步");
            }
            Step(90);Assert(s.Stage==(i==1?"break":"complete"),"wait for learner");
            if(i==1){PauseRun("主试暂停");Resume();Assert(!paused,"rest resume");}
            ClickStep(i==3?"下一步":"直接开始");
        }
        Assert(s.Stage=="survey","four rounds");EndSurvey();Assert(s.Stage=="interview","interview");
        Assert(RecordingProblem()!="","absent mic");Leave(false);Console.WriteLine("WPF integration / P01 OK");
        Begin("save test",2,true,true);Accept(true,true);string runId=s.Id;RequestExit();QuitStudy(true);
        Assert(!Active&&db.List().First().Status=="active"&&!floatWin.IsVisible,"save and quit");
        RestoreRun(runId);Assert(s.Stage=="profile"&&floatWin.IsVisible,"restore saved stage");
        RequestExit();QuitStudy(false);Assert(!Active&&db.List().First().Status=="aborted"&&!sheet.IsVisible,"end trial and exit");
        CheckAudio();
        await CheckOperator();
        Console.WriteLine("Minimize / pause / panel / quit / restore / privacy OK");
        Assert(File.ReadAllLines(Path.Combine(db.ExportCohort(),"runs.csv")).Length==13,"rehearsal isolated");
        leaving=true;player.AllowClose();
    }
}
}
