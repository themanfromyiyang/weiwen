using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using System.Linq;
using System.Text;

namespace WeiWen;
internal static class Apple {
    const string Obj="/usr/lib/libobjc.A.dylib";
    [DllImport(Obj)]static extern nint objc_getClass(string name);
    [DllImport(Obj)]static extern nint sel_registerName(string name);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern nint Message(nint receiver,nint method,nint a=default,nint b=default,nint c=default);
    [StructLayout(LayoutKind.Sequential)]struct NSPoint {public double X,Y;}
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern NSPoint Location(nint receiver,nint method);
    static nint Send(nint obj,string method,nint a=default,nint b=default,nint c=default)=>Message(obj,sel_registerName(method),a,b,c);
    static nint Class(string name)=>objc_getClass(name);
    static nint Host(Window w){
        var h=w.TryGetPlatformHandle();
        if(h==null)return nint.Zero;
        if(h.HandleDescriptor=="NSWindow")return h.Handle;
        if(h.HandleDescriptor=="NSView")return Send(h.Handle,"window");
        return nint.Zero;
    }
    // Cocoa frames are in points. Flip Y for the top-left based canvas.
    [StructLayout(LayoutKind.Sequential)]struct FrameRect {public double X,Y,W,H;}
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern FrameRect GetRect(nint receiver,nint method);
    [DllImport(Obj,EntryPoint="objc_msgSend_stret")]static extern void GetRectIntel(out FrameRect rect,nint receiver,nint method);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern void SetPoint(nint receiver,nint method,NSPoint p);
    static Rect ReadFrame(nint receiver,string selector){
        FrameRect f;
        var sel=sel_registerName(selector);
        if(RuntimeInformation.ProcessArchitecture==Architecture.X64)GetRectIntel(out f,receiver,sel);
        else f=GetRect(receiver,sel);
        return new Rect(f.X,-f.Y-f.H,f.W,f.H);
    }
    public static Rect Frame(Window w)=>ReadFrame(Host(w),"frame");
    public static Rect Work(Window w){
        var screen=Send(Host(w),"screen");
        return ReadFrame(screen!=0?screen:Send(Class("NSScreen"),"mainScreen"),"visibleFrame");
    }
    public static void Place(Window w,Point top)=>SetPoint(Host(w),sel_registerName("setFrameTopLeftPoint:"),new NSPoint{X=top.X,Y=-top.Y});
    public static Point Pointer(Window w,Point fallback){
        var h=Host(w);if(h==nint.Zero)return fallback;
        var p=Location(h,sel_registerName("mouseLocationOutsideOfEventStream"));
        return new Point(p.X,w.ClientSize.Height-p.Y);
    }
    public static void Pass(Window w,bool ignore){
        var h=Host(w);if(h!=nint.Zero&&((int)Send(h,"ignoresMouseEvents")!=0)!=ignore)Send(h,"setIgnoresMouseEvents:",ignore?1:0);
    }
    static string Text(nint str)=>str==nint.Zero?"":Marshal.PtrToStringUTF8(Send(str,"UTF8String"))??"";
    static nint String(string s){
        var ptr=Marshal.StringToCoTaskMemUTF8(s);
        try{return Send(Class("NSString"),"stringWithUTF8String:",ptr);}
        finally{Marshal.FreeCoTaskMem(ptr);}
    }

    [DllImport(Quartz)]
    [return:MarshalAs(UnmanagedType.I1)]
    internal static extern bool CGPreflightScreenCaptureAccess();
    [DllImport(Quartz)]
    [return:MarshalAs(UnmanagedType.I1)]
    internal static extern bool CGRequestScreenCaptureAccess();

    internal readonly record struct Source(int Pid,int Window,int Title);
    [DllImport(Quartz)]static extern nint CGWindowListCopyWindowInfo(uint options,uint relative);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]static extern void CFRelease(nint value);
    // Query window order, not the order in SCShareableContent.windows.
    internal static Source Front(){
        var app=Send(Send(Class("NSWorkspace"),"sharedWorkspace"),"frontmostApplication");
        int pid=(int)Send(app,"processIdentifier");
        var target=Text(Send(app,"bundleIdentifier"));
        if(pid<=0||pid==Environment.ProcessId||string.IsNullOrWhiteSpace(target)||
            System.Text.RegularExpressions.Regex.IsMatch(target,"1password|keychain|password|wechat|messages|signal|slack|mail|wallet|terminal|bitwarden",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return default;
        var windows=CGWindowListCopyWindowInfo(17,0);
        if(windows==0)return default;
        try{
            var owner=String("kCGWindowOwnerPID");var layer=String("kCGWindowLayer");
            for(int i=0,n=(int)Send(windows,"count");i<n;i++){
                var w=Send(windows,"objectAtIndex:",i);
                int Number(nint k)=>(int)Send(Send(w,"objectForKey:",k),"intValue");
                if(Number(owner)!=pid||Number(layer)!=0)continue;
                var title=Text(Send(w,"objectForKey:",String("kCGWindowName")));
                int id=Number(String("kCGWindowNumber"));
                if(id<=0||Private(title))return default;
                return new Source(pid,id,title.GetHashCode());
            }
            return default;
        }finally{CFRelease(windows);}
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void Callback(nint block,nint result,nint error);
    static readonly Callback onList=SelectWindow,onImage=ReadImage;
    const string SystemLib="/usr/lib/libSystem.B.dylib";
    [DllImport(SystemLib)]static extern nint _Block_copy(nint value);
    [DllImport(SystemLib)]static extern void _Block_release(nint value);
    static readonly nint stackClass=NativeLibrary.GetExport(NativeLibrary.Load(SystemLib),"_NSConcreteStackBlock");
    static readonly nint descriptor=Descriptor();
    static nint Descriptor(){
        var d=Marshal.AllocHGlobal(16);
        Marshal.WriteInt64(d,0,0);Marshal.WriteInt64(d,8,40);
        return d;
    }
    // Each copied block carries a request id, never a reference to the latest scan.
    static unsafe nint Block(Callback callback,long token){
        long* data=stackalloc long[5];
        data[0]=stackClass;data[1]=0;data[2]=Marshal.GetFunctionPointerForDelegate(callback);
        data[3]=descriptor;data[4]=token;
        return _Block_copy((nint)data);
    }
    sealed class Capture(Source source){
        public readonly Source Source=source;
        public readonly TaskCompletionSource<string> Done=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<long,Capture> pending=new();
    static long serial;
    static bool loaded;
    internal static async Task<string> Read(Source source){
        if(source==default||!OperatingSystem.IsMacOSVersionAtLeast(14))return "";
        if(!CGPreflightScreenCaptureAccess())throw new UnauthorizedAccessException();
        if(!loaded){
            NativeLibrary.Load("/System/Library/Frameworks/ScreenCaptureKit.framework/ScreenCaptureKit");
            NativeLibrary.Load("/System/Library/Frameworks/Vision.framework/Vision");
            loaded=true;
        }
        var job=new Capture(source);
        long token=System.Threading.Interlocked.Increment(ref serial);
        pending[token]=job;
        try{
            var b=Block(onList,token);
            try{Send(Class("SCShareableContent"),"getShareableContentExcludingDesktopWindows:onScreenWindowsOnly:completionHandler:",1,1,b);}
            finally{_Block_release(b);}
            return await job.Done.Task.WaitAsync(TimeSpan.FromSeconds(8));
        }finally{pending.TryRemove(token,out _);}
    }
    internal static bool TestCallbacks(){
        var b=Block(onList,-1);
        try{
            if(Marshal.ReadInt64(b,32)!=-1)return false;
            SelectWindow(b,0,0);
            return true;
        }finally{_Block_release(b);}
    }
    static void SelectWindow(nint block,nint result,nint error){
        long token=Marshal.ReadInt64(block,32);
        if(!pending.TryGetValue(token,out var job))return;
        var task=job.Done;
        try{
            if(result==nint.Zero){task.TrySetException(new InvalidOperationException());return;}
            var windows=Send(result,"windows");
            int count=(int)Send(windows,"count");
            for(int i=0;i<count;i++){
                var w=Send(windows,"objectAtIndex:",i);
                if((int)Send(Send(w,"owningApplication"),"processID")!=job.Source.Pid||(int)Send(w,"windowID")!=job.Source.Window||(int)Send(w,"windowLayer")!=0)continue;
                string title=Text(Send(w,"title"));
                if(!pending.ContainsKey(token)||Private(title)||!CGPreflightScreenCaptureAccess()||Front()!=job.Source)break;
                var filter=Send(Send(Class("SCContentFilter"),"alloc"),"initWithDesktopIndependentWindow:",w);
                var cfg=Send(Class("SCStreamConfiguration"),"new");
                Send(cfg,"setShowsCursor:",0);
                Send(cfg,"setWidth:",1600);Send(cfg,"setHeight:",1000);
                var imageBlock=Block(onImage,token);
                try{Send(Class("SCScreenshotManager"),"captureImageWithFilter:configuration:completionHandler:",filter,cfg,imageBlock);}
                finally{_Block_release(imageBlock);Send(filter,"release");Send(cfg,"release");}return;
            }
            task.TrySetResult("");
        }catch(Exception ex){task.TrySetException(ex);}
    }
    internal static bool Private(string s)=>System.Text.RegularExpressions.Regex.IsMatch(s,"验证码|密码|密钥|银行卡|支付|登录|隐私浏览|无痕|password|sign in|private browsing|incognito|api[ _-]?key|sk-[a-z0-9_-]{12,}",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static void ReadImage(nint block,nint image,nint error){
        if(!pending.TryGetValue(Marshal.ReadInt64(block,32),out var job))return;
        var task=job.Done;
        if(image==nint.Zero){task.TrySetException(new InvalidOperationException());return;}
        var retained=CGImageRetain(image);
        Task.Run(()=>{
            var pool=Send(Class("NSAutoreleasePool"),"new");
            nint handler=default,request=default;
            try{
                handler=Send(Send(Class("VNImageRequestHandler"),"alloc"),"initWithCGImage:options:",retained,Send(Class("NSDictionary"),"dictionary"));
                request=Send(Class("VNRecognizeTextRequest"),"new");
                var langs=Send(Class("NSMutableArray"),"array");
                foreach(string lang in new[]{"zh-Hans","en-US"})Send(langs,"addObject:",String(lang));
                Send(request,"setRecognitionLanguages:",langs);
                Send(handler,"performRequests:error:",Send(Class("NSArray"),"arrayWithObject:",request));
                var results=Send(request,"results");
                var text=new StringBuilder();
                for(int i=0;i<(int)Send(results,"count")&&i<100;i++){
                    var obs=Send(results,"objectAtIndex:",i);
                    text.AppendLine(Text(Send(Send(Send(obs,"topCandidates:",1),"firstObject"),"string")));
                }
                var s=text.ToString();task.TrySetResult(Private(s)?"":s);
            }catch(Exception ex){task.TrySetException(ex);}
            finally{CGImageRelease(retained);Send(request,"release");Send(handler,"release");Send(pool,"drain");}
        });
    }
    const string Quartz="/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    [DllImport(Quartz)]static extern nint CGImageRetain(nint image);
    [DllImport(Quartz)]static extern void CGImageRelease(nint image);
}

internal sealed partial class Companion {
    const string AL="/System/Library/Frameworks/OpenAL.framework/OpenAL";
    [DllImport(AL)]static extern nint alcCaptureOpenDevice(nint dev,uint rate,int format,int samples);
    [DllImport(AL)]static extern void alcCaptureStart(nint d);
    [DllImport(AL)]static extern void alcCaptureStop(nint d);
    [DllImport(AL)]static extern byte alcCaptureCloseDevice(nint d);
    [DllImport(AL)]static extern void alcGetIntegerv(nint d,int key,int size,out int n);
    [DllImport(AL)]static extern void alcCaptureSamples(nint d,[Out]short[] buffer,int count);
    nint mic;
    readonly short[] audio=new short[4096];
    bool StartAudio(){
        if(!OperatingSystem.IsMacOS())return false;
        try{
            mic=alcCaptureOpenDevice(nint.Zero,16000,0x1101,16000);
            if(mic!=nint.Zero)alcCaptureStart(mic);
        }catch{StopAudio();}
        return mic!=nint.Zero;
    }
    void Meter(){
        if(mic==nint.Zero)return;
        alcGetIntegerv(mic,0x312,1,out int count);count=Math.Min(count,audio.Length);
        if(count<1)return;
        alcCaptureSamples(mic,audio,count);
        double sum=0;for(int i=0;i<count;i++)sum+=audio[i]*(double)audio[i];
        art.Air.Level=Math.Min(1,Math.Sqrt(sum/count)/3000);art.Air.Heard|=art.Air.Level>.14;
        Array.Clear(audio);
    }
    void StopAudio(){
        if(mic!=nint.Zero){alcCaptureStop(mic);alcCaptureCloseDevice(mic);mic=nint.Zero;}
        if(art!=null)art.Air.MicOn=false;
    }
}
