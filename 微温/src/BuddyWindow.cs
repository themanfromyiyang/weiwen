using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading.Tasks;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class BuddyWindow : Window
    {
        const int MiddleX=500, Ground=526;
        internal readonly Scene Scene=new Scene();
        internal readonly Session State=new Session();
        readonly DispatcherTimer heartbeat=new DispatcherTimer(DispatcherPriority.Render);
        readonly Func<double> clock;
        readonly ShakeMeter shake=new ShakeMeter();
        internal StageArt Art;
        internal Preferences Config;
        internal SettingsWindow Settings;
        internal readonly bool Isolated;
        Voice mic;
        Point lastReplyPointer;
        ResponseLine hoverReply;
        double lastVoice, pressTime;
        Point origin, originalAnchor, previous, grip;
        Rub rubbing;
        ActionId pressed;
        double distance;
        bool shuttingDown,demoOnShake;
        internal double Now=>clock();
        bool wide;
        internal Point Anchor=>new Point(Left+Art.Anchor.X,Top+Art.Anchor.Y);

        public BuddyWindow(bool isolated=false):this(isolated,isolated?new Preferences():Preferences.Load(),ScreenArea.Current,Desktop.IdleSeconds,null,new OpenAiReader()){}
        internal BuddyWindow(bool isolated,Preferences options,FindSurface active,Func<double> idle,Func<double> seconds,OpenAiReader reader)
        {
            Isolated=isolated;
            var watch=Stopwatch.StartNew();
            findSurface=active;idleSeconds=idle;agent=reader;
            clock=seconds??(()=>watch.Elapsed.TotalSeconds);
            Config=options;
            State.Joined+=q=>{lesson.Asked(q);LogQuestion(q);};
            State.Interval=Config.Interval;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Title=Brand.Name;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
            AllowsTransparency=true; Topmost=true; Width=1000; Height=804;
            Left=0;Top=0;
            Content=Scene; UseLayoutRounding=true;
            TextOptions.SetTextRenderingMode(Scene,TextRenderingMode.Grayscale);
            PreviewMouseLeftButtonDown+=OnPress;
            PreviewMouseLeftButtonUp+=OnRelease;
            PreviewMouseRightButtonUp+=(s,e)=>{if(pressed==ActionId.None && Art.At(e.GetPosition(Scene))!=ActionId.None)OpenSettings();e.Handled=true;};
            PreviewMouseMove+=OnMove;
            MouseLeave+=(s,e)=>{if(pressed==ActionId.None){Art.Over=ActionId.None;Art.BodyHover=false;Scene.InvalidateVisual();}};
            LostMouseCapture+=(s,e)=>{if(pressed!=ActionId.None && !Scene.IsMouseCaptured) CancelGesture();};
            heartbeat.Tick+=(s,e)=>Tick();
            Closed+=(s,e)=>
            {
                shuttingDown=true;CompositionTarget.Rendering-=MenuFrame;heartbeat.Stop();CancelGesture();PauseReading(true);
                Settings?.Shutdown();
                if(!Isolated)TrayDetach();
            };
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var src=(HwndSource)PresentationSource.FromVisual(this);
            Desktop.Dpi=src.CompositionTarget.TransformToDevice.M11;
            src.AddHook(Filter);
            if(!Isolated)Desktop.Passive(this);
            Art=Scene.Art=new StageArt(State,Config,new Point(MiddleX,Ground),new Rect(0,0,Width,Height));
            if(!Isolated)LoadJournal();
            Home(); Art.Update(Now,true); Scene.InvalidateVisual();
            if(!Isolated)TrayAttach();
            heartbeat.Interval=TimeSpan.FromMilliseconds(40); heartbeat.Start();
        }
        IntPtr Filter(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(msg==0x84 && Art!=null && pressed==ActionId.None)
            {
                long lp=l.ToInt64();
                var here=new Point((short)(lp & 0xffff)/Desktop.Dpi-Left,(short)((lp>>16)&0xffff)/Desktop.Dpi-Top);
                if(Art.At(here)==ActionId.None) {handled=true;return new IntPtr(-1);}
            }
            return IntPtr.Zero;
        }
        public void MoveAnchor(Point a)
        {
            var wa=Desktop.WorkArea(a);
            double margin=77*Config.Scale+11;
            double x=Math.Max(wa.Left+margin,Math.Min(wa.Right-margin,a.X));
            double y=Math.Max(wa.Top+156*Config.Scale+9,Math.Min(wa.Bottom-68*Config.Scale-5,a.Y));
            // Only expand the transparent surface while bubbles are visible.
            Left=wide?wa.Left:Math.Round(x-MiddleX);Top=wide?wa.Top:Math.Round(y-Ground);
            Width=wide?wa.Width:1000;Height=wide?wa.Height:804;
            Art.Anchor=new Point(x-Left,y-Top);
            Art.Work=new Rect(wa.Left-Left,wa.Top-Top,wa.Width,wa.Height);
            Art.Viewport=new Rect(0,0,Width,Height);
        }
        void Home()
        {
            var wa=SystemParameters.WorkArea;
            MoveAnchor(new Point(wa.Right-136,wa.Bottom-99));
        }
        internal void Recall()
        {
            if(shuttingDown)return;
            if(Settings!=null){Settings.Activate();return;}
            Home();Show();
            Topmost=false;Topmost=true;
            Art.Flash("我在这儿  ·  右键设置",3.7);
        }
        internal void SleepNow()=>StopStudy(false);
        internal void EndStudy()=>StopStudy(true);
        void StopStudy(bool finish)
        {
            if(shuttingDown)return;
            demoOnShake=false;CancelGesture();PauseReading(finish);
            Art.AllowHint=false; Art.Menu=false;Art.ScreenStatus="";Art.Toast="";
            Settings?.Panel.RequireShake();
            if(finish){State.EndStudy(Now);Art.Flash("学习已结束，记录还在",3);}
            else State.Sleep(Now);
            Art.Air.ShowManual=false;Tick();
        }
        internal void WakeNow()
        {
            Art.AllowHint=false;Art.Menu=false;Art.Toast="";
            Art.AwakenedAt=Now;
            StartStudy(Config.Source);
            Art.Flash((Config.WholeDesktop?"整个桌面":"前台窗口")+(Config.Source==Mode.Cloud?" · 云端共读":" · 本机共读"),3.5);
        }
        internal void OpenSettings()
        {
            if(shuttingDown)return;
            if(Settings!=null){Settings.Activate();return;}
            Art.Menu=false;
            CancelGesture(); StopDialogue(); CancelThinking();StopScan();
            if(State.Live)State.SetPause(true,Now);
            var win=Settings=new SettingsWindow(Config,Anchor,agent.Usage);
            if(Isolated)win.Panel.Persist=p=>{};
            win.Panel.SetQuestionMode(State);

            win.Panel.ExitRequested+=Close;
            win.Panel.DemoRequested+=()=>{win.Close();ApplyAction(State.Live&&State.Mode==Mode.Demo?ActionId.Follow:ActionId.Sample);};
            win.Panel.AskRequested+=()=>{
                win.Close();
                if(State.Live){ApplyAction(ActionId.Ask);Tick();}
            };
            win.Panel.Applied+=(p,start)=>
            {
                demoOnShake=false;
                start=start && State.Live;
                bool refresh=State.Sharing && (Config.Source!=p.Source || Config.Endpoint!=p.Endpoint || Config.ApiKey!=p.ApiKey || Config.Model!=p.Model || Config.WholeDesktop!=p.WholeDesktop||Config.Dialogue!=p.Dialogue||Config.TextOnly!=p.TextOnly||Config.Interval!=p.Interval);
                if(Config.ApiKey!=p.ApiKey)account++;
                double old=Config.Scale;
                Config=Art.Config=p; State.Interval=p.Interval;
                if(old!=p.Scale){Art.Resize();MoveAnchor(Anchor);}
                if(refresh||start)SleepNow();
                win.Close();
                if(start)WakeNow();
                else if(refresh || State.Dozing)
                {
                    Art.Flash("设置已保存，摇醒后生效",3.6);
                }
                else Art.Flash("设置已保存",1.6);
                Tick();
            };
            win.Closed+=(s,e)=>{Settings=null;if(!shuttingDown){nextCheck=0;Tick();}};
            win.Show();win.Activate();
        }

        void OnPress(object sender,MouseButtonEventArgs e)
        {
            if(Art==null || Settings!=null || pressed!=ActionId.None)return;
            Point local=e.GetPosition(Scene);
            ActionId hit=Art.At(local);
            if(hit==ActionId.None)return;
            if(hit==ActionId.Talk)
            {
                var bubble=Art.Air.Pick(State,local);
                if(bubble==null)return;
                State.Select(bubble);
            }
            pressed=hit;
            origin=previous=Desktop.Mouse(); originalAnchor=Anchor;distance=0;
            pressTime=Now; rubbing=Rub.Move;
            if(!Mouse.Capture(Scene,CaptureMode.Element)) {pressed=ActionId.None;return;}
            if(Art.Menu && Art.Cluster.Grab(hit,local)){Scene.Cursor=Cursors.SizeAll;}
            else if(hit==ActionId.Move || BubbleArt.IsLimb(hit))
            {
                if(e.ClickCount>=2 && hit==ActionId.Move && !(Art.Menu&&Art.Cluster.Closing))
                {
                    CancelGesture();
                    if(Art.Menu)Art.Cluster.Reverse(Now);
                    Art.Pat(Now);Tick();e.Handled=true;return;
                }
                grip=Art.Model(local);shake.Begin(origin,Now);Art.Effort=0;
                // Pin the face only after the pointer crosses the drag threshold.
                if(hit!=ActionId.Move)BeginContact();
            }
            else if(hit==ActionId.Talk)BeginVoice();
            Tick();e.Handled=true;
        }

        void UpdatePointer(Point pt)
        {
            var hit=Art.At(pt);
            if(hit==ActionId.Talk)State.Select(Art.Air.Pick(State,pt));
            if(hit==Art.Over)return;
            Art.Over=hit;
            Art.BodyHover=hit==ActionId.Move||BubbleArt.IsLimb(hit);
            Scene.Cursor=hit==ActionId.Move?Cursors.SizeAll:hit==ActionId.None?Cursors.Arrow:Cursors.Hand;
            Scene.InvalidateVisual();
        }
        void OnMove(object sender,MouseEventArgs e)
        {
            if(Art==null)return;
            if(pressed==ActionId.None)UpdatePointer(e.GetPosition(Scene));
            else if(Art.Cluster.Holding)Art.Cluster.Pull(Desktop.Mouse()-origin);
            else if(Art.Dragging || pressed==ActionId.Move)Track(Desktop.Mouse());
        }
        void BeginContact()
        {
            Art.Dragging=true;Scene.Cursor=Cursors.SizeAll;
            var rig=Art.Pet.Rig;
            int limb=BubbleArt.IsLimb(pressed)?(int)pressed-(int)ActionId.ArmL:-1;
            rig.Grab(limb,grip);
        }
        void Track(Point cursor)
        {
            double now=Now;
            if((cursor-previous).Length<.55)return;
            Vector drift=cursor-origin;
            distance=Math.Max(distance,drift.Length);
            if(!Art.Dragging)
            {
                if(distance<4)return;
                BeginContact();
            }
            var gesture=shake.Move(cursor,now);
            if(gesture>rubbing) rubbing=gesture;
            if(State.Dozing) Art.Effort=Math.Max(Art.Effort,shake.Effort);
            double room=(Top+Art.Work.Bottom-cursor.Y)/Config.Scale;
            Vector overflow=Art.Pet.Rig.Dynamics.Move(grip+drift/Config.Scale,room);
            var next=originalAnchor+overflow*Config.Scale;
            if((next-Anchor).Length>.49)MoveAnchor(next);
            previous=cursor;
        }
        void OnRelease(object sender,MouseButtonEventArgs e)
        {
            if(pressed==ActionId.None)return;
            var hit=pressed;
            if(Art.Dragging || hit==ActionId.Move)Track(Desktop.Mouse());
            bool click=Art.Cluster.Holding?Art.Cluster.Release(Desktop.Mouse()-origin):hit==Art.At(e.GetPosition(Scene));
            pressed=ActionId.None; Art.Dragging=false;Art.Pet.Rig.Release();
            if(Scene.IsMouseCaptured)Scene.ReleaseMouseCapture();
            if(hit==ActionId.Talk)EndVoice(false);
            else if(hit==ActionId.Move||BubbleArt.IsLimb(hit))
            {
                if(State.Dozing && rubbing==Rub.Wake)
                {
                    if(demoOnShake){demoOnShake=false;State.EndStudy(Now);Art.AwakenedAt=Now;StartStudy(Mode.Demo);}
                    else WakeNow();
                }
                else if(State.Dozing && rubbing==Rub.Stir) State.Stir(Now);
                else if(distance<4 && Now-pressTime<.55)
                {
                    if(State.Dozing)Art.Flash(demoOnShake?"用力摇醒试一题":"抓住头，快速大幅来回摇",2.8);
                    else if(State.Live && hit==ActionId.Move)ToggleMenu();
                }
            }
            else if(click)ApplyAction(hit);
            Art.Over=ActionId.None; Art.BodyHover=false;
            Tick();e.Handled=true;
        }

        internal void ApplyAction(ActionId hit)
        {
            if(MenuAction(hit))return;
            switch(hit)
            {
                case ActionId.Open: ToggleMenu();break;
                case ActionId.Settings: OpenSettings();break;
                case ActionId.Stop: SleepNow();break;
                case ActionId.EndStudy: EndStudy();break;
                case ActionId.Follow:
                    if(State.Live){SleepNow();State.EndStudy(Now);WakeNow();}
                    break;
                case ActionId.Sample:
                    if(State.Dozing){demoOnShake=true;Art.Flash("用力摇醒试一题",4);}
                    else {
                        SleepNow();State.EndStudy(Now);
                        Art.AwakenedAt=Now;StartStudy(Mode.Demo);
                        Art.Flash("内置示例 · 不读屏",3);
                    }
                    break;
                case ActionId.CancelResponse:if(dialogueRequest!=null)StopDialogue();break;
                case ActionId.Skip:State.Finish(Now,false);break;
                case ActionId.Silent:State.Finish(Now,true);break;
                case ActionId.Close:if(Art.Menu&&!Art.Cluster.Closing)Art.Cluster.Reverse(Now);break;
                case ActionId.Ask:
                    State.QuietUntil=0;
                    Art.Menu=false;nextCheck=0;
                    if(State.Full || State.Merging)break;
                    State.ResumeStudy(Now);
                    if(State.Mode==Mode.Demo){RefreshGuard();State.Hurry();}
                    else if(State.Phase==Phase.Reading){manualElapsed=State.Elapsed;forceAsk=true;RefreshGuard();}
                    break;
            }
        }
        void ToggleMenu()
        {
            if(State.Phase==Phase.Responding || State.Phase==Phase.Dissolving || State.Phase==Phase.Listening || State.Merging)return;
            if(Art.Menu)Art.Cluster.Reverse(Now);
            else
            {
                RefreshJournal();
                Art.OpenMenu(Now);
                if(State.Sharing){CancelThinking();StopScan();}
            }
            nextCheck=0;
        }
        void CancelGesture()
        {
            pressed=ActionId.None;
            if(Art!=null){Art.Cluster.Release(new Vector());Art.Dragging=false; Art.Pet.Rig.Release();}
            if(Scene.IsMouseCaptured)Scene.ReleaseMouseCapture();
            EndVoice(true);
        }
        void BeginVoice()
        {
            lastVoice=Now;
            State.Listen(Now);
            Art.Air.MicOn=false;Art.Air.Level=0;Art.Air.Heard=false;
            if(!Isolated){ mic=new Voice(State.Semantic(Config));Art.Air.MicOn=mic.Start(); }
        }
        void EndVoice(bool cancel)
        {
            bool heard=false;byte[] wave=null;
            if(mic!=null)
            {
                mic.Dispose();heard=mic.Meter.Heard;
                wave=mic.TakeAudio(heard&&!cancel && State.Phase==Phase.Listening && State.Semantic(Config));mic=null;
            }
            if(State.Phase!=Phase.Listening)return;
            if(wave!=null){Art.Air.MicOn=false;Art.Air.ShowManual=false;Converse(wave);return;}
            State.Release(!cancel&&heard,Now);
            Art.Air.MicOn=false; Art.Air.ShowManual=!heard&&!cancel;
            if(!heard && !cancel)Art.Flash("可以再按住说，或点我说完了",3.2);
        }

        bool renderingMenu;
        TimeSpan lastFrame;
        void MenuFrame(object sender,EventArgs e)
        {
            var frame=((RenderingEventArgs)e).RenderingTime;
            if(frame==lastFrame||shuttingDown)return;
            lastFrame=frame;
            Tick();
        }

        internal void Tick()
        {
            if(Art==null||shuttingDown)return;
            double now=Now;
            if(pressed!=ActionId.None && Mouse.LeftButton!=MouseButtonState.Pressed)CancelGesture();
            if(AutoSleepDue(now)){SleepNow();return;}
            Point? pointer=null;
            if(Art.Dragging||(!Isolated&&State.Live&&IsVisible))pointer=Desktop.Mouse();
            if(Art.Dragging||pressed==ActionId.Move)Track(pointer??Desktop.Mouse());
            if(State.Phase==Phase.Listening)
            {
                if(now-lastVoice>120){CancelGesture(); Art.Air.ShowManual=true;}
                else if(mic!=null)
                {
                    mic.Poll();
                    Art.Air.Level=mic.Meter.Level; Art.Air.MicOn=mic.Opened;Art.Air.Heard=mic.Meter.Heard;
                }
            }
            if(IsVisible && State.Active!=null && !Art.Menu && Settings==null && pressed==ActionId.None)
            {
                // A drifting bubble can move under a still mouse without a WM_MOUSEMOVE.
                var cursor=pointer??Desktop.Mouse();
                var pt=new Point(cursor.X-Left,cursor.Y-Top);
                if(State.Phase==Phase.Responding && State.Reply!=null && Art.Air.Orb.Contains(pt,3))
                {
                    if((pt-lastReplyPointer).Length>2)hoverReply=State.Reply;
                    if(hoverReply==State.Reply)State.HoldReply(now);
                }
                else hoverReply=null;
                lastReplyPointer=pt;
                UpdatePointer(pt);
            }
            if(Art.Menu&&pointer.HasValue&&pressed==ActionId.None&&Settings==null)
                UpdatePointer(new Point(pointer.Value.X-Left,pointer.Value.Y-Top));
            Art.Air.Breath(State,now);
            RefreshGuard();
            if(State.Advance(now))GetQuestion();
            bool showOrbs=State.Active!=null && !(State.Dozing && Art.Air.Stored);
            if(IsVisible && showOrbs!=wide)
            {
                var old=Art.Anchor;
                wide=showOrbs;MoveAnchor(Anchor);
                Art.Cluster.ShiftLeaving(Art.Anchor-old);
            }
            Point? local=pointer.HasValue&&State.Live?new Point(pointer.Value.X-Left,pointer.Value.Y-Top):(Point?)null;
            Art.Update(now,false,local);
            RefreshOverlayMasks();
            Scene.InvalidateVisual();
            // Let WPF drive the menu once per frame. Resume the idle timer on exit.
            bool animate=Art.Transitioning&&IsVisible;
            if(animate!=renderingMenu)
            {
                renderingMenu=animate;
                if(animate){heartbeat.Stop();CompositionTarget.Rendering+=MenuFrame;}
                else{CompositionTarget.Rendering-=MenuFrame;heartbeat.Start();}
            }
            if(animate)return;
            var gap=(Art.Dragging||Art.Pet.Rig.Moving||Art.Eyes.InMotion||State.Merging)?16:
                (State.Phase==Phase.Dissolving||State.Phase==Phase.Listening||now-Art.AwakenedAt<1.1||
                 State.Phase==Phase.Stirring||State.Phase==Phase.Sleeping&&Art.LastPose.SleepBubble<.995||
                 Art.Air.Animating || State.Phase==Phase.Asking && now-Art.Born<2)?23:
                State.Phase==Phase.Sleeping?46:Art.LastPose.Focus>.05?32:42;
            if(heartbeat.Interval.TotalMilliseconds!=gap)heartbeat.Interval=TimeSpan.FromMilliseconds(gap);
        }
    }
}
