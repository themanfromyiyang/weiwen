using System;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;

namespace WeiWen
{
    // The question is a pigment cloud, with no panel fill, outline, text or controls in its idle state.
    internal sealed class Mist
    {
        static readonly BitmapSource[,] textures=new BitmapSource[4,2];
        static readonly double[] noise=NoiseTable();
        static int warming;
        public static void Prewarm()
        {
            if(Interlocked.Exchange(ref warming,1)!=0)return;
            Task.Run(()=>
            {
                try
                {
                    Field(2,true); // The menu retains its own background.
                    foreach(int k in new[]{1,2,3,0})Field(k,false);
                }
                catch(Exception){Interlocked.Exchange(ref warming,0);} // A cache miss is retried on demand.
            });
        }
        static double[] NoiseTable()
        {
            var r=new Random(31789);
            var a=new double[128*128];
            for(int i=0;i<a.Length;i++)a[i]=r.NextDouble()*2-1;
            return a;
        }
        static double Sample(int x,int y)=>noise[(x&127)|((y&127)<<7)];
        static double N(double x,double y)
        {
            int i=(int)Math.Floor(x), j=(int)Math.Floor(y);
            double a=Smooth(x-i),b=Smooth(y-j);
            return Lerp(Lerp(Sample(i,j),Sample(i+1,j),a),Lerp(Sample(i,j+1),Sample(i+1,j+1),a),b);
        }
        static double Sq(double x)=>x*x;
        static double G(double x,double y)=>Math.Exp(-x*x-y*y);
        static int Clip(double c,double a)=>(int)(a*Math.Min(255,Math.Max(0,c)));
        public static BitmapSource Field(int kind,bool wide)
        {
            int idx=wide?1:0;
            var cached=Volatile.Read(ref textures[kind,idx]);
            if(cached!=null)return cached;
            Color sheen=C("FFFCF1"), lightCore=C("FFFCF9");
            int width=wide?660:210,height=wide?384:210;
            int[] pixels=new int[width*height];
            var random=new Random(73021);
            Color tone=Glow[kind],pigment=Palette[kind];
            Color accent=new[]{C("99F1DB"),C("FFCE65"),C("F7AECB"),C("F4E382")}[kind];
            Color cool=new[]{C("8F74D6"),C("DA71BE"),C("8198F2"),C("44ABC7")}[kind];
            for(int j=0,k=0;j<height;j++)
            for(int i=0;i<width;i++,k++)
            {
                double x=(2*i+1.0)/width-1,y=(2*j+1.0)/height-1;
                double ax=x*(wide?1.11:1.49), ay=y*(wide?1.19:1.54);
                double rr=ax*ax+ay*ay;
                if(rr>1.67)continue;
                double a=N(x*3.7+9,y*4.95+10), b=N(x*9-12,y*9+3), fine=N(x*24+7,y*18);
                double airy=a*.66+b*.3+fine*.21;
                double body=Math.Sqrt(rr)+(.042*a+.039*b+.015*fine)*(wide?1.18:1);
                double scatter=(random.NextDouble()+random.NextDouble()+random.NextDouble()-1.5);
                double full=wide?1-Smooth((body-.645)/.477):1-Smooth((body-.54)/.651);
                double alpha=Sat(full*(wide?1.16:1.12)+Math.Max(0,airy)*.16*G((body-.85)/.192,0));
                alpha=Sat(alpha+scatter*.112*alpha*(1-alpha));
                alpha*=1-Smooth((Math.Max(Math.Abs(x),Math.Abs(y))-.89)/.108);
                if(alpha<.00395)continue;
                double cloud=Sat(1.14-body+.14*airy);
                double light=G((ax+.41)/.58,(ay+.5)/.42);
                double fire=G((ax-.29)/.74,(ay-.15)/.61);
                double edge=G((ax+.45)/.78,(ay-.55)/.44);
                Color c=Mix(pigment,tone,Sat(.5+.22*airy+cloud*.72));
                c=Mix(c,cool,edge*.76);
                c=Mix(c,accent,fire*(wide?.62:.94));
                c=Mix(c,sheen,Sat(light*.83+.47*G((ax+.12)/.6,(ay+.1)/.47)));
                if(wide)
                {
                    double middle=1-Smooth((body-.31)/.53);
                    c=Mix(c,lightCore,Sat(.16+middle*.78+.06*airy));
                }
                double n=scatter*(wide?8+19*body:22);
                pixels[k]=(int)(255*alpha)<<24|Clip(c.R+n,alpha)<<16|Clip(c.G+n,alpha)<<8|Clip(c.B+n,alpha);
            }
            var result=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels,width*4);
            result.Freeze();
            return Interlocked.CompareExchange(ref textures[kind,idx],result,null)??result;
        }

        public Point Position{get;private set;}
        internal Point Destination;
        Vector velocity;
        double movedAt;
        internal void Float(Point start,Point anchor,Rect work,Bubble b,double now,bool freeze)
        {
            double dt=Math.Min(.12,Math.Max(0,now-movedAt));movedAt=now;
            if(velocity.LengthSquared==0)
            {
                Destination=start;
                double side=anchor.X>work.Left+work.Width*.5?-1:1;
                velocity=new Vector(side*(33+6*Math.Sin(b.Id*4.1)),(b.Slot%2==0?1:-1)*(15+8*Math.Cos(b.Id)));
                dt=0;
            }
            if(freeze)return;
            double phase=b.Id*2.39996;
            var wind=new Vector(6*Math.Sin(now*.46+phase),9*Math.Cos(now*.33+phase));
            Destination+=(velocity+wind)*dt;
        }
        internal void Confine(Rect work)
        {
            double x=Math.Max(work.Left+56,Math.Min(work.Right-56,Destination.X));
            double y=Math.Max(work.Top+56,Math.Min(work.Bottom-56,Destination.Y));
            if(x!=Destination.X)velocity.X=Math.Sign(x-Destination.X)*Math.Abs(velocity.X);
            if(y!=Destination.Y)velocity.Y=Math.Sign(y-Destination.Y)*Math.Abs(velocity.Y);
            Destination=new Point(x,y);
        }
        internal void Avoid(Point other,double spacing)
        {
            var axis=Destination-other;
            double distance=axis.Length;
            if(distance>=spacing)return;
            axis=distance>.01?axis/distance:new Vector(1,0);
            double approach=Vector.Multiply(velocity,axis);
            if(approach<0)velocity-=2*approach*axis;
            Destination+=axis*(spacing-distance);
        }
        double visualExpansion;
        bool sleeping;
        // End interaction immediately, while the cloud folds back into a drop.
        public double Expanded=>sleeping?0:visualExpansion;
        public double Emergence{get;private set;}
        public bool Focused{get;private set;}
        readonly Thermal.QuestionDrop drop=new Thermal.QuestionDrop();
        double born=double.NaN, drift, lastInside, lastTime,voice,lastDraw;
        Point source,rest;
        bool joined,grouped;
        public bool Manual;
        public double ManualUntil;
        double direction;
        int type;
        public void Reset(){born=double.NaN;Focused=false;visualExpansion=Emergence=drift=voice=0;}
        public void Update(Point tip,Point anchor,Rect work,Question q,Phase phase,double time,double birthday,bool hover,bool keepOpen,
            Point? berth=null,Point? joinAt=null,bool background=false)
        {
            bool first=birthday!=born;
            if(birthday!=born)
            {
                born=birthday;source=tip;drift=visualExpansion=voice=0;lastTime=lastDraw=birthday;lastInside=-100;
                direction=anchor.X>work.X+work.Width*.5?-1:1;
                joined=joinAt.HasValue;grouped=berth.HasValue;
                if(joined)drift=2;
                Position=rest=joinAt??tip;type=(int)q.Kind;Focused=false;
            }
            double elapsed=Math.Max(0,time-lastTime);lastTime=time;
            double dt=Math.Min(.16,elapsed);
            double age=Math.Max(0,time-born);
            Emergence=joined?1:Smooth(age/.86);
            sleeping=phase==Phase.Sleeping || phase==Phase.Stirring;
            if(sleeping)
            {
                hover=keepOpen=Manual=false;
                lastInside=-100;
            }
            if(background)lastInside=-100;
            if((hover&&(joined||age>=1.03))||phase==Phase.Listening||keepOpen)lastInside=time;
            Focused=phase==Phase.Listening||phase==Phase.Dissolving||time-lastInside<.42;
            if(phase!=Phase.Dissolving)
                visualExpansion=Lerp(visualExpansion,Focused?1:0,1-Math.Exp(-(Focused?11:sleeping?32:8.5)*dt));
            if(!Focused && visualExpansion<=.12)drift+=elapsed;
            if(Focused || visualExpansion>.12)
            {
                // Expand inward near screen edges, keeping the original pointer inside.
                var bounds=work;
                double hx=Math.Min(220,bounds.Width*.5),hy=Math.Min(120+15*Math.Max(0,BubbleArt.Rows(q)-2),bounds.Height*.5);
                var safe=new Point(Math.Max(bounds.Left+hx,Math.Min(bounds.Right-hx,rest.X)),
                    Math.Max(bounds.Top+hy,Math.Min(bounds.Bottom-hy,rest.Y)));
                Position=rest+(safe-rest)*Smooth(visualExpansion);
                return;
            }
            if(drift<.31)source=tip;
            // Flight and orbit share a clock. Both stop while the user is
            // reading, including a hover on the first interactive frame.
            double safeW=Math.Min(work.Width*.485,219),safeH=Math.Min(work.Height*.476,136);
            double tx=anchor.X+direction*(169+61*Math.Sin(drift*.35+type*.33)+17*Math.Sin(drift*.17));
            double ty=anchor.Y-312-53*Math.Sin(drift*.421-.7)-32*Math.Sin(drift*.17);
            if(anchor.Y-work.Top<350){tx=anchor.X+direction*(255+27*Math.Sin(drift*.32));ty=anchor.Y-74-Math.Cos(.43*drift)*60;}
            tx=Math.Max(work.Left+safeW,Math.Min(work.Right-safeW,tx));
            ty=Math.Max(work.Top+safeH,Math.Min(work.Bottom-safeH,ty));
            tx=Math.Max(anchor.X-275,Math.Min(anchor.X+275,tx));
            ty=Math.Max(anchor.Y-388,Math.Min(anchor.Y-8,ty));
            double rise=Smooth(drift/.51);
            double flight=Smooth((drift-.325)/.79);
            var lift=source+new Vector(direction*(2.8+13*rise),-4-32*rise);
            var target=berth??new Point(tx,ty);
            var next=lift+(target-lift)*flight-new Vector(0,14*Math.Sin(flight*Math.PI));
            grouped|=berth.HasValue;
            if(joined || (grouped && !first && drift>1.115))
                next=rest+(next-rest)*(1-Math.Exp(-dt*(joined && age<.4?1.95:5.4)));
            Position=rest=next;
        }
        // Keep the ordinary orbit as the destination. Project onto a bowed
        // path from the moving mouth, preserving continuity if sleep reverses.
        bool inhaling;
        double outside=1,from=1,stretch,angle;
        internal double Outside=>outside;
        public void Breathe(Point mouth,bool sleep,double age,int index)
        {
            if(inhaling!=sleep){from=outside;inhaling=sleep;}
            double u=Sat((age-.11-index*.125)/.72);
            outside=Lerp(from,sleep?0:1,u);
            if(outside>=1)return;
            var span=Position-mouth;
            double bend=Math.Min(64,span.Length*.18)*(index%2==0?1:-1);
            var normal=new Vector(-span.Y,span.X)/Math.Max(1,span.Length);
            double f=Smooth(outside);
            f*=2-f;
            double arc=4*f*(1-f);
            Position=mouth+span*f+normal*(bend*arc);
            var tangent=span+normal*(4*bend*(1-2*f));
            angle=Math.Atan2(tangent.Y,tangent.X)*180/Math.PI;
            stretch=.42*Math.Sin(Math.PI*Math.Pow(outside,.72));
        }
        void DrawBreath(DrawingContext d,int kind,double t)
        {
            if(outside<.01)return;
            double r=36.8*Math.Pow(outside,.82);
            double bounce=inhaling?0:.13*Math.Sin(Math.PI*Sat((outside-.56)/.44));
            r*=1+bounce;
            d.PushOpacity(Smooth(outside/.085));
            d.PushTransform(new RotateTransform(angle,Position.X,Position.Y));
            drop.Draw(d,kind,Position,Position,t,r*(1+stretch),r/(1+stretch),0,0,stretch);
            d.Pop();d.Pop();
        }

        public Rect Box(int rows)
        {
            double w=Lerp(107,436,Expanded), h=Lerp(109,232+Math.Max(0,rows-2)*30,Expanded);
            return new Rect(Position.X-w*.5,Position.Y-h*.5,w,h);
        }
        public bool Contains(Point pt,int lines)
        {
            if(outside<1)return false;
            if(!joined && (Emergence<.94 || lastTime-born<1.03))return false;
            if(Focused && (pt-rest).Length<47)return true;
            Rect b=Box(lines);
            return Sq((pt.X-Position.X)/(b.Width*.433))+Sq((pt.Y-Position.Y)/(b.Height*.431))<1;
        }

        readonly Crossfade<Tuple<string,string,bool,bool,bool,ResponseLine>> captions=new Crossfade<Tuple<string,string,bool,bool,bool,ResponseLine>>();
        double extraHeight;
        public void Draw(DrawingContext d,Question q,Phase phase,double t,double age,Point tip,BubbleArt ui,double petScale=1,bool front=true,ResponseLine reply=null,bool follow=false)
        {
            if(outside<1){DrawBreath(d,(int)q.Kind,t);return;}
            bool listen=phase==Phase.Listening;
            bool reacting=phase==Phase.Responding || phase==Phase.Dissolving && reply!=null;
            double vanish=phase==Phase.Dissolving?Sat(age/.92):0;
            int k=(int)q.Kind;
            double x=Position.X,y=Position.Y;
            double cloud=Smooth(visualExpansion);
            double dt=Math.Max(0,t-lastDraw);lastDraw=t;
            voice=Lerp(voice,listen&&ui.MicOn?Sat(ui.Level):0,1-Math.Exp(-dt*9));
            // The neck pulls thin, releases and the compressed volume springs back.
            double neck=1-Smooth((drift-.32)/.19);
            double u=Math.Max(0,drift-.45);
            double spring=Math.Sin(u*16)*Math.Exp(-4.8*u);
            double strain=.16*Smooth(drift/.4)*neck-.19*spring+.045*Math.Sin(t*2.14);
            double scale=Lerp(petScale,1,Smooth(drift/.43));
            double size=(4.8*scale+32*Emergence)*(1+.034*Math.Sin(t*1.64)+.10*spring);
            double open=cloud+.095*Math.Sin(cloud*Math.PI);
            double puff=1+.06*voice+.15*Smooth(vanish*2.4);
            double rx=Lerp(size*(1-strain),188,open)*puff;
            var lines=cloud>0?BubbleArt.Lines(reacting?(reply?.Text??"让我想一想…"):q.Text,15):null;
            extraHeight=Lerp(extraHeight,Math.Max(0,(lines?.Length??2)-2)*13,1-Math.Exp(-dt*17));
            double ry=Lerp(size*(1+strain),94+extraHeight,cloud)*puff;
            d.PushOpacity(1-Smooth(vanish*1.65));
            if(vanish<.61)
            {
                var at=Position+new Vector(direction*2.8,-4)*(scale-1);
                drop.Draw(d,k,at,tip,t,rx,ry,neck,cloud,spring);
            }
            if(cloud>.62)
            {
                d.PushOpacity(Smooth((cloud-.62)/.38)*(1-Smooth(vanish*4)));
                string heading=reacting?(reply?.Label??Brand.Name):follow?"我还想问问":joined?"一起想想  ·  "+q.Label:q.Label;
                var content=Tuple.Create(heading,reacting?(reply?.Text??"让我想一想…"):q.Text,listen,reacting,ui.ShowManual,reply);
                captions.Paint(d,t,content,(item,active)=>{
                    active=active && front && !sleeping && !ui.InFlight && vanish==0 && cloud>.8;
                    bool recording=item.Item3,answering=item.Item4,manual=item.Item5;
                    var response=item.Item6;
                    var rows=item.Equals(content)?lines:BubbleArt.Lines(item.Item2,15);
                    double top=y-(rows.Length-1)*13-2;
                    Center(d,item.Item1,x,top-31,12.8,Dark[k],true,ui.Dpi);
                    for(int i=0;i<rows.Length;i++) Center(d,rows[i],x,top+i*26,17.4,Text,false,ui.Dpi);
                    double baseY=top+26*(rows.Length-1)+32;
                    if(answering)
                    {
                        Center(d,response==null?"正在转写和思考":response.Kind=="retry"?"稍后可重说或点「我说完了」":response.Kind=="unsure"?"这颗气泡先留着":"",x,baseY,12,Hint,false,ui.Dpi);
                    }
                    else if(recording&&ui.MicOn)
                    {
                        for(int i=0;i<11;i++)
                        {
                            double m=1.55+ui.Level*8*(.27+.73*Math.Abs(Math.Sin(t*16+.63*i)));
                            Line(d,Stroke(Dark[k],2.56),x-78+i*4,baseY-m,x-78+i*4,baseY+m);
                        }
                        Center(d,ui.CloudVoice?"松手后上传录音":ui.Heard?"我在听，松手就好":"在听呢…",x+31,baseY,12.7,Dark[k],true,ui.Dpi);
                    }
                    else if(recording)Center(d,"麦克风不可用，松手可确认",x,baseY,12,Dark[k],true,ui.Dpi);
                    else if(manual)
                    {
                        Center(d,"再按住说",x-46,baseY,12.6,Hint,false,ui.Dpi);
                        Center(d,"我说完了",x+42,baseY,12.8,Dark[k],true,ui.Dpi);
                        if(active)ui.Buttons.Add(new Target(new Rect(x+3,baseY-16,88,32),ActionId.Silent));
                    }
                    else
                    {
                        Microphone(d,x-(ui.CloudVoice?(q.Source!=null?103:78):46),baseY,Dark[k],.84);
                        Center(d,ui.CloudVoice?(q.Source!=null?"按住确认或纠正 · 松手上传录音":"按住说 · 松手上传录音"):"按住和我说",x+8,baseY,13,Dark[k],true,ui.Dpi);
                    }
                    if(answering && response==null)
                    {
                        Center(d,"取消",x+114,top-29,12,Hint,false,ui.Dpi);
                        if(active)ui.Buttons.Add(new Target(new Rect(x+92,top-42,44,26),ActionId.CancelResponse));
                    }
                    if(!recording && !answering && vanish==0)
                    {
                        double cx=x+114, cy=top-29;
                        Center(d,"稍后",cx,cy,11.6,Hint,false,ui.Dpi);
                        if(active)ui.Buttons.Add(new Target(new Rect(cx-22,cy-13,44,26),ActionId.Skip));
                    }
                },true);
                d.Pop();
            }
            d.Pop();
            if(vanish>0)Scatter(d,x,y,k,vanish,Expanded);
        }

        static void Scatter(DrawingContext d,double x,double y,int k,double t,double wide)
        {
            var fleck=Field(k,false);
            for(int j=0;j<78;j++)
            {
                // Stable identities prevent particles jumping when neighbours fade.
                double start=.12+.115*Sample(j,13);
                double u=Sat((t-start)/.76);
                double opacity=Smooth(u*5)*(1-Smooth(u))*.87;
                if(opacity<.01)continue;
                double a=j*2.39996,dist=Math.Sqrt((j+.5)/78);
                double px=x+Math.Cos(a)*dist*(34+135*wide+u*55)+12*Math.Sin(a+u*4)*u;
                double py=y+Math.Sin(a)*dist*(30+53*wide+u*36)-u*(43+32*Sample(j,17));
                double r=(1-u*.82)*(7+5.5*Sample(j,11));
                d.PushOpacity(opacity);
                d.DrawImage(fleck,new Rect(px-r,py-r*(1+.28*u),2*r,2*r*(1+.28*u)));
                d.Pop();
            }
        }
    }
}
