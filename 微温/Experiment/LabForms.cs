using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static WeiWen.LabUI;

namespace WeiWen
{
    // Native learner surfaces. The session owns routing, timers and persistence.
    internal static class LabForms
    {
        static string Get(Dictionary<string,string> data, string key)
            => data.TryGetValue(key, out string s) ? s ?? "" : "";

        static FrameworkElement Sheet(FrameworkElement body, FrameworkElement footer, bool center = false)
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(70) });
            if (center) body.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(body);
            footer.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetRow(footer, 1);
            grid.Children.Add(footer);
            return grid;
        }

        public static FrameworkElement Consent(Action<bool,bool> accepted, Action declined, bool rehearsal=false)
        {
            var agree = Check("我已了解本次研究的安排和数据用途，自愿参加。");
            var audio = Check("我同意在微课中按住说话时录音，并保存我的讲解。");
            var interview = Check("我同意进入访谈后自动录音，并保存双方的谈话。");
            bool Ready() => agree.IsChecked == true && audio.IsChecked == true && interview.IsChecked == true;
            var next = Btn("同意并继续", () => { if (Ready()) accepted(true, true); }, 164);
            next.IsEnabled = Ready();
            foreach (var box in new[] { agree, audio, interview })
            {
                box.Checked += (s, e) => next.IsEnabled = Ready();
                box.Unchecked += (s, e) => next.IsEnabled = Ready();
                box.Indeterminate += (s, e) => next.IsEnabled = Ready();
            }

            var body = Col(
                Txt(rehearsal ? "模拟试跑  ·  讲解和访谈均需录音" : "接下来大约需要 45 分钟。你可以随时提出休息或退出。", 22, Charcoal, true),
                Txt("你将观看四段微课，预估自己的测验成绩，再完成每节课的闭卷测验。中途有一次休息，最后还有一份问卷和简短访谈。学习搭子会一直陪在桌面上，有时会请你讲一讲。你可以回应，也可以跳过。", 17, Mauve, false, 12),
                Rule(14, 12),
                Txt("我们会记录什么？", 18, Charcoal, true),
                Txt("研究团队会用编号记录你的学习背景、播放和互动操作、预测分数、作答情况、问卷及现场观察，用于研究网课学习体验。程序在本机保存数据，不录屏，也不会自动上传。", 16, Mauve, false, 6),
                Txt((rehearsal ? "模拟数据不计入正式实验。" : "") +
                    "参加本场需要同意保存讲解和访谈录音。操作练习不保存录音。微课中按住说话时开始录音，松开后保存。提交整体问卷后，系统自动录制访谈。暂停时停止录音，你也可以随时退出。", 16, Mauve, false, 8),
                Txt("请逐项确认，勾选全部三项后才能继续。", 16, Charcoal, true, 10),
                Space(Box(Col(agree, audio, interview), Paper, 11, 14), 0, 12),
                Txt("请先听实验员说明谁能访问数据、保存多久，以及如何联系研究团队和申请撤回数据。", 15, Mauve, false, 14));
            return Sheet(body, Ends(Soft("不参加，退出", declined, 148, 46), next));
        }

        // A compact, keyboard accessible single-choice row shared by familiarity and experience ratings.
        static FrameworkElement Scale(string label, string key, Dictionary<string,string> data,
                                      bool withNA, Action changed)
        {
            var group = Row();
            var buttons = new Dictionary<string, Button>();
            Action<string> choose = value => {
                data[key] = value;
                foreach (var pair in buttons) Mark(pair.Value, pair.Key == value);
                changed();
            };
            for (int i = 1; i <= (withNA ? 8 : 7); ++i)
            {
                string value = i == 8 ? "NA" : i.ToString();
                string word = i == 8 ? "不适用" : value;
                var b = Soft(word, () => choose(value), i == 8 ? 77 : 43, 36);
                b.Padding = new Thickness(1, 0, 1, 0);
                AutomationProperties.SetName(b, label + "  " + word);
                Mark(b, Get(data, key) == value);
                buttons.Add(value, b);
                group.Children.Add(Space(b, 6));
            }
            var row = Split(Txt(label, 16), group, withNA ? 426 : 343);
            row.Height = withNA ? 53 : 40;
            group.VerticalAlignment = VerticalAlignment.Center;
            return row;
        }

        public static FrameworkElement Profile(Dictionary<string,string> data, Action next)
        {
            var hint = Txt("", 15, Mauve);
            var done = Btn("进入操作练习", next, 170);
            var keys = LabMaterials.ChineseUnits.Select((u, i) => "familiar_" + (char)('A'+i)).ToArray();
            string[] habits = { "grade", "video_hours", "ai_frequency", "feynman_experience", "explain_frequency" };
            Action update = () => {
                int pending = keys.Concat(habits).Count(k => Get(data,k) == "");
                string age = Get(data,"age");
                bool invalid = age != "" && (!int.TryParse(age, out int years) || years <= 0);
                hint.Text = invalid ? "年龄请填写整数，或留空。" :
                    pending > 0 ? "还有 " + pending + " 项待选择" : "已完成选择，可以继续。";
                done.IsEnabled = pending == 0 && !invalid;
            };
            FrameworkElement field(string title, string key, int max)
            {
                var input = Input(Get(data,key), max, 37);
                AutomationProperties.SetName(input, title);
                input.BorderThickness = new Thickness(0);
                input.Background = Brushes.Transparent;
                var frame = Box(input, Paper, 0, 9, Line);
                input.IsKeyboardFocusWithinChanged += (s,e) => frame.BorderBrush = B(input.IsKeyboardFocusWithin ? Mauve : Line);
                input.TextChanged += (s,e) => { data[key] = input.Text.Trim(); update(); };
                return Col(Txt(title, 14, Mauve), Space(frame, 0, 3));
            }
            FrameworkElement select(string title, string key, params string[] labels)
            {
                string[] options = labels.Concat(new[] { "不便回答" }).ToArray();
                var menu = Menu(options, Array.IndexOf(options, Get(data,key)));
                menu.Height = 39;
                menu.Padding = new Thickness(8,4,6,4);
                AutomationProperties.SetName(menu, title);
                var value = Txt("",16);
                void display()
                {
                    value.Text = menu.SelectedItem as string ?? "请选择";
                    value.Foreground = B(menu.SelectedIndex < 0 ? Mauve : Charcoal);
                }
                display();
                menu.SelectionChanged += (s,e) => { display(); data[key] = menu.SelectedItem as string ?? ""; update(); };
                // The native combo retains keyboard navigation, focus, popup and screen-reader behavior.
                var frame = Box(Ends(value,Txt("⌄",18,Mauve)), Paper, 0, 9, Line);
                frame.Padding = new Thickness(12,0,12,0);
                frame.IsHitTestVisible = false;
                menu.Opacity = 0;
                menu.Cursor = Cursors.Hand;
                menu.IsKeyboardFocusWithinChanged += (s,e) => frame.BorderBrush = B(menu.IsKeyboardFocusWithin ? Mauve : Line);
                var stack = new Grid();
                stack.Children.Add(menu);
                stack.Children.Add(frame);
                return Col(Txt(title, 14, Mauve), Space(stack, 0, 3));
            }
            var first = Split(Split(field("年龄（选填）", "age", 3), field("专业方向（选填）", "major", 32), 154, true),
                  select("年级", "grade", "大一", "大二", "大三", "大四", "硕士研究生", "博士研究生", "其他"), 258);
            var second = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(-8, 12, -8, 0) };
            second.Children.Add(Space(select("每周看网课的时间", habits[1], "几乎不看", "不足 1 小时", "1–2 小时", "3–5 小时", "6–10 小时", "超过 10 小时"), 8,0,8));
            second.Children.Add(Space(select("用 AI 辅助学习", habits[2], "从不", "很少", "偶尔", "经常", "几乎每次"), 8,0,8));
            second.Children.Add(Space(select("接触费曼学习法的情况", habits[3], "没听过", "听过但没用过", "尝试过", "经常使用"), 8,0,8));
            second.Children.Add(Space(select("把所学内容讲给别人听", habits[4], "从不", "很少", "偶尔", "经常", "几乎每次"), 8,0,8));
            var body = Col(first, second, Rule(18, 14),
                Ends(Txt("你对这些主题有多熟悉？", 18, Charcoal, true), Txt("1  完全不了解　　 7  能完整解释原理", 15, Mauve)), Rule(9, 6));
            for (int i = 0; i < keys.Length; i++)
                body.Children.Add(Scale(LabMaterials.Titles[i], keys[i], data, false, update));
            update();
            return Sheet(body, Ends(hint, done));
        }

        // Blank until an explicit click or navigation key, including an intentional zero.
        sealed class ScoreTrack : Slider
        {
            public int? Picked { get; private set; }
            readonly Action<int> onPick;
            public ScoreTrack(Action<int> onPick)
            {
                this.onPick = onPick;
                Minimum = 0;
                Maximum = 100;
                SmallChange = 1;
                LargeChange = 10;
                Template = new ControlTemplate(typeof(Slider));
                Height = 50;
                Cursor = Cursors.Hand;
                AutomationProperties.SetName(this, "预计得分，0 至 100 分");
            }
            void Pick(int n)
            {
                Picked = Math.Max(0, Math.Min(100, n));
                Value = Picked.Value;
                onPick(Picked.Value);
                InvalidateVisual();
            }
            void PointTo(MouseEventArgs e)
            {
                Pick((int)Math.Round((e.GetPosition(this).X - 15) * 100 / Math.Max(1, ActualWidth - 30)));
            }
            protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
            {
                e.Handled = true;
                Focus();
                CaptureMouse();
                PointTo(e);
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) PointTo(e);
            }
            protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
            {
                if (!IsMouseCaptured) return;
                e.Handled = true;
                PointTo(e);
                ReleaseMouseCapture();
            }
            protected override void OnPreviewKeyDown(KeyEventArgs e)
            {
                int n = Picked ?? 0;
                switch(e.Key)
                {
                    case Key.Home: n = 0; break;
                    case Key.End: n = 100; break;
                    case Key.Right: case Key.Up: n++; break;
                    case Key.Left: case Key.Down: n--; break;
                    case Key.PageUp: n += 10; break;
                    case Key.PageDown: n -= 10; break;
                    default: base.OnPreviewKeyDown(e); return;
                }
                e.Handled = true;
                Pick(n);
            }
            protected override void OnRender(DrawingContext d)
            {
                d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
                double width = Math.Max(1, ActualWidth - 30);
                d.DrawRoundedRectangle(B(Line), null, new Rect(15,21,width,8), 4,4);
                for (int i = 0; i <= 10; i++)
                    d.DrawEllipse(B("B5B3C4"), null, new Point(15+width*i/10,25), 1.7,1.7);
                if (!Picked.HasValue) return;
                double x = width * Picked.Value / 100;
                d.DrawRoundedRectangle(B(Charcoal), null, new Rect(15,21,x,8), 4,4);
                d.DrawEllipse(B(Light), new Pen(B(Charcoal), 4), new Point(x+15,25), 10,10);
            }
        }

        static FrameworkElement ScorePicker(Action<int> pick, bool practice)
        {
            var score = Txt("—", practice ? 34 : 56, Charcoal, true);
            var track = new ScoreTrack(value => { score.Text = value.ToString(); pick(value); });
            var current = Align(Row(score, Space(Txt("分", 18, Mauve), 7, 8)));
            var scale = Col(current, track, Ends(Txt("0", 16, Mauve), Txt("100", 16, Mauve)));
            var panel=Box(scale, Paper, practice ? 16 : 27, 18);panel.Background=LabHeat.Panel;return panel;
        }

        public static FrameworkElement Prediction(Action<int> submit)
        {
            int? value = null;
            var done = Btn("下一步", () => { if (value.HasValue) submit(value.Value); }, 160);
            done.IsEnabled = false;
            var question = Txt(LabMaterials.Prediction, 22, Charcoal, true);
            var body = Col(question, Space(ScorePicker(v => { value = v; done.IsEnabled = true; }, false), 0, 30));
            body.MaxWidth = 1100;
            return Sheet(body, Ends(Txt("点击或拖动滑条选择分数，用方向键微调。", 15, Mauve), done), true);
        }

        public static FrameworkElement Practice(Action retry, Action next)
        {
            var done = Btn("开始学习", next, 142);
            done.IsEnabled = false;
            var body = Col(
                Txt("试着和桌面上的搭子打个招呼", 21, Charcoal, true),
                Txt("把鼠标移到气泡上就能看到问题。按住语音按钮回答，讲完松开。正式学习时，按住说话会暂停视频。", 17, Mauve, false, 9),
                Txt("想过一会儿再答，移开鼠标就好。点「跳过」会结束这道题。", 17, Mauve, false, 8),
                Rule(22,20),
                Txt("试着选一个预计分数", 20, Charcoal, true),
                Txt("点击或拖动滑条。这次选择只用来练习。", 16, Mauve, false, 6),
                Space(ScorePicker(v => done.IsEnabled=true, true), 0, 12));
            var cta = Ends(Soft("再试一次气泡", retry, 162, 46), done);
            return Sheet(body, cta, true);
        }

        public static FrameworkElement Quiz(int unit, int[] answers, int index, Action<int,int> choose,
                                            Action<int> navigate, Action finish)
        {
            var paper = LabMaterials.Quiz[unit];
            var q = paper[index];
            int picked = answers[index];
            bool confirming = false;
            var tabs = Row();
            var options = new Button[q.Options.Length];
            var progress = Txt("", 15, Mauve);
            Button action = null;
            action = Btn("交卷", trySubmit, 124);
            var back = Soft("上一题", () => navigate(index-1), 116, 46);
            var next = Btn("下一题", () => navigate(index+1), 116);
            back.IsEnabled = index > 0;
            next.Visibility = index == paper.Length - 1 ? Visibility.Collapsed : Visibility.Visible;
            int answerAt(int i) => i == index ? picked : answers[i];
            int missing() => Enumerable.Range(0, paper.Length).Count(i => answerAt(i) < 0);
            void refresh()
            {
                confirming = false;
                action.Content = "交卷";
                Mark(action, index == paper.Length-1);
                progress.Text = "已作答 " + (paper.Length - missing()) + " / " + paper.Length + " 题";
                progress.Foreground = B(Mauve);
                for (int i = 0; i < paper.Length; ++i)
                    Mark((Button)tabs.Children[i], i == index, answerAt(i) >= 0);
                for (int i = 0; i < options.Length; ++i)
                    Mark(options[i], i == picked);
            }
            void trySubmit()
            {
                if (missing() == 0 || confirming) { finish(); return; }
                confirming = true;
                progress.Text = "还有 " + missing() + " 题未答。现在交卷，未答题将计 0 分。";
                progress.Foreground = B(Accent);
                action.Content = "确认交卷";
                action.Background = B(Accent);
                action.Foreground = B(Light);
            }
            for (int i = 0; i < paper.Length; ++i)
            {
                int target = i;
                var tab = Soft((i+1).ToString(), () => { if (target != index) navigate(target); else refresh(); }, 46, 40);
                tab.Padding = new Thickness(0);
                AutomationProperties.SetName(tab, "第 " + (i+1) + " 题");
                tabs.Children.Add(Space(tab, 0, 0, 8));
            }
            var head = Ends(tabs, Chip((options.Length == 2 ? "判断题" : "单选题") + "   ·   " + q.Points + " 分"));
            var body = Col(head, Rule(16,16), Txt(q.Text, 22, Charcoal, true));
            var list = Col();
            for (int i = 0; i < options.Length; ++i)
            {
                int option = i;
                string label = (options.Length > 2 ? "ABCD"[i] + "     " : "") + q.Options[i];
                var b = Btn(label, () => {
                    picked = option;
                    choose(index, picked);
                    refresh();
                }, 0, Stone, Charcoal, 62, 18);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.Padding = new Thickness(24,0,24,0);
                options[i] = b;
                list.Children.Add(Space(b,0,10));
            }
            body.Children.Add(Space(list, 0, 14));
            refresh();
            return Sheet(body, Ends(progress, Row(back, Space(next,12), Space(action,12))));
        }

        public static FrameworkElement Ratings(bool brief, Dictionary<string,string> data, Action submit)
        {
            var questions = brief ? LabMaterials.Brief : LabMaterials.Survey;
            string[] keys = questions.Select((q,i) => (brief ? "brief" : "survey") + (i+1)).ToArray();
            var done = Btn(brief ? "下一步" : "提交评价", submit, 140);
            var count = Txt("", 15, Mauve);
            Action update = () => {
                int n = keys.Count(k => Get(data, k) != "");
                count.Text = "已选择 " + n + " / " + questions.Length + " 项";
                done.IsEnabled = n == questions.Length;
            };
            var body = Col(Ends(Txt(brief ? "请回想刚才这一节课。" : "请回想今天的四节课，没经历过的情况可选「不适用」。", 16, Mauve),
                                Txt("1  非常不同意　　 7  非常同意", 16, Charcoal, true)), Rule(13, 6));
            for (int i = 0; i < keys.Length; ++i)
                body.Children.Add(Scale(questions[i], keys[i], data, true, update));
            update();
            return Sheet(body, Ends(count, done), brief);
        }
    }
}
