using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Render
    {
        const string SoftFile=PreviewPrefix+"软体与热流.mp4";
        // Model-space cursor travel from mouse-down. Only the cursor is scripted.
        static Vector SoftDrag(int take,double u)
        {
            if(take==2)
            {
                double rock=Math.Sin(4*Math.PI*u)*Math.Sin(Math.PI*u);
                return new Vector(74*rock-36*Smooth(u),-32*Smooth(u/.21)*Smooth((1-u)/.22));
            }
            var tug=take==0?new Vector(-21,-2):new Vector(22,-9);
            var top=take==0?new Vector(-109,-42):new Vector(87,-54);
            var end=take==0?new Vector(-86,-4):new Vector(90,4);
            return tug*Smooth(u/.21)+(top-tug)*Smooth((u-.23)/.35)+(end-top)*Smooth((u-.71)/.29);
        }

        static void SoftTimeline(DrawingContext d,int take,double progress)
        {
            string[] labels={"拉住小手","提起小脚","摇摇脑袋","热量流动","思考聚热","回应降温"};
            var active=C("FFE7D3");
            for(int i=0;i<labels.Length;i++)
            {
                double x=85+188*i;
                double fraction=i<take?1:i>take?0:progress;
                var ink=i==take?active:C("ADA7C4");
                Line(d,Stroke(C("FFFFFF"),2,.18),x,642,x+170,642);
                if(fraction>0)Line(d,Stroke(active,2.4,i==take?1:.36),x,642,x+170*fraction,642);
                if(i==take)Spot(d,active,x+170*fraction,642,3.7);
                Center(d,labels[i],x+85,671,18,ink,i==take);
            }
        }

        public static void SoftPreview()
        {
            const int fps=48, frames=168, press=26, release=112;
            const double scale=2.55;
            var bg=Paint(Fw,Fh,1,d=>
            {
                d.DrawRectangle(new LinearGradientBrush(C("29263F"),C("202135"),67),null,new Rect(0,0,Fw,Fh));
                d.DrawEllipse(Puff(C("7763C8"),.28),null,new Point(970,150),750,594);
                d.DrawEllipse(Puff(C("EA8F97"),.16),null,new Point(300,665),646,507);
                double divider=FilmBrand(d,62,43,23,"FFEEE2")+21;
                Line(d,Stroke(C("D2CBE8"),1,.52),divider,51,divider,69);
                Say(d,"软体动作与热量流动",divider+18,48,17,"D4CDEA");
            });
            var pet=new Thermal((int)(160*scale));
            var rig=pet.Rig;
            Point anchor=new Point(732,479),home=anchor;
            Point World(Point local)=>anchor+(local-new Point(80,145))*scale;
            Point grip=default(Point),from=new Point(970,500),mouse=from;
            int[] picks={0,3,-1};
            int[] stills={0,44,76,118,244,285,394,416,503,578,696,819,891,989};
            var demo=new HeatSequence(Mode.Demo);
            const int total=6*frames;
            var pixels=new byte[Fw*Fh*4];
            Directory.CreateDirectory("preview");
            string file=Path.GetFullPath(SoftFile);
            Marshal.ThrowExceptionForHR(StartVideo(file,Fw,Fh,fps));
            try
            {
                for(int i=0;i<total;i++)
                {
                    int take=i/frames,f=i%frames,pick=picks[Math.Min(2,take)];
                    double t=i/(double)fps;
                    var pose=Pose.At(t,.54,1);
                    pose.Look=.45*Math.Sin(t*1.32-1.6);
                    pose.Lift=0;
                    pose.Blink=Smooth(1-Math.Abs(f-release-5)/5.0);
                    if(i==0)rig.Update(pose,0);
                    bool moving=take<picks.Length,held=moving&&f>=press&&f<release;
                    if(moving&&f<=press)
                    {
                        grip=pick<0?rig.Head.XY+new Vector(-15,-19):
                            pick<2?rig.Limbs[pick].Tip.XY:rig.Limbs[pick].Middle.XY;
                        mouse=Between(from,World(grip),f/(double)press);
                        if(f==press)
                        {
                            home=anchor;
                            rig.Grab(pick,grip);
                        }
                    }
                    if(held)
                    {
                        var travel=SoftDrag(take,(f-press)/(double)(release-press-1));
                        anchor=home+rig.Dynamics.Move(grip+travel)*scale;
                        mouse=home+(grip+travel-new Point(80,145))*scale;
                    }
                    if(moving&&f>=release)
                    {
                        if(f==release){rig.Release();from=mouse;}
                        var away=new Vector(take==0?-132:157,take==2?-44:68);
                        mouse=Between(from,from+away,(f-release)/23.0);
                        if(f==frames-1)from=mouse;
                    }
                    if(!moving)
                    {
                        // Replay the actual demo timer. Simulate acknowledging the
                        // question, with no microphone and no desktop capture.
                        double elapsed=t-10.5;
                        if(take==5&&f==6)demo.State.Listen(elapsed);
                        if(take==5&&f==36)demo.State.Release(true,elapsed);
                        pose=demo.Until(elapsed);
                        double transition=Smooth(elapsed/.8);
                        pose.Time=t;
                        pose.Look=Lerp(.45*Math.Sin(t*1.32-1.6),pose.Look,transition);
                        pose.Heat=Lerp(.54,pose.Heat,transition);
                        pose.Lift*=transition;
                    }
                    pet.Frame(pose,1.0/fps);
                    var frame=Paint(Fw,Fh,1,d=>
                    {
                        d.DrawImage(bg,new Rect(0,0,Fw,Fh));
                        var origin=World(rig.Dynamics.Offset.XY);
                        d.PushTransform(new TranslateTransform(origin.X,origin.Y));
                        d.PushTransform(new ScaleTransform(scale,scale));
                        pet.Composite(d,pose);
                        d.Pop();d.Pop();
                        if(moving)
                        {
                            d.PushOpacity(take==2?1-Smooth((f-145)/20.0):1);
                            CursorMark(d,mouse,held,t);
                            d.Pop();
                        }
                        SoftTimeline(d,take,f/(double)(frames-1));
                    });
                    if(Array.IndexOf(stills,i)>=0)File.WriteAllBytes(@"build\soft-"+i.ToString("000")+".png",Png(frame));
                    frame.CopyPixels(pixels,Fw*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(pixels,i));
                    if(i%120==0){GC.Collect();Console.WriteLine("Soft motion "+i+" / "+total);}
                }
            }
            finally { Marshal.ThrowExceptionForHR(FinishVideo()); }
        }
    }
}
