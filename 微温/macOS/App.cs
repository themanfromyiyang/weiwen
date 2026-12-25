using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using Avalonia.Media.Imaging;
namespace WeiWen;

public sealed class MacApp:Application {
    [STAThread] public static void Main(string[] args)=>AppBuilder.Configure<MacApp>().UsePlatformDetect()
        .StartWithClassicDesktopLifetime(args);
    public override void Initialize(){
        Name=Brand.Name;
        Styles.Add(new FluentTheme());
    }
    public override void OnFrameworkInitializationCompleted(){
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life){
            var test=life.Args?.Contains("--self-test")==true;
            var win=new Companion(test);
            life.MainWindow=win;
            if(test)win.Opened+=(_,_)=>Dispatcher.UIThread.Post(()=>win.Test());
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed partial class Companion:Window {
    readonly Session state=new();
    readonly Preferences config=new();
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly ShakeMeter shake=new();
    readonly DispatcherTimer timer=new();
    readonly CanvasView view;
    readonly bool test;
    StageArt art;
    double Now=>watch.Elapsed.TotalSeconds;
    ActionId press;
    Point down,start;
    Rub rub;
    double travel;
    Window settings;

    sealed class CanvasView:Control {
        public StageArt Art;
        public override void Render(DrawingContext d){Art?.Paint(new Painter(d));}
    }
    public Companion(bool testing){
        test=testing;Title=Brand.Name;Width=760;Height=610;
        CanResize=false;SystemDecorations=SystemDecorations.None;
        Background=Brushes.Transparent;TransparencyLevelHint=new[]{WindowTransparencyLevel.Transparent};
        Topmost=true;ShowActivated=false;ShowInTaskbar=false;
        Content=view=new CanvasView();
        PointerMoved+=(_,e)=>mouse=e.GetPosition(view);
        Opened+=(_,_)=>{
            var area=Apple.Work(this);
            Width=Math.Min(760,area.Width);
            Height=Math.Min(610,area.Height);
            Apple.Place(this,new Point(area.Right-Width,area.Bottom-Height));
            rest=new Point(Width-136,Height-96);
            art=view.Art=new StageArt(state,config,rest,new Rect(0,0,Width,Height));
            art.Update(Now,true);
            if(!test){if(OperatingSystem.IsMacOS())Load();timer.Interval=TimeSpan.FromMilliseconds(30);timer.Tick+=(_,_)=>Frame();timer.Start();}
        };
        Closed+=(_,_)=>{timer.Stop();StopAudio();epoch++;if(!test)Store();};
        PointerPressed+=Press;PointerMoved+=Move;PointerReleased+=Release;
        PointerCaptureLost+=(_,_)=>{if(press!=ActionId.None)Cancel();};
    }
    void Cancel(){
        if(press==ActionId.Talk){StopAudio();state.Release(false,Now);}
        press=ActionId.None;art.Cluster.Release(default);DropPet();
    }
    void Press(object sender,PointerPressedEventArgs e){
        if(art==null||settings!=null||press!=ActionId.None)return;
        down=e.GetPosition(view);var id=art.At(down);
        if(id==ActionId.None)return;
        if(e.GetCurrentPoint(view).Properties.IsRightButtonPressed){Settings();return;}
        if(e.ClickCount==2&&id==ActionId.Move&&!art.Menu){art.Pat(Now);return;}
        BeginPlacement();press=id;travel=0;rub=Rub.Move;e.Pointer.Capture(view);
        if(art.Menu&&art.Cluster.Grab(id,down))return;
        if(id==ActionId.Move||BubbleArt.IsLimb(id))shake.Begin(down,Now);
        if(id==ActionId.Talk){
            state.Select(art.Air.Pick(state,down));state.Listen(Now);
            art.Air.MicOn=StartAudio();art.Air.Heard=false;
        }
    }
    void Move(object sender,PointerEventArgs e){
        if(art==null)return;
        DragTo(e.GetPosition(view));
    }
    void DragTo(Point p){
        Vector delta=p-down;
        if(press==ActionId.Move||BubbleArt.IsLimb(press))
            delta+=Apple.Frame(this).TopLeft-pressWindow;
        travel=Math.Max(travel,delta.Length);
        if(art.Cluster.Holding){art.Cluster.Pull(delta);return;}
        if(press!=ActionId.Move&&!BubbleArt.IsLimb(press))return;
        if(travel<4)return;
        var dynamics=art.Pet.Rig.Dynamics;
        if(!art.Dragging){
            art.Dragging=true;
            art.Pet.Rig.Grab(press==ActionId.Move?-1:(int)press-(int)ActionId.ArmL,art.Model(down));
            grip=art.Model(down);
        }
        var gesture=shake.Move(down+delta,Now);if(gesture>rub)rub=gesture;
        art.Effort=shake.Effort;
        var drift=dynamics.Move(grip+delta/art.Scale,(Height-p.Y)/art.Scale);
        cursorX=pressWindow.X+down.X+delta.X;
        bodyDrag=press==ActionId.Move;
        PositionPet(drift);
        KeepVisible();
    }
    Point grip;
    void Release(object sender,PointerReleasedEventArgs e){
        if(press==ActionId.None)return;
        var p=e.GetPosition(view);var id=press;
        bool click=art.Cluster.Holding?art.Cluster.Release(p-down):art.At(p)==id&&travel<5;
        press=ActionId.None;DropPet();e.Pointer.Capture(null);
        if(id==ActionId.Talk){
            bool heard=art.Air.Heard;StopAudio();state.Release(heard,Now);art.Air.ShowManual=!heard;
            if(heard)Store();return;
        }
        if(id==ActionId.Move||BubbleArt.IsLimb(id)){
            if(state.Dozing&&rub==Rub.Wake)Start(sleeping?.Mode??Mode.Local,sleeping);
            else if(state.Dozing&&rub==Rub.Stir)state.Stir(Now);
            else if(travel<4){if(state.Live||art.Menu)Menu();else art.Flash("用力摇醒 · 右键设置");}
        }else if(click)Act(id);
    }
    void Menu(){
        if(art.Menu){art.Cluster.Reverse(Now);return;}
        Store();art.Menu=true;art.Cluster.Items=entries.ToList();art.Cluster.Current=entry;
        if(entry!=null&&!art.Cluster.Items.Contains(entry))art.Cluster.Items.Insert(0,entry);
    }
    void Act(ActionId id){
        var ui=art.Cluster;
        switch(id){
            case ActionId.Open:Menu();break;
            case ActionId.Stop:Sleep();break;case ActionId.EndStudy:Sleep();sleeping=null;state.EndStudy(Now);break;
            case ActionId.Settings:Settings();break;
            case ActionId.Fresh:Start(Mode.Local);break;
            case ActionId.Continue:
                if(ui.Selected==entry)Menu();else Start(ui.Selected.Mode,ui.Selected);
                break;
            case ActionId.ConfirmErase:
                if(ui.Selected!=entry){if(sleeping==ui.Selected)sleeping=null;entries.Remove(ui.Selected);ui.Items.Remove(ui.Selected);Store();}
                ui.Navigate(ActionId.History,Now);break;
            case ActionId.Skip:
                state.Defer(Now);art.Air.ShowManual=false;art.Flash("已保留，稍后移到气泡上继续");Store();break;
            case ActionId.Silent:state.Finish(Now,true);Store();break;
            default:ui.Navigate(id,Now);break;
        }
    }
    void Settings(){
        if(settings!=null)return;
        art.Menu=false;state.SetPause(true,Now);
        var box=new StackPanel{Spacing=12,Margin=new Thickness(24)};
        var win=settings=new Window{FontFamily=Ink.Font,Title=Brand.Name+" · 设置",Width=390,SizeToContent=SizeToContent.Height,CanResize=false,Content=box,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        box.Children.Add(new TextBlock{Text=Brand.Name+"   /   Mac 2.9.3",FontSize=22});
        void Option(string text,Action action,bool enabled=true){
            var b=new Button{Content=text,IsEnabled=enabled,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};
            b.Click+=(_,_)=>{win.Close();action();};box.Children.Add(b);
        }
        bool allowed=CanReadScreen();
        box.Children.Add(new TextBlock{Text=allowed?"录屏权限已生效":"录屏权限未生效 · 已停止读屏",FontSize=14});
        if(!allowed){
            Option("申请录屏权限",()=>{
                if(!CanReadScreen()&&!requestedPermission){
                    requestedPermission=true;
                    Apple.CGRequestScreenCaptureAccess();
                }
                art.Flash(CanReadScreen()?"已授权，请手动开始共读":"允许后请退出并重新打开 THERMIND",7);
            },!requestedPermission);
            Option("打开系统录屏设置",()=>{
                try{Process.Start(new ProcessStartInfo("x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture"){UseShellExecute=true});}
                catch{art.Flash("请在隐私与安全性中打开录屏权限",6);}
            });
        }
        Option("现在提问",Ask,state.Live&&!state.Full);
        Option("试一题   ·   内置演示，不读屏",()=>Start(Mode.Demo));
        Option("开始共读   ·   本机识字",()=>Start(Mode.Local),allowed);
        Option("一起学过的",()=>{Menu();art.Cluster.Navigate(ActionId.History,Now);},entries.Count>0||entry!=null);
        Option("休眠",Sleep,state.Live);Option("退出 "+Brand.Name,Close);
        box.Children.Add(new TextBlock{Text="共读时识别前台窗口。请先授予屏幕录制权限。按住问题时只检测麦克风音量。学习记录保存在本机。",TextWrapping=TextWrapping.Wrap,FontSize=13});
        var fade=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        double start=Now,from=0;
        bool closing=false,done=false;
        win.Opacity=0;
        win.Closing+=(_,e)=>{
            if(done||!IsVisible)return;
            e.Cancel=true;
            if(closing)return;
            closing=true;box.IsEnabled=false;
            start=Now;from=win.Opacity;fade.Start();
        };
        fade.Tick+=(_,_)=>{
            double u=Ink.Smooth((Now-start)/(closing?.15:.2));
            win.Opacity=closing?from*(1-u):u;
            if(u<1)return;
            fade.Stop();
            if(closing){done=true;win.Close();}
        };
        win.Closed+=(_,_)=>{fade.Stop();settings=null;};
        win.Show();start=Now;fade.Start();
    }
    Point mouse;
    void Frame(){
        if(art==null)return;
        double t=Now;
        if(OperatingSystem.IsMacOS())mouse=Apple.Pointer(this,mouse);
        if(press==ActionId.None){
            var hover=art.At(mouse);art.Over=hover;art.BodyHover=hover==ActionId.Move||BubbleArt.IsLimb(hover);
            if(hover==ActionId.Talk)state.Select(art.Air.Pick(state,mouse));
            if(OperatingSystem.IsMacOS())Apple.Pass(this,hover==ActionId.None);
        }
        if(state.Phase==Phase.Listening){if(t-state.Since>120)Cancel();else Meter();}
        Study(t);
        UpdatePet(t,mouse);view.InvalidateVisual();
    }
}


