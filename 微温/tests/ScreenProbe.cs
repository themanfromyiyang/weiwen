using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading;
using System.Threading.Tasks;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class ScreenArea
    {
        public Snapshot TestCard()
        {
            if(Whole || pid!=Desktop.OurId)throw new InvalidOperationException("Only the test card is allowed");
            return ReadView(System.Drawing.Rectangle.Empty,()=>Unchanged() && Fixture(Handle).Bounds==Bounds);
        }
        public bool TestUnchanged()=>Unchanged();
        // Available only in Checks.exe. Keep test reads inside our own opaque, topmost fixture.
        internal static ScreenArea Fixture(IntPtr hwnd)
        {
            if(Desktop.Pid(hwnd)!=Desktop.OurId)throw new InvalidOperationException("Expected a local test window.");
            var r=Visible(hwnd);
            if(r.Width<500||r.Height<200||r.Width>1800||r.Height>1100)throw new InvalidOperationException("Invalid fixture size");
            for(int x=1;x<r.Width;x+=40)for(int y=1;y<r.Height;y+=40)
                if(Desktop.WindowAt(r.Left+x,r.Top+y)!=hwnd)throw new InvalidOperationException("Another window is over the fixture.");
            return new ScreenArea(r,hwnd,false,Desktop.Title(hwnd),Desktop.OurId);
        }
    }
    internal static class OnScreen
    {
        public static int Run()
        {
            int result=1;
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var page=new StackPanel{Margin=new Thickness(38,36,38,20)};
            var title=new TextBlock{Text="解释深度错觉",FontFamily=Font,Foreground=B(Text),FontWeight=FontWeights.Bold,FontSize=34};
            page.Children.Add(title);
            var lines=new TextBlock{Text="我们会高估自己对熟悉事物的理解。\n自己讲一遍，才发现哪里说不清。",Margin=new Thickness(0,23,0,15),
                FontFamily=Font,FontSize=22,LineHeight=37,Foreground=B(Text)};
            page.Children.Add(lines);
            page.Children.Add(new TextBlock{Text=Brand.Name+" 正在测试识字，只读取这张示例卡片",FontFamily=Font,Foreground=B(Hint),FontSize=14});
            var w=new Window{Title=Brand.Name+" · 示例卡片",Topmost=true,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=670,Height=300,Content=page,Background=B("FFF2ED")};
            app.MainWindow=w;
            w.ContentRendered+=async (s,e)=>{
                try
                {
                    await Task.Delay(310);
                    var h=new WindowInteropHelper(w).Handle;
                    var area=ScreenArea.Fixture(h);
                    if(Desktop.GetForegroundWindow()!=h)
                    {
                        if(area.Read(System.Drawing.Rectangle.Empty,false)!=null)throw new InvalidOperationException("Foreground filter failed.");
                        Console.WriteLine("PASS: main app refused an unfocused capture.");
                    }
                    var frame=area.TestCard();
                    if(frame==null)throw new InvalidOperationException("Fixture is not readable.");
                    var notes=await LocalOcr.ScanAsync(frame,CancellationToken.None);
                    frame.Discard();
                    if(!notes.Page.Contains("解释深度错觉"))throw new InvalidOperationException("Fixture heading was not detected.");
                    Console.WriteLine("PASS: capture of own opaque WPF fixture, full client -> OCR -> recognized heading.");
                    int frames=0,selected=0;
                    var timing=System.Diagnostics.Stopwatch.StartNew();
                    var pump=Task.Run(()=>FramePump.RunAsync(area.Bounds.Size,
                        raw=>{
                            if(timing.Elapsed.TotalSeconds>=3)return false;
                            if(!area.Capture(raw,System.Drawing.Rectangle.Empty,
                                ()=>area.TestUnchanged() && ScreenArea.Fixture(h).Bounds==area.Bounds))return false;
                            frames++;return true;
                        },async (raw,at)=>{
                            var snap=Snapshot.FromBitmap(raw,true,true);
                            try
                            {
                                var text=await LocalOcr.ScanAsync(snap,CancellationToken.None);
                                if(text.Page.Contains("解释深度错觉"))selected++;
                            }
                            finally{snap.Discard();}
                        },CancellationToken.None));
                    await Task.Delay(650);
                    lines.Text="这是下一页课件。\n熟悉一个词和能解释它有什么区别？";
                    await Task.Delay(900);
                    lines.Text="本节小结\n试着用自己的话解释一下。";
                    await pump;
                    if(frames<38 || selected<3 || selected>=frames)throw new InvalidOperationException($"Fixture stream: {frames} frames, {selected} OCR images.");
                    Console.WriteLine($"PASS: owned WPF card, 3 seconds, {frames} captures, {selected} key frames verified with Windows OCR.");
                    w.Title=Brand.Name+" · 第二张示例卡片";
                    if(area.TestUnchanged())throw new InvalidOperationException("Could not detect title change.");
                    Console.WriteLine("PASS: old context invalidated when the fixture changed.");
                    result=0;
                }
                catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message);}
                finally{w.Close();}
            };
            app.Run(w);
            return result;
        }
    }
}
