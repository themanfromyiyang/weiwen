using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed class SoftMenu
    {
        public List<Entry> Items=new List<Entry>();
        public Entry Selected,Current;
        public bool Transcripts;
        public string Notice="",Warning="";
        enum View { Home, History, Detail, Delete }
        View view;
        int page,part,parts;
        double opened,last;
        public bool Closing {get;private set;}
        // Traverse the same staggered timeline in either direction, including mid-flight turns.
        const double Pause=.012, Stagger=.052, Flight=.52;
        double Duration=>Home?Pause+4*Stagger+Flight:.5+.035*Math.Max(0,drawCount-1);
        int drawCount;
        internal double ProgressAt(double time)=>Math.Max(0,Math.Min(Duration,Closing?opened-time:time-opened));
        public void Reverse(double time)
        {
            double age=ProgressAt(time);
            Closing=!Closing;
            opened=Closing?time+age:time-age;
            if(Closing){held=ActionId.None;Notice="";}
        }
        public bool Returned(double time)=>Closing&&time>=opened;
        sealed class Puff
        {
            public Drop Shape;
            public ActionId Id;
            public Point Center;
            public Vector Radius;
            public string Label,Hint;
            public int Tone;
            public double Size,Scale,U;
            public Vector Shift;
        }
        readonly List<Puff> visible=new List<Puff>();
        readonly Dictionary<ActionId,Thermal.QuestionDrop> buds=new Dictionary<ActionId,Thermal.QuestionDrop>();
        ActionId held,spring,hover;
        double entered;
        readonly Dictionary<ActionId,double> emphasis=new Dictionary<ActionId,double>();
        public bool Home=>view==View.Home;
        public Rect Around(Point anchor,Rect work,double scale)
        {
            // The approved arc is measured from the pet's seated anchor at 1.28x.
            double y=anchor.Y-245-133*(scale-1.28);
            sideArc=y<work.Top+48;
            mirror=anchor.X-work.Left<229;
            double x=anchor.X+(mirror?-64:-167);
            x=Math.Max(work.Left+57,Math.Min(work.Right-288,x));
            if(sideArc)y=Math.Max(work.Top+48,Math.Min(work.Bottom-361,anchor.Y-190));
            return new Rect(x,y,231,sideArc?312:168);
        }
        bool mirror,sideArc;
        Vector pull,velocity;
        readonly Dictionary<ActionId,Drop> mesh=new Dictionary<ActionId,Drop>();

        bool dragged;
        public bool Holding=>held!=ActionId.None;
        public bool Grab(ActionId id,Point pointer)
        {
            if(Closing||!visible.Any(x=>x.Id==id))return false;
            var item=visible.First(x=>x.Id==id);
            mesh[id].Grip((pointer-item.Center)/item.Scale+item.Shift);
            held=spring=id;dragged=false;velocity=pull=new Vector();return true;
        }
        public void Pull(Vector delta)
        {
            dragged|=delta.Length>5;
            pull=delta;
        }
        public bool Release(Vector delta)
        {
            if(!Holding)return false;
            Pull(delta);held=ActionId.None;
            return !dragged;
        }
        public ActionId Hit(Point pt)
        {
            if(Closing)return ActionId.None;
            for(int i=visible.Count-1;i>=0;i--)
            {
                var x=visible[i];var a=pt-x.Center;
                if(Math.Pow(a.X/x.Radius.X,2)+Math.Pow(a.Y/x.Radius.Y,2)<1)return x.Id;
            }
            return ActionId.None;
        }
        List<Puff> frame,leaving;
        bool frameHome,leavingHome;
        double leftAt;
        internal bool Leaving(double time)=>leaving!=null && time-leftAt<.19;
        public void ResetFrame(){frame=null;visible.Clear();}
        public void ShiftLeaving(Vector delta)
        {
            if(leaving==null)return;
            foreach(var p in leaving)p.Center+=delta;
            leavingTip+=delta;bannerCenter+=delta;
        }
        readonly Crossfade<string> banner=new Crossfade<string>();
        Point bannerCenter;
        public void PaintBanner(DrawingContext d,double time,bool open)
        {
            var message=Notice!=""?Notice:Warning;
            banner.Paint(d,time,!open||Closing||message==""?null:message,(text,active)=>{
                var c=bannerCenter;
                d.DrawImage(Mist.Field(1,true),new Rect(c.X-170,c.Y-32,340,64));
                Center(d,text,c.X,c.Y,14,Text,false,Desktop.Dpi);
            });
        }
        public void Leave(double time)
        {
            visible.Clear();
            if(frame==null)return;
            leaving=frame;leavingTip=frameTip;leavingHome=frameHome;leftAt=time;frame=null;
        }
        public void PaintLeaving(DrawingContext d,double time)
        {
            if(leaving==null)return;
            double alpha=1-Smooth((time-leftAt)/.19);
            if(alpha<=0){leaving=null;return;}
            d.PushOpacity(alpha);
            DrawItems(d,leaving,leavingHome,false,time,leavingTip);
            d.Pop();
        }
        Point frameTip,leavingTip;
        void Rise(double time)
        {
            Leave(time);
            Closing=false;drawCount=0;last=opened=time;visible.Clear();emphasis.Clear();hover=ActionId.None;held=spring=ActionId.None;velocity=pull=new Vector();
        }
        public void Open(double time){view=View.Home;Notice="";Selected=null;Rise(time);}
        public bool Navigate(ActionId id,double now)
        {
            Notice="";
            switch(id)
            {
                case ActionId.Close:if(view==View.Detail)return true;return false;
                case ActionId.Home: Open(now);return true;
                case ActionId.ReturnList:
                case ActionId.History:
                    if(view==View.Home||view==View.Delete)page=0;
                    view=View.History;Selected=null;break;
                case ActionId.Record0:case ActionId.Record1:case ActionId.Record2:
                    Selected=Items[page*3+(int)id-(int)ActionId.Record0];view=View.Detail;part=0;break;
                case ActionId.Erase:view=View.Delete;break;
                case ActionId.CancelErase:view=View.Detail;break;
                case ActionId.BackPage:case ActionId.ForwardPage:
                    int change=id==ActionId.BackPage?-1:1;
                    if(view==View.History)page+=change;else part+=change;
                    break;
                default:return false;
            }
            Rise(now);return true;
        }
        static string Short(string s,int n)=>s.Length>n?s.Substring(0,n-1)+"…":s;
        static string Info(Entry e)
        {
            var mins=(int)(e.Completed+e.Confirmed)/60;
            return (mins>0?mins+" 分钟":"不足 1 分钟")+" · "+e.Lines.Count+" 条对话"+
                (e.Pending.Length>0?" · "+e.Pending.Length+" 待答":"");
        }
        public void Paint(DrawingContext d,Rect box,Point tip,Session state,double time,ActionId over)
        {
            double dt=Math.Min(.08,time-last);last=time;
            if(!Holding)
                for(int i=0;i<8;i++)
                {
                    velocity-= (pull*245+velocity*19)*(dt/8);
                    pull+=velocity*(dt/8);
                }
            visible.Clear();
            double age=Closing?ProgressAt(time):Math.Max(0,time-opened);
            Point origin=new Point(box.X+183,box.Y);
            if(hover!=over){hover=over;entered=time;}
            void Add(ActionId id,double x,double y,double w,double h,int tone,string label,double size=17,string hint="")
            {
                int k=visible.Count;
                double u=Home?Sat((age-Pause-k*Stagger)/Flight):Sat((age-k*.035)/.5);
                double grow=Home?.1+.9*Smooth(u/.87):1-Math.Pow(1-u,3)+.115*Math.Sin(u*Math.PI*1.7)*Math.Sin(u*Math.PI);
                Point home=origin+new Vector(x+2*Math.Sin(time*1.7+k),y+3*Math.Cos(time*1.95+k*2));
                if(!mesh.TryGetValue(id,out var drop)||drop.W!=w||drop.H!=h)mesh[id]=drop=new Drop(w,h);
                var shift=drop.Step(dt,id==held,pull);
                double weight=id==spring?0:.025;
                var offset=pull*weight;
                var pos=tip+(home-tip)*grow+offset+new Vector(Math.Sin(u*Math.PI)*14,0);
                if(Home)
                {
                    // A short neck grows from the crown, then the drop peels away.
                    double rise=Smooth(u/.38),flight=Smooth((u-.16)/.84);
                    var lift=tip+new Vector((mirror?1:-1)*rise*6,-3-23*rise);
                    pos=lift+(home-lift)*flight+offset-new Vector(0,12*Math.Sin(flight*Math.PI));
                }
                emphasis.TryGetValue(id,out double amt);
                bool focus=!Closing&&id==hover&&!Holding;
                amt+=((focus?1:0)-amt)*(1-Math.Exp(-dt*17));
                emphasis[id]=amt;
                double phase=time-entered;
                if(focus)pos+=new Vector(3.1*Math.Sin(phase*47),1.6*Math.Sin(phase*32))*Math.Exp(-phase*7);
                var hot=1+.098*amt;
                var sizeX=w*.5*grow*hot*(1+Math.Abs(offset.X)*.002-Math.Abs(offset.Y)*.001);
                var sizeY=h*.5*grow*hot*(1+Math.Abs(offset.Y)*.003-Math.Abs(offset.X)*.001);
                visible.Add(new Puff{Shape=drop,Id=id,U=u,Center=pos+shift,Shift=shift,Scale=grow*hot,Radius=new Vector(sizeX,sizeY),Tone=tone,Label=label,Size=size*grow*hot,Hint=hint});
            }
            void Pages(int index,int total)
            {
                if(index>0)Add(ActionId.BackPage,-122,309,76,48,0,"上一页",14);
                if(index+1<total)Add(ActionId.ForwardPage,122,309,76,48,0,"下一页",14);
            }
            if(view==View.Home)
            {
                void Orb(ActionId id,double x,double y,double sideX,string title)
                {
                    if(sideArc){x=sideX;y=visible.Count*78;}
                    Add(id,(mirror?231-x:x)-183,y,89,68,3,title,14.5);
                }
                Orb(ActionId.Fresh,231,19,48,"开始新学习");
                Orb(ActionId.History,136,0,11,"一起学过的");
                Orb(ActionId.Settings,49,27,0,"设置");
                Orb(ActionId.Stop,0,92,11,"休眠");
                Orb(ActionId.EndStudy,1,168,48,"结束学习");
            }
            else if(view==View.History)
            {
                Add(ActionId.Home,-119,25,81,51,2,"返回");
                Add(ActionId.Consent,35,25,194,52,3,Transcripts?"保存回答转写 · 已开":"保存回答转写 · 已关",14);
                for(int i=0;i<3&&page*3+i<Items.Count;i++)
                {
                    var e=Items[page*3+i];
                    string when=e==Current?"当前":e.Updated.ToString("M/d HH:mm");
                    Add(ActionId.Record0+i,i==1?43:-39,Items.Count>3?92+i*80:101+i*95,245,Items.Count>3?86:107,i==0?2:i==1?1:0,
                        Short(e.Title,11),19,when+" · "+Info(e));
                }
                Pages(page,(Items.Count+2)/3);
            }
            else if(view==View.Detail)
            {
                var e=Selected;
                Add(ActionId.History,-124,23,82,48,0,"返回");
                Add(ActionId.Continue,4,24,140,61,3,e==Current?"回到学习":"继续一起学");
                if(e!=Current)Add(ActionId.Erase,122,24,70,49,1,"删除",14);
                var text=e.Pending.Select(q=>"待答  "+q.Text).Concat(e.Lines.Select(Entry.DisplayLine).Where(s=>!e.Pending.Any(q=>s==Entry.QuestionPrefix+q.Text)).Reverse())
                    .Concat(e.Notes.Reverse().Select(s=>"笔记  "+s));
                var rows=text.SelectMany(s=>BubbleArt.Lines(s.Replace("\n"," ").Replace("\r"," "),15)).ToList();
                parts=Math.Max(1,(rows.Count+5)/6);Pages(part,parts);
                var lines=rows.Count==0?"还没有问答":string.Join("\n",rows.Skip(part*6).Take(6));
                Add(ActionId.Close,0,170,350,238,2,Short(e.Title,14),19,lines);
                Add(ActionId.ReturnList,0,313,143,43,3,"返回列表  "+(part+1)+" / "+parts,14);
            }
            else
            {
                Add(ActionId.CancelErase,0,125,280,120,2,"保留这段学习",19,Short(Selected.Title,13));
                Add(ActionId.ConfirmErase,26,228,182,77,1,"确认删除记录",16);
            }
            drawCount=visible.Count;
            var ordered=visible.OrderBy(p=>p.Id==spring&&pull.Length>1?2:p.Id==over?1:0).ToList();
            visible.Clear();
            frame=ordered;frameHome=Home;frameTip=tip;
            DrawItems(d,ordered,Home,true,time,tip);
            if(Notice!=""||Warning!="")bannerCenter=Home?new Point(box.X+115,box.Y+120):origin+new Vector(0,281);
        }
        void DrawItems(DrawingContext d,List<Puff> ordered,bool home,bool interactive,double time,Point tip)
        {
            foreach(var p in ordered)
            {
                if(p.Size<1)continue;
                var c=p.Center;
                bool detail=p.Id==ActionId.Close;
                if(home&&p.U<=0)continue;
                double body=home?Smooth((p.U-.56)/.36):Smooth(p.U/.22);
                if(home&&body<1)
                {
                    if(!buds.TryGetValue(p.Id,out var bud))buds[p.Id]=bud=new Thermal.QuestionDrop(96);
                    double neck=1-Smooth((p.U-.19)/.18);
                    double recoil=Math.Max(0,p.U-.31);
                    double bounce=Math.Sin(recoil*16)*Math.Exp(-4.8*recoil);
                    double strain=.16*Smooth(p.U/.27)*neck-.19*bounce;
                    d.PushOpacity(Smooth(p.U/.10)*(1-body*body));
                    bud.Draw(d,p.Tone,c,tip,time,p.Radius.X*(1-strain),p.Radius.Y*(1+strain),neck,0,bounce);
                    d.Pop();
                }
                if(body>0)
                {
                    d.PushOpacity(body);
                    // Offset the currents without changing the palette or hover order.
                    double flowTime=home?time+1.37*(int)p.Id:time;
                    p.Shape.Draw(d,c,p.Shift,p.Scale,p.Tone,flowTime);
                    d.Pop();
                }
                double caption=Smooth((p.U-(home?.69:.48))/(home?.24:.34));
                if(caption<=0)continue;
                if(interactive&&caption>.65)visible.Add(p);
                d.PushOpacity(caption);
                double y=c.Y-(detail?74:p.Hint==""?0:10);
                Center(d,p.Label,c.X,y,p.Size,Text,false,Desktop.Dpi);
                if(p.Hint!="")
                {
                    var lines=p.Hint.Split('\n');
                    for(int j=0;j<lines.Length;j++)
                        Center(d,lines[j],c.X,y+(detail?33+j*20:23),detail?15:12,Text,false,Desktop.Dpi);
                }
                d.Pop();
            }
        }
    }
}
