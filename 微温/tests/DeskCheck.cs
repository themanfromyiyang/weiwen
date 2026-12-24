using System;
using System.Windows;
using System.Threading.Tasks;
using System.Windows.Threading;
namespace WeiWen
{
    // Interactive quality gate. Uses the real desktop window, without credentials, tray, screen uploads or a microphone.
    internal static class DeskCheck
    {
        [STAThread]
        static int Main()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var host=new BuddyWindow(true){Title=Brand.Name+" · 交互验证",ShowInTaskbar=true};
            app.MainWindow=host;
            host.Loaded+=(s,e)=>
            {
                var work=SystemParameters.WorkArea;
                host.MoveAnchor(new Point(work.X+work.Width*.5,work.Y+work.Height*.66));
            };
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
            timer.Tick+=(s,e)=>{timer.Stop();host.Close();};timer.Start();
            return app.Run(host);
        }
    }
}
