using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;
using Screen=System.Windows.Forms.Screen;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;

namespace WeiWen {
internal sealed partial class LabApp {
    Window home,console,sheet,floatWin;
    LabPlayer player;
    LabBuddy buddy;
    DispatcherTimer timer;
    bool invisible=false;
    bool leaving,dual,displayLost;
    Rect work,side;
    double scale=1;
    static string LabRoot()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"THERMIND","Experiment");
    [STAThread] public static int Main(){
        using(var mutex=new Mutex(true,@"Local\THERMIND-Lab-v1",out bool first)){
            if(!first){MessageBox.Show("实验版已在运行。请使用当前场次。","THERMIND");return 0;}
            try{
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var lab=new LabApp();
                app.DispatcherUnhandledException+=(x,e)=>{
                    e.Handled=true;
                    if(lab.Active){
                        lab.timer?.Stop();lab.player?.Pause();lab.floatWin?.Hide();lab.console?.Hide();lab.home?.Hide();
                        try{lab.StopInterview();}catch{}
                        try{lab.buddy?.StopTalk();}catch{}
                        try{lab.Save();}catch{}
                        MessageBox.Show("本次学习已暂停，请通知实验员从历史记录恢复。","学习暂停");
                        try{File.AppendAllText(Path.Combine(lab.root,"error.log"),DateTime.Now.ToString("s")+"  "+e.Exception.GetType().Name+"  "+e.Exception.StackTrace+Environment.NewLine);}catch{}
                        app.Shutdown(2);
                    }else MessageBox.Show(e.Exception.Message,"THERMIND 实验版");
                };
                lab.baseDir=AppDomain.CurrentDomain.BaseDirectory;lab.root=LabRoot();
                LabMaterials.Validate();
                using(lab.db=new LabStore(lab.root)){
                    lab.SetupWindows();
                    lab.Home();lab.home.Show();lab.home.Activate();lab.ShowBuddy();
                    // A rehearsal shortcut always starts at consent, with both audio choices off.
                    if(Environment.GetCommandLineArgs().Contains("--demo-p01") && lab.Missing().Length==0)
                        app.Startup+=(sender,args)=>lab.Begin("P01-MIC",1,true,true);
                    try{app.Run();}
                    finally{if(lab.Active){lab.StopInterview();lab.buddy?.StopTalk();}}
                }
                return 0;
            }catch(Exception e){MessageBox.Show(e.Message,"THERMIND 实验版 · 启动检查");return 1;}
        }
    }
    static Window Surface(string title,bool top=false){
        return new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Title=title,WindowStartupLocation=WindowStartupLocation.Manual,
            Background=B(Paper),FontFamily=Ink.Font,ShowInTaskbar=false,Topmost=top};
    }
    Rect Area(Screen a)=>new Rect((a.WorkingArea.X-(invisible?14400:0))/scale,(a.WorkingArea.Y-(invisible?14200:0))/scale,a.WorkingArea.Width/scale,a.WorkingArea.Height/scale);
    static void Place(Window w,Rect bounds,double width,double height){
        var f=Math.Min(1,Math.Min(bounds.Width/width,bounds.Height/height));
        w.Width=Math.Floor(width*f);w.Height=Math.Floor(height*f);
        w.Left=Math.Round(bounds.Left+(bounds.Width-w.Width)*.5);w.Top=Math.Round(bounds.Top+(bounds.Height-w.Height)*.5);
    }
    void SetupWindows(){
        home=new Window{Title="THERMIND 实验版",FontFamily=Ink.Font,WindowStartupLocation=WindowStartupLocation.Manual,Background=B(Paper),MinWidth=740,MinHeight=510};
        ConfigureFrame(home,740,510);
        var mainHandle=new WindowInteropHelper(home).EnsureHandle();
        scale=HwndSource.FromHwnd(mainHandle).CompositionTarget.TransformToDevice.M11;
        SetAreas(Selection());PlaceDesk();
        console=new Window{Title="THERMIND · 实验监控台",ShowActivated=false,FontFamily=Ink.Font,Background=B(Paper),ShowInTaskbar=false};
        ConfigureFrame(console,740,500);
        sheet=new Window{Title="THERMIND · 学习窗口",FontFamily=Ink.Font,Background=B(Paper)};TrackWindow(sheet);Desktop.Dpi=scale;
        floatWin=Surface("学习搭子",true);floatWin.AllowsTransparency=true;floatWin.Background=Brushes.Transparent;floatWin.ShowActivated=false;
        buddy=new LabBuddy();buddy.Signal+=OnBuddy;
        DesktopBuddy();
        player=new LabPlayer();player.Signal+=OnPlayer;TrackWindow(player);
        foreach(var w in new Window[]{sheet,floatWin,console}){
            w.Closing+=(a,e)=>{
                if(leaving)return;
                e.Cancel=true;
                home.Dispatcher.BeginInvoke((Action)(()=>{
                    if(!Active){home.Close();return;}
                    if(w==console)DismissPanel();
                    else RequestExit();
                }));
            };
        }
        foreach(var w in new Window[]{sheet,player,console,menu,floatWin}){
            w.AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler(PanelShortcut),true);
        }
        home.Closing+=(a,e)=>{
            if(leaving)return;
            if(Active){e.Cancel=true;RequestExit();return;}
            leaving=true;player.AllowClose();Application.Current.Shutdown();
        };
        var hook=HwndSource.FromHwnd(mainHandle);
        hook.AddHook(DispatchHotkeys);
        var ch=new WindowInteropHelper(console).EnsureHandle();
        HwndSource.FromHwnd(ch).AddHook(ProtectConsole);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=(a,e)=>home.Dispatcher.BeginInvoke((Action)LostDisplay,DispatcherPriority.Send);
        Microsoft.Win32.SystemEvents.SessionSwitch+=(a,e)=>{if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock)home.Dispatcher.BeginInvoke((Action)(()=>PauseRun("Windows 已锁定")));};
        timer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=(a,e)=>Tick();timer.Start();
    }
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint mod,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    void Keys(bool install){
        if(invisible)return;
        var handle=new WindowInteropHelper(home).Handle;
        if(!Listen(install&&pad!=IntPtr.Zero)&&install)throw new InvalidOperationException("主试键盘未就绪，请重新绑定。");
        for(int i=0;i<5;i++){
            if(i==3)continue; // Shift+E is local to the study windows.
            UnregisterHotKey(handle,710+i);
            if(install&&(i!=0||(!s.Auto&&pad==IntPtr.Zero))&&(i<4||s.Trial)&&!RegisterHotKey(handle,710+i,i==0?0x4000u:0x4006u,(uint)(i==4?0x4E:0x78+i))){
                if(i==0&&!dual&&!s.Auto)Log("使用控制台按钮发送邀请");
                Log("快捷键被占用",i==4?"演练快进":"F"+(9+i));
            }
        }
    }
    IntPtr DispatchHotkeys(IntPtr h,int message,IntPtr key,IntPtr data,ref bool handled){
        if(message==0xFE&&key.ToInt32()==2)PadRemoved(data);
        if(message==0xFF)DeviceAction(data);
        if(message==0x312&&Active){
            handled=true;
            switch(key.ToInt32()-710){
              case 0:SendNow();break;
              case 1:if(paused)Resume();else PauseRun("主试暂停");break;
              case 2:Log("观察标记");break;
              case 4:Fast();break;
            }
        }
        return IntPtr.Zero;
    }
    IntPtr ProtectConsole(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        // A display change can relocate the console to the participant's screen.
        // Do not intercept normal move, size or maximize messages.
        if(msg==0x7E&&Active){console.Hide();home.Dispatcher.BeginInvoke((Action)LostDisplay);}
        return IntPtr.Zero;
    }
    void LostDisplay(){
        buddy.CloseMenu();
        if(!Active){
            SetAreas(Selection());ResetLocation();
            if(home.WindowState==WindowState.Normal)PlaceDesk();
            if(inDashboard)Home();
            return;
        }
        panelArea=Rect.Empty;
        HideInlinePanel();console.Hide();dual=false;displayLost=true;player.SetTrial(s.Trial);
        SetAreas(Selection());Arrange();
        PauseRun("显示器配置改变");
    }
    void Arrange(){
        var area=LearnerArea();
        // These are independent windows. Apply their defaults only at session start
        // or when the monitor configuration changes, never on a page transition.
        player.WindowState=sheet.WindowState=WindowState.Normal;
        double extraW=2*SystemParameters.ResizeFrameVerticalBorderWidth;
        double extraH=2*SystemParameters.ResizeFrameHorizontalBorderHeight+SystemParameters.CaptionHeight;
        double pw=Math.Floor(Math.Min(area.Width-extraW-32,(work.Height-extraH-88)*16/9));
        Place(player,area,pw+extraW,Math.Round(pw*9/16)+54+extraH);
        Place(sheet,area,1068+extraW,728+extraH);
        ResetLocation();
    }
    void ReturnToDesk(){
        // Move private results to the controller monitor once, leaving manual
        // positioning intact when navigating between setup, history and help.
        if(dual){
            home.WindowState=WindowState.Normal;
            Place(home,side,Math.Min(side.Width*.95,1192),Math.Min(side.Height*.95,809));
        }
    }
    void Prepare(){
        if(testing)return;
        interviewWarning="";recordingNotice=null;stopRecording=null;
        holding=changing=loading=displayLost=inlinePanel=canResume=exitScreen=padLost=false;
        buddy.CloseMenu();panelArea=Rect.Empty;
        // Keep the formal console out of participant taskbar and Alt+Tab previews.
        console.ShowInTaskbar=s.Trial&&!invisible;
        var plan=Selection();preferred=plan.Key;SetAreas(plan);
        dual=plan.Dual;player.SetTrial(SingleDemo);Arrange();Keys(true);home.Hide();home.Content=null;
        if(dual)ShowPanel();
        Log("显示方式",plan.Label);
    }
    void ResetBuddy(){
        holding=restorePlay=false;
        if(testing)return;
        changing=true;buddy.Reset();changing=false;
    }
    void SetWav(){
        if(s.Record&&s.Accepted&&s.InterviewConsent&&s.N>0&&CanExplain)
            buddy.SetRecording(Path.Combine(db.RecordingFolder(s.Id),s.N+"_"+r.Code+".wav"));
    }
    void Practice(){
        ResetBuddy();ShowBuddy();buddy.Invite(1,LabMaterials.Practice);
    }
    void StartPlayback(){
        if(!Active||paused||!InVideo||!player.Ready)return;
        if(s.Stage=="example")player.UnlockExample();
        player.ControlsEnabled=!holding;
        if(!r.UserPaused&&!holding)player.Play();
    }
    void Restage(){
        if(testing)return;
        if(s.Stage=="t1"||s.Stage=="waitX")r.Pos=90;
        Route();
        if(CanExplain&&r.Sent&&r.Shown>=0&&!r.Done&&!r.Skipped)buddy.Invite(r.Kind(),r.Invitation());
        else if(CanExplain&&r.Sent&&r.Shown<0&&r.Fault==""&&!r.Done)buddy.Invite(r.Kind(),r.Invitation());
    }
}
}
