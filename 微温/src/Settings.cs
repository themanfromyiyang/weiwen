using System;
using System.Threading;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Documents;
using System.Windows.Controls.Primitives;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class SettingsPanel : StackPanel
    {
        internal static readonly FontFamily SettingsFont=Ink.Font;
        readonly TextBox api=new TextBox();
        readonly ComboBox model=new ComboBox{IsEditable=true,IsTextSearchEnabled=false,StaysOpenOnEdit=true,MaxDropDownHeight=350,
            ItemsSource=OpenAiReader.Presets,VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        readonly CheckBox dialogue=new CheckBox{Content="语义回应 · 松手后上传录音，转写和回应另计费",Foreground=B(Hint),FontSize=12.5,Cursor=Cursors.Hand};
        readonly CheckBox textOnly=new CheckBox{Content="读屏只发文字，省去图片用量",VerticalContentAlignment=VerticalAlignment.Center,Foreground=B(Hint),FontSize=12.5,Cursor=Cursors.Hand};
        readonly TextBlock usage=Txt("",12,C("756289"));
        readonly TextBlock timing=Txt("",12,Hint);
        readonly PasswordBox secret=new PasswordBox();
        readonly CheckBox remember=new CheckBox{Content="在这台电脑记住密钥",VerticalContentAlignment=VerticalAlignment.Center,
            Foreground=B(Hint),FontSize=12,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
        readonly TextBlock status=Txt("",12,Hint);
        readonly TextBlock hint=Txt("",12,Hint);
        readonly Button local=Btn("本机识字"),cloud=Btn("OpenAI API"), test=Btn("测试连接"), reset=Btn("清空");
        readonly Button foreground=Btn("前台窗口"), desktop=Btn("整个桌面");
        bool whole;
        readonly Button[] sizes={Btn("小"),Btn("适中"),Btn("大")};
        readonly Button[] delays={Btn("看时机"),Btn("3 分钟"),Btn("5 分钟")};
        readonly Button save=Btn("保存",true), start=Btn("保存并共读"),demo=Btn("试一题"),ask=Btn("现在提问");
        Mode source;
        int sizeIndex,delayIndex;
        CancellationTokenSource checking;
        public event Action<Preferences,bool> Applied;
        public event Action Cancelled,ExitRequested,DemoRequested,AskRequested;
        public event Action DragTitle;
        public Action<Preferences> Persist=p=>p.Save();
        public Func<Preferences,CancellationToken,System.Threading.Tasks.Task> TestConnection=(p,ct)=>new OpenAiReader().ProbeAsync(p,ct);
        internal TextBox AddressBox=>api;
        internal ComboBox ModelBox=>model;
        internal CheckBox DialogueBox=>dialogue;
        internal CheckBox TextOnlyBox=>textOnly;
        internal Button DesktopButton=>desktop;
        internal PasswordBox KeyBox=>secret;
        internal Button ApiButton=>cloud;
        internal Button SaveButton=>save;
        internal Button AskButton=>ask;
        internal Button DemoButton=>demo;
        internal void SetQuestionMode(Session state)
        {
            ask.IsEnabled=state.Live&&!state.Full&&!state.Merging;
            if(state.Full)ask.ToolTip="已有五个问题，先回答或跳过一个。";
            if(state.Mode==Mode.Demo&&state.Live)
            {
                demo.Content="开始共读";
                demo.ToolTip="退出演示，用当前已保存的设置共读。";
                if(ask.IsEnabled)ask.ToolTip="提前看下一道内置示例。";
            }
            if(state.Dozing)RequireShake();
        }
        internal void RequireShake()
        {
            Reveal(start,false);
            ask.IsEnabled=false;ask.ToolTip="摇醒 "+Brand.Name+" 进入共读后，就能根据当前内容出题。";
            demo.Content="试一题";demo.ToolTip="选择后需要用力摇醒 "+Brand.Name+"，才会开始演示。";
        }
        internal Button TestButton=>test;
        internal string Notice=>status.Text;

        static TextBlock Txt(string s,double size,Color c,bool bold=false)
        {
            return new TextBlock{Text=s,FontSize=size,Foreground=B(c),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        static DoubleAnimation Ease(double from,double to,int ms=160)=>new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms))
            {EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
        static void Reveal(FrameworkElement item,bool show)
        {
            if(item.IsHitTestVisible==show && (show?item.Visibility==Visibility.Visible:item.Visibility==Visibility.Collapsed||item.HasAnimatedProperties))return;
            item.IsHitTestVisible=show;
            if(!item.IsLoaded)
            {
                item.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                return;
            }
            double opacity=item.Visibility==Visibility.Visible?item.Opacity:0;
            item.BeginAnimation(MaxHeightProperty,null);
            item.Visibility=Visibility.Visible;
            item.Measure(new Size(420,double.PositiveInfinity));
            double height=Math.Max(item.ActualHeight,item.DesiredSize.Height-item.Margin.Top-item.Margin.Bottom);
            if(height<=0)height=26;
            item.ClipToBounds=true;
            var fade=Ease(opacity,show?1:0);
            fade.Completed+=(s,e)=>{
                if(item.IsHitTestVisible!=show)return;
                if(!show)item.Visibility=Visibility.Collapsed;
                item.BeginAnimation(MaxHeightProperty,null);
                item.BeginAnimation(OpacityProperty,null);
            };
            item.BeginAnimation(MaxHeightProperty,Ease(opacity*height,show?height:0));
            item.BeginAnimation(OpacityProperty,fade);
        }
        static void SetActive(Button b,bool pressed)
        {
            SolidColorBrush Tint(Brush old,Color target)
            {
                var brush=new SolidColorBrush(target);
                if(b.IsLoaded && old is SolidColorBrush from && from.Color!=target)
                    brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from.Color,target,TimeSpan.FromMilliseconds(150)));
                return brush;
            }
            b.Background=Tint(b.Background,C(pressed?"403854":"F2EFF5"));
            b.Foreground=Tint(b.Foreground,C(pressed?"FFFFFF":"514B65"));
            b.FontWeight=pressed?FontWeights.SemiBold:FontWeights.Normal;
        }
        static Button Btn(string title,bool active=false)
        {
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
            var caption=new FrameworkElementFactory(typeof(ContentPresenter));
            caption.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            caption.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            border.AppendChild(caption);
            var btn=new Button{Content=title,Cursor=Cursors.Hand,Height=34,FontSize=13,
                Template=new ControlTemplate(typeof(Button)){VisualTree=border}};
            SetActive(btn,active);
            void Hover()=>btn.BeginAnimation(OpacityProperty,Ease(btn.Opacity,!btn.IsEnabled?.52:btn.IsMouseOver?.79:1,120));
            btn.MouseEnter+=(s,e)=>Hover();
            btn.MouseLeave+=(s,e)=>Hover();
            btn.IsEnabledChanged+=(s,e)=>Hover();
            return btn;
        }
        static Grid Row(params UIElement[] items)
        {
            var p=new Grid();
            for(int i=0;i<items.Length;i++)
            {
                p.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                Grid.SetColumn(items[i],i);p.Children.Add(items[i]);
                if(items[i] is Button b) b.Margin=new Thickness(i==0?0:3,0,i==items.Length-1?0:3,0);
            }
            return p;
        }
        static Border Field(Control box)
        {
            box.FontSize=13.2;box.FontFamily=Latin;box.Foreground=B(Text);
            box.Background=Brushes.Transparent;box.BorderThickness=new Thickness(0);
            box.VerticalContentAlignment=VerticalAlignment.Center;box.Padding=new Thickness(0);
            var bg=new Border{CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),BorderBrush=B("E5DEEB"),Background=B("FFFEFE"),
                Height=35,Padding=new Thickness(11,0,11,0),Child=box};
            box.GotKeyboardFocus+=(s,e)=>bg.BorderBrush=B("8571B2");
            box.LostKeyboardFocus+=(s,e)=>bg.BorderBrush=B("E5DEEB");
            return bg;
        }
        static DockPanel Pair(UIElement left,FrameworkElement right,double width)
        {
            var p=new DockPanel();
            right.Width=width;
            DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);p.Children.Add(left);
            return p;
        }
        void Add(FrameworkElement el,int gap=0)
        {
            el.Margin=new Thickness(27,gap,27,0); Children.Add(el);
        }
        void Report(string msg,bool error=false)
        {
            status.Text=msg;status.Foreground=B(error?"AB3E44":"526878");
            status.ToolTip=msg;
        }
        public SettingsPanel(Preferences p,UsageCounter meter=null)
        {
            TextElement.SetFontFamily(this,SettingsFont);
            Width=456; Background=B("FFFDFC");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            var bar=new Grid{Height=98,Background=new LinearGradientBrush(C("E9E5F9"),C("FFDDCE"),14)};
            bar.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)DragTitle?.Invoke();};
            var art=new Portrait{HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(13,3,0,4),IsHitTestVisible=false};
            bar.Children.Add(art);
            var texts=new StackPanel{Margin=new Thickness(111,0,44,0),VerticalAlignment=VerticalAlignment.Center};
            texts.Children.Add(Txt(Brand.Name,23,Text,true));
            var subtitle=Txt("有点跟不上时，我就冒个泡。",13,C("685770"));subtitle.Margin=new Thickness(0,4,0,0);texts.Children.Add(subtitle);
            bar.Children.Add(texts);
            var close=Btn("×");close.HorizontalAlignment=HorizontalAlignment.Right;close.VerticalAlignment=VerticalAlignment.Top;
            close.FontFamily=Latin;close.FontSize=21;close.Width=32;close.Height=32;close.Margin=new Thickness(0,14,16,0);
            close.Background=B(Colors.White,.66); close.Click+=(s,e)=>Cancelled?.Invoke();bar.Children.Add(close);
            Children.Add(bar);
            demo.Height=27;demo.FontSize=12.5;demo.ToolTip="不读屏，用内置问题体验多气泡和融合。";
            demo.Click+=(s,e)=>DemoRequested?.Invoke();
            ask.Height=27;ask.FontSize=12.5;ask.ToolTip="按当前共读内容提前出题，需要可读画面或字幕。";
            ToolTipService.SetShowOnDisabled(ask,true);
            ask.Click+=(s,e)=>AskRequested?.Invoke();
            Add(Pair(Txt("摇醒后自动共读",14.5,Text,true),Row(ask,demo),192),12);
            whole=p.WholeDesktop;
            desktop.ToolTip="包括所有显示器上的可见窗口。云端模式可能把同时可见的其他内容一并发送。";
            foreground.ToolTip="自动跟随当前活动窗口，不需要框选。";
            foreground.Click+=(s,e)=>{whole=false;Refresh();};
            desktop.Click+=(s,e)=>{whole=true;Refresh();};
            Add(Row(foreground,desktop),6);
            Add(Row(local,cloud),8);
            Add(hint,6);
            textOnly.IsChecked=p.TextOnly;
            textOnly.ToolTip="读屏仅发送课程笔记、识别文字、同课复述和提问记录。关闭后，观察时发送本段关键帧，提问时可重复发送最近 3 分钟的关键帧。";
            Add(textOnly,7);
            dialogue.IsChecked=p.Dialogue;
            dialogue.ToolTip="只对本轮云端新题启用。把录音发给下方接口转写，再发送转写、题目和课程笔记。同课后续提问会使用最近20条听懂后的复述。支持 gpt-transcribe 的服务可用。";
            Add(dialogue,7);
            var label=Txt("API Key",13,Text,true);
            reset.Height=24;reset.FontSize=12;reset.Background=Brushes.Transparent;reset.Foreground=B(Hint);
            Add(Pair(label,reset,43),9);
            secret.MaxLength=1024;
            secret.Password=p.ApiKey;
            secret.ToolTip="此处粘贴密钥。清空并保存可移除已记住的密钥。";
            Add(Field(secret),3);
            api.MaxLength=400;api.Text=p.Endpoint;
            model.Text=p.Model;
            var addressHeader=Txt("接口地址",12.4,Hint);
            Add(Pair(addressHeader,ModelHeader(),193),4);
            var modelField=Field(model);modelField.Margin=new Thickness(9,0,0,0);
            modelField.Padding=new Thickness(5,1,4,1);
            Add(Pair(Field(api),modelField,202),1);
            Add(modelNote,5);
            api.ToolTip="使用支持图片输入与结构化输出的 Responses API。可填 /v1 或完整 /v1/responses 地址。";
            model.ToolTip="从下拉列表选择或直接输入。实际可用性取决于 API 账户和服务商。";
            remember.IsChecked=p.Remember;
            remember.ToolTip="使用 Windows 当前用户的数据保护功能加密本地设置。";
            test.Height=29;test.FontSize=12.5;
            test.ToolTip="仅发送一条极短的测试文字，可能产生少量 API 费用。";
            Add(Pair(remember,test,89),7);
            Add(status,4);
            usage.Text=(meter??new UsageCounter()).ToString();usage.ToolTip="仅统计本次打开 "+Brand.Name+" 后，学习判断和提问返回的 usage，不含连接测试。";
            Add(usage,5);
            Add(new Border{Height=1,Background=B("EDE8EF")},12);
            var choices=new StackPanel();
            timing.TextAlignment=TextAlignment.Right;
            timing.ToolTip="看时机模式先跟读至少 1 分钟，遇到知识点收尾再问，3 分钟后也能继续等。云端会分段判断，产生 API 用量。";
            choices.Children.Add(Pair(Txt("提问间隔",13.8,Text,true),timing,308));
            var delayRow=Row(delays);delayRow.Margin=new Thickness(0,7,0,0);choices.Children.Add(delayRow);
            Add(choices,11);
            Add(Pair(Txt("桌面大小",13.8,Text,true),Row(sizes),222),10);
            Add(Txt("按住气泡才开麦。默认只测音量，开启语义回应后会上传录音。",12,Hint),11);
            var quit=Btn("退出 "+Brand.Name);quit.Background=Brushes.Transparent;quit.Foreground=B("805B70");quit.Width=130;
            quit.HorizontalAlignment=HorizontalAlignment.Left;
            var actions=Row(start,save); start.Height=save.Height=38;
            Add(Pair(quit,actions,252),16);
            Children.Add(new Border{Height=22});
            sizeIndex=Array.IndexOf(Preferences.Sizes,p.Scale);
            delayIndex=Array.IndexOf(Preferences.Times,p.Interval);
            for(int j=0;j<delays.Length;j++) {int k=j;delays[j].Click+=(s,e)=>{delayIndex=k;Refresh();};}
            for(int j=0;j<sizes.Length;j++) {int k=j;sizes[j].Click+=(s,e)=>{sizeIndex=k;Refresh();};}
            local.Click+=(s,e)=>{CancelListing();source=Mode.Local;Refresh();};
            cloud.Click+=(s,e)=>{source=Mode.Cloud;Refresh();};
            source=p.Source;
            void Edited()
            {
                CancelTest();CancelListing();
                Report("测试只发送一句文字，可能产生少量费用。");
                Refresh();
            }
            api.TextChanged+=(s,e)=>
            {
                RestorePresets(false);
                dialogue.IsChecked=false;
                bool hadKey=secret.Password.Length>0;
                if(hadKey)secret.Clear();
                Edited();
                if(hadKey)Report("已更换接口，请重新填写此地址使用的密钥。",true);
            };
            model.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((s,e)=>{if(!rewritingList)Edited();}));
            model.SelectionChanged+=(s,e)=>{if(rewritingList)return; if(model.SelectedIndex>=0)source=Mode.Cloud;Edited(); };
            textOnly.Checked+=(s,e)=>Refresh();textOnly.Unchecked+=(s,e)=>Refresh();
            secret.PasswordChanged+=(s,e)=>{RestorePresets(false);if(secret.Password.Length>0)source=Mode.Cloud; Edited();};
            reset.Click+=(s,e)=>{secret.Clear();remember.IsChecked=false;source=Mode.Local;Edited();Report("保存后移除本机记住的密钥。");};
            test.Click+=(s,e)=>Probe();
            save.ToolTip="仅保存设置。切换共读范围、模型或接口后需重新摇醒。";
            start.ToolTip="立即用当前设置共读，休眠时停止。";
            save.Click+=(s,e)=>Confirm(false);
            start.Click+=(s,e)=>Confirm(true);
            quit.Click+=(s,e)=>ExitRequested?.Invoke();
            Refresh();
            Report(!string.IsNullOrEmpty(p.EffectiveKey)&&p.ApiKey.Length==0?"已检测到本机 OPENAI_API_KEY。":"测试只发送一句文字，可能产生少量费用。");
        }
        void Refresh()
        {
            SetActive(foreground,!whole);SetActive(desktop,whole);
            SetActive(local,source==Mode.Local);SetActive(cloud,source==Mode.Cloud);
            int seconds=Preferences.Times[delayIndex];
            timing.Text=seconds==Session.DynamicInterval?"学满 1 分钟，等合适的停顿":"有效共学满 "+(seconds/60)+" 分钟后提问";
            for(int i=0;i<delays.Length;i++)SetActive(delays[i],i==delayIndex);
            for(int i=0;i<sizes.Length;i++)SetActive(sizes[i],i==sizeIndex);
            foreach(var item in new FrameworkElement[]{dialogue,textOnly,usage,modelNote})Reveal(item,source==Mode.Cloud);
            try
            {
                string host=Preferences.Address(api.Text).IdnHost;
                modelNote.Text=OpenAiReader.Description(model.Text.Trim());
                modelNote.ToolTip=modelNote.Text;
                string range=whole?"整个桌面":"前台窗口";
                hint.Text=source==Mode.Local?"本机 15 FPS 跟读"+range+"，零 API 用量。":
                    "Sol 分段判断，向 "+host+" 发送"+range+(textOnly.IsChecked==true?"文字及笔记。":"关键帧、文字及笔记。提问回看 3 分钟。");
            }
            catch { hint.Text="请填写支持 Responses API 的接口地址。"; }
            hint.ToolTip=hint.Text+(source==Mode.Cloud?" 使用 gpt-6.2-sol 判断学习状态，选择的模型负责提问，均会产生用量。":"")+" 唤醒后按 15 FPS 采集，休眠保留摘要，结束学习清空记忆。";
        }
        Preferences Read(bool testing=false,bool listing=false)
        {
            var p=new Preferences{ApiKey=secret.Password.Trim(),Model=listing?OpenAiReader.DefaultModel:model.Text.Trim(),Endpoint=api.Text.Trim(),
                Source=testing?Mode.Cloud:source,WholeDesktop=whole,TextOnly=textOnly.IsChecked==true,Dialogue=source==Mode.Cloud && dialogue.IsChecked==true,Scale=Preferences.Sizes[sizeIndex],Interval=Preferences.Times[delayIndex],
                Remember=remember.IsChecked==true&&secret.Password.Trim().Length>0};
            if(p.Source==Mode.Local && p.ApiKey.Length==0)
            {
                if(p.Model=="")p.Model=OpenAiReader.DefaultModel;
                if(p.Endpoint=="")p.Endpoint=Preferences.OpenAI;
            }
            p.Validate();return p;
        }
        async void Probe()
        {
            CancelListing();CancelTest();
            using(var c=new CancellationTokenSource())
            {
                checking=c;
                try
                {
                    var p=Read(true);test.IsEnabled=false;
                    Report("正在测试 "+p.Name+"…");
                    await TestConnection(p,c.Token);
                    if(!c.IsCancellationRequested)Report("文字连接成功。图片能力将在共读时使用。");
                }
                catch(StudyException ex){ if(!c.IsCancellationRequested)Report(ex.Message,true); }
                catch(Exception){if(!c.IsCancellationRequested)Report("连接失败，请检查网络和接口地址。",true);}
                finally{ if(checking==c){checking=null;test.IsEnabled=true;} }
            }
        }
        void Confirm(bool begin)
        {
            try
            {
                var config=Read();
                Persist(config); CancelTest();CancelListing();
                Applied?.Invoke(config,begin);
            }
            catch(StudyException ex){Report(ex.Message,true);}
            catch {Report("无法保存，请检查本地设置目录的写入权限。",true);}
        }
        void CancelTest() {checking?.Cancel();checking=null;test.IsEnabled=true;}
        public void Clear(){CancelTest();CancelListing();secret.Clear();}
    }

    internal sealed class Portrait:FrameworkElement
    {
        readonly Thermal model=new Thermal(195);
        public Portrait(){Width=96;Height=91;}
        protected override void OnRender(DrawingContext d)
        {
            d.PushTransform(new ScaleTransform(.595,.595));
            var pose=Pose.At(1.2,.96,1);pose.Waiting=true;
            model.Draw(d,pose);
            var bead=model.Rig.Bead;
            BubbleArt.Disk(d,bead.X+9,bead.Y-11,7.5,C("FC9B77"),1);
            d.Pop();
        }
    }

    internal sealed class SettingsWindow:Window
    {
        bool finished,closing;
        public void Shutdown(){finished=true;Close();}
        public readonly SettingsPanel Panel;
        public SettingsWindow(Preferences p,Point anchor,UsageCounter meter=null)
        {
            Title=Brand.Name+" · 设置"; WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            WindowStartupLocation=WindowStartupLocation.Manual;AllowsTransparency=true;
            Topmost=true; ShowInTaskbar=true;Background=Brushes.Transparent;FontFamily=SettingsPanel.SettingsFont;
            UseLayoutRounding=true; SnapsToDevicePixels=true;
            Panel=new SettingsPanel(p,meter);
            var wa=Desktop.WorkArea(anchor);
            Panel.Measure(new Size(456,double.PositiveInfinity));
            double hh=Math.Min(Panel.DesiredSize.Height,wa.Height-52);
            Width=Panel.DesiredSize.Width+32+(hh<Panel.DesiredSize.Height?19:0);Height=hh+32;
            Left=Math.Max(wa.Left+3,Math.Min(wa.Right-Width-3,anchor.X-Width-64));
            if(anchor.X<wa.Left+Width+42) Left=Math.Max(wa.Left,Math.Min(wa.Right-Width,anchor.X+56));
            Top=Math.Max(wa.Top,Math.Min(wa.Bottom-Height,anchor.Y-Height*.82));
            var scroll=new ScrollViewer{Content=Panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            var box=new Border{Child=scroll,Margin=new Thickness(15),CornerRadius=new CornerRadius(22),
                BorderThickness=new Thickness(1),BorderBrush=B("E9DFE6"),Background=B(Paper),
                Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=23,Opacity=.225,ShadowDepth=3,Color=C("4D355E")}};
            scroll.SizeChanged+=(s,e)=>scroll.Clip=new RectangleGeometry(new Rect(0,0,scroll.ActualWidth,scroll.ActualHeight),21,21);
            Content=box;
            box.Opacity=0;
            var lift=new TranslateTransform(0,9);
            box.RenderTransform=lift;
            void Animate(bool opening)
            {
                var duration=TimeSpan.FromMilliseconds(opening?210:155);
                var ease=new QuadraticEase{EasingMode=opening?EasingMode.EaseOut:EasingMode.EaseIn};
                var fade=new DoubleAnimation(box.Opacity,opening?1:0,duration){EasingFunction=ease};
                if(!opening)fade.Completed+=(s,e)=>{finished=true;Close();};
                box.BeginAnimation(OpacityProperty,fade);
                lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(lift.Y,opening?0:9,duration){EasingFunction=ease});
            }
            Loaded+=(s,e)=>Animate(true);
            Closing+=(s,e)=>{
                if(finished||!IsLoaded)return;
                e.Cancel=true;
                if(closing)return;
                closing=true;box.IsHitTestVisible=false;box.IsEnabled=false;
                Animate(false);
            };
            Panel.SizeChanged+=(s,e)=>{
                if(e.NewSize.Height<100)return;
                double ideal=Math.Min(wa.Height-50,e.NewSize.Height);
                Width=488+(ideal<e.NewSize.Height?19:0);Height=ideal+32;
                if(Top+Height>wa.Bottom)Top=Math.Max(wa.Top,wa.Bottom-Height);
            };
            Panel.DragTitle+=()=>{ if(Mouse.LeftButton==MouseButtonState.Pressed) DragMove(); };
            Panel.Cancelled+=Close;
            Closed+=(s,e)=>Panel.Clear();
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && !Panel.ModelBox.IsDropDownOpen) Close();};
        }
    }
}
