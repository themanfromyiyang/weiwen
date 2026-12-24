using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Render
    {
        const string GravityFile=PreviewPrefix+"提手与提脚.mp4";
        const int SwingRate=48;
        sealed class LiftTake
        {
            const double Scale=1.86;
            readonly Thermal pet=new Thermal(314);
            readonly int limb;
            readonly Point seat;
            readonly Gaze gaze=new Gaze();
            Point anchor,grip,cursor;
            Pose pose;
            bool held;
            public LiftTake(int pick,int x)
            {
                limb=pick;anchor=seat=new Point(x,565);
                pose=Pose.At(0,.51,1);pose.Look=pose.Lift=0;pet.Frame(pose,0);
            }
            Point World(Point local)=>anchor+(local-new Point(80,145))*Scale;
            public void Advance(int f,bool draw)
            {
                var rig=pet.Rig;var sim=rig.Dynamics;
                const int press=27,release=264;
                double t=f/(double)SwingRate,dt=1.0/SwingRate;
                pose.Time=t;pose.Blink=Smooth(1-Math.Abs(t-1.15)/.09)+Smooth(1-Math.Abs(t-5.72)/.1);
                held=f>=press && f<release;
                if(f<=press)
                {
                    var b=rig.Limbs[limb];
                    grip=limb<2?b.Tip.XY:b.Points[3].XY;
                    if(pet.Hit(grip)!=limb)grip=b.Middle.XY;
                    cursor=Between(seat+new Vector(140,5),World(grip),f/(double)press);
                    if(f==press)
                    {
                        if(pet.Hit(grip)!=limb)throw new Exception("Missed the limb "+limb);
                        rig.Grab(limb,grip);
                    }
                }
                if(held)
                {
                    double up=Smooth((t-.6)/.97);
                    double shift=Smooth((t-2.85)/.28)-1.66*Smooth((t-3.13)/.38)+.66*Smooth((t-3.51)/.27);
                    var move=new Vector(57*shift+(limb<2?-16:20)*up,(limb<2?-121:-139)*up);
                    cursor=seat+(grip+move-new Point(80,145))*Scale;
                    anchor=seat+sim.Move(grip+move)*Scale;
                }
                if(f==release)rig.Release();
                gaze.Update(ref pose,cursor,World(rig.Head.XY)+(sim.Offset.XY-new Point())*Scale,Scale,dt);
                if(draw)pet.Frame(pose,dt);else rig.Update(pose,dt);
                if(held)
                {
                    var handle=World(sim.Grip.XY)+(sim.Offset.XY-new Point())*Scale;
                    if((handle-cursor).Length>.1)throw new Exception("Lost pointer contact at "+f);
                }
            }
            public void PaintPet(DrawingContext d)
            {
                var sim=pet.Rig.Dynamics;
                var origin=World(sim.Offset.XY);
                if(held && sim.Lift>.2)
                {
                    var pen=Stroke(C("FFEDD8"),1.6,.44*sim.Lift);
                    for(double y=cursor.Y+26;y<568;y+=10)Line(d,pen,cursor.X,y,cursor.X,y+2.2);
                }
                d.PushTransform(new TranslateTransform(origin.X,origin.Y));
                d.PushTransform(new ScaleTransform(Scale,Scale));
                pet.Composite(d,pose);d.Pop();d.Pop();
                if(held && sim.Lift>.2)
                {
                    var com=origin+(sim.BalancePoint().XY-new Point())*Scale;
                    d.DrawEllipse(B("30294D",.64),Stroke(C("FFF2DF"),1.5,.94),com,7,7);
                    Spot(d,C("FFF4DB"),com.X,com.Y,2.5);
                }
                d.PushOpacity(Smooth(pose.Time/.24)*(1-Smooth((pose.Time-5.5)/.35)));
                CursorMark(d,cursor,held,pose.Time);d.Pop();
            }
        }
        public static void GravityPreview(bool sheet)
        {
            var bg=Paint(Fw,Fh,1,d=>{
                d.DrawRectangle(new LinearGradientBrush(C("211F37"),C("28253E"),70),null,new Rect(0,0,Fw,Fh));
                d.DrawEllipse(Puff(C("7A60BC"),.32),null,new Point(296,430),535,490);
                d.DrawEllipse(Puff(C("A95878"),.27),null,new Point(975,416),520,480);
                double edge=FilmBrand(d,54,36,24,"FFF0D8");
                Say(d,"提起与落地",edge+24,41,18,"D6CDE9");
                Line(d,Stroke(C("ECE2FD"),1,.24),640,124,640,597);
                Center(d,"提手",332,633,25,C("F7EBFF"),true);
                Center(d,"提脚",948,633,25,C("FFEAD7"),true);
                d.DrawEllipse(B("30294D"),Stroke(C("FFF2DF"),1.5),new Point(1062,55),7,7);
                Spot(d,C("FFF4DB"),1062,55,2.5);
                Say(d,"重心",1080,43,17,"F2E2D5");
                for(int j=0;j<4;j++)Line(d,Stroke(C("FFEDD8"),1.7,.78),1149,43+7*j,1149,45+7*j);
                Say(d,"垂线",1164,43,17,"F2E2D5");
            });
            int[] keys={26,45,57,64,72,83,100,131,164,193,250,267,270,274,279,328};
            var stills=new BitmapSource[keys.Length];
            var a=new LiftTake(0,332);var b=new LiftTake(3,948);
            byte[] pixels=new byte[Fw*Fh*4];
            if(!sheet)Marshal.ThrowExceptionForHR(StartVideo(Path.GetFullPath(GravityFile),Fw,Fh,SwingRate));
            try
            {
                for(int i=0;i<SwingRate*7;i++)
                {
                    int index=Array.IndexOf(keys,i);
                    bool draw=!sheet || index>=0 || i==26;
                    a.Advance(i,draw);b.Advance(i,draw);
                    if(!draw)continue;
                    var image=Paint(Fw,Fh,1,d=>{d.DrawImage(bg,new Rect(0,0,Fw,Fh));a.PaintPet(d);b.PaintPet(d);});
                    if(sheet)stills[index]=image;
                    else
                    {
                        image.CopyPixels(pixels,Fw*4,0);
                        Marshal.ThrowExceptionForHR(WriteFrame(pixels,i));
                    }
                }
            }
            finally { if(!sheet)Marshal.ThrowExceptionForHR(FinishVideo()); }
            if(sheet)File.WriteAllBytes(@"build\swing.png",Png(Paint(1920,1080,1,d=>{
                for(int k=0;k<keys.Length;k++)d.DrawImage(stills[k],new Rect(k%4*480,k/4*270,480,270));
            })));
        }
    }
}
