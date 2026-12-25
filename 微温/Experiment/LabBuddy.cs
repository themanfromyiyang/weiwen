using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static WeiWen.Ink;

namespace WeiWen
{
    // Embedded experiment surface. It owns a fresh local Session, never a desktop
    // monitor, journal or model client. Only the host can issue an invitation.
    internal sealed partial class LabBuddy : FrameworkElement
    {
        readonly Session session = new Session();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly DispatcherTimer timer;
        readonly Thermal.QuestionDrop drop = new Thermal.QuestionDrop();
        readonly StageArt stage;
        readonly Rect talk = new Rect(66, 158, 115, 35);
        readonly Rect skip = new Rect(186, 158, 58, 35);
        Point center = new Point(Mid, Floor-294);
        Point bubble;
        Question pending;
        string[] lines;
        string wavPath;
        Voice mic;
        double nextPaint, lastPaint, opened, inside, dpi = 1;
        bool issued, shown, expanded, retry, heard, noMic, skipping;

        public event Action<string,string> Signal;
        public bool HasInvite => pending != null || session.CanAnswer(session.Active) || IsSpeaking;
        public bool IsSpeaking => mic != null;
        public bool Recording => wavPath!=null && mic!=null && mic.Opened;
        public bool Passive { get; private set; }
        public void SetPassive(bool value)
        {
            if (value == Passive) return;
            if (value) {
                StopTalk();
                inside = -10;
                opened = 0;
                expanded = false;
                Cursor = null;
            }
            Passive = value;
            nextPaint = 0;
            InvalidateVisual();
        }
        double Now => clock.Elapsed.TotalSeconds;
        void Notify(string name, string detail = "") => Signal?.Invoke(name, detail);

        public LabBuddy()
        {
            Width = 1000;
            Height = 804;
            ClipToBounds = true;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            stage = new StageArt(session, new Preferences { Scale = 1.28 },
                                 new Point(Mid, Floor), new Rect(0, 0, Width, Height));
            timer = new DispatcherTimer(DispatcherPriority.Input);
            timer.Interval = TimeSpan.FromMilliseconds(24);
            timer.Tick += (s, e) => Step();
            Loaded += (s, e) => VisibilityChanged();
            Unloaded += (s, e) => { timer.Stop(); StopTalk(); };
            IsVisibleChanged += (s, e) => VisibilityChanged();
            Reset();
        }

        void VisibilityChanged()
        {
            if (!IsLoaded || !IsVisible)
            {
                timer.Stop();
                StopTalk();
                return;
            }
            dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            nextPaint = 0;
            timer.Start();
            Step();
        }

        public void Reset()
        {
            StopTalk();
            CloseMenu();
            wavPath = null;
            pending = null;
            issued = shown = expanded = retry = skipping = false;
            opened = nextPaint = 0;
            inside = -10;
            Cursor = null;
            double t = Now;
            session.EndStudy(t);
            session.Begin(Mode.Local, t);
            stage.Update(t, true);
            InvalidateVisual();
        }

        public void SetRecording(string wavPathOrNull)
        {
            if (IsSpeaking && !String.IsNullOrWhiteSpace(wavPathOrNull))
                throw new InvalidOperationException("请在讲解开始前设置录音文件。");
            wavPath = String.IsNullOrWhiteSpace(wavPathOrNull) ? null : wavPathOrNull;
        }

        public void Invite(int kind, string text)
        {
            if (kind < 1 || kind > 4) throw new ArgumentOutOfRangeException(nameof(kind));
            if (String.IsNullOrWhiteSpace(text)) throw new ArgumentException(nameof(text));
            if (issued || !session.StartQuestion(Now)) return;
            CloseMenu();
            issued = true;
            pending = new Question((Kind)(kind - 1), text);
            lines = BubbleArt.Lines(text, 13);
            nextPaint = 0;
        }

        void Step()
        {
            if (IsSpeaking)
            {
                mic.Poll();
                if (!mic.Opened && !noMic)
                {
                    noMic = true;
                    Notify("fault", "麦克风已断开");
                }
                if (IsSpeaking)
                {
                    stage.Air.Level = mic.Meter.Level;
                    if (!heard && mic.Meter.Heard)
                    {
                        heard = true;
                        Notify("voice");
                    }
                }
            }
            double t = Now;
            if (t < nextPaint) return;
            double dt = Math.Max(0, Math.Min(.1, t - lastPaint));
            lastPaint = t;
            nextPaint = t + (session.Phase == Phase.Reading && !HasInvite ? .048 : .02);
            var pointer = headless ? new Point(Mid-120,Floor-110) : Mouse.GetPosition(this);
            if (Passive)
            {
                // Remain on the desktop, without progressing, showing or accepting a prompt.
                Animate(pointer, t);
                InvalidateVisual();
                return;
            }
            session.Advance(t);
            if (pending != null && t - session.Since >= .25)
            {
                session.Present(pending, session.Generation, t);
                pending = null;
            }
            Animate(pointer, t);
            if (session.Active != null && session.Phase != Phase.Dissolving)
            {
                // Keep the floating drop in a narrow, predictable berth above the
                // character. Expanded text and controls follow its current monitor.
                double age = t - session.Active.Born;
                Point tip = stage.World(stage.Pet.Rig.Bead.XY);
                double rise = Smooth(age / .57);
                var target = center + new Vector(16 * Math.Sin(age), 9 * Math.Sin(age * 1.64));
                bubble = tip + (target - tip) * rise;
                if (age >= .45 && !shown)
                {
                    shown = true;
                    Notify("shown");
                }
                bool over = !MenuOpen && !stage.Dragging && IsMouseOver && ((pointer - bubble).Length < 47 ||
                    opened > .12 && new Rect(14, 21, 282, 206).Contains(PromptPoint(pointer)));
                if ((shown && over) || IsSpeaking) inside = t;
                bool focus = t - inside < .32 || IsSpeaking;
                opened = Sat(opened + dt * (focus ? 4.8 : -4.1));
                if (!expanded && opened > .85)
                {
                    expanded = true;
                    Notify("expand");
                }
                else if (expanded && opened <= .12)
                {
                    expanded = false;
                    Notify("collapse");
                }
            }
            InvalidateVisual();
        }

        bool CanClick(Point point) => !Passive && expanded && opened >= .85 && session.CanAnswer(session.Active)
                                     && (talk.Contains(point) || skip.Contains(point));

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            var p = e.GetPosition(this);
            var hit = At(p);
            if (hit==ActionId.None || hit==ActionId.Open || !CaptureMouse()) return;
            e.Handled = true;
            if(hit!=ActionId.Talk&&hit!=ActionId.Skip){
                BeginPointer(hit,p,Desktop.Mouse(),e.ClickCount);
                if(pressed==ActionId.None) ReleaseMouseCapture();
                return;
            }
            CloseMenu();
            skipping = hit==ActionId.Skip;
            if (skipping) return;
            retry = heard = noMic = false;
            session.Listen(Now);
            mic = new Voice(wavPath != null);
            Notify("press");
            if (!IsSpeaking) return;
            noMic = !mic.Start();
            stage.Air.MicOn = !noMic;
            if (noMic) Notify("fault", "麦克风不可用，请暂停并检查设备");
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!IsMouseCaptured) return;
            e.Handled = true;
            if(pressed!=ActionId.None){EndPointer(Desktop.Mouse());return;}
            if (skipping && skip.Contains(PromptPoint(e.GetPosition(this))) && session.CanAnswer(session.Active))
            {
                session.Finish(Now, false);
                Notify("skip");
            }
            StopTalk();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (!IsMouseCaptured) { CancelPointer(); StopTalk(); }
        }

        public void StopTalk()
        {
            var take = mic;
            mic = null;
            skipping = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (take == null) return;
            take.Dispose();
            stage.Air.MicOn = false;
            stage.Air.Level = 0;
            bool detected = take.Meter.Heard;
            retry = !detected && !noMic;
            session.Release(!retry, Now);
            string path = wavPath;
            byte[] wave = take.TakeAudio(path != null);
            if (detected && !heard) Notify("voice");
            Notify("release", detected ? "voice" : noMic ? "no_mic" : "silent");
            if (wave == null) {
                if (path != null && !noMic) Notify("fault","未收到讲解录音，请检查麦克风");
                return;
            }
            try
            {
                string file = Save(path, wave);
                Notify("audio", file);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                Notify("fault", "未能保存录音 · " + ex.Message);
            }
            finally { Array.Clear(wave, 0, wave.Length); }
        }

        static string Save(string path, byte[] wave)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(folder);
            string stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(path));
            for (int i = 1; ; i++)
            {
                string file = stem + (i == 1 ? "" : "_" + i.ToString("00")) + ".wav";
                FileStream output;
                try { output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
                catch (IOException) when (File.Exists(file) && i < 1000) { continue; }
                using (output) { output.Write(wave, 0, wave.Length); output.Flush(true); }
                return file;
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            if (!Passive && HasInvite) d.DrawRectangle(Brushes.Transparent, null, new Rect(center.X-148,center.Y-113,296,226));
            d.PushTransform(new TranslateTransform(stage.Origin.X, stage.Origin.Y));
            d.PushTransform(new ScaleTransform(stage.Scale, stage.Scale));
            stage.Pet.Composite(d, stage.LastPose);
            d.Pop();
            d.Pop();
            DrawDesktop(d);
            if (Passive || session.Active == null) return;
            int k = (int)session.Question.Kind;
            double t = stage.Time;
            double age = Math.Max(0, t - session.Active.Born);
            double vanish = session.Phase == Phase.Dissolving ? Sat((t - session.Since) / .88) : 0;
            double reveal = Smooth(opened);
            Point tip = stage.World(stage.Pet.Rig.Bead.XY);
            Point place = bubble + (center - bubble) * reveal;
            double loosen = 1 - Smooth((age - .07) / .22);
            double size = (6 + 32 * Smooth(age / .54)) * (1 + .043 * Math.Sin(2.9 * age));
            d.PushOpacity(stage.BubbleOpacity * (1 - Smooth(vanish * 1.8)));
            if (vanish < .56)
            {
                drop.Draw(d, k, place, tip, t, Lerp(size, 143, reveal), Lerp(size, 108, reveal),
                          loosen, reveal, .06 * Math.Sin(t * 1.8));
            }
            if (opened > .6)
            {
                d.PushOpacity(Smooth((opened - .6) / .4) * (1 - Smooth(vanish * 4)));
                d.PushTransform(new TranslateTransform(center.X-155,center.Y-124));
                DrawPrompt(d, k);
                d.Pop();
                d.Pop();
            }
            if (shown)
            {
                string hint = IsSpeaking ? "讲完松开" : opened >= .7 ? "移开鼠标，待会儿还能再看" : "鼠标移到气泡上看问题";
                Center(d, hint, Math.Max(stage.Work.Left+118,Math.Min(stage.Work.Right-118,Mid)), Floor+30, 13, Hint, false, dpi);
            }
            d.Pop();
            if (vanish > 0)
            {
                for (int j = 0; j < 35; j++)
                {
                    double a = j * 2.39996;
                    double r = Math.Sqrt((j + 1) / 35.0) * (1 + vanish * .6);
                    Spot(d, Palette[k], center.X + Math.Cos(a) * r * 118, center.Y + Math.Sin(a) * r * 75 - 20 * vanish,
                         2 + j % 4, .48 * Math.Sin(vanish * Math.PI));
                }
            }
        }

        void DrawPrompt(DrawingContext d, int k)
        {
            for (int i = 0; i < lines.Length; i++)
                Center(d, lines[i], 155, 106 + (i - (lines.Length - 1) * .5) * 25, 16.3, Text, false, dpi);
            var pointer = headless ? new Point(Mid-120,Floor-110) : Mouse.GetPosition(this);
            pointer=PromptPoint(pointer);
            if (IsSpeaking)
            {
                if (noMic) Center(d, "未录音，请联系实验员", 155, 175, 13, Dark[k], true, dpi);
                else
                {
                    for (int i = 0; i < 9; i++)
                    {
                        double h = 1.9 + stage.Air.Level * 10 * Math.Abs(Math.Sin(stage.Time * 16 + .65 * i));
                        Line(d, Stroke(Dark[k], 2.6), 107 + 4 * i, 175 - h, 107 + 4 * i, 175 + h);
                    }
                    Center(d, "我在听", 179, 175, 14, Dark[k], true, dpi);
                }
                return;
            }
            d.DrawRoundedRectangle(B(Dark[k], talk.Contains(pointer) ? 1 : .91), null, talk, 17, 17);
            Microphone(d, 87, 175, Colors.White);
            Center(d, retry ? "再按住说" : "按住说话", 134, 175, 14, Colors.White, true, dpi);
            if (skip.Contains(pointer)) d.DrawRoundedRectangle(B(Dark[k], .09), null, skip, 17, 17);
            Center(d, "跳过", 214, 175, 14, Dark[k], false, dpi);
        }
    }
}
