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

    // THERMIND V4.4. The numbered slots and study protocol stay fixed across material sets.
    internal static class LabMaterials
    {
        public static readonly string[] ChineseUnits = { "甲", "乙", "丙", "丁", "戊", "己" };
        public const string MaterialVersion = "M2", PromptVersion = "3.2", QuizVersion = "4.2";
        public static readonly string[] Titles = { "滚动快门与运动畸变", "热管与两相传热", "互电容与多点触控", "按压式洗手液瓶", "机器学习中的过拟合", "不倒翁" };
        public static readonly string[] Kinds = { "概念重述", "机制讲解", "条件推演", "实例生成" };
        public static readonly string[] Videos = Titles.Select((title,i) =>
            Path.Combine("THERMIND_实验样片", "结构动画版", "实验材料_M2", ChineseUnits[i] + "_" + title + ".mp4")).ToArray();

        public static readonly string Practice = "你好呀！可以告诉我，你平时喜欢在哪里学习吗？";
        public static readonly string Prediction = "本节的闭卷测验有 2 道判断题，每题 10 分，还有 4 道单选题，每题 20 分。满分 100 分，你预计自己能得多少分？";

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

        public static readonly string[] InterviewTitles =
        {
            "访谈开场", "理解判断与预测调整", "提问与思考", "提问时机与回应", "自主学习时的判断"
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

        // Each invitation is answerable before the example starts at 90 s.
        public static readonly string[][] Prompts =
        {
            new[] // A  滚动快门与运动畸变
            {
                "我没听懂滚动快门。拍一张照片时，各行开始曝光的时间有什么特点？",
                "风扇的扇叶明明是直的，怎么拍出来就弯了？能讲给我听吗？",
                "要是竖杆往左走，还是从上往下拍，下端会偏向哪边？为什么？",
                "除了扇叶和竖杆，你还想到什么会被拍变形？给我讲讲原因吧。",
            },
            new[] // B  热管与两相传热
            {
                "我想弄懂热管里的毛细作用。它帮了什么忙，又是靠什么做到的？",
                "水蒸气到了散热片那头，热量怎么传给散热片的？跟我讲讲吧。",
                "要是热管两头的蒸汽压力一样了，蒸汽还会被推向冷端吗？为什么？",
                "除了纸巾和热管，你还在哪儿见过毛细作用？给我讲讲水是怎么走的。",
            },
            new[] // C  互电容与多点触控
            {
                "我想弄懂屏幕上的互电容。它说的是谁和谁之间的什么关系？",
                "手指隔着玻璃碰了一下，下面的电极怎么就能察觉？讲给我听吧。",
                "要是手指从左边滑到右边，图上的深色区域会怎么变？为什么？",
                "除了手机，你还想在哪儿用多点触控？讲讲它得分清哪些位置吧。",
            },
            new[] // D  按压式洗手液瓶
            {
                "把我当成一滴洗手液吧。到了单向阀这儿，来和回各有什么规矩？",
                "我按一下，出来一小份。泵头里这一份挤完了，下一份怎么接上？",
                "按头只弹回一半就停了。你会怎么判断这次补进的量跟平常有什么不同？",
                "我这儿有个单向阀。你想把它装在哪儿，哪边放行、哪边拦住？",
            },
            new[] // E  机器学习中的过拟合
            {
                "我想弄懂过拟合。模型在原来的点和新位置上，分别会表现得怎样？",
                "橙线穿过了所有的训练点，怎么一换位置就猜不准了？给我讲讲吧。",
                "要是把留出来的点也拿去画线，再用它们检验，还可靠吗？为什么？",
                "除了猜小球的高度，你还能举个例子，讲讲模型会怎样过拟合吗？",
            },
            new[] // F  不倒翁
            {
                "我想自己画出力臂。笔尖放在哪儿，往哪边画，画到哪儿停？",
                "不倒翁摆到正中那一刻，重力还能带着它转吗？从支点那儿讲给我听。",
                "这回从直立往左轻推。你怎么找出重力作用线落在支点哪边？",
                "我老碰倒桌上的东西。你挑一样改成圆底，讲讲怎么让它自己站回来。",
            },
        };

        // Q1–2 concept, Q3–4 mechanism, Q5–6 a new situation. Same paper at all timings.
        public static readonly LabQuestion[][] Quiz =
        {
            new[] // A  滚动快门与运动畸变
            {
                new LabQuestion("曝光是感光元件收集光的过程。", 0, 10,
                    "对", "错"),
                new LabQuestion("单行曝光时长就是从第一行开始拍到最后一行开始拍的时间。", 1, 10,
                    "对", "错"),
                new LabQuestion("拍一根匀速横移的竖杆，每行拍得都很清楚。照片里的杆子为什么仍可能是斜的？", 1, 20,
                    "越靠下的行曝光越久", "各行记录的是不同时刻的位置", "每一行都拍到了很长的拖影", "各行把杆子放大了不同的倍数"),
                new LabQuestion("保持横移速度和各行开始曝光的时刻不变，只缩短每行曝光时间。原本模糊的斜杆会怎样？", 3, 20,
                    "边缘更清楚，倾斜减小", "边缘更模糊，倾斜不变", "边缘更模糊，倾斜减小", "边缘更清楚，倾斜不变"),
                new LabQuestion("传送带上的竖直标签每毫秒向右移 2 格。相机从上往下扫，顶、底两行相隔 4 毫秒开始曝光。底端相对顶端偏了多少？", 0, 20,
                    "向右 8 格", "向左 8 格", "向右 2 格", "向左 2 格"),
                new LabQuestion("拍摄匀速平移的竖直门框，移动速度加倍，扫过门框从上到下的时间减半。上下两端的水平错位量会怎样？", 2, 20,
                    "变成原来的一半", "变成原来的两倍", "保持不变", "变成原来的四倍"),
            },
            new[] // B  热管与两相传热
            {
                new LabQuestion("热管里水蒸发时会吸热，水蒸气凝结时会放热。", 0, 10,
                    "对", "错"),
                new LabQuestion("除了管内水的循环，热管的铜管壁本身也能传热。", 0, 10,
                    "对", "错"),
                new LabQuestion("热管水平放置时，是什么推动水蒸气沿中间的通道向冷端流动？", 3, 20,
                    "内壁小孔直接吸走蒸汽", "冷端的液态水把蒸汽拉过去", "冷端的蒸汽压力略高", "热端的蒸汽压力略高"),
                new LabQuestion("芯片持续发热，流回热端的水赶不上蒸发。为什么热端温度容易升高？", 1, 20,
                    "冷端积水，蒸汽压力就会降到零", "部分小孔变干，蒸发带走的热量减少", "热端积水增多，蒸汽通道被水堵住", "小孔变干，铜壁也就不能导热了"),
                new LabQuestion("投影仪里有一根水平热管，内壁小孔在中段被堵住，中央通道仍畅通。哪一步最先直接受到影响？", 1, 20,
                    "蒸汽从热端流向冷端", "液态水从冷端流回热端", "管壁把热量传给散热片", "冷端的蒸汽遇冷凝结"),
                new LabQuestion("灯具的热管一端贴着发热灯珠，另一端接散热片。其余条件相同，哪种安装方式最容易让回流的水供不上？", 0, 20,
                    "灯珠比散热片高 10 厘米", "灯珠比散热片高 2 厘米", "灯珠与散热片等高", "灯珠比散热片低 10 厘米"),
            },
            new[] // C  互电容与多点触控
            {
                new LabQuestion("视频中的横、竖电极在交叉处直接接通。", 1, 10,
                    "对", "错"),
                new LabQuestion("控制器会记下没人触摸时各个交点的读数，作为比较的基准。", 0, 10,
                    "对", "错"),
                new LabQuestion("发射电极的电压变化时，隔着绝缘层的接收电极为什么也能感应到？", 2, 20,
                    "绝缘层暂时变成了导线", "两组电极在交点处互换位置", "两组电极之间的电场发生了变化", "手指把两组电极直接连在一起"),
                new LabQuestion("为什么只记下有变化的行号和列号，有时会认错两根手指的位置？", 3, 20,
                    "扫描一行后其他行就没有信号了", "每行只允许一个交点发生变化", "两根手指让所有交点变化一样大", "不同的按法可能留下相同的行号和列号"),
                new LabQuestion("触控板上四个交点的读数从 80、60、90、70 分别变成 68、58、89、67。手指最可能靠近哪一点？", 0, 20,
                    "第一个", "第二个", "第三个", "第四个"),
                new LabQuestion("一张触控桌上，两处变化最大的位置都在第 2 行，分别是第 1 列和第 5 列。只保留每行变化最大的一个交点，会有什么问题？", 1, 20,
                    "两个触点会被记到不同的行", "其中一个触点的位置会丢失", "两列之间会多出一个触点", "两个位置仍能完整保留"),
            },
            new[] // D  按压式洗手液瓶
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
            new[] // E  机器学习中的过拟合
            {
                new LabQuestion("用来拟合曲线的那批读数属于训练数据。", 0, 10,
                    "对", "错"),
                new LabQuestion("按视频中的误差算法，一次猜高 2 厘米、一次猜低 2 厘米，平均误差为零。", 1, 10,
                    "对", "错"),
                new LabQuestion("让曲线更灵活后，训练误差降低，验证误差却升高了。最可能的原因是什么？", 1, 20,
                    "验证数据开始参与画线", "曲线连测量时的偶然偏差也学进去了", "测量时的偏差都被消除了", "曲线更准确地抓住了共同规律"),
                new LabQuestion("比较几条曲线在新位置上的预测表现，为什么要在画线前留出一部分读数？", 0, 20,
                    "用没参与画线的读数检验预测", "让留下的读数都落在曲线上", "去掉所有测量不准的读数", "让模型在训练点上少犯错"),
                new LabQuestion("四个模型用同一批数据预测送餐时间，误差如下，单位是分钟。根据现有结果，预测新订单首选哪个模型？", 3, 20,
                    "甲　训练 0，验证 6", "乙　训练 1，验证 4", "丙　训练 4，验证 5", "丁　训练 2，验证 3"),
                new LabQuestion("用更复杂的模型识别手写数字，训练图片和验证图片都没换。哪种变化最像过拟合？", 2, 20,
                    "训练错误减少，验证错误减少", "训练错误增加，验证错误增加", "训练错误减少，验证错误增加", "训练错误增加，验证错误减少"),
            },
            new[] // F  不倒翁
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
        };

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException("实验材料校验失败，" + message);
        }

        public static void Validate()
        {
            Check(Titles.Length == 6 && ChineseUnits.Length == 6 && Videos.Length == 6 &&
                  Prompts.Length == 6 && Quiz.Length == 6 && Kinds.Length == 4, "单元或问法数量不符");
            Check(Survey.Length == 8 && Brief.Length == 2 && InterviewTitles.Length == 5 &&
                  !Survey.Concat(Brief).Concat(InterviewTitles).Concat(new[] { Prediction, Practice }).Any(string.IsNullOrWhiteSpace),
                  "问卷或说明不完整");
            Check(Prompts.SelectMany(p => p).Distinct().Count() == 24, "邀请内容缺失或重复");
            Check(Quiz.SelectMany(p => p).Select(q => q.Text).Distinct().Count() == 36, "测验题干缺失或重复");
            // Independent cross-check against the experimenter's summary answer table.
            string[] keys = { "对错BDAC", "对对DBBA", "错对CDAB", "对对CADB", "对错BADC", "对错CDCA" };
            for (int u = 0; u < 6; ++u)
            {
                Check(Path.GetFileName(Videos[u]) == ChineseUnits[u] + "_" + Titles[u] + ".mp4", Titles[u] + "视频不匹配");
                Check(Prompts[u].Length == 4 && Prompts[u].All(p => !string.IsNullOrWhiteSpace(p) && p.Length >= 27 && p.Length <= 33) && Prompts[u][1].Length <= 31, Titles[u] + "邀请不完整");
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
