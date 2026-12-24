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
        // Use production poses and textures, isolating the body from the reading UI.
        public static void BodyFilm()
        {
            const int width=864,height=640,fps=30,duration=27;
            const double scale=2.6;
            var s=new Session();
            var art=new StageArt(s,new Preferences{Scale=scale},new Point(690,490),new Rect(0,0,960,640));
            double[] marks={0,7.2,9.9,11.3,15,17.2,19.8,22.3,24};
            string[] titles={"熟睡","半梦半醒","伸懒腰","一起看课","想一想","有个问题","侧耳听","听懂了","睡着了"};
            var bg=Paint(width,height,1,d=>
            {
                d.DrawRectangle(new LinearGradientBrush(C("312F49"),C("201F34"),61),null,new Rect(0,0,width,height));
                d.DrawEllipse(Puff(C("8368C5"),.22),null,new Point(564,155),513,515);
                d.DrawEllipse(Puff(C("EF9F93"),.13),null,new Point(203,505),419,404);
                double divider=FilmBrand(d,42,33,22,"FFEADA")+22;
                Line(d,Stroke(C("EBDAFF"),1,.44),divider,39,divider,60);
                Say(d,"身体动作",divider+20,37,17,"D4CDEA");
            });
            byte[] bytes=new byte[width*height*4];
            Directory.CreateDirectory("preview");
            var path=Path.GetFullPath(PreviewPrefix+"呼吸与身体动作.mp4");
            Marshal.ThrowExceptionForHR(StartVideo(path,width,height,fps));
            try
            {
                for(int i=0;i<duration*fps;i++)
                {
                    double t=i/(double)fps;
                    if(i==216)s.Stir(t);
                    if(i==297){s.Begin(Mode.Demo,t);art.AwakenedAt=t;}
                    s.Advance(t);
                    if(i==516){s.Present(Prompts.Demo(Kind.Cause,0),s.Generation,t);art.Born=t;}
                    if(i==594){s.Listen(t);art.Air.MicOn=true;}
                    if(s.Phase==Phase.Listening)art.Air.Level=.22+.68*Math.Abs(Math.Sin(7.5*t)*Math.Cos(4*t));
                    if(i==669){s.Release(true,t);art.Air.MicOn=false;}
                    if(i==720)s.Sleep(t);
                    art.Update(t,i==0);
                    var frame=Paint(width,height,1,d=>
                    {
                        d.DrawImage(bg,new Rect(0,0,width,height));
                        d.PushTransform(new TranslateTransform(width*.5-80*scale,479-145*scale));
                        d.PushTransform(new ScaleTransform(scale,scale));
                        art.Pet.Composite(d,art.LastPose);
                        d.Pop();d.Pop();
                        int k=0;
                        while(k+1<marks.Length&&marks[k+1]<=t)k++;
                        double opacity=k>0?Smooth((t-marks[k])/.2):1;
                        if(k+1<marks.Length)opacity*=Smooth((marks[k+1]-t)/.19);
                        Center(d,titles[k],width*.5,554,23,Fade(C("FFF0E7"),opacity),true);
                        double u=t/duration;
                        Line(d,Stroke(C("E9DDFF"),2,.18),218,600,646,600);
                        Line(d,Stroke(C("F6BAA9"),2),218,600,218+428*u,600);
                        Spot(d,C("FFE0CE"),218+428*u,600,3.4);
                    });
                    frame.CopyPixels(bytes,width*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(bytes,i));
                    if(i%150==0)Console.WriteLine("Body film "+i+" / "+duration*fps);
                }
            }
            finally { Marshal.ThrowExceptionForHR(FinishVideo()); }
        }
    }
}
