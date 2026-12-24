using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using Screen=System.Windows.Forms.Screen;
using static WeiWen.LabUI;
using static WeiWen.LabMaterials;

namespace WeiWen {
internal sealed partial class LabApp {
    static readonly string[] Ordinal={"第一节","第二节","第三节","第四节"};
    static string When(char x)=>x=='0'?"自主学习":x=='X'?"即时解释":x=='Y'?"学习行为":"阶段回顾";
    static string PhaseColor(char x)=>x=='0'?Mauve:x=='X'?"45539A":x=='Y'?"9D3D59":"8B4829";
    static string PhaseBg(char x)=>x=='0'?Stone:x=='X'?"DFEAFD":x=='Y'?"FFE2E9":"FFE8C9";
    static string PlanName(int n)=>"P"+n.ToString("00");
    static FrameworkElement Stat(string label,string value,bool good=true){
        return Ends(Txt(label,16,Mauve),Txt(value,16,good?Teal:Accent,true),12);
    }
    static Border LabelChip(string code){
        var c=code[1];return Chip(UnitCode(code)+"   "+When(c),PhaseColor(c),PhaseBg(c));
    }
    FrameworkElement Schedule(int n){
        var stack=Col();
        for(int i=0;i<4;i++){
            string c=Plan[n-1][i];var t=Txt(Titles[c[0]-'A'],16,Charcoal,true);
            stack.Children.Add(Ends(Row(Txt(Ordinal[i],14,Mauve),Space(t,18)),LabelChip(c),12));
        }
        return stack;
    }
    static Button SelectButton(string name,Action change,bool chosen){
        var button=Soft(name,change,142,43);Mark(button,chosen);return button;
    }
    bool trial=true,inDashboard;
    int demoPlan=1;
    string name="",preferred;
    string[] Missing()=>Videos.Where(path=>!File.Exists(Path.Combine(baseDir,path))).ToArray();
    void Home(){
        inDashboard=true;
        binding=false;Listen(false);work=Area(Screen.PrimaryScreen);
        home.Content=Frame(Dashboard(),1160,760);
    }
    FrameworkElement Dashboard(){
        var screens=Screen.AllScreens.Where(x=>!x.Primary).ToArray();
        var records=db.List();var used=db.UsedPlans();
        var available=Enumerable.Range(1,12).Except(used).ToArray();
        var missing=Missing();
        int picked=demoPlan;
        bool demo=trial;
        if(!demo&&available.Length>0)picked=available[new Random().Next(available.Length)];
        padButton=Btn(pad==IntPtr.Zero?"绑定主试键盘":"解除键盘绑定",BindDevice,150,Light,Charcoal,44,15);
        padButton.ToolTip="可选。点击后在独立键盘按 F8。按 F9 发送，F10 暂停，F11 标记，F12 模拟快进。";
        var title=Ends(Row(Logo("THERMIND",true),Space(Chip("实验版",Accent,Rose),12)),
            Row(Txt("研究方案  V4.2",15,Mauve),Space(padButton,20),Space(Btn("历史记录与导出",()=>History(null),168,Light,Charcoal,44,15),20)));
        var tip=Txt("",15,Accent,false,12);
        var badge=Txt("新建场次",24,Charcoal,true);
        var who=Input(demo?"DEMO":name,24);
        var plans=Menu(Enumerable.Range(1,12).Select(n=>PlanName(n)+"   ·   "+string.Join("   ",Plan[n-1].Select(UnitCode))).ToArray(),picked-1);
        var mode=Menu(new[]{"单屏 · Shift + E 切换实验员面板"}.Concat(screens.Select((x,i)=>"主屏学习  /  副屏 "+(i+1)+" 控制   "+x.Bounds.Width+" × "+x.Bounds.Height)).ToArray(),screens.Length>0&&preferred!="single"?Math.Max(1,Array.FindIndex(screens,x=>x.DeviceName==preferred)+1):0);
        var note=Txt("",15,Teal,true);
        void PanelHint(){note.Text=mode.SelectedIndex==0?"场次开始后按 Shift + E 打开面板，再按一次收起。":"控制台自动显示在副屏，可按 Shift + E 收起或打开。";}
        mode.SelectionChanged+=(a,b)=>PanelHint();PanelHint();
        var guide=Box(note,Green,0,11);guide.Height=43;guide.Padding=new Thickness(12,0,12,0);
        var schedule=Box(null,Paper,15,13);schedule.Background=LabHeat.Panel;
        void SetSchedule(){schedule.Child=Schedule(picked);}
        SetSchedule();
        plans.SelectionChanged+=(a,e)=>{if(plans.SelectedIndex>=0){demoPlan=picked=plans.SelectedIndex+1;SetSchedule();}};
        var auto=Check("模拟时自动发送邀请",true);
        auto.ToolTip="关闭后由主试按 F9，行为触发轮依旧需要自主暂停或回看。";
        void Change(bool d){
            if(d==demo)return;
            if(!demo)name=who.Text.Trim();
            preferred=mode.SelectedIndex>0?screens[mode.SelectedIndex-1].DeviceName:"single";trial=d;Home();
        }
        var modeButtons=Row(SelectButton("模拟试跑",()=>Change(true),demo),Space(SelectButton("正式实验",()=>Change(false),!demo),8));
        var action=Btn(demo?"开始模拟试跑":"分配序列并开始",()=>{
            var nm=who.Text.Trim();
            if(missing.Length>0){tip.Text="缺少正式视频，请检查结构动画版目录。";return;}
            if(nm.Length==0||!demo&&nm=="DEMO"){tip.Text="请先填写参与者的匿名编号。";return;}
            if(binding){tip.Text="请按 F8 绑定主试键盘，或再次点击按钮取消。";return;}
            if(!demo&&available.Length==0){tip.Text="12 条正式序列都已分配。";return;}
            screenName=mode.SelectedIndex>0?screens[mode.SelectedIndex-1].DeviceName:null;
            try{Begin(nm,picked,demo,auto.IsChecked==true);}
            catch(Exception e){tip.Text=e.Message;if(Active)RollBackOpen();}
        },0,Accent,Light,49,17);
        var left=Col(Ends(badge,modeButtons),Rule(18,16),Txt("匿名编号",15,Mauve,true),Space(LabHeat.FieldInput(who),0,6),
            Txt("显示方式",15,Mauve,true,16),Space(LabHeat.Picker(mode),0,6),
            Txt("实验员面板",15,Mauve,true,16),Space(guide,0,6),
            Txt(demo?"试跑序列":"正式序列",15,Mauve,true,16),Space(demo?LabHeat.Picker(plans):Box(Txt("从剩余 "+available.Length+" 条中随机抽取，不放回",16,Charcoal,true),Paper,10,8),0,6),
            demo?(FrameworkElement)Space(auto,0,10,0,4):Txt("正式实验由主试按规则触发，每轮至多一次。",15,Mauve,false,16),
            Space(action,0,14),tip);
        var leftCard=Box(left,Light,26,21,Line);leftCard.Height=579;
        var rightTitle=Ends(Txt(demo?"序列预览":"正式实验进度",21,Charcoal,true),Chip(demo?"不占正式名额":"已完成 "+records.Count(z=>!z.Rehearsal&&z.Status=="finished")+" / 12",Teal,Green));
        var check=Col(Ends(Txt("材料检查",20,Charcoal,true),Chip(missing.Length==0?"本地就绪":"检查路径",missing.Length==0?Teal:Accent,missing.Length==0?Green:Rose)),
           Stat("3 分钟微课   ·   含电子墨水屏",(6-missing.Length)+" / 6",missing.Length==0),
           Stat("24 条邀请     ·     36 道测验","已校验"),Stat("数据库已连接  ·  待恢复 "+records.Count(z=>z.Status=="active")+" 场","音频输入设备 "+waveInGetNumDevs()+" 个",waveInGetNumDevs()!=0));
        var right=Col(rightTitle,demo?Space(schedule,0,10):(FrameworkElement)Space(Box(Col(Txt("每人学习 4 个单元",18,Charcoal,true),Txt("搭子全程在场。1 轮自主学习，3 轮主动邀请。第二轮后休息两分钟。",16,Mauve,false,8),Txt("请确认已说明数据访问范围、保留期限和退出方式，提前检查耳机及麦克风。",16,Mauve,false,10)),Paper,22,14),0,20),Rule(17,13),check,
            Space(Box(Txt("F9  发送邀请      Ctrl + Shift + F10  暂停或继续\nShift + E  切换面板"+(demo?"      Ctrl + Shift + N  试跑快进":"      面板内可快进或跳过视频"),14,"5C506A",true), "F5F1FA",14,12),0,16));
        var rightCard=Box(right,Light,26,21,Line);rightCard.Height=579;
        var body=Split(leftCard,rightCard,511,false,20);
        return Space(Col(title,Space(body,0,25),Ends(Txt("单屏打开面板时，屏幕前的人都能看到实验信息。双屏可将控制台放在副屏。",15,Mauve),
            Row(Soft("刷新设备",Home,120,38),Space(Soft("操作说明",Help,118,38),8)),15)),32,23,32);
    }
    void RollBackOpen(){
        Keys(false);s=null;ended=false;console.Hide();if(home.Content==null)Home();home.Show();
    }
    void Help(){
        inDashboard=false;
        binding=false;Listen(false);
        var content=Col(Ends(Logo("THERMIND  ·  操作说明",true),Btn("返回",Home,110)),
           Rule(),Txt("开始前",20,Charcoal,true),Txt("保持程序和「THERMIND_实验样片」文件夹相邻。默认模拟 P01，试跑不占用正式名额。拖动搭子可换位置，点击搭子可展开菜单。试跑时点「实验员面板」查看实时进度，点「收起面板」返回。正式场次请在 Windows 扩展显示模式下让主试坐在副屏前。",17,Mauve,false,9),
           Txt("主试操作",20,Charcoal,true,19),Txt("F9 只发送当前已满足条件的邀请。X 在提交第一次预测后等待发送，Y 只在案例段首次自主暂停或回看后可发，Z 在片尾等待发送。无行为不补问。气泡移开后可以再看，跳过则结束本题。",17,Mauve,false,8),
           Txt("Ctrl + Shift 配合 F10 暂停或继续，配合 F11 标记。Shift + E 打开或收起面板。可快进 15 秒、跳到节点或跳过剩余视频，预测和测验仍需完成。操作单独记录。",17,Mauve,false,10),
           Txt("可在首页绑定主试键盘。按 F8 确认设备后，前台使用 F9 发送、F10 暂停、F11 标记、F12 演练快进。只有事先绑定的设备能用这些单键。",16,Teal,false,9),Txt("记录与退出",20,Charcoal,true,19),Txt("系统只在按住说话期间检测音量。正式学习另获授权才保存 WAV。讲解与回顾共享 60 秒，按住时扣时，发声另记。回看单独记录。预测超时保留填写机会，闭卷测验到时自动交卷。",17,Mauve,false,8),
           Txt("完成访谈后向参与者说明人工触发。在控制台结束并存档，历史记录支持恢复、讲解编码和 CSV 导出。最小化会暂停计时。退出时可以保存进度或结束场次。系统不锁定 Windows。",17,Mauve,false,10),Txt("本机数据位置   "+root,15,Teal,true,18));
        home.Content=Frame(Space(Box(content,Light,32),32,26,32,26),1160,760);
    }
    void History(string id){
        inDashboard=false;
        binding=false;Listen(false);
        home.Content=Frame(LabHistory.Build(db,RestoreSetup,Home,id),1160,760);
    }
    void RestoreSetup(string id){
        var info=db.List().First(x=>x.Id==id);
        var e=Txt("",15,Accent);
        var mon=Screen.AllScreens.Where(x=>!x.Primary).ToArray();
        var mode=Menu(new[]{"单屏 · Shift + E 切换实验员面板"}.Concat(mon.Select(x=>"扩展屏   "+x.DeviceName)).ToArray(),mon.Length>0?1:0);
        var b=Col(Txt("恢复场次   ·   "+info.Anonymous,23,Charcoal,true),Txt("按 Shift + E 可随时切换实验员面板。",16,Mauve,false,17),
            Space(mode,0,15),Space(e,0,13),Ends(Soft("返回",()=>History(id)),Btn("恢复进度",()=>{
            if(Missing().Length>0){e.Text="请先恢复材料目录。";return;}
            screenName=mode.SelectedIndex==0?null:mon[mode.SelectedIndex-1].DeviceName;
            try{RestoreRun(id);}catch(Exception ex){e.Text=ex.Message;if(Active)RollBackOpen();}
        }),16));b.Width=480;home.Content=Frame(Align(Box(b,Light,32)),1160,760);
    }
}
}
