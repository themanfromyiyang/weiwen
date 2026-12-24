using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace WeiWen
{
    internal sealed class MergeSuggestion
    {
        public int First,Second;
        public Question Question;
    }

    internal static class QuestionFusion
    {
        static readonly Regex Generic=new Regex(@"^(?:概念|条件|问题|结果|研究|例子|实验|作用|方法|理论|例题|知识点|学习|说明|课程|分析|总结|对比|变化|定义|内容|案例|解释|方法论)$");
        static readonly Regex Quoted=new Regex("「([^」]{2,16})」");
        public static string Subject(Question q,string material)
        {
            var match=Quoted.Match(q.Text);
            if(match.Success && material.Contains(match.Groups[1].Value))return match.Groups[1].Value;
            string term=Prompts.Concept(material);
            if(term=="解释深度错觉" && q.Text==Prompts.Demo(q.Kind,0).Text)return term;
            return term!=null && q.Text.Contains(term)?term:"";
        }
        public static string DemoTopic(int turn)=>(turn/4)%2==0?"解释深度错觉":"对照组";

        // For the built-in lessons we know the exact relation between the two examples.
        public static void Demo(Session state,double now)
        {
            var b=state.Active;
            bool illusion=b.Topic=="解释深度错觉";
            if(b.Question.Kind!=Kind.WhatIf)return;
            var a=state.LessonBubbles.LastOrDefault(x=>!x.Joined && x.Topic==b.Topic &&
                x.Question.Kind==Kind.Cause);
            if(a==null)return;
            var joined=illusion
                ?new Question(Kind.Cause,"我都能选对答案了，怎么一讲给你听就卡住了？")
                :new Question(Kind.WhatIf,"两盆花的温度也不同，还能用对照组看出光照的影响吗？");
            state.Propose(a,b,joined,b.Topic,now);
        }
        static bool Specific(string term)=>!string.IsNullOrWhiteSpace(term) && term.Length>=2 &&
            term.Length<=16 && !Generic.IsMatch(term) && !new Reading(term).Sensitive;
        static bool Has(string text,string term)=>text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        static Question SameTopic(Kind a,Kind b,string term)
        {
            if(a==b)return null;
            if(a>b)return SameTopic(b,a,term);
            if(term=="解释深度错觉" && a==Kind.Cause && b==Kind.WhatIf)
                return new Question(Kind.Cause,"我都能选对答案了，怎么一讲给你听就卡住了？");
            string name="「"+term+"」";
            if(a==Kind.Retell && b==Kind.Cause)return new Question(Kind.Retell,"我只记住了"+name+"这个名字，它在这一步做了什么？");
            if(a==Kind.Retell && b==Kind.WhatIf)return new Question(b,"换掉哪个条件，刚才对"+name+"的解释就不成立了呀？");
            if(a==Kind.Retell)return new Question(b,"你能用身边的一个例子，讲清楚什么是"+name+"吗？");
            if(a==Kind.Cause && b==Kind.WhatIf)return new Question(b,"要让"+name+"的结果改变，得改动其中哪一步呀？");
            if(a==Kind.Cause)return new Question(b,"我想看看"+name+"是怎么发生的，身边有这样的事吗？");
            return new Question(Kind.WhatIf,"能举个例子，讲讲换掉什么条件会改变"+name+"的结果吗？");
        }
        public static void Local(Session state,Lesson lesson,string current,double now)
        {
            if(state.Fusion!=null || state.Bubbles.Count<2 || string.IsNullOrWhiteSpace(current) ||
                new Reading(current).Sensitive)return;
            var live=state.LessonBubbles.Where(x=>!x.Joined && Specific(x.Topic) && Has(current,x.Topic)).ToArray();
            var clauses=Regex.Split(current,@"[。！？；\r\n]");
            int best=0;
            Bubble left=null,right=null;Question result=null;
            foreach(var a in live)
            foreach(var b in live)
            {
                if(a.Id>=b.Id)continue;
                bool same=string.Equals(a.Topic,b.Topic,StringComparison.OrdinalIgnoreCase);
                Question q;
                if(same)q=SameTopic(a.Question.Kind,b.Question.Kind,a.Topic);
                else
                {
                    // Two headings on one page do not imply a connection.
                    if(a.Topic.Length+b.Topic.Length>21 || Has(a.Topic,b.Topic) || Has(b.Topic,a.Topic) ||
                        !clauses.Any(s=>s.Length<=90 && Has(s,a.Topic) && Has(s,b.Topic) &&
                            Regex.IsMatch(s,@"对比|相比|区别|不同|影响|导致|关系|联系|取决于|引起|决定|依赖|相关|从而|因此|使得|作用于")))continue;
                    q=new Question(Kind.Retell,"刚才讲的「"+a.Topic+"」和「"+b.Topic+"」，是怎么联系起来的呀？");
                }
                if(q==null || lesson.Asked(q.Text))continue;
                int score=(same?8:6)+(b==state.Active?2:0)+(a.Question.Kind!=b.Question.Kind?1:0);
                if(score<=best)continue;
                best=score;left=a;right=b;result=q;
            }
            if(result!=null)state.Propose(left,right,result,left.Topic,now);
        }

        // Zero denotes the new question in this response. Other IDs belong to the
        // specific live set that was sent, never to indices that can shift in flight.
        public static string Candidates(Session state,bool asking)
        {
            var items=state.LessonBubbles.Where(b=>!b.Joined && b.Question.Source==null).ToArray();
            if(state.Fusion!=null || items.Length+(asking?1:0)<2)return "";
            return string.Join("\n",items.Select(x=>x.Id+" "+x.Question.Text));
        }
        static readonly Regex Filler=new Regex(@"为什么|怎么|什么|能不能|能用|讲讲|告诉我|刚才|例子|这个|那个|如果|一个|可以|还是|时候|换个|明明|会不会|怎样|知道|情况|条件|结果|问题|一下|解释一下|不一样|哪里|影响|试试|这样|这里|那里|没有|同学|我们|发生|背后|怎样|需要|有点|给我|不同|时候");
        internal static bool Linked(string source,string text,string exclude=null)
        {
            foreach(Match word in Regex.Matches(Filler.Replace(source," "),@"[\u4e00-\u9fff]{2,}|[a-zA-Z]{3,}"))
            {
                if(word.Value[0]<128){if(Has(text,word.Value) && (exclude==null || !Has(exclude,word.Value)))return true;continue;}
                for(int i=0;i+1<word.Length;i++)
                {
                    var token=word.Value.Substring(i,2);
                    if(!Generic.IsMatch(token) && Has(text,token) && (exclude==null || !Has(exclude,token)))return true;
                }
            }
            return false;
        }
        public static bool Cloud(Session state,Lesson lesson,StudyResult study,Bubble fresh,double now)
        {
            var m=study.Merge;
            if(!study.Learning || study.Timing=="wait" || m?.Question==null || lesson.Asked(m.Question.Text))return false;
            Bubble Find(int id)=>id==0?fresh:state.LessonBubbles.FirstOrDefault(x=>x.Id==id && x!=fresh);
            var a=Find(m.First);var b=Find(m.Second);
            if(a==null || b==null || a==b)return false;
            string context=study.Topic+" "+study.Summary,combined=m.Question.Text;
            if(Prompts.Quality(m.Question,context)==0 || !Linked(context,combined) || !Linked(a.Question.Text,combined) || !Linked(b.Question.Text,combined))return false;
            return state.Propose(a,b,m.Question,study.Topic,now);
        }
    }
}
