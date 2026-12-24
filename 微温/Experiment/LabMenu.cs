using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;
namespace WeiWen {
internal sealed partial class LabApp {
    Window menu;
    TextBlock menuProgress;
    void InitMenu(){
        menu=Surface("THERMIND · 快捷操作",!invisible);
        menu.AllowsTransparency=true;menu.Background=Brushes.Transparent;
        menu.ShowActivated=!invisible;menu.UseLayoutRounding=true;
        new System.Windows.Interop.WindowInteropHelper(menu).EnsureHandle();
        menu.Deactivated+=(a,b)=>{if(menu.IsVisible&&!invisible)buddy.CloseMenu();};
        menu.PreviewKeyDown+=(a,b)=>{if(b.Key==Key.Escape){buddy.CloseMenu();b.Handled=true;}};
        menu.Closing+=(a,b)=>{if(!leaving){b.Cancel=true;home.Dispatcher.BeginInvoke((Action)buddy.CloseMenu);}};
    }
    void BringHome(Action view=null){
        if(Active)return;
        RestoreWindow(home);
        view?.Invoke();
        home.Show();if(!invisible)home.Activate();
    }
    void UpdateMenuTime(){
        if(!Active||menuProgress==null)return;
        menuProgress.Text=InVideo?Clock(r.Pos)+" / 03:00":s.Limit>0?"剩余 "+Clock(Math.Ceiling(Remaining)):"";
    }
    void DisplayMenu(bool show){
        if(!show){menu.Hide();menu.Content=null;menuProgress=null;return;}
        bool idle=!Active;
        bool minimized=!idle&&sheet.WindowState==WindowState.Minimized;
        bool available=paused&&canResume&&!exitScreen;
        bool live=SingleDemo&&!exitScreen;
        string state=idle?"实验版":minimized?"已最小化":paused?"已暂停":s.Trial?"模拟试跑":"学习中";
        var icon=Logo("THERMIND",false);
        var head=Ends(Row(icon,Space(Chip(state,Teal,Light),10)),WindowIcon("\uE8BB","收起快捷操作",buddy.CloseMenu));
        var body=Col();body.Width=296;
        Button Command(string label,Action fn,double width=0,string bg=Stone,string fg=Charcoal,double height=41){
            var b=Btn(label,()=>{buddy.CloseMenu();fn();},width,bg,fg,height,15);
            b.Padding=new Thickness(6,0,6,0);return b;
        }
        void Add(FrameworkElement item,double gap=10){body.Children.Add(Space(item,0,gap));}
        if(idle){
            Add(Txt("实验准备",21,Charcoal,true),0);
            Add(Txt("选择场次、检查材料或恢复上次进度。",15,Mauve),3);
            Add(Command("打开实验面板",()=>BringHome(inDashboard?null:(Action)Home),0,Charcoal,Light,45),17);
            Add(Row(Command("历史记录与导出",()=>BringHome(()=>History(null)),158),
                    Space(Command("操作说明",()=>BringHome(Help),128),10)));
            Add(Rule(),14);
            Add(Ends(Txt("拖动搭子可换位置",14,Mauve),Command("退出程序",home.Close,94,Light,Accent,33)),7);
        }else{
            bool inLesson=s.N>0&&s.Stage!="interview"&&s.Stage!="survey"&&s.Stage!="break";
            string name=inLesson?Titles[r.Unit()]:StageName(s.Stage);
            Add(Txt(name,20,Charcoal,true),0);
            menuProgress=Txt("",14,Teal,true);UpdateMenuTime();
            Add(Ends(Txt(inLesson?"第 "+s.N+" / 4 节    "+StageName(s.Stage):"微课学习",15,Mauve),menuProgress),4);
            Add(Command(available?"继续学习":minimized?"恢复学习窗口":"回到学习窗口",BackToStudy,0,Charcoal,Light,45),15);
            if(live){
                bool fast=!paused&&!holding&&!loading&&(InVideo||s.Stage=="quiz"||s.Stage=="review"||s.Stage=="break"||s.Stage=="brief");
                var panel=Command(inlinePanel?"收起实验员面板":"实验员面板",TogglePanel,fast?145:0,Green,Teal);
                Add(fast?(FrameworkElement)Row(panel,Space(Command(InVideo?"快进到下一步":s.Stage=="quiz"?"模拟交卷":"跳过倒计时",Fast,141),10)):panel);
            }
            Add(Rule(),14);
            var row=Row();
            if(!paused)row.Children.Add(Command("暂停学习",()=>{FocusStudy();PauseRun("申请暂停");},104,Paper));
            if(!minimized)row.Children.Add(Space(Command("最小化",MinimizeStudy,74,Paper),paused?0:8));
            Add(Ends(row,Command("退出学习",RequestExit,102,Light,Accent)),10);
        }
        var frame=Box(Col(head,Space(Box(body,Light,17,16),0,11)),Light,11,22);
        frame.Background=LabHeat.Surface;
        frame.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Ink.C("353054"),Opacity=.20,BlurRadius=22,ShadowDepth=4};
        var outer=Space(frame,14,14,14,18);
        outer.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        double w=Math.Ceiling(outer.DesiredSize.Width),h=Math.Ceiling(outer.DesiredSize.Height);
        menu.Content=outer;menu.Width=w;menu.Height=h;
        var p=buddy.Anchor;
        double x=p.X>work.Left+work.Width*.5?p.X-w-98:p.X+98;
        double y=p.Y-h+42;
        if((!buddy.HasInvite||buddy.Passive)&&p.Y-work.Top>=h+185){
            x=p.X-w/2;y=p.Y-h-179;
        }else if(buddy.HasInvite&&!buddy.Passive&&p.Y-work.Top<413)y=p.Y+54;
        menu.Left=Math.Round(Math.Max(work.Left,Math.Min(work.Right-w,x)));
        menu.Top=Math.Round(Math.Max(work.Top,Math.Min(work.Bottom-h,y)));
        menu.Show();Lift(menu);
        if(!invisible){
            menu.Activate();
            frame.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(130)));
            var move=new TranslateTransform();frame.RenderTransform=move;
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(12,0,TimeSpan.FromMilliseconds(160)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        }
    }
}
}
