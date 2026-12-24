using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace WeiWen
{
    internal sealed partial class BuddyWindow
    {
        const double AutoSleepSeconds=120,FirstCheck=15,SegmentSeconds=60;
        readonly ReadingMemory memory=new ReadingMemory();
        Lesson lesson=new Lesson();
        IReadingSurface selection;
        readonly FindSurface findSurface;
        readonly Func<double> idleSeconds;
        readonly OpenAiReader agent;
        CancellationTokenSource request,scan;
        double lastMotionAt,lastStudyAt,nextCheck,nextScan,wokeAt,notesFrom;
        double confirmed,completed,checkpoint,manualElapsed,retryAfter;
        bool forceAsk,confirmedHere,rejected;

        void StopRequest(){var c=request;request=null;c?.Cancel();}
        void StopScan(){var c=scan;scan=null;c?.Cancel();}
        void CancelThinking()
        {
            StopRequest();
            if(State.Sharing && State.Phase==Phase.Thinking)
                State.ResumeAt(Now,forceAsk?manualElapsed:confirmed);
            forceAsk=false;
        }
        void ResetSegment()
        {
            lesson.Gap="";Art.Puzzled=false;Art.RealizedAt=double.NegativeInfinity;
            confirmedHere=false;
            checkpoint=confirmed+FirstCheck;
            notesFrom=Now;
        }
        void ClearWindow()
        {
            StopScan();CancelThinking();
            if(State.Sharing && State.Phase==Phase.Reading)
            {
                if(State.Mode==Mode.Local)SaveLocal();
                State.ResumeAt(Now,confirmed);
            }
            State.ForgetProposal();
            lastEvidence=null;memory.Clear();selection=null;nextScan=retryAfter=0;rejected=false;
            ResetSegment();
        }

        internal void StartStudy(Mode mode,Entry restore=null,bool manual=false)
        {
            if(State.Live)SleepNow();
            scope=ReadingScope(mode);
            BeginEntry(mode,restore,manual);
            Art.Toast="";Art.ScreenStatus="";Art.Menu=false;Art.Air.ShowManual=false;
            Mist.Prewarm();
            wokeAt=lastMotionAt=lastStudyAt=Now;
            State.Begin(mode,wokeAt);
            if(restore!=null)RestoreEntry(restore);
            Tick();
        }
        bool AutoSleepDue(double now)
        {
            if(!State.Live)return false;
            if(Art.Menu && idleSeconds()<AutoSleepSeconds){lastStudyAt=now;return false;}
            if(State.Phase==Phase.Listening || State.Phase==Phase.Responding)
            {
                lastMotionAt=lastStudyAt=now;
                return false;
            }
            if(State.Phase==Phase.Dissolving && State.Acknowledged)lastMotionAt=lastStudyAt=State.Since;
            return (now-lastMotionAt>=AutoSleepSeconds && idleSeconds()>=AutoSleepSeconds) ||
                (State.Sharing && now-lastStudyAt>=AutoSleepSeconds);
        }
        void ScanFailure(string message)
        {
            if(shuttingDown)return;
            SleepNow();
            Art.Flash(message,8);
        }
        void SaveLocal()
        {
            if(!confirmedHere || State.Elapsed<=confirmed)return;
            string segment=memory.Notes(Now,notesFrom);
            lesson.Remember(completed+State.Elapsed,"","",segment);
            if(selection!=null && selection.StillCurrent() && !memory.Hidden)
                QuestionFusion.Local(State,lesson,segment,Now);
            confirmed=State.Elapsed;notesFrom=Now;
        }
        void RefreshGuard()
        {
            if(!State.Live)return;
            memory.ExpireImages(Now);
            State.Held=Now<State.QuietUntil || Art.Menu || Settings!=null || Art.Dragging || Art.ReadingBubble;
            if(State.Held || State.Merging || Art.Air.InFlight)
            {
                State.SetPause(true,Now);nextCheck=0;
                StopScan();CancelThinking();
                return;
            }
            if(!State.Sharing){State.SetPause(false,Now);return;}
            if(State.Fusion!=null && !State.Merging && (selection==null || !selection.StillCurrent()))
                State.ForgetProposal();
            if(State.Phase!=Phase.Reading && State.Phase!=Phase.Thinking)
            {
                StopScan();State.SetPause(false,Now);return;
            }
            if(Now<nextCheck)return;
            double now=Now;
            nextCheck=now+.22;
            if(Isolated){State.SetPause(true,now);Art.ScreenStatus="验证版 · 不读屏";return;}
            var current=findSurface(Config.WholeDesktop,out string reason);
            if(current==null)
            {
                if(selection!=null)ClearWindow();
                Art.ScreenStatus=reason;State.SetPause(true,now);return;
            }
            if(!current.Same(selection) || current.Bounds!=selection.Bounds)
            {
                bool firstRequest=forceAsk && selection==null;
                ClearWindow();selection=current;nextScan=now+.65;
                if(firstRequest){forceAsk=true;manualElapsed=confirmed;}
            }
            if(State.Phase==Phase.Thinking)return;
            if(scan==null && now>=nextScan && (State.Remaining>.4 || State.Paused))Observe(selection);
            bool cloud=State.Mode==Mode.Cloud;
            bool useful=memory.Ready(now,State.Mode,Config.TextOnly);
            bool study=cloud || memory.Current.StudyContent || selection.HasStudyTitle;
            if(useful && !memory.Hidden && request==null && (memory.Current.StudyContent || selection.HasStudyTitle))
                TryResume(memory.Current.Page+"\n"+memory.Current.Captions);
            bool stalled=memory.Stalled(now) || (!memory.MayAsk(now) && (State.Remaining<=1 || State.Elapsed>=Session.EarliestOpportunity));
            bool wait=!useful || !forceAsk && (!study || stalled || now<retryAfter);
            if(!cloud && !wait && !forceAsk)confirmedHere=true;
            State.SetPause(wait || request!=null && State.Remaining<.6,now);
            Art.ScreenStatus=memory.Hidden?"隐私内容 · 暂停":
                forceAsk&&!useful?"等画面或字幕再提问":memory.Samples<1?"正在跟看":stalled?"等新内容":!useful?"等画面或字幕":
                !study || now<retryAfter?"等待学习内容":cloud && !confirmedHere?"正在辨认课程":
                State.Full?"五个问题，先聊一个吧":
                "共学 "+Lesson.Stamp(State.Elapsed)+(State.Adaptive?"":" / "+Lesson.Stamp(State.Elapsed+State.Remaining));
            if(wait)return;
            if(forceAsk)
            {
                StopRequest();
                State.SetPause(false,now);State.Hurry();return;
            }
            if(request!=null)return;
            bool eligible=!State.Full && State.Adaptive && State.Elapsed>=Session.EarliestOpportunity;
            bool boundary=eligible && memory.AtBoundary(now,notesFrom);
            if(!cloud && eligible && (boundary || State.Elapsed>=Session.ReviewTarget && now-memory.LastChange>=2))
            {
                if(State.StartQuestion(now))GetQuestion();
                return;
            }
            if(State.Remaining>1 && (State.Elapsed>=checkpoint || boundary && State.Elapsed-confirmed>=20))
            {
                if(cloud)Evaluate(false);
                else {SaveLocal();checkpoint=confirmed+SegmentSeconds;}
            }
        }

        // Only immutable desktop rectangles cross from WPF to the capture worker.
        volatile System.Drawing.Rectangle[] overlayMasks=Array.Empty<System.Drawing.Rectangle>();
        void RefreshOverlayMasks()
        {
            if(!State.Sharing || State.Active==null)
            {
                overlayMasks=Array.Empty<System.Drawing.Rectangle>();return;
            }
            var masks=new System.Drawing.Rectangle[State.Bubbles.Count];
            int i=0;
            foreach(var b in State.Bubbles)
            {
                var box=Art.Air.View(b).Box(BubbleArt.Rows(b.Question));
                box.Inflate(12,12);box.Offset(Left,Top);
                masks[i++]=Desktop.ScreenCoords(box);
            }
            overlayMasks=masks;
        }
        async void Observe(IReadingSurface area)
        {
            var me=Desktop.ScreenCoords(new Rect(Anchor.X-117,Anchor.Y-149*Config.Scale,234,149*Config.Scale+44));
            bool keepImage=State.Mode==Mode.Cloud && !Config.TextOnly;
            using(var c=new CancellationTokenSource())
            {
                scan=c;var ct=c.Token;
                async Task Process(Snapshot frame,double captured)
                {
                    if(frame==null)return;
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        var notes=await LocalOcr.ScanAsync(frame,ct).ConfigureAwait(false);
                        frame.ReleasePixels();
                        await Dispatcher.InvokeAsync(()=>{
                            if(scan!=c || ct.IsCancellationRequested || shuttingDown || selection!=area ||
                                State.Phase!=Phase.Reading || Art.Dragging || Settings!=null || Art.Menu ||
                                !area.StillCurrent() || Now-captured>=7.8)return;
                            memory.Add(frame,notes,captured);frame=null;
                            if(memory.Hidden)
                            {
                                lastEvidence=null;
                                State.ForgetProposal();CancelThinking();State.ResumeAt(Now,confirmed);ResetSegment();
                            }
                            else
                            {
                                if(State.Mode==Mode.Local && notes.StudyContent && memory.LastChange==captured)
                                {
                                    if(memory.FollowLocal(notes.Captions+"\n"+notes.Page))Art.RealizedAt=Now;
                                    Art.Puzzled=memory.Curious;
                                }
                                lastMotionAt=Math.Max(lastMotionAt,memory.LastChange);
                                if(!rejected && (area.HasStudyTitle || notes.StudyContent || confirmedHere))
                                    lastStudyAt=captured;
                            }
                            nextCheck=0;
                        });
                    }
                    finally{frame?.Discard();}
                }
                try
                {
                    if(area is ScreenArea screen)
                    {
                        double start=Now;
                        await Task.Run(()=>FramePump.RunAsync(screen.Bounds.Size,
                            raw=>screen.Capture(raw,me,()=>!ct.IsCancellationRequested && screen.StillCurrent(),overlayMasks),
                            (raw,at)=>Process(Snapshot.FromBitmap(raw,true,keepImage),start+at),ct),ct);
                    }
                    else
                    {
                        // A single-shot surface (e.g. a virtual clock driving a lesson replay).
                        double at=Now;
                        nextScan=at+3.6;
                        await Task.Run(()=>Process(area.Read(me,keepImage),at),ct);
                    }
                }
                catch(OperationCanceledException) when(ct.IsCancellationRequested){}
                catch(InvalidOperationException){if(!ct.IsCancellationRequested)ScanFailure("请检查 Windows 识字语言包");}
                catch(Exception)
                {
                    if(!ct.IsCancellationRequested)
                    {
                        nextScan=Now+4;State.SetPause(true,Now);
                        Art.Flash("暂时看不清这个窗口",3);
                    }
                }
                finally{if(scan==c)scan=null;}
            }
        }

        void Publish(Question q,int generation,string topic)
        {
            double t=Now;
            if(!State.Present(q,generation,t,topic))return;
            LogQuestion(q);Art.Born=t;Art.Menu=false;Art.Toast="";Art.ScreenStatus="";
        }
        internal void GetQuestion()
        {
            if(State.Mode==Mode.Demo)
            {
                Publish(Prompts.Demo(State.NextKind,State.Turn),State.Generation,QuestionFusion.DemoTopic(State.Turn));
                QuestionFusion.Demo(State,Now);return;
            }
            StopScan();
            Evaluate(true);
        }
        async void Evaluate(bool ask)
        {
            int generation=State.Generation;
            var current=selection;
            var options=Config.Copy();
            var kind=State.NextKind;
            bool manual=ask && forceAsk;
            double end=Now,credit=manual?manualElapsed:State.Elapsed;
            bool opportunity=!ask && !State.Full && State.Adaptive && credit>=Session.EarliestOpportunity;
            string candidates=QuestionFusion.Candidates(State,ask||opportunity);
            StudyResult result=null;
            using(var c=new CancellationTokenSource())
            {
                request=c;var ct=c.Token;
                bool Obsolete()=>ct.IsCancellationRequested||generation!=State.Generation||selection!=current||request!=c||shuttingDown;
                bool Guard()
                {
                    if(Obsolete())return false;
                    if(Isolated||State.Held||Art.Menu||Art.Dragging||Settings!=null||current==null||!current.StillCurrent())
                    {
                        CancelThinking();nextCheck=0;return false;
                    }
                    return true;
                }
                try
                {
                    if(!Guard())return;
                    if(!memory.Ready(end,State.Mode,Config.TextOnly)||!manual && (memory.Stalled(end) || (ask || opportunity) && !memory.MayAsk(end)))
                    {
                        CancelThinking();return;
                    }
                    var requestLesson=lesson;
                    void SelectCandidate(StudyResult analysis)
                    {
                        if(analysis.Source!=null && (!options.Dialogue || lesson!=requestLesson ||
                            State.LessonBubbles.Any(b=>b.Question.Source==analysis.Source)))
                        {
                            analysis.Source=null;
                            analysis.Question=null;
                            analysis.Merge=null;
                        }
                        var chosen=lesson.Choose(analysis);
                        if(chosen!=analysis.Question)analysis.Merge=null;
                        analysis.Question=chosen;
                    }
                    Question q;
                    string notes=memory.Notes(end,notesFrom);
                    if(State.Mode==Mode.Cloud)
                    {
                        var history=lesson.Context(options.Dialogue);
                        if(options.Dialogue && (ask||opportunity))
                            history+=lesson.Recall(notes,State.LessonBubbles.Select(b=>b.Question.Source));
                        using(var images=memory.RequestImages(!options.TextOnly,end,notesFrom,ask||opportunity))
                        {
                            if(!Guard())return;
                            result=await Task.Run(()=>agent.AnalyzeAsync(images,kind,history,options,ct,notes,
                                ask||opportunity,wokeAt,opportunity?(double?)credit:null,current.StillCurrent,candidates),ct);
                            if(!Guard())return;
                            if(!result.Learning)
                            {
                                // None of the provisional time or content from this segment is retained.
                                State.ForgetProposal();State.ResumeAt(Now,confirmed);memory.Clear();ResetSegment();
                                rejected=true;retryAfter=Now+FirstCheck;
                                Art.ScreenStatus="等待学习内容";return;
                            }
                            credit+=TryResume(result.Topic+" "+result.Summary,result.Topic);
                            if(result.Disposition=="resolved" && lesson.Gap.Length>0)Art.RealizedAt=Now;
                            lesson.Observe(result);
                            Art.Puzzled=lesson.Gap.Length>0;
                            SelectCandidate(result);

                            lesson.Remember(completed+credit,result.Topic,result.Summary,notes);
                            confirmedHere=true;rejected=false;lastStudyAt=Now;
                            confirmed=credit;notesFrom=end;
                            checkpoint=(Math.Floor(confirmed/SegmentSeconds)+1)*SegmentSeconds;
                            if(opportunity)
                            {
                                // A natural break can bring the next review forward. A course
                                // still mid-explanation can continue beyond the three-minute target.
                                checkpoint=Math.Max(confirmed+20,checkpoint);
                                if(!memory.MayAsk(Now) || !result.CanInterrupt(credit) || lesson.Asked(result.Question.Text))
                                {
                                    if(result.Timing!="wait" && memory.LastBoundary<=end)
                                        QuestionFusion.Cloud(State,lesson,result,null,Now);
                                    if(credit>=Session.ReviewTarget+SegmentSeconds && end-memory.LastChange>SegmentSeconds)
                                        memory.Result(false);
                                    return;
                                }
                                if(options.Model!=OpenAiReader.DefaultModel)
                                {
                                    // Reuse the same decision snapshot, dropping frames that aged out during timing analysis.
                                    images.ExpireBefore(Now-ReadingMemory.VisualSeconds);
                                    result=await Task.Run(()=>agent.AnalyzeAsync(images,kind,history,options,ct,notes,true,wokeAt,null,current.StillCurrent,candidates),ct);
                                    if(!Guard() || !result.Learning)return;
                                    if(result.Structured)
                                    {
                                        if(result.Disposition=="resolved" && lesson.Gap.Length>0)Art.RealizedAt=Now;
                                        lesson.Observe(result);
                                        Art.Puzzled=lesson.Gap.Length>0;
                                    }
                                    SelectCandidate(result);
                                    if(result.Question==null)return;
                                }
                                if(!memory.Ready(Now,State.Mode,options.TextOnly) || memory.LastBoundary>end ||
                                    !State.StartQuestion(Now))return;
                                StopScan();
                            }
                            else if(!ask)
                            {
                                if(result.Timing!="wait" && memory.LastBoundary<=end)
                                    QuestionFusion.Cloud(State,lesson,result,null,Now);
                                return;
                            }
                            q=result.Question;
                        }
                    }
                    else
                    {
                        lesson.Remember(completed+credit,"","",notes);
                        q=memory.AskLocal(end,kind,State.Turn,lesson.Asked);
                    }
                    if(!Guard())return;
                    if(!manual && !memory.MayAsk(Now))
                    {
                        State.ResumeAt(Now,credit);return;
                    }
                    if(q==null || lesson.Asked(q.Text))
                    {
                        if(result!=null && result.Structured)
                        {
                            // A fixed interval is not a deadline. Keep the pending gap for the next segment.
                            State.ResumeAt(Now,manual?credit:0);
                            if(!manual)completed+=credit;
                            confirmed=manual?credit:0;
                            checkpoint=confirmed+SegmentSeconds;
                            memory.Result(false);
                            if(manual)Art.Flash(result.Disposition=="resolved"?"这一步我想通了":"我再跟着看一会儿",3);
                            return;
                        }
                        memory.Result(false);
                        Art.Flash(State.Mode==Mode.Local?"试试打开视频字幕":"我再跟着看一会儿",4);
                        Art.ScreenStatus="等新内容";
                        State.ResumeAt(Now,manual?credit:0);
                        if(!manual)completed+=credit;
                        confirmed=manual?credit:0;ResetSegment();return;
                    }
                    memory.Result(true);memory.FinishTurn();lesson.Asked(q);
                    completed+=credit;confirmed=0;ResetSegment();
                    if(result!=null)
                    {
                        Publish(q,generation,result.Topic);
                        var applied=lesson.FindIdea(q.Source);
                        if(applied!=null && State.Active?.Question==q)applied.LastExample=result.Topic+" "+result.Summary;
                        QuestionFusion.Cloud(State,lesson,result,State.Active,Now);
                    }
                    else
                    {
                        string material=memory.Current.Captions+"\n"+memory.Current.Page;
                        Publish(q,generation,QuestionFusion.Subject(q,material));
                        QuestionFusion.Local(State,lesson,material,Now);
                    }
                }
                catch(OperationCanceledException) when(!ct.IsCancellationRequested)
                {
                    if(!Obsolete())ClearWindow();
                }
                catch(Exception ex)
                {
                    if(Obsolete())return;
                    string msg=ex is StudyException?ex.Message:State.Mode==Mode.Local?"本机识字暂不可用":
                        "连接失败，请检查接口和网络";
                    ScanFailure(msg);
                }
                finally
                {
                    if(request==c){request=null;forceAsk=false;nextCheck=0;}
                }
            }
        }
    }
}
