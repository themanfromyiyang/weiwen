using System;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Tray=System.Windows.Forms;

[assembly: AssemblyTitle(WeiWen.Brand.Name)]
[assembly: AssemblyProduct(WeiWen.Brand.Name+" · 学习搭子")]
[assembly: AssemblyDescription("会发热、冒泡、问问题的桌面小同学")]
[assembly: AssemblyVersion("2.10.0.0")]
// build.ps1 calls csc directly. Without this attribute the CLR selects legacy TLS defaults.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace WeiWen
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            using (var mutex=new Mutex(true,@"Local\WeiWen-Study-20-12",out bool first))
            using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\WeiWen-Study-Recall"))
            {
                if(!first){signal.Set();return 0;}
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var buddy=new BuddyWindow();
                var reg=ThreadPool.RegisterWaitForSingleObject(signal,(s,timeout)=>
                {
                    if(!buddy.Dispatcher.HasShutdownStarted)buddy.Dispatcher.BeginInvoke((Action)buddy.Recall);
                },null,Timeout.Infinite,false);
                app.MainWindow=buddy;
                if(Array.IndexOf(args,"--settings")>=0)buddy.Loaded+=(s,e)=>buddy.Dispatcher.BeginInvoke((Action)buddy.OpenSettings);
                try{return app.Run(buddy);}
                finally{reg.Unregister(null);mutex.ReleaseMutex();}
            }
        }
    }

    internal sealed partial class BuddyWindow
    {
        Tray.NotifyIcon tray;
        Tray.ContextMenuStrip trayMenu;
        System.Drawing.Icon trayArt;
        void TrayAttach()
        {
            try
            {
                trayArt=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                trayMenu=new Tray.ContextMenuStrip();
                var menuFont=new System.Drawing.Font(Ink.PreferredFont+" 55 Regular",trayMenu.Font.Size);
                if(menuFont.Name.StartsWith(Ink.PreferredFont,StringComparison.OrdinalIgnoreCase) ||
                   menuFont.Name.StartsWith("阿里巴巴普惠体",StringComparison.Ordinal))
                    trayMenu.Font=menuFont;
                trayMenu.Disposed+=(s,e)=>menuFont.Dispose();
                var fade=new Tray.Timer{Interval=15};
                var elapsed=new System.Diagnostics.Stopwatch();
                bool dismiss=false;
                double from=0;
                trayMenu.Opening+=(s,e)=>{
                    dismiss=false;from=trayMenu.Opacity=0;
                    elapsed.Restart();fade.Start();
                };
                trayMenu.Closing+=(s,e)=>{
                    if(shuttingDown||trayMenu.Opacity<=.01)return;
                    e.Cancel=true;
                    if(dismiss)return;
                    dismiss=true;from=trayMenu.Opacity;
                    elapsed.Restart();fade.Start();
                };
                fade.Tick+=(s,e)=>{
                    double u=Ink.Smooth(elapsed.Elapsed.TotalMilliseconds/(dismiss?115:155));
                    trayMenu.Opacity=from+((dismiss?0:1)-from)*u;
                    if(u<1)return;
                    fade.Stop();
                    if(dismiss)trayMenu.Close();
                };
                trayMenu.Disposed+=(s,e)=>fade.Dispose();
                trayMenu.Items.Add("叫回 "+Brand.Name,null,(s,e)=>Recall());
                trayMenu.Items.Add("设置",null,(s,e)=>OpenSettings());
                trayMenu.Items.Add("让它休眠",null,(s,e)=>SleepNow());
                trayMenu.Items.Add("结束学习",null,(s,e)=>EndStudy());
                trayMenu.Items.Add(new Tray.ToolStripSeparator());
                trayMenu.Items.Add("退出 "+Brand.Name,null,(s,e)=>Close());
                tray=new Tray.NotifyIcon{Icon=trayArt,Text=Brand.Name+" · 学习搭子",ContextMenuStrip=trayMenu,Visible=true};
                tray.MouseClick+=(s,e)=>{if(e.Button==Tray.MouseButtons.Left) Recall();};
            }
            catch { /* Right-clicking the character remains available without the tray. */ }
            SystemEvents.SessionSwitch+=OnSessionChange;SystemEvents.PowerModeChanged+=OnPower;
            SystemEvents.DisplaySettingsChanged+=OnScreenChanged;
        }
        void OnSessionChange(object s,SessionSwitchEventArgs e)
        {
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect)
                Dispatcher.BeginInvoke((Action)SleepNow);
        }
        void OnPower(object s,PowerModeChangedEventArgs e)
        {
            if(e.Mode==PowerModes.Suspend) Dispatcher.BeginInvoke((Action)SleepNow);
        }
        void OnScreenChanged(object s,EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(()=>{SleepNow();Recall();}));
        }
        void TrayDetach()
        {
            SystemEvents.SessionSwitch-=OnSessionChange;SystemEvents.PowerModeChanged-=OnPower;
            SystemEvents.DisplaySettingsChanged-=OnScreenChanged;
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            trayMenu?.Dispose();trayArt?.Dispose();
        }
    }
}
