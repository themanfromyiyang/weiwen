using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen {
internal sealed partial class LabBuddy {
    const double Mid=500,Floor=526;
    Window host;
    Rect bounds;
    Rect[] displays;
    internal Rect CurrentArea=>bounds;
    internal Point ToDesktop(Point local)=>new Point(host.Left+local.X,host.Top+local.Y);
    Point down,prior,grip,seat;
    double travel,pressedAt;
    ActionId pressed;
    bool headless;
    readonly ShakeMeter shake=new ShakeMeter();
    internal event Action<bool> MenuRequested;
    internal bool MenuOpen {get;private set;}
    internal Point Anchor=>new Point(host.Left+Mid,host.Top+Floor);
    internal Point Head=>stage.World(stage.Pet.Rig.Head.XY);
    internal bool Moving=>stage.Dragging;
    internal void Attach(Window window,bool isolated){
        host=window;headless=isolated;
        host.Width=Width;host.Height=Height;
        host.Content=this;
        var hwnd=new WindowInteropHelper(host).EnsureHandle();
        Desktop.Passive(host);
        HwndSource.FromHwnd(hwnd).AddHook(Filter);
        MouseLeave+=(a,b)=>{if(pressed==ActionId.None){stage.Over=ActionId.None;stage.BodyHover=false;}};
    }
    internal void SetDisplays(Rect[] areas,Rect study){
        CancelPointer();
        displays=areas;
        bounds=study;
        MoveTo(new Point(study.Right-Math.Min(182,Math.Max(120,study.Width*.1075)),study.Bottom-98));
    }
    // Use the pointer's monitor rather than the transparent host's center.
    // Desktop coordinates may be negative or contain gaps between work areas.
    Rect AreaAt(Point p){
        Rect best=bounds;
        double distance=double.PositiveInfinity;
        foreach(var area in displays){
            double dx=Math.Max(0,Math.Max(area.Left-p.X,p.X-area.Right));
            double dy=Math.Max(0,Math.Max(area.Top-p.Y,p.Y-area.Bottom));
            double d=dx*dx+dy*dy;
            if(d<distance){best=area;distance=d;}
        }
        return best;
    }
    internal void MoveTo(Point at){
        var wa=bounds;
        double side=77*stage.Scale+11;
        double x=Math.Max(wa.Left+side,Math.Min(wa.Right-side,at.X));
        double y=Math.Max(wa.Top+156*stage.Scale+9,Math.Min(wa.Bottom-68*stage.Scale-5,at.Y));
        // Keep the original grip through the seam. Clamp to a single work
        // area only when dropping so neither the face nor its prompt is lost.
        if(Moving&&displays.Length>1){x=at.X;y=at.Y;}
        host.Left=Math.Round(x-Mid);host.Top=Math.Round(y-Floor);
        stage.Work=new Rect(wa.Left-host.Left,wa.Top-host.Top,wa.Width,wa.Height);
        // The prompt stays reachable even when the pet is near a desktop edge.
        var area=stage.Work;
        double px=Mid,py=Floor-294;
        if(py<area.Top+118){px+=Mid>area.Left+area.Width/2?-254:254;py=Floor-104;}
        center=new Point(Math.Max(area.Left+153,Math.Min(area.Right-153,px)),Math.Max(area.Top+118,Math.Min(area.Bottom-113,py)));
    }
    internal void Tip(string text,double seconds=4){stage.Flash(text,seconds);InvalidateVisual();}
    internal void CloseMenu(){
        if(!MenuOpen)return;
        MenuOpen=false;MenuRequested?.Invoke(false);
    }
    internal void ToggleMenu(){
        if(IsSpeaking||pressed!=ActionId.None)return;
        stage.Toast="";
        MenuOpen=!MenuOpen;MenuRequested?.Invoke(MenuOpen);
        nextPaint=0;InvalidateVisual();
    }
    internal ActionId At(Point point){
        if(!Passive&&HasInvite&&session.Active!=null&&stage.BubbleOpacity>.65){
            var q=PromptPoint(point);
            if(CanClick(q))return skip.Contains(q)?ActionId.Skip:ActionId.Talk;
            if((point-bubble).Length<49||opened>.10&&new Rect(12,16,286,214).Contains(q))return ActionId.Open;
        }
        if(stage.Air.Hit(point)==ActionId.Open)return ActionId.Move;
        var k=stage.Pet.Hit(stage.Model(point));
        return k<0?(k==-1?ActionId.Move:ActionId.None):ActionId.ArmL+k;
    }
    IntPtr Filter(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x21){handled=true;return new IntPtr(3);}
        if(msg==0x84&&!IsMouseCaptured){
            long lp=l.ToInt64();
            var p=new Point((short)(lp&65535)/Desktop.Dpi-host.Left,(short)((lp>>16)&65535)/Desktop.Dpi-host.Top);
            if(At(p)==ActionId.None){handled=true;return new IntPtr(-1);}
        }
        return IntPtr.Zero;
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters ht){
        return At(ht.HitPoint)==ActionId.None?null:new PointHitTestResult(this,ht.HitPoint);
    }
    Point PromptPoint(Point local)=>local-(center-new Point(155,124));
    // Identical grip coordinates and distance thresholds to BuddyWindow. Only the
    // experiment menu and invitation use different commands.
    void Contact(){
        CloseMenu();stage.Dragging=true;Cursor=Cursors.SizeAll;
        int limb=BubbleArt.IsLimb(pressed)?(int)pressed-(int)ActionId.ArmL:-1;
        stage.Pet.Rig.Grab(limb,grip);
    }
    internal void BeginPointer(ActionId hit,Point point,Point cursor,int clicks){
        if(hit==ActionId.None||pressed!=ActionId.None)return;
        down=prior=cursor;seat=Anchor;travel=0;pressedAt=Now;
        if(clicks>=2&&hit==ActionId.Move){
            CloseMenu();stage.Pat(Now);return;
        }
        pressed=hit;
        if(hit==ActionId.Move||BubbleArt.IsLimb(hit)){
            grip=stage.Model(point);shake.Begin(cursor,Now);stage.Effort=0;
            if(hit!=ActionId.Move)Contact();
        }
    }
    internal void TrackPointer(Point cursor){
        if((!stage.Dragging&&pressed!=ActionId.Move)||(cursor-prior).Length<.55)return;
        Vector drift=cursor-down;travel=Math.Max(travel,drift.Length);
        if(!stage.Dragging){if(travel<4)return;Contact();}
        shake.Move(cursor,Now);
        var target=AreaAt(cursor);
        bool crossed=target!=bounds;
        bounds=target;
        double room=(bounds.Bottom-cursor.Y)/stage.Scale;
        Vector overflow=stage.Pet.Rig.Dynamics.Move(grip+drift/stage.Scale,room);
        var next=seat+overflow*stage.Scale;
        if(crossed||(next-Anchor).Length>.49)MoveTo(next);
        prior=cursor;
    }
    void CancelPointer(){
        if(pressed==ActionId.None)return;
        pressed=ActionId.None;
        bool landed=stage.Dragging;
        stage.Dragging=false;stage.Pet.Rig.Release();stage.Over=ActionId.None;stage.BodyHover=false;
        if(landed)MoveTo(Anchor);
        if(IsMouseCaptured)ReleaseMouseCapture();
    }
    internal void EndPointer(Point cursor){
        var hit=pressed;TrackPointer(cursor);
        CancelPointer();
        if(hit==ActionId.Move&&travel<4&&Now-pressedAt<.55)ToggleMenu();
        nextPaint=0;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(pressed!=ActionId.None)TrackPointer(Desktop.Mouse());
    }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e){
        if(!IsMouseCaptured&&At(e.GetPosition(this))!=ActionId.None){ToggleMenu();e.Handled=true;}
    }
    void Animate(Point p,double time){
        if(!headless&&pressed!=ActionId.None){
            if(Mouse.LeftButton!=MouseButtonState.Pressed)CancelPointer();else TrackPointer(Desktop.Mouse());
        }
        if(pressed==ActionId.None&&!IsSpeaking){
            var h=headless?ActionId.None:At(p);
            stage.Over=h;stage.BodyHover=h==ActionId.Move||BubbleArt.IsLimb(h);
            Cursor=h==ActionId.Move?Cursors.SizeAll:h==ActionId.None?null:Cursors.Hand;
        }
        stage.Update(time,false,p);
        bool quick=stage.Dragging||stage.Pet.Rig.Moving||stage.Eyes.InMotion;
        int delay=quick?16:!Passive&&HasInvite?23:40;
        if(timer.Interval.TotalMilliseconds!=delay)timer.Interval=TimeSpan.FromMilliseconds(delay);
        nextPaint=time+delay*.00070;
    }
    void DrawDesktop(DrawingContext d){
        double t=stage.Time;
        stage.Air.Time=t;stage.Air.Buttons.Clear();
        if(stage.Dragging||MenuOpen)return;
        string label=stage.Toast!=""&&t<stage.ShowUntil?stage.Toast:
           stage.BodyHover?(BubbleArt.IsLimb(stage.Over)?"拉拉手脚，松开回弹":"点我展开  ·  拖动我换位置"):null;
        if(label!=null&&(Passive||!HasInvite)){
            double x=Math.Max(stage.Work.Left+125,Math.Min(stage.Work.Right-125,Mid));
            stage.Air.Pill(d,x,Floor+26,label,ActionId.Open,C("D8664A"));
        }
    }
}
}
