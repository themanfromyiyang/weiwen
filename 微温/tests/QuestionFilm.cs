using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Storage;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Render
    {
        public static void AskFilm()
        {
            const int w=864,h=640,fps=30;
            var s=new Session();
            var art=new StageArt(s,new Preferences{Scale=1.65},new Point(563,492),new Rect(0,58,w,h-58)){AllowHint=false};
            s.Begin(Mode.Demo,0);
            art.Update(0,true);
            for(int i=1;i<=20;i++){s.Advance(i*.25);art.Update(i*.25);}
            var bg=Paint(w,h,1,d=>
            {
                d.DrawRectangle(new LinearGradientBrush(C("312F49"),C("201F34"),61),null,new Rect(0,0,w,h));
                d.DrawEllipse(Puff(C("8368C5"),.22),null,new Point(564,155),513,515);
                d.DrawEllipse(Puff(C("EF9F93"),.13),null,new Point(203,505),419,404);
                double divider=FilmBrand(d,42,33,22,"FFEADA")+22;
                Line(d,Stroke(C("EBDAFF"),1,.44),divider,39,divider,60);
                Say(d,"提问气泡",divider+20,37,17,"D4CDEA");
                Say(d,"模拟讲解",740,42,14,"BDB6D4");
            });
            Directory.CreateDirectory("preview");
            var bytes=new byte[w*h*4];
            string file=Path.GetFullPath(PreviewPrefix+"提问气泡.mp4");
            Marshal.ThrowExceptionForHR(StartVideo(file,w,h,fps));
            try
            {
                Point far=new Point(94,417),pt=far;
                for(int f=0;f<360;f++)
                {
                    double t=f/(double)fps,now=5+t;
                    if(s.Advance(now)){s.Present(Prompts.Demo(Kind.Cause,0),s.Generation,now);art.Born=now;}
                    var orb=art.Air.Orb;
                    if(t>=3.7&&t<9.7)
                    {
                        pt=Between(far,orb.Position+new Vector(-19,18),(t-3.7)/.95);
                        pt+=new Vector(-63,39)*Smooth((t-4.8)/.64);
                        art.Over=orb.Contains(pt,2)?ActionId.Talk:ActionId.None;
                    }
                    if(f==222){s.Listen(now);art.Air.MicOn=true;}
                    if(s.Phase==Phase.Listening)
                    {
                        art.Air.Heard=f>233;
                        art.Air.Level=.25+.67*Math.Abs(Math.Sin(t*7.1)*Math.Cos(t*5));
                    }
                    if(f==291){s.Release(true,now);art.Air.MicOn=false;art.Over=ActionId.None;}
                    if(f>=291)pt=Between(orb.Position+new Vector(-82,57),far,(t-9.7)/.83);
                    art.Update(now);
                    var frame=Paint(w,h,1,d=>
                    {
                        d.DrawImage(bg,new Rect(0,0,w,h));
                        art.Paint(d);
                        if(t>=3.4&&t<10.56)
                        {
                            d.PushOpacity(Smooth((t-3.4)/.25)*Smooth((10.56-t)/.25));
                            CursorMark(d,pt,s.Phase==Phase.Listening,t);d.Pop();
                        }
                        Line(d,Stroke(C("E9DDFF"),2,.18),218,593,646,593);
                        Line(d,Stroke(C("F6BAA9"),2),218,593,218+428*t/12,593);
                        Spot(d,C("FFE0CE"),218+428*t/12,593,3.4);
                    });
                    if(Array.IndexOf(new[]{41,54,59,66,99,162,247,302,352},f)>=0)
                        File.WriteAllBytes(@"build\ask"+f+".png",Png(frame));
                    frame.CopyPixels(bytes,w*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(bytes,f));
                }
            }
            finally{Marshal.ThrowExceptionForHR(FinishVideo());}
            Task.Run(async ()=>{
                var media=await StorageFile.GetFileFromPathAsync(file).AsTask().ConfigureAwait(false);
                var composition=new MediaComposition();
                composition.Clips.Add(await MediaClip.CreateFromFileAsync(media).AsTask().ConfigureAwait(false));
                Console.WriteLine("Question clip "+composition.Duration.TotalSeconds+" s");
                if(Math.Abs(composition.Duration.TotalSeconds-12)>.05)throw new Exception("Unexpected length");
                foreach(int f in new[]{54,99,162,247,302,352})
                {
                    using(var thumb=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(f/30.0),w,h,VideoFramePrecision.NearestFrame).AsTask().ConfigureAwait(false))
                    using(var stream=thumb.AsStreamForRead())
                    using(var frame=new System.Drawing.Bitmap(stream))
                        frame.Save(@"build\decoded-ask"+f+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }).GetAwaiter().GetResult();
        }
    }
}
