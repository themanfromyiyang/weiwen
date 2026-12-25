using System;
using System.Collections.Generic;
using System.Linq;
using static WeiWen.LabMaterials;

namespace WeiWen
{
    // Only Script is read aloud verbatim. Context and Probes belong to the operator.
    internal sealed class LabInterviewPage
    {
        public readonly string Title, Context, Script, Probes, RoundKey;
        public readonly int Seconds;

        public LabInterviewPage(string title, int seconds, string rounds, string context, string script, string probes)
        {
            Title = title;
            Seconds = seconds;
            RoundKey = rounds;
            Context = context;
            Script = script;
            Probes = probes;
        }
    }

    internal static class LabInterviewGuide
    {
        // Use observations saved at the end of each round. Never infer exposure from
        // the allocation alone, or a meaningful explanation from audio/press events.
        sealed class Round
        {
            public int Number, T1, T2, Kind;
            public string Title, Prompt, Status, Trigger;
            public char Timing;
            public bool Shown, Pressed;

            public string Key => Number.ToString();
            public string Label => "第 " + Number + " 轮 · " + Title;
            public bool Predictions => T1 >= 0 && T2 >= 0;
            public string Estimates => Predictions ? T1 + " → " + T2 : "估分记录不全";
            public string Action
            {
                get
                {
                    if (Timing == '0') return "自主学习";
                    if (!Shown) return Status == "N" ? "未触发" : Status == "F" ? "未展示" : "未确认展示";
                    switch (Status)
                    {
                        case "S": return "已跳过";
                        case "D": return "稍后按下讲解键";
                        case "R": return "直接按下讲解键";
                        default: return Pressed ? "按过讲解键，未确认回应" : "未按讲解键";
                    }
                }
            }
            public string Details => Shown ? When + " · " + Kinds[Kind - 1] + " · " + Action : Action;
            public string When => Timing == 'X' ? "首次估分后" : Timing == 'Z' ? "片尾回顾" :
                Trigger.Contains("回看") ? "主动回看" : Trigger.Contains("暂停") ? "自主暂停" : "学习行为触发";

            public static Round Read(Dictionary<string,string> row, string[] plan)
            {
                string Get(string name) => row.TryGetValue(name, out var value) ? value ?? "" : "";
                int Estimate(string name) => int.TryParse(Get(name), out int n) && n >= 0 && n <= 100 ? n : -1;
                if (!int.TryParse(Get("row_key"), out int number) || number < 1 || number > plan.Length ||
                    Get("code") != plan[number - 1]) return null;
                var code = new LabRound { Code = plan[number - 1] };
                string status = Get("status");
                bool shown = code.Timing() != '0' && Get("shown") == "1" && status != "F" && status != "N";
                return new Round {
                    Number = number, Title = Get("title") == "" ? Titles[code.Unit()] : Get("title"),
                    Timing = code.Timing(), Kind = code.Kind(), Trigger = Get("trigger"), Status = status,
                    Shown = shown, Prompt = !shown ? "" : Get("prompt") == "" ? code.Invitation() : Get("prompt"),
                    Pressed = status == "D" || status == "R" || (int.TryParse(Get("presses"), out int count) && count > 0),
                    T1 = Estimate("T1"), T2 = Estimate("T2")
                };
            }
        }

        public static LabInterviewPage[] Build(LabStore db, string id, int plan)
        {
            var rounds = db.RowsFor(id, "rounds").Select(row => Round.Read(row, Plan[plan - 1]))
                .Where(r => r != null).OrderBy(r => r.Number).ToArray();
            return Pages(rounds);
        }

        // Synthetic prompts for operator rehearsal only. Never written to study tables.
        internal static LabInterviewPage[] P01Drill()
        {
            return Pages(Plan[0].Select((code,i)=>{
                var r=new LabRound{Code=code};
                return new Round{
                    Number=i+1,Title=Titles[r.Unit()],Prompt=r.Invitation(),Timing=r.Timing(),Kind=r.Kind(),
                    T1=new[]{85,90,80,80}[i],T2=new[]{90,75,85,70}[i],Shown=i>0,Pressed=i>0,
                    Trigger=i==3?"首次主动回看":"",Status=new[]{"C0","R","D","R"}[i]
                };
            }).ToArray());
        }

        static LabInterviewPage[] Pages(Round[] rounds)
        {
            var shown = rounds.Where(r => r.Shown).ToArray();
            string keys = string.Join(",", shown.Select(r => r.Key));
            var control = rounds.FirstOrDefault(r => r.Timing == '0');
            var focus = rounds.Where(r => r.Predictions)
                .OrderByDescending(r => r.Shown && r.Pressed)
                .ThenByDescending(r => r.Shown)
                .ThenByDescending(r => Math.Abs(r.T2 - r.T1))
                .ThenBy(r => r.Number).FirstOrDefault();
            return new[] {
                Opening(rounds),
                Estimates(focus),
                PromptsPage(shown, keys),
                TimingPage(shown, keys),
                Independent(control, control != null && shown.Any(r => r.Number < control.Number))
            };
        }

        static LabInterviewPage Opening(Round[] rounds)
        {
            string context = "先确认显示「访谈录音中」，并确认双方收音正常。不要透露成绩或预期结果。";
            if (rounds.Length > 0) context += "\n" + string.Join("\n", rounds.Select(r => r.Label + "  " + r.Estimates + "  ·  " + r.Details));
            return new LabInterviewPage(InterviewTitles[0], 15, "", context,
                "刚才的学习和测验都完成了。接下来想花几分钟，聊聊你刚才学习时的一些想法。这里没有标准答案，按你当时的真实感受说就好。记不清也没关系。",
                "");
        }

        static LabInterviewPage Estimates(Round r)
        {
            string context = "两次估分记录不全，请对方自己选一节课。";
            string start = "回想一下你印象比较深的一节课。";
            if (r != null)
            {
                int delta = r.T2 - r.T1;
                string change = delta == 0 ? "分数未变" : (delta > 0 ? "上调 " : "下调 ") + Math.Abs(delta) + " 分";
                context = r.Label + "  ·  " + r.Details + "\n估分 " + r.Estimates + "  ·  " + change + "。先听对方回忆，不读出分数。";
                start = "我们先回忆一下《" + r.Title + "》这一节。";
            }
            return new LabInterviewPage(InterviewTitles[1], 80, r?.Key ?? "", context,
                start + "第一次估计自己能考多少分的时候，你主要是怎么考虑的？\n第二次估分时，你又是怎么想的？两次估分之间发生了什么？",
                (r != null && r.T1 == r.T2 ? "两次估分一样，你当时考虑的事情也一样吗？\n" : "") +
                "【把握有变化】是什么让你有这种感觉的？能说个具体的地方吗？\n" +
                "【讲不清】当时卡在哪儿了？你觉得是还没弄懂，还是一时不知道怎么表达？或者有别的原因？\n" +
                "【后半段视频】哪些内容影响了你的判断？\n" +
                "真正做题时，有没有什么地方和你原来想的不太一样？");
        }

        static string ProbeForKind(Round r)
        {
            switch (r.Kind)
            {
                case 1: return "你当时是怎么用自己的话讲这个概念的？";
                case 2: return "你当时是怎么把前后几个步骤联系起来的？";
                case 3: return "看到条件变了，你是怎么判断接下来会发生什么的？";
                default: return "你是怎么想到这个例子的？怎么判断它合不合适？";
            }
        }

        static LabInterviewPage PromptsPage(Round[] shown, string keys)
        {
            if (shown.Length == 0)
                return new LabInterviewPage(InterviewTitles[2], 75, "", "本场没有确认展示的邀请。可跳过本题，或只回顾学习过程。",
                    "这几节课里，有没有哪个地方让你多想了一会儿？当时你是怎么想的？",
                    "这对你判断自己学懂了多少，有什么影响吗？");
            string context = "先让对方回忆，必要时再提示课名。确认对方想过怎么答，再按问法追问。";
            foreach (var r in shown)
                context += "\n" + r.Label + " · " + Kinds[r.Kind - 1] + " · " + r.Action + "\n" + r.Prompt;
            string lead = shown.Length == 1 ? "你还记得《" + shown[0].Title + "》那节课里，搭子问了什么吗？" :
                "刚才搭子问了几个问题，你还记得哪一个？";
            return new LabInterviewPage(InterviewTitles[2], 75, keys, context,
                lead + "当时看到这个问题，你首先想到了什么？\n这个问题有没有影响你对自己掌握程度的判断？能举个例子吗？",
                "你当时有没有想过怎么回答？要是想过，能说说你是怎么组织答案的吗？\n" +
                string.Join("\n", shown.Select(r => "第 " + r.Number + " 轮 · " + ProbeForKind(r))) +
                (shown.Length > 1 ? "\n如果还记得另一个问题，这两次思考的过程有什么不同吗？" : ""));
        }

        static string ProbeForTiming(Round r)
        {
            string when = r.When == "主动回看" ? "你当时往回看，是想看什么？" :
                r.When == "自主暂停" ? "你当时为什么想暂停一下？" :
                r.Timing == 'Z' ? "视频结束后那段时间，你是怎么用的？" :
                r.Timing == 'X' ? "第一次估完分之后，你原本打算做什么？" : "当时你正在做什么？";
            string response;
            switch (r.Status)
            {
                case "S": response = "那次你选择跳过，当时是怎么考虑的？"; break;
                case "D": response = "你过了一会儿才按住说话，那段时间你在想什么？"; break;
                case "R": response = "当时是什么让你决定按住说话的？"; break;
                default: response = "你当时注意到那个问题了吗？有没有在心里想过怎么回答？"; break;
            }
            return "第 " + r.Number + " 轮 · " + when + " " + response;
        }

        static LabInterviewPage TimingPage(Round[] shown, string keys)
        {
            if (shown.Length == 0)
                return new LabInterviewPage(InterviewTitles[3], 55, "", "没有可回顾的提问时机。可跳过本题，或只问学习节奏。",
                    "这几节课里，有没有哪一段你想停下来想一想，或者再看一遍？",
                    "当时你在想什么？后来你是怎么做的？");
            return new LabInterviewPage(InterviewTitles[3], 55, keys,
                "按对方回忆选问。未注意到气泡时，不追问它的影响。\n" +
                string.Join("\n", shown.Select(r => r.Label + " · " + r.When + " · " + r.Action)),
                "再聊聊搭子提问的时间。有没有哪一次让你印象比较深？\n它出现之前，你在做什么，或者在想什么？看到问题之后呢？",
                string.Join("\n", shown.Select(ProbeForTiming)));
        }

        static LabInterviewPage Independent(Round r, bool earlierPrompt)
        {
            return new LabInterviewPage(InterviewTitles[4], 15, r?.Key ?? "",
                r == null ? "没有可核对的自主学习记录。可跳过本题。" : r.Label + " · 自主学习，时间允许时补问。",
                (r == null ? "你自己学习的时候，" : "学《" + r.Title + "》的时候，搭子没有提问。那会儿") +
                "你是怎么判断自己学懂了多少的？", "当时你有没有在心里试着把刚学的内容讲一遍？" +
                (earlierPrompt ? "\n前面几节课里搭子提过的问题，对你后来自己学习的方式有什么影响吗？" : ""));
        }

        public static string Debrief(bool auto)
        {
            return "今天的访谈就到这里，谢谢你的参与。现在可以跟你介绍一下这次研究想了解的内容了。\n\n" +
                "有时候我们看完一段讲解，觉得自己听懂了，真要讲给别人听，才发现有些地方还没想清楚。我们想了解，学习搭子主动邀请你讲一讲，会不会影响你判断自己懂了多少。我们也想知道，不同的问法和提问时间会带来怎样的体验。\n\n" +
                "搭子的问题都是提前准备好的。" +
                (auto ? "系统会根据学习进度，或是你暂停、回看视频的操作，按预先设定的规则自动发出邀请。实验员负责观察和处理设备或流程问题。" :
                        "这次模拟试跑采用手动发送。实验员根据学习进度和操作提示来发送邀请。") +
                "无论你选择回答、稍后再答，还是跳过，都能帮助我们了解实际使用情况。\n\n关于今天的实验，你还有什么想了解的吗？";
        }
    }
}
