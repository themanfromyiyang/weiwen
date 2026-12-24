using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal sealed class Pending
    {
        public string Text,Topic;
        public Kind Kind;
    }
    internal sealed class Entry
    {
        internal const string QuestionPrefix=Brand.Name+" 问  ";

        // Update legacy speaker labels only for display, leaving lesson text and transcripts intact.
        internal static string DisplayLine(string line)
        {
            const string question="微温问  ",reply="微温  ";
            if(line.StartsWith(question,StringComparison.Ordinal))return QuestionPrefix+line.Substring(question.Length);
            if(line.StartsWith(reply,StringComparison.Ordinal))return Brand.Name+"  "+line.Substring(reply.Length);
            return line;
        }

        public string Id=Guid.NewGuid().ToString("N"),Title="",Scope="",Learned="";
        public DateTime Updated=DateTime.Now;
        public Mode Mode;
        public bool Finished;
        public double Completed,Confirmed;
        public Kind Next;
        public int Turn;
        public Teaching[] Growth;
        public string[] Notes={},Topics={},Asked={},Taught={};
        public string Understanding="",Stage="";
        public List<string> Lines=new List<string>();
        public Pending[] Pending={};
    }
    internal sealed class Journal
    {
        public List<Entry> Items=new List<Entry>();
        public bool Transcripts;
        static JavaScriptSerializer Json()=>new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        public static Journal Read(string path)
        {
            if(!File.Exists(path))return new Journal();
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            return Json().Deserialize<Journal>(Encoding.UTF8.GetString(bytes))??throw new InvalidDataException();
        }
        public void Write(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes=Encoding.UTF8.GetBytes(Json().Serialize(this));
            File.WriteAllBytes(path+".tmp",ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
        }
    }
    internal sealed partial class Session
    {
        internal void ForgetBubbles(Entry item)
        {
            bubbles.RemoveAll(b=>b.Owner==item);
            if(!bubbles.Contains(Active))Active=bubbles.LastOrDefault();
        }
        internal void BringBack(Entry item,double now)
        {
            foreach(var p in item.Pending.Take(Capacity))
                AddBubble(new Question(p.Kind,p.Text),now,p.Topic);
            // Historical questions can be answered locally, never sent as new cloud input.
            foreach(var b in bubbles)b.Owner=item;
            lessonStart=serial;
        }
    }
    internal sealed partial class BuddyWindow
    {
        Journal journal=new Journal();
        Entry entry;
        bool manualSession,unreadable,loaded;
        static string JournalPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WeiWen","sessions.bin");
        void LoadJournal()
        {
            loaded=true;
            try{journal=Journal.Read(JournalPath);}
            catch(Exception){unreadable=true;Art.Cluster.Warning="记录读取失败，本次仅临时保留";}
        }
        void StoreJournal()
        {
            if(!loaded||Isolated||unreadable)return;
            try{journal.Write(JournalPath);Art.Cluster.Warning="";}
            catch(Exception){Art.Cluster.Warning="保存失败，请先别退出";Art.Flash(Art.Cluster.Warning,5);}
        }
        string JournalScope(Mode m)
        {
            if(m==Mode.Demo)return "Demo";
            var key=m+"|"+Config.WholeDesktop;
            if(m==Mode.Local)return key;
            using(var sha=SHA256.Create())
                return key+"|"+Config.Endpoint+"|"+Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Config.EffectiveKey??"")));
        }
        void BeginEntry(Mode mode,Entry restore,bool manual)
        {
            manualSession=manual;
            entry=restore??new Entry{Mode=mode,Scope=JournalScope(mode)};
            entry.Finished=false;
        }
        void LogQuestion(Question q)
        {
            if(entry==null)return;
            var idea=lesson.FindIdea(q.Source);
            entry.Lines.Add(idea==null?Entry.QuestionPrefix+q.Text:"试着用 #"+idea.Id+"  "+q.Text+"  ← "+idea.Idea);
        }
        void LogReply(Bubble bubble,ResponseLine line)
        {
            if(entry==null||line.Kind=="retry")return;
            if(journal.Transcripts&&!string.IsNullOrEmpty(line.Transcript))entry.Lines.Add("我说  "+line.Transcript);
            var origin=bubble.Question.Origin??bubble.Question.Text;
            entry.Lines.Add((line.RecordLabel??Brand.Name)+"  "+line.Text+
                (line.RecordLabel?.StartsWith("学到")==true?"  ← "+origin:""));
            line.Transcript=null;
        }
        void SnapshotEntry()
        {
            if(entry==null)return;
            entry.Updated=DateTime.Now;
            entry.Title=lesson.Title??State.LessonBubbles.FirstOrDefault()?.Topic??entry.Title;
            if(string.IsNullOrWhiteSpace(entry.Title))entry.Title=entry.Mode==Mode.Demo?"试一题":"共读 "+entry.Updated.ToString("HH:mm");
            entry.Completed=completed;entry.Confirmed=Math.Max(confirmed,State.Mode==Mode.Local&&confirmedHere?State.Elapsed:0);
            entry.Turn=State.Turn;entry.Next=State.NextKind;
            foreach(var bubble in State.Bubbles)if(bubble.Owner==null)bubble.Owner=entry;
            entry.Pending=State.Bubbles.Where(b=>b.Owner==entry&&(State.Phase!=Phase.Dissolving||b!=State.Active))
                .Select(b=>new Pending{Text=b.Question.Text,Kind=b.Question.Kind,Topic=b.Topic}).ToArray();
            entry.Notes=lesson.Notes();entry.Topics=lesson.Topics();entry.Asked=lesson.AskedTexts();
            entry.Learned=learned;entry.Growth=lesson.Growth();entry.Taught=lesson.Teachings();entry.Understanding=lesson.Understanding;entry.Stage=lesson.Stage;
        }
        void SaveEntry(bool finish)
        {
            if(entry==null)return;
            SnapshotEntry();
            if(entry.Notes.Length==0&&entry.Lines.Count==0&&entry.Pending.Length==0&&!journal.Items.Contains(entry))return;
            entry.Finished=finish&&!shuttingDown;
            journal.Items.Remove(entry);journal.Items.Insert(0,entry);
            StoreJournal();
        }
        void RestoreEntry(Entry e)
        {
            saved.RemoveAll(s=>s.Record==e);
            lesson.Load(e);completed=e.Completed;confirmed=e.Confirmed;learned=e.Learned;
            State.RestoreTurn(e.Turn,e.Next);State.BringBack(e,Now);
            State.ResumeAt(Now,confirmed);ResetSegment();
        }
        void RefreshJournal()
        {
            SnapshotEntry();
            var ui=Art.Cluster;
            ui.Items=journal.Items.Where(x=>x!=entry).ToList();
            if(entry!=null)ui.Items.Insert(0,entry);
            ui.Current=entry;ui.Transcripts=journal.Transcripts;
        }
        bool MenuAction(ActionId action)
        {
            var ui=Art.Cluster;
            switch(action)
            {
                case ActionId.Fresh:
                case ActionId.Continue:
                    var e=action==ActionId.Fresh?null:ui.Selected;
                    if(e!=null&&e==entry){Art.Cluster.Reverse(Now);return true;}
                    if(e!=null&&e.Mode!=Mode.Demo&&(e.Mode!=Config.Source||e.Scope!=JournalScope(Config.Source)))
                    {ui.Notice="请先恢复原共读模式、范围和接口";return true;}
                    SleepNow();State.EndStudy(Now);
                    StartStudy(e?.Mode??Config.Source,e,true);
                    Art.Flash(e==null?"一起学点新的吧":"接着上次学",2);
                    return true;
                case ActionId.Consent:
                    journal.Transcripts=!journal.Transcripts;StoreJournal();RefreshJournal();return true;
                case ActionId.ConfirmErase:
                    if(ui.Selected==null||ui.Selected==entry)return true;
                    saved.RemoveAll(s=>s.Record==ui.Selected);
                    State.ForgetBubbles(ui.Selected);journal.Items.Remove(ui.Selected);StoreJournal();RefreshJournal();
                    ui.Navigate(ActionId.History,Now);return true;
                default:return ui.Navigate(action,Now);
            }
        }
    }
}
