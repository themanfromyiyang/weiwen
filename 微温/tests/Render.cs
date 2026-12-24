using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;
namespace WeiWen
{
    internal static partial class Render
    {
        internal const string PreviewPrefix=@"preview\"+Brand.Name+"-";
        public static RenderTargetBitmap Paint(int width,int height,double scale,Action<DrawingContext> action)
        {
            var view=new DrawingVisual();
            using(var d=view.RenderOpen())
            {
                d.PushTransform(new ScaleTransform(scale,scale));
                action(d);
                d.Pop();
            }
            var result=new RenderTargetBitmap((int)Math.Round(width*scale),(int)Math.Round(height*scale),96,96,PixelFormats.Pbgra32);
            result.Render(view);
            result.Freeze();
            return result;
        }
        internal static byte[] Png(BitmapSource bitmap)
        {
            var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=new MemoryStream()) { e.Save(f); return f.ToArray(); }
        }
        public static void Icon()
        {
            int[] sizes={16,24,32,48,64,128,256};
            byte[][] parts=sizes.Select(s=>Png(Paint(160,160,s/160.0,d=>
            {
                d.PushTransform(new ScaleTransform(1.265,1.265,80,93));
                new Thermal(Math.Max(160,s)).Draw(d,Pose.At(1,.97,1));
                d.Pop();
            }))).ToArray();
            using(var w=new BinaryWriter(File.Create(@"build\WeiWen.ico")))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)parts.Length);
                int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                    w.Write(parts[i].Length); w.Write(offset); offset+=parts[i].Length;
                }
                foreach(var bytes in parts) w.Write(bytes);
            }
        }
        public static void Contact()
        {
            var panel=new SettingsPanel(new Preferences{Source=Mode.Cloud});
            panel.Measure(new Size(456,5000));panel.Arrange(new Rect(0,0,456,panel.DesiredSize.Height));panel.UpdateLayout();
            var widget=new RenderTargetBitmap(456,(int)Math.Ceiling(panel.ActualHeight),96,96,PixelFormats.Pbgra32);
            widget.Render(panel); File.WriteAllBytes(@"build\settings.png",Png(widget));
            File.WriteAllBytes(@"build\bubbles.png",Png(Paint(1290,860,1,d=>
            {
                d.DrawRectangle(B("F5EAEB"),null,new Rect(0,0,1290,430));
                d.DrawRectangle(B("2B2A48"),null,new Rect(0,430,1290,430));
                for(int j=0;j<6;j++)
                {
                    d.PushTransform(new TranslateTransform(j%3*430,j/3*430));
                    var b=new BubbleArt{Time=1.4,MicOn=true,Level=.67,Heard=true};
                    var p=Pose.At(1.4,1,1);p.Look=-.86;p.Waiting=true;
                    var model=new Thermal(240);
                    d.PushTransform(new TranslateTransform(206,200));d.PushTransform(new ScaleTransform(1.35,1.35));
                    model.Draw(d,p); d.Pop();d.Pop();
                    var tip=new Point(206+model.Rig.Bead.X*1.35,200+model.Rig.Bead.Y*1.35);
                    var q=Prompts.Demo((Kind)(j%4),0);
                    var box=new Rect(0,0,430,430);
                    for(int i=0;i<82;i++)b.Orb.Update(tip,new Point(314,396),box,q,Phase.Asking,i*.04,0,i>58&&j!=0&&j!=3,false);
                    b.Orb.Draw(d,q,j==5?Phase.Listening:Phase.Asking,3.29,1.2,tip,b);
                    d.Pop();
                }
            })));
            File.WriteAllBytes(@"build\detail.png",Png(Paint(480,188,3,d=>
            {
                d.DrawRectangle(B("F6D3D5"),null,new Rect(0,0,480,188));
                for(int i=0;i<3;i++)
                {
                    var p=Pose.At(1.39, new[]{.09,.43,1}[i],i==0?0:1);
                    if(i==0)p.Look=0;
                    d.PushTransform(new TranslateTransform(160*i,20));
                    new Thermal(480).Draw(d,p);d.Pop();
                }
            })));
            File.WriteAllBytes(@"build\pulls.png",Png(Paint(820,420,1.5,d=>
            {
                d.DrawRectangle(B("FFEEF1"),null,new Rect(0,0,820,420));
                for(int j=0;j<8;j++)
                {
                    int limb=j%4;
                    var p=Pose.At(.6,.79,1);
                    var m=new Thermal(240);m.Rig.Update(p,0);
                    var from=m.Rig.Limbs[limb].Tip.XY;
                    m.Rig.Grab(limb,from);
                    m.Rig.Drag(new Point(from.X+(limb%2==0?-1:1)*(j>=4?22:51),from.Y+(j>=4?-45:limb>1?40:5)));
                    for(int f=0; f<50; f++) m.Rig.Update(p,.016);
                    d.PushTransform(new TranslateTransform(20+205*(j%4),13+(j/4)*210));
                    m.Draw(d,p,.016);d.Pop();
                }
            })));
            File.WriteAllBytes(@"build\looks.png",Png(Paint(920,510,1,d=>
            {
                d.DrawRectangle(B("F6F1F0"),null,new Rect(0,0,920,510));
                for(int i=0;i<4;i++)
                {
                    var p=Pose.At(.53, new[]{.09,.37,.7,1}[i],i==0?0:1);
                    p.Look=i==0?0:-.65;
                    double scale=1.43;
                    d.PushTransform(new TranslateTransform(230*i,26)); d.PushTransform(new ScaleTransform(scale,scale));
                    new Thermal(230).Draw(d,p);
                    d.Pop();d.Pop();
                }
                d.DrawRectangle(B("29283C"),null,new Rect(0,273,920,237));
                for(int i=0;i<5;i++)
                {
                    var p=Pose.At(1.8, new[]{.09,.23,.5,.99,.29}[i],i==0?0:i==1?.44:1);
                    p.Look=i==0?0:.5; p.Nodding=i==4?.84:0;
                    d.PushTransform(new TranslateTransform(12+i*184,301));
                    new Thermal(160).Draw(d,p); d.Pop();
                }
            })));
        }
    }
}
