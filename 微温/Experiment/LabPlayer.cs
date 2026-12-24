using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static WeiWen.LabUI;

namespace WeiWen
{
    // Native, owned video window. Only UserToggle and UserSeek report learner
    // playback actions. The host may pause/play without creating Y opportunities.
    internal sealed class LabPlayer : Window
    {
        const double Cut = 90, End = 180;
        readonly Grid video = new Grid { Background = B("11111A"), ClipToBounds = true };
        readonly Grid controls = new Grid { Height = 54, Background = Brushes.Transparent };
        readonly TextBlock heading = Txt("", 16, Charcoal, true);
        readonly TextBlock time = Txt("00:00", 14, Charcoal, true);
        readonly TextBlock notice = Txt("", 17, "E6E4EB", true);
        readonly Border curtain;
        readonly Button toggle, audio, panel, pauseRun;
        bool trialMode;
        public void SetTrial(bool show){trialMode=show;LayoutBar();}
        void LayoutBar(){
            panel.Visibility=trialMode?Visibility.Visible:Visibility.Collapsed;
            int right=(trialMode?123:0)+119;
            var available=(Content is Grid root&&root.ActualWidth>0?root.ActualWidth:ActualWidth)-right;
            controls.Margin=new Thickness(available<805?129:Math.Min(345,available*.39),0,right,0);
            volume.Width=available<580?36:72;
            audio.Visibility=available<520?Visibility.Collapsed:Visibility.Visible;
            volume.Visibility=available<520?Visibility.Collapsed:Visibility.Visible;
            SyncHeading();
        }
        readonly Scrubber progress, volume;
        readonly DispatcherTimer pulse = new DispatcherTimer(DispatcherPriority.Render);
        readonly Stopwatch clock = Stopwatch.StartNew();
        MediaElement media;
        double position, watched, deferredResume, interaction, level = .7, openedAt, lastChange;
        bool unlocked, held, finished, allowClose, enabled, fading, failed, started;

        public event Action<string,double,double> Signal;
        public double Position => position;
        public bool Ready { get; private set; }
        public bool Playing { get; private set; }
        public string Error { get; private set; } = "";
        bool Interactive => enabled && Ready && !held && !finished;
        public bool ControlsEnabled
        {
            get => enabled;
            set { enabled = value; SyncControls(); }
        }
        double Now => clock.Elapsed.TotalSeconds;
        void Report(string name) => Signal?.Invoke(name, position, position);

        public LabPlayer()
        {
            Title = "微课";
            Width = 960;
            Height = 594;
            ResizeMode = ResizeMode.CanResize;
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = LabHeat.Header;
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            SourceInitialized += (s, e) =>
            {
                // DWM ignores the corner preference on versions before Windows 11.
                int round = 2;
                DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, sizeof(int));
            };
            Closing += (s,e) =>
            {
                if (!allowClose) { e.Cancel = true; Dispatcher.BeginInvoke((Action)(()=>Report("exit"))); }
            };
            Closed += (s,e) => Unload();
            PreviewKeyDown += KeyAction;
            MouseMove += (s,e) => WakeBar();
            IsVisibleChanged += (s,e) => { if (!IsVisible) Pause(); };
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) });
            layout.RowDefinitions.Add(new RowDefinition());
            pauseRun=Btn("暂停学习",()=>Report("pause_run"),90,Stone,Charcoal,36,14);
            pauseRun.Focusable=false;pauseRun.Padding=new Thickness(3,0,3,0);
            pauseRun.ToolTip="暂停学习和计时。仅暂停视频请用左侧播放键或空格。";
            panel=Btn("实验员面板",()=>Report("panel"),113,Light,Teal,36,14);
            panel.Margin=new Thickness(0,0,8,0);panel.Focusable=false;panel.Padding=new Thickness(4,0,4,0);
            var rule = Box(null, Line, 0, 0);
            rule.Width = 1;
            rule.Height = 19;
            heading.TextWrapping = TextWrapping.NoWrap;
            var header = Space(Ends(Row(Logo("微课",false), Space(rule,17,0,17), heading),Row(panel,pauseRun)),21,0,15);
            layout.Children.Add(header);
            Grid.SetRow(video, 1);
            layout.Children.Add(video);
            Content = layout;

            var click = new Border { Background = Brushes.Transparent };
            click.MouseLeftButtonDown += (s,e) => { e.Handled = true; if (e.ClickCount == 1) UserToggle(); };
            video.Children.Add(click);
            // Burned-in captions and diagrams must remain visible even during scrubbing.
            // On a compact display the toolbar temporarily takes the place of the title.
            layout.SizeChanged += (s,e) => LayoutBar();
            progress = new Scrubber(false, v => UserSeek(v * End));
            progress.Preview += v => time.Text = Clock(v * End);
            progress.Cancelled += () => time.Text = Clock(position);
            volume = new Scrubber(true, AdjustVolume) { Width = 80, Value = level, Limit = 1 };
            toggle = IconButton("\uE768", "播放或暂停  ·  空格", UserToggle, 19);
            var back = IconButton("\uE7A7", "回看 10 秒  ·  ←", () => UserSeek(position - 10), 17);
            back.Content = Row(new TextBlock {Text="\uE7A7",FontFamily=back.FontFamily,VerticalAlignment=VerticalAlignment.Center},
                               Space(Txt("10 秒", 13, Mauve),4));
            back.Width = 64;
            audio = IconButton("\uE995", "静音或恢复  ·  ↑ ↓ 调整音量", () => AdjustVolume(level < .01 ? .7 : 0), 16);
            volume.Preview += v => audio.Content = v < .01 ? "\uE74F" : "\uE995";
            volume.Cancelled += () => audio.Content = level < .01 ? "\uE74F" : "\uE995";
            var left = Row(toggle, back, Space(time,10), Space(Txt("/ 03:00",14,Mauve),6));
            var right = Row(audio, volume);
            var bar = new DockPanel();
            DockPanel.SetDock(left,Dock.Left);
            DockPanel.SetDock(right,Dock.Right);
            bar.Children.Add(left);
            bar.Children.Add(right);
            bar.Children.Add(Space(progress,12,0,6));
            controls.Children.Add(bar);
            layout.Children.Add(controls);
            curtain = Box(Align(notice), "14151F", 0, 0);
            video.Children.Add(curtain);
            pulse.Interval = TimeSpan.FromMilliseconds(14);
            pulse.Tick += (s,e) => Tick();
            LayoutBar();SyncControls();
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);

        static Button IconButton(string glyph, string tip, Action click, int size, bool main = true)
        {
            var b = Btn(glyph, click, 40, "00000000", main ? Charcoal : Mauve, 40, size);
            b.FontFamily = new FontFamily("Segoe MDL2 Assets");
            b.FontWeight = FontWeights.Normal;
            b.Padding = new Thickness(0);
            b.Focusable = false;
            b.ToolTip = tip;System.Windows.Automation.AutomationProperties.SetName(b,tip);
            b.MouseEnter += (s,e) => b.Background = B(Stone);
            b.MouseLeave += (s,e) => b.Background = Brushes.Transparent;
            return b;
        }

        void Mask(string label)
        {
            notice.Text = label ?? "";
            curtain.Visibility = label == null ? Visibility.Collapsed : Visibility.Visible;
        }

        public void Load(int unit, string path, double resumeAt = 0)
        {
            Unload();
            heading.Text = LabMaterials.Titles[unit];
            Title = heading.Text + " · 微课";
            Mask("正在准备视频…");
            position = watched = Math.Max(0, Math.Min(End, resumeAt));
            media = new MediaElement {
                LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual,
                Stretch = Stretch.Uniform, ScrubbingEnabled = true, Volume = level, IsHitTestVisible = false
            };
            media.MediaOpened += Opened;
            media.MediaFailed += MediaFailure;
            media.MediaEnded += MediaEnd;
            video.Children.Insert(0, media);
            openedAt = Now;
            pulse.Start();
            try
            {
                if (!File.Exists(path)) { Fail("找不到本节视频，请检查材料目录。"); return; }
                media.Source = new Uri(Path.GetFullPath(path), UriKind.Absolute);
                media.Pause();
            }
            catch (Exception e) { Fail(e.Message); }
        }

        void Opened(object sender, RoutedEventArgs e)
        {
            if (sender != media || failed || Ready) return;
            if (!media.HasVideo || !media.HasAudio || !media.NaturalDuration.HasTimeSpan ||
                Math.Abs(media.NaturalDuration.TimeSpan.TotalSeconds - End) > .2)
            {
                Fail("视频缺少音画轨道或时长不符，请检查三分钟正式成片。");
                return;
            }
            if (!unlocked && position > Cut)
            {
                // A recovery controller may wait for ready before unlocking segment 2.
                deferredResume = position;
                position = watched = Cut;
            }
            Ready = true;
            if (position > 0) media.Position = TimeSpan.FromSeconds(position);
            Mask(null);
            SyncControls();
            Refresh();
            Report("ready");
        }

        void MediaFailure(object sender, ExceptionRoutedEventArgs e)
        {
            if (sender == media) Fail(e.ErrorException?.Message ?? "视频解码失败");
        }
        void Fail(string error)
        {
            if (failed) return;
            failed = true;
            Error = error;
            pulse.Stop();
            Ready = Playing = false;
            if (media != null) media.Close();
            Mask("视频暂时无法播放，请联系实验员");
            SyncControls();
            Report("fault");
        }
        public void ResetVolume(){level=.7;volume.Value=level;audio.Content="\uE995";if(media!=null)media.Volume=level;}
        public void Unload()
        {
            pulse.Stop();
            Ready = Playing = enabled = unlocked = held = finished = failed = started = false;
            if (media != null)
            {
                media.MediaOpened -= Opened;
                media.MediaFailed -= MediaFailure;
                media.MediaEnded -= MediaEnd;
                media.Close();
                video.Children.Remove(media);
                media = null;
            }
            position = watched = deferredResume = 0;
            Error = "";
            SyncControls();
            Mask("");
            Refresh();
        }

        public void AllowClose() => allowClose = true;
        public void Play()
        {
            if (!Ready || Playing || held || finished) return;
            if (!unlocked && position >= Cut) { HoldBoundary(); return; }
            if (position >= End) { Finish(); return; }
            lastChange = Now;
            media.Play();
            // The WPF media pipeline can reset a pre-open seek on first Play.
            if (!started && position > 0) media.Position = TimeSpan.FromSeconds(position);
            started = Playing = true;
            WakeBar();
            Refresh();
        }
        public void Pause()
        {
            if (!Playing) return;
            media.Pause();
            Playing = false;
            SyncPosition();
            WakeBar();
            Refresh();
        }
        public void UnlockExample()
        {
            unlocked = true;
            held = false;
            if (Ready && deferredResume > 0)
            {
                Seek(deferredResume);
                deferredResume = 0;
            }
            if (Ready && !finished) Mask(null);
            SyncControls();
        }
        internal void MoveForOperator(double target)
        {
            if(!Ready||held||finished)return;
            Seek(Math.Min(unlocked?End:Cut,Math.Max(position,target)));
            Refresh();
        }
        public void DemoJump()
        {
            if (!Ready || held || finished) return;
            Seek((unlocked ? End : Cut) - .5);
        }

        internal void UserSpace()=>UserToggle();
        void UserToggle()
        {
            if (!Interactive) return;
            if (Playing) { Pause(); Report("pause"); }
            else { Play(); if (Playing) Report("play"); }
        }
        void UserSeek(double seconds)
        {
            if (!Interactive) return;
            double from = position, to = Math.Max(0, Math.Min(seconds, watched));
            if (Math.Abs(to - from) < .01) return;
            Seek(to);
            Signal?.Invoke(to < from ? "rewind" : "seek", from, to);
        }
        void Seek(double target)
        {
            position = target;
            watched = Math.Max(position, watched);
            lastChange = Now;
            media.Position = TimeSpan.FromSeconds(target);
            WakeBar();
            Refresh();
        }
        void AdjustVolume(double next)
        {
            if (!Interactive) return;
            double old = level;
            level = Math.Max(0, Math.Min(1, next));
            volume.Value = media.Volume = level;
            audio.Content = level < .01 ? "\uE74F" : "\uE995";
            WakeBar();
            if (old != level) Signal?.Invoke("volume", old, level);
        }
        void KeyAction(object sender, KeyEventArgs e)
        {
            if (!Interactive || Keyboard.Modifiers != ModifierKeys.None) return;
            switch (e.Key)
            {
                case Key.Space: if (!e.IsRepeat) UserToggle(); break;
                case Key.Left: if (!e.IsRepeat) UserSeek(position - 10); break;
                case Key.Right: if (!e.IsRepeat) UserSeek(position + 10); break;
                case Key.Up: AdjustVolume(level + .05); break;
                case Key.Down: AdjustVolume(level - .05); break;
                default: return;
            }
            e.Handled = true;
        }
        void WakeBar()
        {
            interaction = Now;
            SetFade(false);
        }
        void SetFade(bool hide)
        {
            if (hide == fading) return;
            fading = hide;
            SyncHeading();
            controls.IsHitTestVisible = !hide;
            controls.BeginAnimation(OpacityProperty, new DoubleAnimation(hide ? 0 : 1, TimeSpan.FromMilliseconds(150)));
        }
        void SyncHeading()
        {
            heading.Visibility = controls.Margin.Left<180 && !fading && controls.Visibility == Visibility.Visible ? Visibility.Hidden : Visibility.Visible;
        }
        void SyncControls()
        {
            if (!Interactive) { progress.Cancel(); volume.Cancel(); }
            controls.Visibility = Interactive ? Visibility.Visible : Visibility.Hidden;
            if (Interactive) WakeBar();
            SyncHeading();
        }
        void Refresh()
        {
            if (!progress.Dragging) time.Text = Clock(position);
            progress.Limit = watched / End;
            progress.Value = position / End;
            toggle.Content = Playing ? "\uE769" : "\uE768";
        }
        void SyncPosition()
        {
            double p = Math.Max(0, Math.Min(unlocked ? End : Cut, media.Position.TotalSeconds));
            if (Math.Abs(position - p) > .001) lastChange = Now;
            position = p;
            watched = Math.Max(position, watched);
        }
        void Tick()
        {
            if (!Ready)
            {
                if (Now - openedAt > 12) Fail("视频载入超时。");
                return;
            }
            if (!Playing) return;
            SyncPosition();
            // Cover the content before the first frame of the example segment.
            if (!unlocked && position >= Cut - .035) { HoldBoundary(); return; }
            if (position >= End - .015) { Finish(); return; }
            if (Now - lastChange > 8) { Fail("视频进度停止，请检查播放设备。"); return; }
            if (Now - interaction > 1.7 && !controls.IsMouseOver && !controls.IsMouseCaptureWithin) SetFade(true);
            Refresh();
        }
        void HoldBoundary()
        {
            if (held || unlocked || !Ready) return;
            held = true;
            Mask("");
            media.Pause();
            Playing = false;
            position = watched = Cut;
            media.Position = TimeSpan.FromSeconds(Cut);
            SyncControls();
            Refresh();
            Report("boundary");
        }
        void MediaEnd(object sender, RoutedEventArgs e)
        {
            if (sender == media && Ready && !finished) Finish();
        }
        void Finish()
        {
            if (finished || !Ready) return;
            if (!unlocked || position < End - 1) { Fail("视频提前结束，请核查本轮记录。"); return; }
            finished = true;
            Mask("");
            Playing = false;
            media.Pause();
            position = watched = End;
            SyncControls();
            Refresh();
            Report("ended");
        }

        // The playhead is preview-only until mouse-up. One drag therefore yields
        // at most one seek, with no synthetic pause or repeated rewind signals.
        sealed class Scrubber : FrameworkElement
        {
            readonly bool sound;
            readonly Action<double> commit;
            double limit, value, draft;
            public event Action<double> Preview;
            public event Action Cancelled;
            public bool Dragging { get; private set; }
            public double Limit { get => limit; set { limit = value; InvalidateVisual(); } }
            public double Value { get => value; set { this.value = value; InvalidateVisual(); } }
            public Scrubber(bool sound, Action<double> commit)
            {
                this.sound = sound;
                this.commit = commit;
                Height = 22;
                VerticalAlignment = VerticalAlignment.Center;
                Cursor = Cursors.Hand;
                MouseEnter += (s,e) => InvalidateVisual();
                MouseLeave += (s,e) => InvalidateVisual();
                LostMouseCapture += (s,e) => Cancel();
                MouseLeftButtonDown += (s,e) =>
                {
                    e.Handled = true;
                    if (!CaptureMouse()) return;
                    Dragging = true;
                    Update(e);
                };
                MouseMove += (s,e) => { if (Dragging) Update(e); };
                MouseLeftButtonUp += (s,e) =>
                {
                    e.Handled = true;
                    if (!Dragging) return;
                    Update(e);
                    Dragging = false;
                    ReleaseMouseCapture();
                    commit(draft);
                    InvalidateVisual();
                };
            }
            public void Cancel()
            {
                if (!Dragging) return;
                Dragging = false;
                if (IsMouseCaptured) ReleaseMouseCapture();
                Cancelled?.Invoke();
                InvalidateVisual();
            }
            void Update(MouseEventArgs e)
            {
                draft = Math.Max(0, Math.Min(limit, (e.GetPosition(this).X - 6) / Math.Max(1, ActualWidth - 12)));
                Preview?.Invoke(draft);
                InvalidateVisual();
            }
            protected override void OnRender(DrawingContext d)
            {
                d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
                double x = Math.Max(1, ActualWidth - 12);
                double n = Dragging ? draft : value;
                double h = IsMouseOver || Dragging ? 5 : 3;
                void Bar(double fraction, string color)
                {
                    d.DrawRoundedRectangle(B(color), null, new Rect(6, 11 - h / 2, x * fraction, h), h / 2, h / 2);
                }
                Bar(1, "E6E4EB");
                if (!sound) Bar(limit, "B6B5CA");
                if(sound)Bar(n,Mauve);else d.DrawRoundedRectangle(LabHeat.Signal,null,new Rect(6,11-h/2,x*n,h),h/2,h/2);
                d.DrawEllipse(B(sound ? Mauve : Accent), null, new Point(6 + x * n, 11), h + 1.5, h + 1.5);
            }
        }
    }
}
