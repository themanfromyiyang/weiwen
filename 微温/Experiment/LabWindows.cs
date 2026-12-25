using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Media;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;
namespace WeiWen {
internal sealed partial class LabApp {
    bool inlinePanel,canResume,quitting,minimizing,exitScreen;
    string pauseReason="";
    Rect panelArea=Rect.Empty;
    readonly System.Collections.Generic.HashSet<Window> maximized=new System.Collections.Generic.HashSet<Window>();
    bool PanelVisible=>console!=null&&console.IsVisible&&console.WindowState!=WindowState.Minimized;
    bool SingleDemo=>Active&&s.Trial&&!dual;
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    void Lift(Window w){
        if(!invisible&&w.IsVisible&&w.Topmost)SetWindowPos(new WindowInteropHelper(w).Handle,new IntPtr(-1),0,0,0,0,0x13);
    }
    void DesktopBuddy(){
        buddy.Attach(floatWin,invisible);
        ResetLocation();
        InitMenu();
        buddy.MenuRequested+=DisplayMenu;
        buddy.SetPassive(true);
        buddy.Tip("THERMIND 实验版  ·  点我展开",6);
    }
    void ShowBuddy(){
        buddy.SetPassive(!Active||paused||!(CanExplain||s.Stage=="practice"));
        if(!floatWin.IsVisible)floatWin.Show();
        Lift(floatWin);
    }
    void BackToStudy(){
        FocusStudy();
        if(canResume&&paused&&!exitScreen)Resume();
    }
    void ConfigureFrame(Window w,double width,double height){
        w.WindowStyle=WindowStyle.SingleBorderWindow;
        w.ResizeMode=ResizeMode.CanResize;
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Topmost=false;
        w.MinWidth=width;w.MinHeight=height;
        w.StateChanged+=(a,b)=>{
            if(w.WindowState==WindowState.Maximized)maximized.Add(w);
            else if(w.WindowState==WindowState.Normal)maximized.Remove(w);
            if(w==console&&Active&&w.IsVisible)inlinePanel=!dual&&PanelVisible;
        };
    }
    void TrackWindow(Window w){
        ConfigureFrame(w,w==player?680:720,w==player?380:500);
        w.ShowInTaskbar=!invisible;
        w.StateChanged+=(a,b)=>{
            if(!Active||minimizing||leaving||!w.IsVisible)return;
            if(w.WindowState==WindowState.Minimized){
                // Let WPF finish WM_SIZE before exchanging the player for the paused
                // task window. Hiding inside WM_SIZE can retain the iconic 158x26 size.
                w.Dispatcher.BeginInvoke((Action)(()=>{
                    if(Active&&!leaving&&w.IsVisible&&w.WindowState==WindowState.Minimized)MinimizeStudy();
                }),System.Windows.Threading.DispatcherPriority.Send);
            }
            else if(w==sheet&&paused)ShowBuddy();
        };
    }
    void RestoreWindow(Window w){
        if(w.WindowState==WindowState.Minimized)w.WindowState=maximized.Contains(w)?WindowState.Maximized:WindowState.Normal;
    }
    void FocusStudy(){
        HideInlinePanel();
        if(!Active)return;
        Window w=paused||!InVideo?sheet:player;
        RestoreWindow(w);
        if(!w.IsVisible)w.Show();
        if(!invisible)w.Activate();
        ShowBuddy();
    }
    void MinimizeStudy(){
        if(!Active||minimizing)return;
        minimizing=true;
        try{
            buddy.CloseMenu();HideInlinePanel();
            RestoreWindow(player);
            if(!paused)PauseRun("最小化学习窗口");
            sheet.WindowState=WindowState.Minimized;
            ShowBuddy();
        }finally{minimizing=false;}
    }
    void HideInlinePanel(){
        if(!inlinePanel)return;
        inlinePanel=false;console.Hide();
    }
    // Handle the chord only while one of our own windows has keyboard focus.
    void PanelShortcut(object sender,System.Windows.Input.KeyEventArgs e){
        var key=e.Key==System.Windows.Input.Key.ImeProcessed?e.ImeProcessedKey:e.Key;
        if(HandlePanelKey(key,System.Windows.Input.Keyboard.Modifiers,e.IsRepeat))e.Handled=true;
    }
    bool HandlePanelKey(System.Windows.Input.Key key,System.Windows.Input.ModifierKeys mods,bool repeat){
        if(!Active||key!=System.Windows.Input.Key.E||mods!=System.Windows.Input.ModifierKeys.Shift)return false;
        if(!repeat)TogglePanel();
        return true;
    }
    void DismissPanel(){
        if(!Active)return;
        inlinePanel=false;console.Hide();
        if(!invisible){
            var learner=InVideo&&!paused?(Window)player:sheet;
            if(learner.IsVisible&&learner.WindowState!=WindowState.Minimized)learner.Activate();
        }
    }
    void TogglePanel(){
        if(!Active||quitting)return;
        buddy.CloseMenu();
        if(PanelVisible){DismissPanel();return;}
        if(exitScreen)PausePage(pauseReason);
        ShowPanel(true);
    }
    void ShowPanel(bool activate=false){
        var bounds=dual?side:LearnerArea();
        if(panelArea!=bounds){
            console.WindowState=WindowState.Normal;
            panelArea=bounds;
            // Leave a visible desktop margin, including on smaller secondary displays.
            var inset=new Rect(bounds.Left+bounds.Width*.035,bounds.Top+bounds.Height*.035,bounds.Width*.93,bounds.Height*.93);
            Place(console,inset,1180,804);
        }else RestoreWindow(console);
        inlinePanel=!dual;
        if(!console.IsVisible){Board();console.Show();}
        RefreshBoard();
        if((activate||inlinePanel)&&!invisible)console.Activate();
        Lift(floatWin);
    }
    Rect LearnerArea(){
        double reserve=Math.Min(364,work.Width*.215);
        return new Rect(work.Left,work.Top,work.Width-reserve,work.Height);
    }
    static Button WindowIcon(string glyph,string title,Action click){
        var b=Btn(glyph,click,40,"00FFFFFF",Charcoal,38,15);
        b.FontFamily=new FontFamily("Segoe MDL2 Assets");b.FontWeight=FontWeights.Normal;
        b.ToolTip=title;b.Padding=new Thickness(0);
        AutomationProperties.SetName(b,title);
        b.MouseEnter+=(a,e)=>b.Background=B(glyph=="\uE8BB"?Rose:Light);
        b.MouseLeave+=(a,e)=>b.Background=Brushes.Transparent;
        return b;
    }
    FrameworkElement LearnerBar(bool pauseButton,bool allowPanel=true){
        return Row(allowPanel&&SingleDemo?Space(Btn("实验员面板",TogglePanel,126,Light,Teal,38,15),0,0,10):null,
            pauseButton?Soft("暂停学习",()=>PauseRun("申请暂停"),106,38):null);
    }
    void Overlay(string title,FrameworkElement center,bool exiting=false){
        var root=new Grid();
        root.Children.Add(Align(Box(center,Light,38,21,Line)));
        root.Children.Add(Space(Align(Ends(Logo(title,false),LearnerBar(false,!exiting)),
            HorizontalAlignment.Stretch,VerticalAlignment.Top),32,19,25));
        sheet.Title="THERMIND · "+title;
        sheet.Content=Frame(root,1068,728);
        ShowBuddy();
    }
    void RequestExit(){
        if(!Active||quitting)return;
        buddy.CloseMenu();FocusStudy();
        if(!paused)PauseRun("申请退出");
        exitScreen=true;
        var c=Col(Txt("要退出本次学习吗？",25,Charcoal,true),
            Txt("计时已暂停。保存进度后，实验员可以从历史记录恢复本场。",17,Mauve,false,12),
            Txt("选择「结束并退出」会保留已有记录，本场无法继续。",16,Mauve,false,8),
            Space(Row(Soft("返回",()=>PausePage(pauseReason),105,46),
                Space(Btn("保存进度并退出",()=>QuitStudy(true),181,Teal),12),
                Space(Btn("结束并退出",()=>QuitStudy(false),151,Accent),12)),0,29));
        c.Width=542;Overlay("退出学习",c,true);
    }
    void QuitStudy(bool keep){
        if(!Active||quitting)return;
        if(!paused)PauseRun("退出学习");
        quitting=true;
        try{
            buddy.StopTalk();
            Log(keep?"保存进度并退出程序":"参与者退出");
            Save();
            if(!keep&&s.Stage=="interview")SaveInterviewDraft();
            if(!keep)db.Finish("aborted");
            ended=true;Keys(false);timer.Stop();player.Unload();
            buddy.Reset();floatWin.Hide();sheet.Hide();console.Hide();home.Hide();
            if(!invisible){leaving=true;player.AllowClose();Application.Current.Shutdown();}
        }finally{quitting=false;}
    }
}
}
