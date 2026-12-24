using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WeiWen
{
    internal sealed class StudyResult
    {
        public bool Learning;
        public string Timing="wait";
        public bool CanInterrupt(double seconds)=>Learning && Question!=null && seconds>=Session.EarliestOpportunity &&
            (Timing=="boundary" || Timing=="review" && seconds>=Session.ReviewTarget);
        public string Topic="",Summary="";
        public Question Question,Alternative;
        public string Source;
        public string Stage="",Understanding="",Gap="",Disposition="";
        public bool Structured=>Disposition.Length>0;
        public MergeSuggestion Merge;
    }

    // A request takes ownership of its own image bytes. The next segment can collect
    // frames during HTTP without sharing mutable arrays with the serializer.
    internal sealed class LessonImages : IDisposable
    {
        internal sealed class Image
        {
            public byte[] Bytes;
            public double At,Novelty;
            public int Weight;
            public void Erase()=>Array.Clear(Bytes,0,Bytes.Length);
        }
        internal readonly List<Image> Items=new List<Image>();
        public double SegmentStart=double.NegativeInfinity;
        public void ExpireBefore(double cutoff)
        {
            while(Items.Count>0 && Items[0].At<cutoff)
            {
                used-=Items[0].Weight;
                Items[0].Erase();
                Items.RemoveAt(0);
            }
        }
        public LessonImages CopyRange(double from,double end,double segmentStart)
        {
            var copy=new LessonImages{SegmentStart=segmentStart};
            foreach(var item in Items)
            {
                if(item.At<from || item.At>end)continue;
                copy.Items.Add(new Image{At=item.At,Novelty=item.Novelty,Weight=item.Weight,
                    Bytes=(byte[])item.Bytes.Clone()});
                copy.used+=item.Weight;
            }
            return copy;
        }
        const int Budget=6*1024*1024;
        int used;
        public void Add(Snapshot snapshot,double at,double novelty)
        {
            if(snapshot.Png.Length==0)return;
            var item=new Image{At=at,Bytes=(byte[])snapshot.Png.Clone(),Novelty=novelty,
                Weight=Math.Max(snapshot.Png.Length,Math.Max(98304,Math.Min(1280*720,snapshot.PixelWidth*snapshot.PixelHeight)/2))};
            Items.Add(item);
            used+=item.Weight;
            // Preserve both endpoints. When motion fills the budget, drop redundant
            // neighbors first, favoring large scene changes and temporal coverage.
            while(used>Budget && Items.Count>2)
            {
                int remove=1;
                double minimum=double.MaxValue;
                for(int i=1;i<Items.Count-1;i++)
                {
                    double value=(Items[i+1].At-Items[i-1].At)*(.1+Items[i].Novelty);
                    if(value<minimum){minimum=value;remove=i;}
                }
                used-=Items[remove].Weight;
                Items[remove].Erase();
                Items.RemoveAt(remove);
            }
        }
        public void Dispose()
        {
            foreach(var item in Items)item.Erase();
            Items.Clear();used=0;
        }
    }

    // Only approved text survives sleep. Raw frames and the OCR buffer belong to ReadingMemory.
    // A bounded prompt carries the opening, the course progression and recent details.
    internal sealed partial class Lesson
    {
        public string Understanding="",Stage="",Gap="";
        public void Observe(StudyResult r)
        {
            if(!r.Learning || !r.Structured)return;
            Stage=r.Stage;Understanding=r.Understanding;
            Gap=r.Disposition=="hold" || r.Disposition=="ready"?r.Gap:"";
        }
        public Question Choose(StudyResult r)
        {
            if(!r.Learning || r.Structured && (r.Disposition!="ready" || r.Gap.Length==0))return null;
            if(r.Source!=null)
            {
                if(LinkApplication(r,r.Question))return r.Question;
                r.Question=null;
            }
            string evidence=r.Topic+" "+r.Summary+" "+r.Gap;
            return new[]{r.Question,r.Alternative}
                .Where(q=>q!=null && !Asked(q.Text) && (!r.Structured || QuestionFusion.Linked(evidence,q.Text)))
                .Select(q=>new {Question=q,Score=Prompts.Quality(q,evidence)})
                .Where(x=>x.Score>0).OrderByDescending(x=>x.Score)
                .Select(x=>x.Question).FirstOrDefault();
        }
        readonly List<string> sections=new List<string>(),questions=new List<string>();
        public int Count=>sections.Count;
        public string Title=>topics.FirstOrDefault();
        public string[] Notes()=>sections.ToArray();
        public string[] Topics()=>topics.ToArray();
        public string[] AskedTexts()=>questions.ToArray();
        public void Load(Entry e){Clear();sections.AddRange(e.Notes);topics.AddRange(e.Topics);questions.AddRange(e.Asked.Skip(Math.Max(0,e.Asked.Length-100)));
            if(e.Growth!=null)taught.AddRange(e.Growth.Reverse().Take(20).Reverse().Select(x=>x.Copy()));
            if(taught.Count==0)foreach(var note in e.Taught??Array.Empty<string>())Teach("",note);
            if(taught.Count==0 && !string.IsNullOrWhiteSpace(e.Learned))Teach("",e.Learned);
            Understanding=e.Understanding??"";Stage=e.Stage??"";}
        public bool Asked(string question)=>questions.Contains(question);
        public void Asked(Question question)
        {
            questions.Add(question.Text);
            if(questions.Count>100)questions.RemoveAt(0);
        }
        public void Clear(){sections.Clear();questions.Clear();topics.Clear();taught.Clear();Stage=Understanding=Gap="";}
        readonly List<string> topics=new List<string>();
        public void Compact()
        {
            var brief=sections.Distinct().ToList();
            sections.Clear();
            if(brief.Count>30)
            {
                int older=brief.Count-29,samples=Math.Min(8,older);
                var overview=Enumerable.Range(0,samples).Select(i=>Excerpt(brief[i*older/samples],75));
                sections.Add(string.Join(" / ",overview));
            }
            sections.AddRange(brief.Skip(Math.Max(0,brief.Count-(brief.Count>30?29:30))).Select(x=>Excerpt(x,400)));
            if(questions.Count>100)questions.RemoveRange(0,questions.Count-100);
        }
        static HashSet<string> Terms(string text)
        {
            var terms=new HashSet<string>();
            foreach(Match m in Regex.Matches(text.ToLowerInvariant(),@"[a-z]{5,}|[一-龥]{3,}"))
            {
                var word=m.Value;
                if(word[0]<128)terms.Add(word);
                else for(int i=0;i<=word.Length-3;i++)terms.Add(word.Substring(i,3));
            }
            return terms;
        }
        public int Match(string text,string concept)
        {
            int score=0;
            foreach(var topic in topics)
            {
                if(topic.Length<3 || Regex.IsMatch(topic,@"^(?:课程|第.+[章节讲]|公开课|学习内容|课堂笔记|课件|lecture|chapter|lesson)$",RegexOptions.IgnoreCase))continue;
                if(string.Equals(concept,topic,StringComparison.OrdinalIgnoreCase))score=20;
                else if(topic.Length>=4 && text.IndexOf(topic,StringComparison.OrdinalIgnoreCase)>=0)
                    score=Math.Max(score,12);
            }
            var words=Terms(text);
            var common=Terms(string.Join(" ",sections));
            common.IntersectWith(words);
            if(common.Count>=5 && common.Count*3>=Math.Min(90,words.Count))score+=common.Count;
            return score;
        }
        public static string Stamp(double time)=>string.Format("{0:00}:{1:00}",(int)time/60,(int)time%60);
        public static string Excerpt(string text,int limit)
        {
            if(text.Length<=limit)return text;
            int part=(limit-4)/3;
            return text.Substring(0,part)+" …"+text.Substring((text.Length-part)/2,part)+" …"+text.Substring(text.Length-part);
        }
        public void Remember(double seconds,string topic,string summary,string notes)
        {
            string entry=(topic+" "+summary).Trim();
            if(string.IsNullOrEmpty(entry))entry=notes;
            if(string.IsNullOrWhiteSpace(entry))return;
            string subject=string.IsNullOrWhiteSpace(topic)?Prompts.Concept(Excerpt(notes??"",600)):topic.Trim();
            if(!string.IsNullOrEmpty(subject) && subject.Length<=48)
            {
                topics.Remove(subject);topics.Add(subject);
                if(topics.Count>8)topics.RemoveAt(0);
            }
            sections.Add(Stamp(seconds)+" "+Excerpt(entry,600));
        }
        public string Context(bool growth=true)
        {
            // Keep complete text for typical lessons. Compress older sections before
            // shortening the most recent ones, never just truncate the opening.
            int old=Math.Max(0,sections.Count-24);
            int length=old==0?600:Math.Max(40,Math.Min(600,40000/old));
            int stride=Math.Max(1,(int)Math.Ceiling(old/1000.0));
            var keep=new List<string>();
            for(int i=0;i<old;i+=stride)keep.Add(Excerpt(sections[i],length));
            keep.AddRange(sections.Skip(old));
            return string.Join("\n",keep)+
                "\n同课听懂后的复述（仅供联系，不能当作朋友原话）\n"+string.Join("\n",taught.Select(x=>growth?"["+x.Key+"] "+x.Note:x.Note))+
                "\n上一段阶段："+Stage+"；我暂时的理解："+Understanding+"；待核对的疑惑："+Gap+
                "\n已问过的问题（也包括跳过的）\n"+
                string.Join("\n",questions.Skip(Math.Max(0,questions.Count-100)));
        }
    }
}
