using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace WeiWen
{
    internal enum Mode { Demo, Local, Cloud }
    internal enum Phase { Sleeping, Stirring, Reading, Thinking, Asking, Listening, Responding, Dissolving }
    internal enum Kind { Retell, Cause, WhatIf, Example }
    internal enum Rub { Move, Stir, Wake }
    internal sealed class Question
    {
        public readonly Kind Kind;
        public readonly string Text;
        public string Source,Origin;
        public bool Revised;
        public static readonly string[] Names = { "换句话说", "为什么", "换个条件", "举个例子" };
        public static readonly string[] Codes = { "retell", "cause", "what_if", "example" };
        public Question(Kind kind, string text) { Kind = kind; Text = text; }
        public string Label { get { return Source==null?Names[(int)Kind]:Revised?"这回我再试试":"用你教的试试"; } }
    }

    // Use total travel AND decisive reversals within a short time span.
    // A long, fast move or a trembling click must never suffice on its own.
    internal sealed class ShakeMeter
    {
        struct Sample { internal Point Pos; internal double At; }
        readonly List<Sample> path = new List<Sample>();
        public double Effort { get; private set; }
        public bool Ready { get; private set; }
        public void Begin(Point p, double t)
        {
            path.Clear(); Ready = false; Effort = 0;
            path.Add(new Sample { Pos = p, At = t });
        }
        // Measure complete strokes between extrema, independent of mouse polling rate.
        // Cap each stroke so a long relocation cannot pay for short corrections.
        double Strength(bool horizontal)
        {
            double Axis(Point pt)=>horizontal?pt.X:pt.Y;
            double start=Axis(path[0].Pos),peak=start,low=start,high=start,travel=0;
            int sign=0,legs=0;
            foreach(var sample in path)
            {
                double x=Axis(sample.Pos);
                if(sign==0)
                {
                    low=Math.Min(low,x);high=Math.Max(high,x);
                    if(high-low<84)continue;
                    start=x==high?low:high;
                    sign=Math.Sign(x-start);peak=x;
                }
                else if((x-peak)*sign>0)peak=x;
                else if((peak-x)*sign>=84)
                {
                    travel+=Math.Min(155,Math.Abs(peak-start));legs++;
                    start=peak;peak=x;sign=-sign;
                }
            }
            if(sign==0)return 0;
            travel+=Math.Min(155,Math.Abs(peak-start));
            return Math.Min(1,Math.Min((legs+1)/4.0,travel/480));
        }
        public Rub Move(Point p, double t)
        {
            if (Ready) return Rub.Wake;
            if (path.Count == 0) Begin(p,t);
            if ((p-path[path.Count-1].Pos).Length >= 3)
                path.Add(new Sample { Pos=p, At=t });
            while (path.Count>1 && t-path[0].At > .76) path.RemoveAt(0);
            Point anchor=path[0].Pos;
            Vector dir = new Vector();
            int turns=0;
            double travel=0, strongest=0;
            for (int i=1; i<path.Count; ++i)
            {
                Vector stride=path[i].Pos-anchor;
                double d=stride.Length;
                if(d<15) continue;
                if (dir.LengthSquared > 0 && Vector.Multiply(dir,stride)/d < -0.38) turns++;
                travel+=d;
                strongest=Math.Max(strongest,d);
                dir=stride/d;
                anchor=path[i].Pos;
            }
            Effort=Math.Max(Strength(true),Strength(false));
            Ready=Effort>=1;
            if(Ready) return Rub.Wake;
            if (turns>=1 && travel>=34 && strongest>=15) return Rub.Stir;
            return Rub.Move;
        }
    }

    // All timings in seconds, from a monotonic clock.
    internal sealed partial class Session
    {
        public Phase Phase {get; private set;} = Phase.Sleeping;
        public Mode Mode {get; private set;} = Mode.Demo;
        public Question Question => Active?.Question;
        public Kind NextKind {get; private set;}
        public double Since {get; private set;}
        public double Heat {get; private set;} = .09;
        public const int DynamicInterval=0, EarliestOpportunity=60, ReviewTarget=180;
        public double Interval = DynamicInterval;
        public bool Adaptive=>Sharing && Interval==DynamicInterval;
        bool urgent;
        public bool Paused {get; private set;}
        public bool Acknowledged {get; private set;}
        public int Generation {get; private set;}
        public int Turn {get; private set;}
        double duration, elapsed, delay, last, initial;
        public bool Dozing => Phase==Phase.Sleeping || Phase==Phase.Stirring;
        public bool Live => !Dozing;
        public bool Sharing => Live && Mode!=Mode.Demo;
        public double Elapsed=>elapsed;
        public double Progress => duration<=0 ? 0 : Math.Min(1,elapsed/duration);
        public double Remaining => Adaptive||Full?double.PositiveInfinity:Math.Max(0,duration-elapsed);

        void Change(Phase p,double now) { Phase=p; Since=last=now; }
        void ResetLesson(bool keepQuestions)
        {
            Reply=null;QuietUntil=FollowUntil=0; Generation++; ResetBubbles(keepQuestions); Paused=false; Acknowledged=false;
            Turn=0; Mode=Mode.Demo; NextKind=Kind.Cause; elapsed=delay=0;urgent=false;
        }
        public void Sleep(double t) { ResetLesson(true); Heat=.09; Change(Phase.Sleeping,t); }
        public void EndStudy(double t){ResetLesson(false);Heat=.09;Change(Phase.Sleeping,t);}
        public void RestoreTurn(int turn,Kind next){Turn=turn;NextKind=next;}
        public void Stir(double t)
        {
            if(!Dozing) return;
            Heat=.22; Change(Phase.Stirring,t);
        }
        public void Begin(Mode m,double t)
        {
            ResetLesson(Dozing); Mode=m; NextKind=m==Mode.Demo?Kind.Cause:Kind.Retell;
            NewPage(t,true);
        }
        void NewPage(double t, bool first)
        {
            duration = Mode==Mode.Demo ? (first ? 6.5 : 14) : Math.Max(ReviewTarget,Interval);
            initial=Heat=first?.30:.17;
            elapsed=0;
            delay=!first && Mode==Mode.Demo ? 1 : 0;
            Change(Phase.Reading,t);
        }
        public void SetPause(bool pause,double t)
        {
            if(Paused==pause) return;
            Paused=pause; last=t;
            if(pause)urgent=false;
        }
        public void Hurry()
        {
            if(Full || Merging || Paused)return;
            if(Phase==Phase.Asking)NewPage(last,false);
            if(Phase!=Phase.Reading) return;
            delay=0;urgent=true;
        }
        public bool StartQuestion(double t)
        {
            if(Phase!=Phase.Reading || Paused || Full || Held || Merging)return false;
            urgent=false;Heat=1;Change(Phase.Thinking,t);
            return true;
        }
        public bool Advance(double t)
        {
            double dt=Math.Max(0,Math.Min(.4,t-last)); last=t;
            AdvanceFusion(dt,t);
            if(Phase==Phase.Responding)
            {
                if(Reply!=null && t>=replyUntil)
                {
                    var response=Reply;
                    if(response.Kind=="retry" || response.Kind=="unsure")
                    {
                        Reply=null;Heat=resumeHeat;
                        Change(resumeReading?Phase.Reading:Phase.Asking,t);
                    }
                    else
                    {
                        Acknowledged=false;
                        Change(Phase.Dissolving,t);
                    }
                }
                return false;
            }
            if(Phase==Phase.Stirring && t-Since>1.65) Sleep(t);
            else if(Phase==Phase.Asking && !Paused && !Held && !Merging && t-Since>=4.25)
                NewPage(t,false);
            else if(Phase==Phase.Dissolving)
            {
                Heat=.17+(Reply==null?.83:Math.Max(0,Heat-.17))*Math.Pow(Math.Max(0,1-(t-Since)/.87),2);
                if(t-Since>=1.03)
                {
                    Reply=null;RemoveActive();
                    if(resumeReading){Heat=resumeHeat; Change(Phase.Reading,t);}
                    else NewPage(t,false);
                }
            }
            else if(Phase==Phase.Reading && !Paused && !Merging && !Held && !(Full && Mode==Mode.Demo))
            {
                if(delay>0) { delay-=dt; return false; }
                elapsed+=dt;
                if(Full){Heat=.24;return false;}
                Heat=initial+(1-initial)*Math.Pow(Progress,.93)*(Adaptive?.84:1);
                if(urgent || (!Adaptive && elapsed>=duration))return StartQuestion(t);
            }
            return false;
        }
        public bool Present(Question q,int generation,double t,string topic="")
        {
            if(generation!=Generation || Phase!=Phase.Thinking || q==null || Full) return false;
            AddBubble(q,t,topic);
            Turn++;NextKind=Mode==Mode.Demo?(Kind)(((int)q.Kind+1)%4):q.Kind;
            Heat=1; Change(Phase.Asking,t); return true;
        }
        public void ResumeStudy(double t){if(Phase==Phase.Asking && !Full)NewPage(t,false);}
        // A rejected lesson segment never shortens the next automatic interval.
        public void ResumeAt(double t,double credit)
        {
            if(Phase!=Phase.Thinking && Phase!=Phase.Reading)return;
            urgent=false;
            elapsed=Math.Min(Adaptive||Full?double.PositiveInfinity:duration,Math.Max(0,credit));
            Heat=initial+(1-initial)*Math.Pow(Progress,.93)*(Adaptive?.84:1);
            Paused=true;
            Change(Phase.Reading,t);
        }
        public void Listen(double t)
        {
            if(!CanAnswer(Active))return;
            RememberPhase();
            Change(Phase.Listening,t);
        }
        public void Release(bool heard,double t)
        {
            if(Phase!=Phase.Listening) return;
            if(!heard) { Change(resumeReading?Phase.Reading:Phase.Asking,t); return; }
            Finish(t,true);
        }
        public void Finish(double t,bool replied)
        {
            if(Phase!=Phase.Listening)
            {
                if(!CanAnswer(Active))return;
                RememberPhase();
            }
            if(Active.Owner!=null)Active.Owner.Pending=Active.Owner.Pending.Where(p=>p.Text!=Active.Question.Text).ToArray();
            Acknowledged=replied;
            if(Fusion!=null && Fusion.Includes(Active))Fusion=null;
            Change(Phase.Dissolving,t);
        }
    }
}
