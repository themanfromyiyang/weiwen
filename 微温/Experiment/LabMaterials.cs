using System;
using System.IO;
using System.Linq;

namespace WeiWen
{
    internal sealed class LabQuestion
    {
        public readonly string Text;
        public readonly string[] Options;
        public readonly int Answer, Points;

        // Answer is the zero-based index of an option. Keep option order fixed.
        public LabQuestion(string text, int answer, int points, params string[] options)
        {
            Text = text;
            Answer = answer;
            Points = points;
            Options = options;
        }
    }

    // Frozen Notion snapshot, 2026-12-23. Display the question text only, never the key.
    // Study V4.2    https://app.notion.com/p/43e8a525f85381f19f6ed05a2ac390d0
    // P01 script    https://app.notion.com/p/43e8a525f853814e86caef89427fb9cc
    // Prompts V3.1  https://app.notion.com/p/43e8a525f85381ea8f44dfee735345a2
    // Quiz V4.1     https://app.notion.com/p/43f8a525f8538188ab34f8db96ee8940
    internal static class LabMaterials
    {
        public static readonly string[] ChineseUnits = { "甲", "乙", "丙", "丁", "戊", "己" };
        public static readonly string[] Titles = { "空调恒温控制", "按压式洗手液瓶", "主动降噪耳机", "不倒翁", "潜水艇沉浮", "电子墨水屏的显示原理" };
        public static readonly string[] Kinds = { "概念重述", "机制讲解", "条件推演", "实例生成" };
        public static readonly string[] Videos =
        {
            "THERMIND_实验样片\\结构动画版\\B配乐版\\甲_空调恒温控制.mp4",
            "THERMIND_实验样片\\结构动画版\\A配乐版\\乙_按压式洗手液瓶.mp4",
            "THERMIND_实验样片\\结构动画版\\A配乐版\\丙_主动降噪耳机.mp4",
            "THERMIND_实验样片\\结构动画版\\B配乐版\\丁_不倒翁.mp4",
            "THERMIND_实验样片\\结构动画版\\C配乐版\\戊_潜水艇沉浮.mp4",
            "THERMIND_实验样片\\结构动画版\\C配乐版\\己_电子墨水屏的显示原理.mp4",
        };

        public static readonly string Practice = "你好呀！可以告诉我，你平时喜欢在哪里学习吗？";
        public static readonly string Prediction = "本节结束后，你将用 3 分钟完成一份闭卷测验。2 道判断题，每题 10 分，4 道四选一单选题，每题 20 分。满分 100 分，你预计自己能得多少分？";

        public static readonly string[] Brief =
        {
            "刚才 THERMIND 出现的时机很合适",
            "刚才的提问打断了我的学习节奏",
        };

        public static readonly string[] Survey =
        {
            "尝试讲给搭子听时，我发现了原先没有意识到的理解缺口。",
            "搭子的邀请让我重新考虑了自己能答对多少题。",
            "搭子的问题和我当时学习的内容相关。",
            "搭子提问的时机合适。",
            "搭子的提问打断了我的学习思路。",
            "我愿意用自己的话向搭子讲解。",
            "向搭子讲解让我感到压力。",
            "今后看网课或读文献时，我愿意继续使用这样的搭子。",
        };

        public static readonly string[] Interview =
        {
            "哪一轮让你最想调整预测分数？当时发生了什么？",
            "讲解中有没有某一步说不清？你是怎么发现的？",
            "哪种问法最能帮你判断自己懂了多少？能回忆一个例子吗？",
            "什么时候最愿意讲给搭子听？为什么？",
            "有没有一次出现得不合适？当时你正在做什么？",
            "有延后或跳过的情况吗？你当时是怎么考虑的？",
            "这次互动更像教同伴还是参加测验？哪些细节影响了你？",
            "在自主学习的那一轮，你有没有试着自己讲一遍？这和前面的学习经历有关系吗？",
            "如果长期用它看网课或读文献，你会保留或关闭哪些提示？",
        };

        // A–F selects the unit. 0 is control. X, Y and Z use the final digit as prompt type.
        public static readonly string[][] Plan =
        {
            new[] { "A0", "BX3", "CZ2", "DY4" }, // P01
            new[] { "A0", "CX4", "EZ3", "FY1" }, // P02
            new[] { "B0", "AX1", "DZ4", "EY2" }, // P03
            new[] { "FX4", "DY1", "B0", "AZ3" }, // P04
            new[] { "EX1", "AY2", "C0", "BZ4" }, // P05
            new[] { "DX2", "CY3", "E0", "AZ1" }, // P06
            new[] { "BY2", "FZ4", "DX1", "C0" }, // P07
            new[] { "EY3", "BZ1", "AX2", "F0" }, // P08
            new[] { "CY4", "EZ2", "FX3", "D0" }, // P09
            new[] { "CZ1", "E0", "FY3", "BX2" }, // P10
            new[] { "FZ2", "D0", "AY4", "CX3" }, // P11
            new[] { "DZ3", "F0", "BY1", "EX4" }, // P12
        };

        public static readonly string[][] Prompts =
        {
            new[] // A  空调恒温控制
            {
                "我只知道屋里几度。要把“偏差”讲清楚，还得知道什么，怎么比？",
                "空调已经调过一轮了。下一轮要不要接着调，它是怎么拿主意的？",
                "热量进来多少，空调就带走多少。温度计会怎么走？带我想一遍。",
                "除了调温，你还想让什么东西自己调？它怎么知道该往哪边调？",
            },
            new[] // B  按压式洗手液瓶
            {
                "把我当成一滴洗手液吧。到了单向阀这儿，来和回各有什么规矩？",
                "我按一下，出来一小份。泵头里这一份挤完了，下一份怎么接上？",
                "按头只弹回一半就停了。你会怎么判断这次补进的量跟平常有什么不同？",
                "我这儿有个单向阀。你想把它装在哪儿，哪边放行、哪边拦住？",
            },
            new[] // C  主动降噪耳机
            {
                "我想拿秒表量一个周期。看着波形，你会叫我什么时候按下、什么时候停？",
                "耳机又添了个声音，我耳边反倒安静了。两种声音碰上时发生了什么？",
                "只把低鸣的频率调高，补偿声照旧。你怎么看出它们还能不能一直抵消？",
                "你最想让哪儿的嗡嗡声小一点？不戴耳机，怎么把主动降噪用在那儿？",
            },
            new[] // D  不倒翁
            {
                "我想自己画出力臂。笔尖放在哪儿，往哪边画，画到哪儿停？",
                "不倒翁摆到正中那一刻，重力还能带着它转吗？从支点那儿讲给我听。",
                "这回从直立往左轻推。你怎么找出重力作用线落在支点哪边？",
                "我老碰倒桌上的东西。你挑一样改成圆底，讲讲怎么让它自己站回来。",
            },
            new[] // E  潜水艇沉浮
            {
                "我看到“合力”又画了一支箭头。这支箭头跟原来那两支是什么关系？",
                "我想给潜艇变重这段配解说。能从压载舱里发生的事讲起吗？",
                "我想让潜艇变重，打算把前舱的水挪到后舱。你帮我看看这个主意行吗？",
                "咱们做个水下玩具吧。你想做成什么样，怎么用刚才那招让它沉下去？",
            },
            new[] // F  电子墨水屏的显示原理
            {
                "我想弄懂“双稳态”这个词。这里的“双”和“稳”分别是什么意思？",
                "屏幕上有一小块从黑变白了。能从微胶囊里发生的事讲起吗？",
                "要是两种颗粒都带正电，上面的电极带负电，它们会怎么走？为什么？",
                "除了看书，你还想在哪儿用墨水屏？它的哪个特点正好用得上？",
            },
        };

        public static readonly LabQuestion[][] Quiz =
        {
            new[] // A  空调恒温控制
            {
                new LabQuestion("室温传感器向控制器提供当前的室温读数。", 0, 10,
                    "对", "错"),
                new LabQuestion("遥控器设定的 25℃ 指的是出风口的目标温度。", 1, 10,
                    "对", "错"),
                new LabQuestion("制冷时，室温从 30℃ 降到 26℃，设定值为 25℃。此时可以减小制冷功率，原因是什么？", 1, 20,
                    "室温已低于目标温度", "室温与目标的差距缩小", "传感器停止测量室温", "室温与目标的差距扩大"),
                new LabQuestion("室温高出目标越多，空调制冷越强。室温 28℃ 不变，把目标从 26℃ 调到 24℃，会怎样？", 3, 20,
                    "减弱制冷", "维持原强度", "暂停制冷", "增强制冷"),
                new LabQuestion("某空调仅在读数高于 25℃ 时制冷。实际室温 27℃，传感器误报 24℃。此时会怎样？", 0, 20,
                    "不启动制冷", "启动低档制冷", "启动高档制冷", "自动调低目标温度"),
                new LabQuestion("恒温水箱在读数达到 40℃ 时停止加热。传感器读数始终比实际高 2℃。刚停加热时实际水温是多少？", 2, 20,
                    "42℃", "40℃", "38℃", "36℃"),
            },
            new[] // B  按压式洗手液瓶
            {
                new LabQuestion("吸液管把泵腔的入口与瓶内液体连通。", 0, 10,
                    "对", "错"),
                new LabQuestion("松手后，泵头里的弹簧帮助活塞复位。", 0, 10,
                    "对", "错"),
                new LabQuestion("泵腔已充满液体。按下活塞时，哪种变化使液体从喷嘴流出？", 2, 20,
                    "泵腔变大，压强升高", "泵腔变小，压强降低", "泵腔变小，压强升高", "泵腔变大，压强降低"),
                new LabQuestion("松开泵头后，泵腔压强低于瓶内液体的压强。正常吸液时，两个阀门处于什么状态？", 0, 20,
                    "入口开，出口关", "入口关，出口开", "两阀都开", "两阀都关"),
                new LabQuestion("若进液阀卡在打开位置，出液阀正常，按下泵头时最可能出现什么现象？", 3, 20,
                    "喷嘴液体只进不出", "泵头无法向下移动", "泵腔内的压强始终下降", "部分液体沿吸液管回流"),
                new LabQuestion("瓶中还有液体，泵腔已空。剪短吸液管后，管口高于液面。松开泵头时主要吸入什么？", 1, 20,
                    "瓶底的洗手液", "液面上方的空气", "喷嘴外的洗手液", "泵腔内残留的液体"),
            },
            new[] // C  主动降噪耳机
            {
                new LabQuestion("主动降噪耳机中，负责采集环境噪声的部件是播放音乐的扬声器。", 1, 10,
                    "对", "错"),
                new LabQuestion("把耳罩加厚以阻挡外界声音，属于主动降噪。", 1, 10,
                    "对", "错"),
                new LabQuestion("在同一耳内位置，哪种补偿声能最充分地抵消一段稳定的单频噪声？", 3, 20,
                    "同频、等幅、同相", "同频、半幅、同相", "同频、半幅、反相", "同频、等幅、反相"),
                new LabQuestion("在耳内同一位置，两列同频等幅的声波波峰对波峰，声音为什么更强？", 1, 20,
                    "两列声波的频率相加", "两列声波的振幅叠加增大", "两列声波的传播速度加倍", "两列声波的振幅相互抵消"),
                new LabQuestion("某补偿声原本恰好抵消稳定的单频噪声。现在补偿声额外延迟半个周期，到达同一位置后会怎样？", 1, 20,
                    "仍然完全抵消", "叠加后比原噪声更强", "只剩原噪声的一半振幅", "原噪声的频率减半"),
                new LabQuestion("测试舱中，某点的单频噪声振幅为 6，同频反相的补偿声振幅为 4。该点剩余振幅是多少？", 0, 20,
                    "2", "4", "6", "10"),
            },
            new[] // D  不倒翁
            {
                new LabQuestion("本课不倒翁的主要配重位于底部。", 0, 10,
                    "对", "错"),
                new LabQuestion("不倒翁倾斜后，重力的方向也跟着外壳一起倾斜。", 1, 10,
                    "对", "错"),
                new LabQuestion("不倒翁被轻推偏后，重力的作用线偏离支点。什么使它开始回正？", 2, 20,
                    "重力变成水平方向", "重力在倾斜时突然增大", "重力对支点产生回正力矩", "支点始终与重心重合"),
                new LabQuestion("同一不倒翁从直立状态轻轻倾斜时，重心升高。松手回到直立位置的过程中，重力势能怎样变化？", 3, 20,
                    "持续增加", "保持不变", "先增后减", "逐渐减小"),
                new LabQuestion("把圆底玩具的配重上移，总质量不变。在同样的倾角下，重力作用线到支点的距离减半。回正力矩如何变化？", 2, 20,
                    "增至两倍", "保持不变", "减为一半", "减为零"),
                new LabQuestion("两个圆底杯架轻微倾斜时，甲的重心升高，乙的重心降低。都从倾斜位置松手，哪个更倾向于回正？", 0, 20,
                    "只有甲", "只有乙", "两者都会", "两者都不会"),
            },
            new[] // E  潜水艇沉浮
            {
                new LabQuestion("潜水艇完全浸没时，排开水的体积就是压载舱内水的体积。", 1, 10,
                    "对", "错"),
                new LabQuestion("潜水艇在静水中静止悬浮，只受浮力和重力时，两者大小相等。", 0, 10,
                    "对", "错"),
                new LabQuestion("潜艇在同一水域完全浸没，排水体积不变。排出部分压载水后，为什么更容易上浮？", 1, 20,
                    "重力增大，浮力不变", "重力减小，浮力不变", "浮力减小，重力不变", "浮力和重力同时增大"),
                new LabQuestion("同一水域中，潜艇完全浸没、外形不变，继续下潜时浮力为何近似不变？假设水的密度均匀。", 0, 20,
                    "排开水的体积和水的密度都不变", "水压随深度增加而减小", "艇内的空气质量随深度自动增加", "下潜速度决定了浮力大小"),
                new LabQuestion("一艘完全浸没的潜艇原本在海水中静止悬浮。移入密度较低的淡水后，质量和排水体积不变。刚释放时会怎样？", 3, 20,
                    "向上加速", "继续静止悬浮", "先向上再静止", "向下加速"),
                new LabQuestion("水下探测器原本静止悬浮。挂上配重后，总重力增加 30 牛，浮力增加 10 牛。忽略其他力，此时的合力是多少？", 3, 20,
                    "向上 40 牛", "向下 40 牛", "向上 20 牛", "向下 20 牛"),
            },
            new[] // F  电子墨水屏的显示原理
            {
                new LabQuestion("微胶囊里的液体会随电场方向改变而变色。", 1, 10,
                    "对", "错"),
                new LabQuestion("本课模型中，微胶囊上方的电极是透明的。", 0, 10,
                    "对", "错"),
                new LabQuestion("按本课模型，上电极带正电、下电极带负电时，电场会把黑白颗粒分别推向哪边？", 0, 20,
                    "黑颗粒向下，白颗粒向上", "黑颗粒向上，白颗粒向下", "两种颗粒都向上", "两种颗粒都向下"),
                new LabQuestion("光照相同时，白颗粒靠近屏幕表面，为什么这一处会更亮？", 2, 20,
                    "颗粒自身发出的光更多", "颗粒吸收的光更多", "反射到眼睛里的光更多", "透到屏幕背面的光更多"),
                new LabQuestion("两张墨水屏价签都标着 8 元。甲还没改价就断电，乙改成 6 元后断电。光线充足，各显示什么？", 1, 20,
                    "甲乙都空白", "甲 8 元，乙 6 元", "甲 8 元，乙空白", "甲空白，乙 6 元"),
                new LabQuestion("墨水屏路牌左半屏正常，右半屏的上下电极接反了。给两边都发出显示黑色的指令，最终会看到什么？", 2, 20,
                    "左右都黑", "左白右黑", "左黑右白", "左右都白"),
            },
        };

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException("实验材料校验失败，" + message);
        }

        public static void Validate()
        {
            Check(Titles.Length == 6 && ChineseUnits.Length == 6 && Videos.Length == 6 &&
                  Prompts.Length == 6 && Quiz.Length == 6 && Kinds.Length == 4, "单元或问法数量不符");
            Check(Survey.Length == 8 && Brief.Length == 2 && Interview.Length == 9 &&
                  !Survey.Concat(Brief).Concat(Interview).Concat(new[] { Prediction, Practice }).Any(string.IsNullOrWhiteSpace),
                  "问卷或说明不完整");
            Check(Prompts.SelectMany(p => p).Distinct().Count() == 24, "邀请内容缺失或重复");
            // Independent cross-check against the experimenter's summary answer table.
            string[] keys = { "对错BDAC", "对对CADB", "错错DBBA", "对错CDCA", "错对BADD", "错对ACBC" };
            for (int u = 0; u < 6; ++u)
            {
                Check(Path.GetFileName(Videos[u]) == ChineseUnits[u] + "_" + Titles[u] + ".mp4", Titles[u] + "视频不匹配");
                Check(Prompts[u].Length == 4 && Prompts[u].All(p => p.Length >= 27 && p.Length <= 33), Titles[u] + "邀请不完整");
                Check(Quiz[u].Length == 6 && Quiz[u].Sum(q => q.Points) == 100, Titles[u] + "题数或总分错误");
                for (int j = 0; j < 6; ++j)
                {
                    LabQuestion q = Quiz[u][j];
                    string labels = j < 2 ? "对错" : "ABCD";
                    Check(!string.IsNullOrWhiteSpace(q.Text) && q.Points == (j < 2 ? 10 : 20) &&
                          q.Options.Length == labels.Length && q.Options.Distinct().Count() == labels.Length &&
                          !q.Options.Any(string.IsNullOrWhiteSpace) && (j >= 2 || string.Concat(q.Options) == labels) &&
                          q.Answer == labels.IndexOf(keys[u][j]), Titles[u] + "第 " + (j + 1) + " 题或答案不符");
                }
            }

            const string conditions = "0XYZ";
            Check(Plan.Length == 12, "应有 12 条排班");
            foreach (var row in Plan)
            {
                Check(row.Length == 4 && row.All(c => c.Length >= 2 && c[0] >= 'A' && c[0] <= 'F' &&
                      (c[1] == '0' ? c.Length == 2 : c.Length == 3 && conditions.Contains(c[1]) && "1234".Contains(c[2]))),
                      "排班格式错误");
                Check(row.Select(c => c[0]).Distinct().Count() == 4 && row.Select(c => c[1]).Distinct().Count() == 4 &&
                      row.Where(c => c.Length == 3).Select(c => c[2]).Distinct().Count() == 3, "同一序列出现重复单元、时机或问法");
            }
            var all = Plan.SelectMany(row => row.Select((code, round) => new { code, round })).ToArray();
            foreach (char t in conditions)
            {
                for (int r = 0; r < 4; ++r)
                    Check(Plan.Count(row => row[r][1] == t) == 3, "各轮时机分配不平衡");
                for (char u = 'A'; u <= 'F'; ++u)
                    Check(all.Count(p => p.code[0] == u && p.code[1] == t) == 2, "单元与时机分配不平衡");
                foreach (char next in conditions.Where(n => n != t))
                    Check(Plan.Sum(row => Enumerable.Range(0, 3).Count(r => row[r][1] == t && row[r+1][1] == next)) == 3,
                          "相邻时机顺序不平衡");
                if (t == '0') continue;
                foreach (char kind in "1234")
                {
                    var slots = all.Where(p => p.code[1] == t && p.code[2] == kind).ToArray();
                    Check(slots.Length == 3 && slots.Select(p => p.round).Distinct().Count() == 3 &&
                          slots.Select(p => p.code[0]).Distinct().Count() == 3, "时机与问法组合分配不平衡");
                }
            }
            for (int r = 0; r < 4; ++r)
                for (char u = 'A'; u <= 'F'; ++u)
                    Check(Plan.Count(row => row[r][0] == u) == 2, "各轮材料分配不平衡");
        }
    }
}
