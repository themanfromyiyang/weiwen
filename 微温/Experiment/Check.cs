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
    internal async Task Exercise(bool smoke){
        root=Path.GetFullPath("build/LabQA/"+Guid.NewGuid().ToString("N"));
        baseDir=Environment.CurrentDirectory;testing=true;
        LabMaterials.Validate();Assert(Missing().Length==0,"media");
        Console.WriteLine("Isolated QA directory "+root);
        using(db=new LabStore(root)){
            Snap(LabUI.Frame(Dashboard(),1160,760),"home");trial=false;Snap(LabUI.Frame(Dashboard(),1160,760),"formal");
            for(int p=1;p<=12;p++){
                Begin("S"+p.ToString("000"),p,false,false);string id=s.Id;Accept(false);ProfileDone();StartRound();
                for(int i=0;i<4;i++){
                    var c=LabMaterials.Plan[p-1][i];
                    Assert(r.Code==c&&s.Stage=="core",c);
                    Assert(!ReadyToSend&&!r.IsY("pause",95,95),"early trigger");
                    Step(90);OnPlayer("boundary",90,90);Assert(s.Stage=="t1","T1");
                    Step(15);Predict(new[]{85,90,80,80}[i]);
                    if(r.Timing()=='X'){Assert(ReadyToSend,"X");SendNow();}
                    Assert(s.Stage=="example","example");
                    if(r.Timing()=='Y'){
                        Assert(!r.IsY("pause",174.2,174.2)&&!r.IsY("pause",89,89)&&!r.IsY("play",95,95),"Y bounds");
                        if(p!=2){
                            OnPlayer("rewind",125,115);Assert(ReadyToSend,"Y");
                            if(p==1){
                                console=new Window();Board();Snap((FrameworkElement)console.Content,"board");
                            }
                            if(p==4)Miss();else SendNow();Step(10);
                            Assert(!ReadyToSend,"duplicate");
                        }
                    }
                    if(r.Sent&&r.Fault==""){
                        OnBuddy("shown","");OnBuddy("expand","");
                        if(p==3)OnBuddy("skip","");
                        else if(p!=6){
                            if(p==5){OnBuddy("collapse","");OnBuddy("expand","");}
                            OnBuddy("press","");OnBuddy("voice","");Step(35);OnBuddy("release","voice");
                        }
                    }
                    Step(90);OnPlayer("ended",180,180);
                    if(r.Timing()=='Z'){
                        Assert(ReadyToSend,"Z");SendNow();OnBuddy("shown","");Step(5);OnBuddy("press","");Step(30);OnBuddy("release","voice");
                    }
                    Assert(s.Stage=="review","review");
                    Assert(s.Limit==(r.Timing()=='0'?30:r.BudgetUsed>0?25:60),"budget");
                    if(p==1&&i==3)Assert(r.Watch==190&&r.Rewinds==1&&r.TimeLeft()==25,"P01 Y");
                    if(p==2&&r.Timing()=='Y')Assert(r.State()=="N","untriggered");
                    if(p==4&&r.Timing()=='Y')Assert(r.State()=="F","missed");
                    if(p==5&&r.Timing()=='Y')Assert(r.State()=="D","delayed");
                    if(p==6&&r.Timing()=='Y')Assert(r.State()=="I","no response");
                    Step(Remaining);Assert(s.Stage=="t2","T2");Step(15);Predict(new[]{90,75,85,70}[i]);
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
                    Step(60);Assert(s.Stage=="brief","quiz timeout");
                    Step(30);if(i==1){Assert(s.Stage=="break","rest");Step(120);}
                }
                Assert(s.Stage=="survey","survey");
                var rounds=db.RowsFor(id,"rounds");Assert(rounds.Length==4&&db.RowsFor(id,"answers").Length==24,"rounds");
                if(p==1){
                    Assert(string.Join(",",rounds.Select(d=>d["abs_error"]))=="20,5,15,10","abs");
                    Assert(string.Join(",",rounds.Select(d=>d["bias"]))=="20,-5,15,-10","bias");
                    Assert(string.Join(",",rounds.Select(d=>d["adjustment"]))=="5,-15,5,-10","adjustments");
                    Console.WriteLine("P01 "+string.Join("/",rounds.Select(z=>z["A"]))+" D=10");
                }
                if(p==3)Assert(rounds[1]["A"]=="NA","fault");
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
                screenName=other.DeviceName;
                Begin("Dual",1,false,false);
                Assert(dual&&console.IsVisible&&!inlinePanel&&sheet.IsVisible,"secondary auto dashboard");
                Assert(!work.IntersectsWith(side)&&side.Contains(FrameBounds(console)),"secondary placement");
                var layout=MoveAndResize(console);
                Chord();Assert(!console.IsVisible&&dual&&!paused,"secondary hidden");
                Chord();Assert(console.IsVisible&&dual&&!inlinePanel&&!paused,"secondary shown");
                AssertSameFrame(console,layout,"secondary remembers manual placement");
                console.WindowState=WindowState.Minimized;Assert(!PanelVisible&&!paused,"controller minimize does not pause");
                Chord();Assert(PanelVisible&&dual&&!paused,"restore secondary via shortcut");
                AssertSameFrame(console,layout,"secondary after restore");
                Leave(false,true);screenName=null;
                Console.WriteLine("Dual-screen selection and visibility OK (offscreen)");
            }
            foreach(int p in new[]{1,3,9,12,5,11}){
                Begin("Admin"+p,p,false,false);
                Assert(!SingleDemo&&!console.IsVisible,"formal starts hidden");
                Assert(!HandlePanelKey(Key.E,ModifierKeys.None,false),"typing E");
                Chord();Assert(console.IsVisible&&inlinePanel&&!paused&&!forward.IsEnabled,"one-key formal entry");
                HandlePanelKey(Key.E,ModifierKeys.Shift,true);Assert(console.IsVisible,"repeat suppressed");Chord();
                Accept(false);ProfileDone();StartRound();
                ((MediaElement)typeof(LabPlayer).GetField("media",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(player)).IsMuted=true;
                await Until(()=>player.Playing,"operator movie");
                int unit=r.Unit();
                AdminVideo(VideoStep.Skip);Assert(r.VideoJumps==0,"hidden controls");
                Chord();
                if(unit==0)Snap((FrameworkElement)console.Content,"operator");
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
                if(r.Timing()=='X'){Assert(s.Stage=="waitX"&&ReadyToSend,"X after skip");Chord();Click(send);Chord();}
                if(!skipCore){
                    Assert(s.Stage=="example"&&player.Playing,"second segment");
                    Chord();Click(forward);
                    Assert(r.Pos>=104.9&&r.Eligible<0,"no synthetic learner Y");
                    Click(skipVideo);
                }
                if(r.Timing()=='Z'){Assert(s.Stage=="waitZ"&&ReadyToSend,"Z on skip");if(!inlinePanel)Chord();Click(send);}
                Assert(s.Stage=="review"&&r.VideoSkipped&&!player.Playing,"all remaining video skipped");
                Assert(r.Pauses==0&&r.Rewinds==0&&r.Replay==0,"separate learner events");
                Step(Remaining);Assert(s.Stage=="t2","T2 preserved");Predict(71);Assert(s.Stage=="quiz","quiz preserved");
                var row=db.RowsFor(s.Id,"rounds").Single();
                Assert(row["operator_video_skip"]=="1"&&int.Parse(row["operator_video_jumps"])>=2,"record admin controls");
                Assert(db.EventsFor(s.Id).Any(a=>a.Contains("实验员跳过视频")),"skip event");
                Console.WriteLine("Shift+E / FF / skip / T1 T2 OK: "+Titles[unit]);Leave(false,true);
            }
        }
        db=previous;
    }
    async Task Smoke(){
        testing=false;invisible=true;SetupWindows();timer.Stop();
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        void Mute(){((MediaElement)typeof(LabPlayer).GetField("media",flags).GetValue(player)).IsMuted=true;}
        void Fire(string method,params object[] a){typeof(LabPlayer).GetMethod(method,flags).Invoke(player,a);}
        void Park(Window w){w.ShowActivated=false;w.Left=work.Left;w.Top=work.Top;w.Topmost=false;}
        Park(home);Park(player);Park(sheet);Park(console);Park(floatWin);
        // Exercise window lifecycle without placing any test surfaces on the actual desktop.
        demoPlan=1;trial=true;
        Place(home,LearnerArea(),1192,809);buddy.SetWork(work,true);Home();home.Show();ShowBuddy();await Task.Delay(550);
        Assert(home.IsVisible&&floatWin.IsVisible&&buddy.Passive,"panel and desktop pet");
        PlayerPreview(home,"launch");
        var pt=buddy.Head;var initial=buddy.Anchor;var cursor=new Point(700,500);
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
        buddy.SetWork(work,true);await Task.Delay(440);
        buddy.BeginPointer(ActionId.Move,buddy.Head,cursor,1);buddy.EndPointer(cursor);await Task.Delay(970);
        Assert(buddy.MenuOpen,"tap opens");
        PlayerPreview(home,"menu");
        Assert(menu.IsVisible&&menu.Left>=work.Left-1&&menu.Top>=work.Top-1&&menu.Left+menu.Width<=work.Right+1&&menu.Top+menu.Height<=work.Bottom+1,"startup quick panel");
        buddy.ToggleMenu();Assert(!menu.IsVisible,"collapse shortcuts");
        Console.WriteLine("Startup / body drag / limb / task menu OK");
        var deskPos=MoveAndResize(home);Home();AssertSameFrame(home,deskPos,"home keeps bounds");
        Begin("Trial",1,true,false);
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
        Accept(false);ProfileDone();await Task.Delay(1050);Assert(buddy.HasInvite,"practice bubble");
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
            if(i==1){Assert(ReadyToSend,"X");SendNow();}
            AssertSameFrame(player,moviePos,"video after T1");
            Assert(player.Playing,"example plays");await Task.Delay(180);
            if(i==3){
                Fire("UserToggle");Assert(ReadyToSend&&!player.Playing,"manual pause");SendNow();await Task.Delay(960);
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
            if(i==2){Assert(ReadyToSend,"Z");SendNow();await Task.Delay(950);Assert(r.Shown>=0,"tail invite");}
            Fast();Predict(65);Assert(s.Stage=="quiz"&&!player.IsVisible&&floatWin.IsVisible&&buddy.Passive&&!buddy.HasInvite,"closed book");
            for(int j=0;j<6;j++){Navigate(j);Choose(j,0);}
            AssertSameFrame(sheet,formPos,"quiz retains window bounds");
            SubmitQuiz();Fast();if(i==1)Fast();
        }
        Assert(s.Stage=="survey","four rounds");EndSurvey();Assert(s.Stage=="interview","interview");
        Leave(true);Console.WriteLine("WPF integration / P01 OK");
        Begin("save test",2,true,true);Accept(false);string runId=s.Id;RequestExit();QuitStudy(true);
        Assert(!Active&&db.List().First().Status=="active"&&!floatWin.IsVisible,"save and quit");
        RestoreRun(runId);Assert(s.Stage=="profile"&&floatWin.IsVisible,"restore saved stage");
        RequestExit();QuitStudy(false);Assert(!Active&&db.List().First().Status=="aborted"&&!sheet.IsVisible,"end trial and exit");
        await CheckOperator();
        Console.WriteLine("Minimize / pause / panel / quit / restore / privacy OK");
        Assert(File.ReadAllLines(Path.Combine(db.ExportCohort(),"runs.csv")).Length==13,"rehearsal isolated");
        leaving=true;player.AllowClose();
    }
}
}
