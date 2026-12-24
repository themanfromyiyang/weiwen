using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Windows.Media.Editing;
using Windows.Storage;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Render
    {
        public static void FusionFilm()
        {
            var s=new Session();
            var art=new StageArt(s,new Preferences{Scale=1.65},new Point(1056,580),
                new Rect(0,0,Fw,Fh)){AllowHint=false};
            s.Begin(Mode.Demo,0);
            var first=Prompts.Demo(Kind.Cause,4);
            var second=Prompts.Demo(Kind.WhatIf,5);
            void Add(Question q,string topic,double now)
            {
                s.Hurry();
                if(!s.Advance(now) || !s.Present(q,s.Generation,now,topic))throw new Exception("Failed to present preview");
                art.Born=now;
            }
            Add(new Question(Kind.Example,"能给我举一个种子发芽的例子吗？"),"萌发",.1);
            Add(new Question(Kind.Retell,"能用自己的话讲讲什么是蒸腾作用吗？"),"蒸腾作用",.2);
            Add(new Question(Kind.Example,"身边有哪些植物会向着光生长呢？"),"向光性",.3);
            art.Update(3,true);
            var bg=Paint(Fw,Fh,1,d=>
            {
                d.DrawRectangle(new LinearGradientBrush(C("302C49"),C("1D1D33"),60),null,new Rect(0,0,Fw,Fh));
                d.DrawEllipse(Puff(C("8773D5"),.25),null,new Point(886,233),566,541);
                d.DrawEllipse(Puff(C("F09585"),.12),null,new Point(161,511),511,467);
                double divider=FilmBrand(d,75,59,25,"FFE6D7")+28;
                Line(d,Stroke(C("EBDAFF"),1,.46),divider,66,divider,91);
                Say(d,"提问气泡",divider+23,65,17,"E6DCFB");
                Say(d,"模拟课堂   /   加速提问",1006,68,15,"CEBFDE");
                Say(d,"光照与植物生长",74,177,38,"FFFCF7",true);
                Say(d,"两盆花的光照不同，温度也不一样。",77,243,21,"D9CFEF");
                Line(d,Stroke(C("FBF0FF"),1,.2),78,306,569,306);
            });
            string file=Path.GetFullPath(PreviewPrefix+"气泡融合.mp4");
            var bytes=new byte[Fw*Fh*4];
            Marshal.ThrowExceptionForHR(StartVideo(file,Fw,Fh,Fps));
            try
            {
                var far=new Point(578,549);
                Point cursor=far;
                for(int f=0;f<14*Fps;f++)
                {
                    double t=f/(double)Fps,now=t+4;
                    if(f==9)Add(first,"对照组",now);
                    else if(f==90){Add(second,"对照组",now);QuestionFusion.Demo(s,now);}
                    else s.Advance(now);
                    var joined=s.Bubbles.FirstOrDefault(b=>b.Joined);
                    if(joined!=null && art.Air.View(joined)!=null)
                    {
                        var at=art.Air.View(joined).Position;
                        var aim=at+new Vector(-26,22)+new Vector(-92,22)*Smooth((t-9.7)/.44);
                        cursor=Between(far,aim,(t-8.85)/.84);
                        if(t>=12.32)cursor=Between(aim,far,(t-12.32)/.65);
                        var hit=art.Air.Pick(s,cursor);
                        art.Over=hit==joined?ActionId.Talk:ActionId.None;
                        if(hit==joined)s.Select(joined);
                    }
                    art.Update(now,false,cursor);
                    var frame=Paint(Fw,Fh,1,d=>
                    {
                        d.DrawImage(bg,new Rect(0,0,Fw,Fh));
                        void Excerpt(Question q,double y,double fade)
                        {
                            d.PushOpacity(fade);
                            BubbleArt.Disk(d,92,y+14,14,Glow[(int)q.Kind],1);
                            var lines=BubbleArt.Lines(q.Text,19);
                            for(int i=0;i<lines.Length;i++)Say(d,lines[i],123,y+i*32,20,"FFF7F3");
                            d.Pop();
                        }
                        Excerpt(first,348,Smooth((t-.3)/.55));
                        Excerpt(second,443,Smooth((t-3)/.55));
                        art.Paint(d);
                        if(t>8.8 && t<13.24)
                        {
                            d.PushOpacity(Smooth((t-8.8)/.2)*Smooth((13.24-t)/.26));
                            CursorMark(d,cursor,false,t);d.Pop();
                        }
                        Say(d,s.Bubbles.Count+" / 5",77,611,20,"FFE1C7",true,true);
                        Say(d,s.Merging?"两滴颜色慢慢交融":joined!=null?"两道相关的问题合成了一个新问题":s.Full?"五个气泡都在，原题继续保留":"不同的问题各自漂浮",153,612,17,"EEE5F8");
                        Line(d,Stroke(C("FDF6FF"),2,.14),78,662,1202,662);
                        Line(d,Stroke(C("F1B9BD"),2),78,662,78+1124*t/14,662);
                    });
                    if(f==154 || f==201 || f==209 || f==215 || f==233 || f==319)
                        File.WriteAllBytes(@"build\fusion-"+f+".png",Png(frame));
                    frame.CopyPixels(bytes,Fw*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(bytes,f));
                }
                if(s.Bubbles.Count!=4 || !s.Bubbles.Any(x=>x.Joined))throw new Exception("Fusion did not complete");
            }
            finally{Marshal.ThrowExceptionForHR(FinishVideo());}
            Task.Run(async ()=>{
                var media=await StorageFile.GetFileFromPathAsync(file).AsTask().ConfigureAwait(false);
                var composition=new MediaComposition();
                composition.Clips.Add(await MediaClip.CreateFromFileAsync(media).AsTask().ConfigureAwait(false));
                if(Math.Abs(composition.Duration.TotalSeconds-14)>.05)throw new Exception("Unexpected clip length");
                foreach(int f in new[]{154,208,319})
                using(var thumb=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(f/30.0),Fw,Fh,VideoFramePrecision.NearestFrame).AsTask().ConfigureAwait(false))
                using(var stream=thumb.AsStreamForRead())
                using(var frame=new System.Drawing.Bitmap(stream))
                    frame.Save(@"build\decoded-fusion-"+f+".png",System.Drawing.Imaging.ImageFormat.Png);
            }).GetAwaiter().GetResult();
            Console.WriteLine("Fusion preview verified at 14 seconds, 420 frames");
        }
    }
}
