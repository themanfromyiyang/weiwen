using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static WeiWen.LabUI;
using Fields = System.Collections.Generic.Dictionary<string,string>;

namespace WeiWen
{
    // This surface belongs to the operator window only. It neither activates
    // nor changes a participant run until an explicit resume/abort action.
    internal static class LabHistory
    {
        public static FrameworkElement Build(LabStore store, Action<string> resume, Action back, string focusId=null)
            => new View(store, resume, back).Build(focusId);

        sealed class View
        {
            const int PageSize = 30;
            readonly LabStore store;
            readonly Action<string> resume;
            readonly Action back;
            readonly Border nav = Box(null, Light, 14, 18, Line);
            readonly Border main = Box(null, Light, 22, 18, Line);
            readonly Border footer = Box(null, Paper, 12, 12);
            readonly string[] tabs = { "学习结果", "讲解编码", "观察笔记", "事件明细", "答卷与问卷" };
            LabRun current;
            bool sameMaterials;
            static readonly string[] LegacyTitles = { "空调恒温控制", "按压式洗手液瓶", "主动降噪耳机", "不倒翁", "潜水艇沉浮", "电子墨水屏的显示原理" };
            Border deletePrompt;
            FrameworkElement historyContent;
            LabRun[] runs;
            Fields[] rounds, notes;
            int tab, round = 1, eventFilter, page;
            bool dirty;
            string exported;

            public View(LabStore db, Action<string> resume, Action back)
            {
                this.store = db;
                this.resume = resume;
                this.back = back;
            }

            static TextBlock Label(string s, double size, string color, bool bold=false)
            {
                var t = Txt(s, size, color, bold);
                t.TextWrapping = TextWrapping.NoWrap;
                t.TextTrimming = TextTrimming.CharacterEllipsis;
                t.ToolTip = s;
                return t;
            }
            static string Time(string s, string format="yyyy-MM-dd  HH:mm")
                => DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                    ? d.ToLocalTime().ToString(format, CultureInfo.InvariantCulture) : "—";
            static string Status(LabRun r) => r.Status == "active" ? "未结束" : r.Status == "finished" ? "已完成" : "已中止";
            static string Get(Fields d, string key, string fallback="—")
                => d != null && d.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value) ? value : fallback;
            static double? Number(string s)
                => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) &&
                    !double.IsNaN(n) && !double.IsInfinity(n) ? (double?)n : null;
            static string Num(double? n) => n?.ToString("0.##", CultureInfo.InvariantCulture) ?? "—";
            static string Plan(LabRun r) => "P" + r.Plan.ToString("00");
            static string Mode(LabRun r) => r.Rehearsal ? "模拟" : "正式";
            Fields Data(int i) => rounds.FirstOrDefault(d => Get(d, "row_key") == i.ToString());
            string Code(int i) => Get(Data(i),"code",LabMaterials.Plan[current.Plan - 1][i - 1]);
            string Title(int i) => Get(Data(i),"title",(sameMaterials ? LabMaterials.Titles : LegacyTitles)[Code(i)[0] - 'A']);

            public FrameworkElement Build(string focusId)
            {
                var header = Ends(Row(Logo("实验记录",true), Space(Chip("仅实验员可见"), 14)),
                    Row(Btn("备份数据库",()=>Guard(()=>{
                        if(dirty){DefaultFoot();return;}
                        if(current!=null) Message("已备份数据库（不含录音）  "+store.Backup());
                    }),130,Light,Charcoal,46,15),
                    Space(Btn("汇总已完成的正式场次",()=>Guard(()=>{
                        if(dirty){DefaultFoot();return;}
                        if(current!=null){exported=store.ExportCohort();DefaultFoot();}
                    }),200,Light,Teal,46,15),12),
                    Space(Btn("返回首页", () => Move(back), 118, Light, Charcoal, 46, 15),12)));
                nav.Height = main.Height = 646;
                var root = Box(Col(header, Space(Split(nav, main, 258, true), 0, 15)), Paper, 0, 0);
                root.Background=Brushes.Transparent;root.Height=760; root.Padding=new Thickness(28, 24, 28, 24);
                Refresh(focusId);
                historyContent=root;
                deletePrompt=Box(null,"9832294A",0,0);
                deletePrompt.Visibility=Visibility.Collapsed;
                deletePrompt.PreviewKeyDown+=CancelOnEscape;
                var surface=new Grid();
                surface.Children.Add(root);surface.Children.Add(deletePrompt);
                return surface;
            }

            void Refresh(string focus)
            {
                runs = store.List();
                Select(runs.FirstOrDefault(x => x.Id == focus) ?? runs.FirstOrDefault());
            }
            void Select(LabRun item)
            {
                current=item; tab=0; round=1; eventFilter=page=0; exported=null; dirty=false;
                var items=Col();
                int index=0;
                foreach (var run in runs)
                {
                    bool selected = run == item;
                    string fg=selected ? Light : Charcoal, muted=selected ? "DDDCE8" : Mauve;
                    var id=Label(run.Anonymous,16,fg,true); id.Width=114;
                    var card=Col(Ends(id,Txt(Status(run),13, selected ? "FFF1CE" : run.Status=="active" ? Accent : Teal,true)),
                        Txt(Plan(run)+"  ·  "+Mode(run)+"    "+Time(run.Date,"MM/dd  HH:mm"),13,muted,false,3));
                    card.Width=177;
                    var btn=Btn("",()=>Move(()=>Select(run)),0,selected?Charcoal:Stone,fg,74);
                    if(selected)btn.Background=LabHeat.Active;btn.Content=card; items.Children.Add(Space(btn,0,0,0,7));
                    if(selected) index=items.Children.Count-1;
                }
                var list=Scroll(items,560);
                list.ScrollToVerticalOffset(Math.Max(0, index - 4)*81);
                nav.Child=Col(Space(Ends(Txt("全部场次",17,Charcoal,true), Chip(runs.Length.ToString())), 3, 2, 3, 13), list);
                if(item==null)
                {
                    main.Child=Align(Col(Txt("还没有实验记录",24,Charcoal,true),
                        Txt("创建模拟或正式场次后，就能在这里查看结果。",16,Mauve,false,6)));
                    return;
                }
                var profile=store.RowsFor(item.Id,"participants").FirstOrDefault(d=>Get(d,"row_key")=="profile");
                sameMaterials=Get(profile,"material_version")==LabMaterials.MaterialVersion;
                rounds=store.RowsFor(item.Id,"rounds");
                notes=store.RowsFor(item.Id,"notes");
                Render();
            }

            void Guard(Action act)
            {
                try { act(); }
                catch(Exception e) { Message(e.Message,Accent); }
            }
            void Move(Action act)
            {
                if(!dirty) { Guard(act); return; }
                footer.Child=Ends(Txt("本轮编码还未保存，离开将丢失修改。",15,Accent,true),
                    Row(Soft("继续编辑",DefaultFoot,105,38),Space(Btn("放弃修改",()=> {
                        dirty=false; Guard(act);
                    },106,Accent,Light,38,15),8)));
            }
            void Message(string s,string color=Teal)
            {
                var msg=Txt(s,15,color,true);
                msg.ToolTip=s;
                footer.Child=Scroll(msg,49);
            }
            void DefaultFoot()
            {
                if(dirty) { Message("编码尚未保存。请点击「保存本轮」后再导出。",Accent);return; }
                if(exported!=null)
                {
                    var path=Input(exported,1024,33);
                    path.IsReadOnly=true; path.FontSize=12; path.ToolTip=exported;
                    path.GotKeyboardFocus+=(s,e)=>path.SelectAll();
                    footer.Child=Split(Col(Txt("已导出 9 份 CSV，点击路径可以复制。",13,Teal,true),path),
                        Btn("打开文件夹",()=>Guard(()=>Process.Start(new ProcessStartInfo(exported) { UseShellExecute=true })),
                            124,Charcoal,Light,39,15),124);
                    return;
                }
                if(current.Status=="active")
                    footer.Child=Ends(Txt(sameMaterials ? "可以恢复最近一次保存的进度，或导出当前已有的记录。" : "旧版材料。请用原版程序继续此场，或在此导出记录。",14,Mauve),
                        Btn("中止此场",AskAbort,116,Rose,Accent,39,15));
                else footer.Child=Col(Txt(current.Status=="finished" ? "此场已结束，原始数据已锁定。" : "此场已中止，已采集的记录仍保留。",15,Charcoal,true),
                    Txt("导出包含原始记录与历次编码，录音文件单独保留在本机。",14,Mauve,false,2));
            }
            void AskDelete()
            {
                if(current==null||dirty){Message("请先保存本轮编码。",Accent);return;}
                var target=current;
                var cancel=Soft("取消",CloseDelete,110);
                var confirm=Btn("确认删除",()=>{
                    if(current!=target||dirty||deletePrompt.Visibility!=Visibility.Visible)return;
                    CloseDelete();
                    Guard(()=>{
                        var warning=store.DeleteRun(target.Id,target.Status);
                        Refresh(null);
                        if(warning!=null){
                            if(current==null)main.Child=Align(Txt(warning,16,Accent,true));
                            else Message(warning,Accent);
                        }
                    });
                },132,"AE3047",Light);
                var title=Label(target.Anonymous+"   ·   "+Plan(target)+"   ·   "+Mode(target)+"   ·   "+Status(target),17,Charcoal,true);
                title.ToolTip=target.Anonymous;
                var block=Col(Txt("删除这场实验记录？",23,Charcoal,true),Space(title,0,18),
                    Txt(Time(target.Date,"yyyy 年 M 月 d 日   HH:mm:ss")+"  开始",15,Mauve,false,4),
                    Txt("将永久删除本场的进度、答卷、问卷、日志、编码、笔记和讲解、访谈录音。已导出的 CSV 和已有备份会保留。",16,Charcoal,false,18),
                    Txt(!target.Rehearsal&&target.Status!="aborted"?"删除后将释放正式序列，操作无法撤销。":"仅删除选中的这一场，操作无法撤销。",15,Accent,true,12),
                    Space(Ends(cancel,confirm),0,24));
                block.Width=500;
                deletePrompt.Child=Align(Box(block,Light,28,24));
                historyContent.IsEnabled=false;
                deletePrompt.Visibility=Visibility.Visible;
                cancel.Focus();
            }
            void CancelOnEscape(object sender,System.Windows.Input.KeyEventArgs e)
            {
                if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;CloseDelete();}
            }
            void CloseDelete()
            {
                deletePrompt.Visibility=Visibility.Collapsed;
                deletePrompt.Child=null;
                historyContent.IsEnabled=true;
            }
            void AskAbort()
            {
                footer.Child=Ends(Col(Txt("确定中止当前场次？",15,Accent,true),
                    Txt("记录会保留，正式序列可重新分配。中止后无法恢复。",14,Mauve)),
                    Row(Soft("取消",DefaultFoot,82,38),Space(Btn("确认中止",()=>Guard(()=> {
                        store.Abort(current.Id); Refresh(current.Id);
                    }),110,Accent,Light,38,15),8)));
            }
            void Render()
            {
                var id=Label(current.Anonymous,23,Charcoal,true); id.MaxWidth=172;
                var top=Col(Row(id,Space(Chip(Plan(current)+"  ·  "+Mode(current), Teal,Green),12),Space(Chip(Status(current)),8)),
                    Txt(Time(current.Date,"yyyy 年 M 月 d 日   HH:mm:ss")+"  开始    ·    "+(sameMaterials ? "材料 "+LabMaterials.MaterialVersion : "旧版材料"),14,Mauve,false,1));
                var actions=Row();
                actions.Children.Add(Space(Soft("本场录音",()=>Guard(()=>{
                    var folder=store.RecordingFolder(current.Id);
                    if(!System.IO.Directory.Exists(folder)||!System.IO.Directory.EnumerateFiles(folder,"*.wav").Any()){
                        Message("本场没有找到录音文件。请核对授权与事件明细。");return;
                    }
                    Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});
                }),110),0,0,10));
                if(current.Status=="active" && sameMaterials)
                    actions.Children.Add(Space(Soft("恢复进度",()=>Move(()=>resume(current.Id)),112),0,0,10));
                actions.Children.Add(Btn("导出 CSV",()=> {
                    if(dirty) {DefaultFoot();return;}
                    Guard(()=>{exported=store.Export(current.Id); DefaultFoot();});
                },112,Charcoal,Light,42,15));
                var strip=Row();
                for(int i=0;i<tabs.Length;i++)
                {
                    int index=i;
                    var b=Soft(tabs[i],()=>{ if(tab!=index) Move(()=>{tab=index; Render();}); },114,38);
                    Mark(b,tab==i);
                    strip.Children.Add(Space(b,0,0,9));
                }
                var content=tab==0 ? Results() : tab==1 ? Coding() : tab==2 ? Notes() : tab==3 ? Events() : Answers();
                var body=Box(content,Light,0,0);body.Height=382;body.VerticalAlignment=VerticalAlignment.Top;
                footer.Height=80;
                DefaultFoot();
                // The previous tree still owns footer until it is detached.
                if(footer.Parent is Panel old) old.Children.Remove(footer);
                var remove=Btn("删除此场",AskDelete,110,Rose,"A2324D",38,15);
                main.Child=Col(Ends(top,actions),Space(Ends(strip,remove),0,15,0,15),body,Space(footer,0,11));
            }

            static Grid Columns(string[] text, double[] widths, bool head=false)
            {
                var g=new Grid();
                for(int i=0;i<text.Length;i++)
                {
                    var t=Label(text[i],head?14:15,head ? Mauve : Charcoal,!head && (i==0 || i==4));
                    t.TextAlignment=i==0 ? TextAlignment.Left : TextAlignment.Center;
                    g.ColumnDefinitions.Add(new ColumnDefinition{Width=widths[i]==0 ? new GridLength(1,GridUnitType.Star) : new GridLength(widths[i])});
                    Grid.SetColumn(t,i);g.Children.Add(t);
                }
                return g;
            }
            FrameworkElement Results()
            {
                var widths=new double[]{0,51,51,51,79,79,79,62};
                var p=Col(Box(Columns(new[]{"轮次 / 课程","T1","T2","成绩","绝对误差","方向偏差","预测调整","状态"},widths,true),Stone,9,9));
                double? baseline=null;
                var intervention = new List<double>();
                for(int i=1;i<=4;i++)
                {
                    var data=Data(i);
                    var error=Number(Get(data,"abs_error"));
                    if(Code(i)[1]=='0') baseline=error;
                    else if(error.HasValue) intervention.Add(error.Value);
                    var cells=new[]{i+"    "+LabMaterials.ChineseUnits[Code(i)[0]-'A']+Code(i).Substring(1)+"    "+Title(i),Get(data,"T1"),Get(data,"T2"),Get(data,"A"),
                        Get(data,"abs_error"),Get(data,"bias"),Get(data,"adjustment"),Get(data,"status")};
                    p.Children.Add(Space(Columns(cells,widths),9,11,9,11));
                    p.Children.Add(Rule(0,0));
                }
                double? avg=intervention.Count==0 ? (double?)null : intervention.Average();
                var stats=Row();
                string[] labels={"自主学习绝对误差","干预平均误差  ·  "+intervention.Count+" 轮有效","个人改善值 D"};
                double?[] values={baseline,avg,baseline-avg};
                for(int i=0;i<3;i++)
                {
                    var card=Box(Col(Txt(labels[i],14,i==2?Teal:Mauve),Txt(Num(values[i]),23,i==2?Teal:Charcoal,true)),i==2?Green:Paper,12,12);
                    if(i==2)card.Background=LabHeat.Header;card.Width=254;
                    stats.Children.Add(Space(card,i==0?0:11));
                }
                p.Children.Add(Space(stats,0,14));
                p.Children.Add(Txt("D 为自主学习误差减去干预平均误差，正值表示预测更准。缺失不补零。",13,Mauve,false,8));
                p.Children.Add(Txt("C0 自主学习    N 无行为    I 未回应    S 跳过    D 延迟回应    R 直接回应    F 故障",13,Mauve,false,2));
                return p;
            }

            FrameworkElement Coding()
            {
                var picker=Row();
                for(int j=1;j<=4;j++)
                {
                    int target=j;
                    var b=Soft("第 "+j+" 轮   "+Code(j),()=>{if(target!=round) Move(()=>{round=target; Render();});},132,36);
                    Mark(b,j==round);picker.Children.Add(Space(b,0,0,9));
                }
                var d=Data(round);
                if(d==null) return Col(picker,Txt("这轮还没有数据，暂时无法编码。",16,Mauve,false,29));
                var revisions=store.CodesFor(current.Id).Where(a=>a[0]==round.ToString()).ToArray();
                var latest=revisions.LastOrDefault();
                string code=Code(round);
                string prompt=code[1]=='0' ? "自主学习。可记录参与者是否自发解释。" :
                    Get(d,"prompt",sameMaterials ? LabMaterials.Prompts[code[0]-'A'][code[2]-'1'] : "本轮未保存原始邀请");
                string shown=Get(d,"shown")=="1" ? "已展示" : Get(d,"shown")=="0" ? "未展示" : "展示未知";
                var info=Box(Col(Txt(Title(round)+"    ·    "+shown+"    ·    按键 "+Get(d,"talk_s")+" 秒    ·    回顾 "+Get(d,"review_s")+" 秒",14,Mauve),
                    Txt(prompt,16,Charcoal,true,3)),Paper,12,12);
                var fields=Row();
                var menu=new ComboBox[4];
                var names=new[]{"相关讲解","讲解正确性","自我修正","明确理解缺口"};
                string[] binary={"待评","是","否","无法判断","不适用"};
                for(int i=0;i<4;i++)
                {
                    var options=i==1 ? new[]{"待评","正确","部分正确","错误","无法判断","不适用"} : binary;
                    int index=latest==null?0:Math.Max(0,Array.IndexOf(options,latest[i+1]));
                    menu[i]=Menu(options,index);
                    menu[i].Width=187;
                    menu[i].SelectionChanged+=(s,e)=>Edited();
                    fields.Children.Add(Space(Col(Txt(names[i],14,Mauve,true),Space(menu[i],0,5)),i==0?0:12));
                }
                var note=Input(latest?[5]??"",4000,77);
                note.VerticalContentAlignment=VerticalAlignment.Top; note.AcceptsReturn=true;
                note.TextWrapping=TextWrapping.Wrap;note.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                note.TextChanged+=(s,e)=>Edited();
                var save=Btn("保存本轮",()=>Guard(()=> {
                    if(!dirty) {Message("编码没有变动。");return;}
                    store.CodeRound(current.Id,round,(string)menu[0].SelectedItem,(string)menu[1].SelectedItem,
                        (string)menu[2].SelectedItem,(string)menu[3].SelectedItem,note.Text);
                    dirty=false; exported=null; Render(); Message("第 "+round+" 轮的编码已保存。导出时会保留历次修改。");
                }),117,Teal,Light,39,15);
                string stamp=latest==null ? "尚未编码" : "第 "+revisions.Length+" 次编码    "+Time(latest[6]);
                return Col(picker,Space(info,0,10),Space(fields,0,9),Txt("依据获准的观察或录音填写备注。讲解有误也可以计为相关讲解。",14,Mauve,false,9),
                    Space(note,0,4),Ends(Txt(stamp,14,Mauve),save,10));
            }
            void Edited()
            {
                if(dirty) return;
                dirty=true; DefaultFoot();
            }
            FrameworkElement Notes()
            {
                var p=Col();
                if(notes.Length==0) p.Children.Add(Txt("本场还没有观察笔记。",16,Mauve));
                foreach(var d in notes)
                {
                    string r=Get(d,"round","");
                    string label=Get(d,"stage")=="interview"?"访谈":string.IsNullOrEmpty(r)||r=="0" ? "全场" : "第 "+r+" 轮";
                    var at=Number(Get(d,"at_s"));
                    if(at.HasValue) label+="    ·    "+Clock(at.Value);
                    if(Get(d,"guide_step","")!=""){
                        label="访谈 "+Get(d,"guide_step")+"  ·  "+Get(d,"guide_title");
                        if(Get(d,"guide_rounds","")!="")label+="    ·    参考轮次 "+Get(d,"guide_rounds");
                        if(at.HasValue)label+="    ·    全场 "+Clock(at.Value);
                        var sec=Number(Get(d,"audio_s",""));
                        if(Get(d,"audio_file","")!=""&&sec.HasValue)
                            label+="    ·    "+Get(d,"audio_file")+"  "+Clock(sec.Value);
                    }
                    p.Children.Add(Space(Box(Col(Txt(label,14,Teal,true),Txt(Get(d,"text"),16,Charcoal,false,4)),Paper,14,12),0,0,5,10));
                }
                return Scroll(p,377);
            }
            FrameworkElement Answers()
            {
                var answers=store.RowsFor(current.Id,"answers");
                var ratings=store.RowsFor(current.Id,"surveys");
                var overall=ratings.FirstOrDefault(d=>Get(d,"row_key")=="overall");
                var p=Col();
                if(overall!=null)
                {
                    p.Children.Add(Txt("整体体验问卷",17,Charcoal,true));
                    for(int i=0;i<LabMaterials.Survey.Length;i++)
                        p.Children.Add(Space(Split(Txt((i+1)+"    "+LabMaterials.Survey[i],15),Txt(Get(overall,"survey"+(i+1)),16,Teal,true),50),0,8));
                    p.Children.Add(Rule());
                }
                for(int i=1;i<=4;i++)
                {
                    var roundAnswers=answers.Where(d=>Get(d,"round")==i.ToString()).ToArray();
                    var brief=ratings.FirstOrDefault(d=>Get(d,"row_key")=="brief"+i);
                    if(roundAnswers.Length==0 && brief==null) continue;
                    var r=Data(i);
                    p.Children.Add(Txt("第 "+i+" 轮    "+Title(i),17,Charcoal,true));
                    p.Children.Add(Txt("概念记忆 "+Get(r,"concept")+" / 20     因果理解 "+Get(r,"causal")+" / 40     迁移应用 "+Get(r,"transfer")+
                        " / 40     用时 "+Get(r,"quiz_s")+" 秒",14,Teal,true,5));
                    if(brief!=null) p.Children.Add(Txt("简评    时机合适 "+Get(brief,"brief1")+"     打断学习 "+Get(brief,"brief2"),14,Mauve,false,4));
                    foreach(var q in roundAnswers)
                    {
                        string info="作答    "+Get(q,"answer","未作答");
                        if(current.Status=="finished" && Get(q,"correct")=="0") info+="\n答案    "+Get(q,"correct_answer");
                        var block=Col(Txt("Q"+Get(q,"item")+"    "+Get(q,"text"),15,Charcoal,true), Txt(info,14,Mauve,false,5));
                        p.Children.Add(Space(Box(Split(block,Txt(Get(q,"points")+" / "+Get(q,"max_points"),14,Teal,true),68),Paper,12,10),0,8));
                    }
                    p.Children.Add(Rule());
                }
                if(p.Children.Count==0) p.Children.Add(Txt("暂无已提交的答卷或问卷。",16,Mauve));
                return Scroll(Space(p,0,0,10),377);
            }
            FrameworkElement Events()
            {
                var data=store.EventsFor(current.Id).Where(d=>eventFilter==0 || d[0]==eventFilter.ToString()).ToArray();
                int count=Math.Max(1,(data.Length+PageSize-1)/PageSize);
                page=Math.Min(page,count-1);
                var strip=Row();
                for(int i=0;i<=4;i++)
                {
                    int j=i;
                    var b=Btn(j==0?"全部":"第 "+j+" 轮",()=>{eventFilter=j;page=0;Render();},82,Stone,Charcoal,34,14);
                    Mark(b,j==eventFilter); strip.Children.Add(Space(b,0,0,6));
                }
                var prev=Btn("上页",()=>{page--;Render();},71,Stone,Charcoal,34,14);
                var next=Btn("下页",()=>{page++;Render();},71,Stone,Charcoal,34,14);
                prev.IsEnabled=page>0; next.IsEnabled=page<count-1;
                var controls=Ends(strip,Row(Txt(data.Length+" 条",14,Mauve),Space(prev,10),Space(Txt((page+1)+" / "+count,14),10,0,10),next));
                var list=Col();
                foreach(var e in data.Skip(page*PageSize).Take(PageSize))
                {
                    var times=Col(Txt(Time(e[5],"HH:mm:ss.fff"),15,Charcoal,true),
                        Txt("第 "+e[0]+" 轮    "+Num(Number(e[1]))+" s",13,Mauve));
                    var fields=Col(Txt(e[3]+"     ·     视频 "+Num(Number(e[2]))+" s",14,Teal,true));
                    if(!string.IsNullOrEmpty(e[4])) fields.Children.Add(Txt(e[4],14,Charcoal,false,2));
                    list.Children.Add(Space(Split(times,fields,155,true),0,0,8));
                    list.Children.Add(Rule(8,8));
                }
                if(data.Length==0) list.Children.Add(Txt("没有匹配的事件。",16,Mauve));
                return Col(controls,Rule(11,11),Scroll(list,320));
            }
        }
    }
}
