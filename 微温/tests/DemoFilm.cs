using System;
using System.IO;
using System.Windows;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Storage;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Render
    {
        const int Fw=1280,Fh=720,Fps=30;
        const string FilmFile=PreviewPrefix+"交互演示.mp4";
        [DllImport("Video.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int StartVideo(string path,int w,int h,int fps);
        [DllImport("Video.dll",ExactSpelling=true)]
        static extern int WriteFrame(byte[] data,int index);
        [DllImport("Video.dll",ExactSpelling=true)]
        static extern int FinishVideo();

        static void Say(DrawingContext d,string s,double x,double y,double size,string rgb,bool bold=false,bool latin=false)
        {
            d.DrawText(Label(s,size,C(rgb),bold,1,latin),new Point(x,y));
        }
        static double FilmBrand(DrawingContext d,double x,double y,double size,string rgb,bool alignRight=false)
        {
            var name=Label(Brand.Name,size,C(rgb),true,1,true);
            double left=alignRight?x-name.Width:x;
            d.DrawText(name,new Point(left,y));
            return left+name.Width;
        }
        static Point Between(Point a,Point b,double t)=>a+(b-a)*Smooth(t);
        static BitmapSource Backdrop()
        {
            return Paint(Fw,Fh,1,d=>
            {
                var bg=new LinearGradientBrush(C("F9EDED"),C("D3CFE0"),31);
                d.DrawRectangle(bg,null,new Rect(0,0,Fw,Fh));
                d.DrawEllipse(Puff(C("FFC4B6"),.66),null,new Point(1060,559),515,495);
                d.DrawEllipse(Puff(C("FFF1DD"),.80),null,new Point(870,483),352,334);
                d.DrawEllipse(Puff(C("AA9EE6"),.42),null,new Point(1170,52),412,430);
                for(int j=19;j>=1;j--)
                    d.DrawRoundedRectangle(B("47344F",.011),null,new Rect(64-j,91-j*.72,534+2*j,524+j*1.65),21+j,21+j);
                d.DrawRoundedRectangle(new LinearGradientBrush(C("3E3B57"),C("26273F"),60),null,new Rect(64,82,534,524),21,21);
                d.PushClip(new RectangleGeometry(new Rect(64,82,534,524),21,21));
                d.DrawEllipse(Puff(C("8880CB"),.3),null,new Point(585,72),276,255);
                d.DrawEllipse(Puff(C("D78F91"),.18),null,new Point(120,493),261,286);
                d.Pop();
                Say(d,"认知心理学  /  第 05 讲",103,120,15,"E4B8B7",true);
                Say(d,"解释深度错觉",101,166,42,"FFFAF4",true);
                Say(d,"Illusion of Explanatory Depth",105,229,18,"CCC7DC",false,true);
                Line(d,Stroke(C("DFD6E8"),.85,.23),105,283,557,283);
                FilmBrand(d,1188,51,24,"49435C",true);
                Say(d,"一起学的桌面搭子",1068,90,15,"605770");
                Say(d,"交互演示    /    加速提问，模拟音量",65,662,14,"605970");
            });
        }

        static void Lesson(DrawingContext d,double t)
        {
            double x0=136;
            for(int i=0;i<5;i++)
            {
                double x=x0+96*i;
                bool gap=i==2||i==4;
                double turn=Smooth((t-4.4)/1.62);
                double h=gap?1-turn:1;
                double r=24+.8*Math.Sin(t*2+i);
                if(i>0)
                {
                    var pen=Stroke(C("DECFE6"),1.25,.43);
                    for(int j=0;j<5;j++) Line(d,pen,x-67+j*8,362,x-64+j*8,362);
                }
                var tone=Mix(C("9EADFF"),C("FFA780"),i*.25);
                double pulse=.5+.5*Math.Sin(t*2.45-i*1.71);
                d.DrawEllipse(Puff(tone,.41*h),null,new Point(x,362),r+18+pulse*9,r+18+pulse*9);
                d.DrawEllipse(null,Stroke(tone,1,.65),new Point(x,362),r+1,r+1);
                var core=new RadialGradientBrush(Mix(tone,Paper,.65),tone){GradientOrigin=new Point(.3,.28),RadiusX=.69,RadiusY=.78};
                d.DrawEllipse(core,null,new Point(x,362),r*h,r*h);
                if(gap)Center(d,"?",x,361,22,Fade(tone,turn),true);
            }
            Center(d,"理解的环节",331,427,15,C("D9D3E1"));
            string[] captions={"读着很熟，就会觉得自己全懂了。","试着讲出来，才发现中间少了几步。","能把每一步连起来吗？"};
            int index=t<4.8?0:t<10.4?1:2;
            double transition=index==0?1:Smooth((t-(index==1?4.8:10.4))/.38);
            d.PushOpacity(transition);
            Center(d,captions[index],331,492+5*(1-transition),21,C("FFF6EE"),true);
            d.Pop();
            double current=52+t;
            double fraction=current/238;
            var white=Stroke(C("FEF6F6"),2.5);
            Line(d,white,106,556,106,570); Line(d,white,113,556,113,570);
            Line(d,Stroke(C("FFFFFF"),2.6,.24),139,563,435,563);
            Line(d,Stroke(C("F9AA8F"),3.3),139,563,139+296*fraction,563);
            Spot(d,C("FFE2CC"),139+296*fraction,563,4);
            Say(d,TimeSpan.FromSeconds(current).ToString(@"m\:ss")+"  /  3:58",459,551,15,"E2DCE6",false,true);
        }
        static void CursorMark(DrawingContext d,Point p,bool down,double t)
        {
            d.PushTransform(new TranslateTransform(p.X,p.Y));
            if(down)
            {
                double r=18+1.7*Math.Sin(10*t);
                d.DrawEllipse(B("FFFFFF",.20),Stroke(C("FFFFFF"),1.7,.89),new Point(),r,r);
            }
            d.PushTransform(new ScaleTransform(down?.9:1.15,down?.9:1.15));
            var g=Geometry.Parse("M0,0 L1,19 L5.5,14.3 L8.7,21.6 L12.4,20 L9.4,13 L16.1,13 Z");
            d.DrawGeometry(B("312D42"),Stroke(C("FFFFFF"),1.35),g);
            d.Pop();d.Pop();
        }
        static void Explain(DrawingContext d,double t)
        {
            double[] starts={0,2,3.68,10.2,12.65,15,18};
            string[] words={"轻拉手臂，松手回弹","抓住脑袋，来回摇醒","一起看课，额头慢慢变热","有个疑问，悄悄冒出来","悬停，让问题展开","按住气泡，讲给它听","回应就好，气泡会散开"};
            int i=0;while(i+1<starts.Length&&t>=starts[i+1])i++;
            double mix=i==0?1:Smooth((t-starts[i])/.32);
            d.PushOpacity(mix);
            Center(d,words[i],943,660+6*(1-mix),22,C("46405D"),true);
            d.Pop();
        }
        // Use the shipping soft body, timer, stage compositor and mist renderer.
        // The only mocked inputs are pointer motion and the microphone envelope.
        public static void Film(bool stills)
        {
            Directory.CreateDirectory("preview");
            if(!stills)Marshal.ThrowExceptionForHR(StartVideo(Path.GetFullPath(FilmFile),Fw,Fh,Fps));
            var bg=Backdrop();
            byte[] pixels=new byte[Fw*Fh*4];
            var state=new Session();
            var home=new Point(1032,546);
            var art=new StageArt(state,new Preferences{Scale=1.65},home,new Rect(0,0,Fw,Fh)){AllowHint=false};
            art.Update(0,true);
            var rig=art.Pet.Rig;
            var shake=new ShakeMeter();
            var hand=rig.Limbs[0].Tip.XY;
            var head=rig.Head.XY;
            var refuge=new Point(662,560);
            Point mouse=refuge, orbit=new Point(), pickup=new Point();
            int[] keys={0,37,90,142,285,328,366,422,500,551,595};
            for(int i=0;i<Fps*21;i++)
            {
                double t=i/(double)Fps;
                bool held=false;
                if(i<24)mouse=Between(new Point(828,509),art.World(rig.Limbs[0].Tip.XY),t/.8);
                if(i==24)
                {
                    hand=rig.Limbs[0].Tip.XY;rig.Grab(0,hand);art.Dragging=true;
                }
                if(i>=24 && i<49)
                {
                    var at=hand+new Vector(-21,-8)*Smooth((t-.8)/.46);
                    mouse=art.World(at);rig.Drag(at);held=true;
                }
                if(i==49){rig.Release();art.Dragging=false;pickup=mouse;}
                if(i>=49 && i<72)mouse=Between(pickup,art.World(rig.Head.XY),(t-49/30.0)/.74);
                if(i==72)
                {
                    head=rig.Head.XY;rig.Grab(-1,head);art.Dragging=true;
                    shake.Begin(art.World(head),t);
                }
                if(i>=72&&i<110)
                {
                    double f=(i-72)/38.0;
                    var shift=new Vector(Math.Sin(f*Math.PI*9)*108*Math.Sin(f*Math.PI),-56*Math.Sin(f*Math.PI));
                    rig.Drag(head+shift/1.65);
                    mouse=home+(head-new Point(80,145))*1.65+shift;held=true;
                    shake.Move(mouse,t);art.Effort=shake.Effort;
                }
                if(i==110)
                {
                    if(!shake.Ready)throw new Exception("Shake did not wake the companion");
                    pickup=mouse;rig.Release();art.Dragging=false;art.Anchor=home;
                    state.Begin(Mode.Demo,t);art.AwakenedAt=t;
                }
                if(i>=110 && i<360)mouse=Between(pickup,refuge,(t-3.75)/1.2);
                if(state.Advance(t))
                {
                    state.Present(Prompts.Demo(Kind.Cause,0),state.Generation,t);art.Born=t;
                }
                if(i>=360 && i<390)
                {
                    mouse=Between(refuge,art.Air.Orb.Position,(t-12)/.92);
                    if(art.Air.Orb.Contains(mouse,2))art.Over=ActionId.Talk;
                }
                if(i==390)
                {
                    if(art.Over!=ActionId.Talk)throw new Exception("Pointer missed the mist bubble");
                    orbit=art.Air.Orb.Position;
                }
                if(i>=390 && i<540)
                    mouse=Between(orbit,orbit+new Vector(90,56),(t-13.1)/.5);
                if(i==450){state.Listen(t);art.Air.MicOn=true;}
                if(i>=450 && i<540)
                {
                    held=true;art.Air.Heard=i>459;
                    art.Air.Level=Smooth((t-15)/.28)*(.24+.68*Math.Abs(Math.Sin(t*8.3)*Math.Cos(t*6.11)));
                }
                if(i==540)
                {
                    state.Release(true,t);pickup=mouse;art.Over=ActionId.None;
                }
                if(i>=540)mouse=Between(pickup,refuge,(t-18.07)/1.16);
                art.Update(t);
                if(stills&&Array.IndexOf(keys,i)<0)continue;
                var frame=Paint(Fw,Fh,1,d=>
                {
                    d.DrawImage(bg,new Rect(0,0,Fw,Fh));Lesson(d,t);art.Paint(d);Explain(d,t);CursorMark(d,mouse,held,t);
                });
                if(stills)File.WriteAllBytes(@"build\frame"+i+".png",Png(frame));
                else
                {
                    frame.CopyPixels(pixels,Fw*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(pixels,i));
                }
                if(i%60==0){GC.Collect();Console.WriteLine("Rendered "+i+" / 630");}
            }
            if(!stills)Marshal.ThrowExceptionForHR(FinishVideo());
        }
        // Decode through the Windows player path, independent of the encoder's raw RGB format.
        static async Task PlayerPreview(bool soft,bool swing)
        {
            var file=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(swing?GravityFile:soft?SoftFile:FilmFile)).AsTask().ConfigureAwait(false);
            var composition=new MediaComposition();
            composition.Clips.Add(await MediaClip.CreateFromFileAsync(file).AsTask().ConfigureAwait(false));
            Console.WriteLine("Duration: "+composition.Duration.TotalSeconds);
            if(Math.Abs(composition.Duration.TotalSeconds-(swing?7:21))>.15)throw new Exception("Unexpected playback duration");
            var samples=swing?new[]{0,1100,2700,3720,5100,5900,6900}:soft?new[]{0,1583,5083,8667,12042,17063,18600,20604}:new[]{0,3033,12200,14100,16500,18366,20950};
            foreach(int ms in samples)
            {
                using(var thumb=await composition.GetThumbnailAsync(TimeSpan.FromMilliseconds(ms),Fw,Fh,VideoFramePrecision.NearestFrame).AsTask().ConfigureAwait(false))
                using(var source=thumb.AsStreamForRead())
                using(var bitmap=new System.Drawing.Bitmap(source))
                {
                    if(bitmap.Width!=Fw || bitmap.Height!=Fh || bitmap.GetPixel(74,260).R>140||
                        (!soft&&bitmap.GetPixel(400,630).R<155) || (soft&&!swing&&bitmap.GetPixel(145,642).R<65))
                        throw new Exception("Unexpected frame colors or orientation at "+ms);
                    bitmap.Save((swing?@"build\decoded-swing-":soft?@"build\decoded-soft-":@"build\decoded")+ms+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
                Console.WriteLine("Decoded and checked "+ms+" ms.");
            }
        }
        public static void FilmCheck(bool soft=false,bool swing=false)=>Task.Run(()=>PlayerPreview(soft,swing)).GetAwaiter().GetResult();
    }
}
