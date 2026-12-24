using System;
using System.Collections.Generic;
using System.Linq;

namespace WeiWen
{
    // One current interpretation per source. Earlier versions remain in the local timeline.
    internal sealed class Teaching
    {
        public int Id,Revision;
        public string Topic="",Origin="",Idea="",LastExample="";
        public string Key => Id+"."+Revision;
        public string Note => (Topic+" "+Idea).Trim();
        public Teaching Copy() => (Teaching)MemberwiseClone();
    }

    internal sealed partial class Lesson
    {
        readonly List<Teaching> taught=new List<Teaching>();
        public string[] Teachings()=>taught.Select(x=>x.Note).ToArray();
        public Teaching[] Growth()=>taught.Select(x=>x.Copy()).ToArray();
        public Teaching Teach(string topic,string reply,string origin="")
        {
            if(string.IsNullOrWhiteSpace(reply))return null;
            var item=new Teaching{Topic=Excerpt(topic??"",48),Idea=reply,Origin=origin};
            item.Id=taught.Count==0?1:taught.Max(x=>x.Id)+1;
            taught.RemoveAll(x=>x.Note==item.Note);
            taught.Add(item);
            if(taught.Count>20)taught.RemoveAt(0);
            return item;
        }
        // Rank cues from the current OCR only. Images and paraphrases still get semantic matching.
        public string Recall(string notes,IEnumerable<string> pending)
        {
            if(taught.Count==0 || string.IsNullOrWhiteSpace(notes))return "";
            var hits=taught.AsEnumerable().Reverse()
                .Where(x=>!pending.Contains(x.Key) && QuestionFusion.Linked(x.Note,notes))
                .OrderByDescending(x=>x.Revision>0).Take(3).Select(x=>x.Key).ToArray();
            return hits.Length==0?"":"\n本段文字可能关联的复述编号（须核对新情境） "+string.Join("、",hits);
        }
        public Teaching FindIdea(string key)=>taught.FirstOrDefault(x=>x.Key==key);
        public Teaching Learn(Question q,string topic,ResponseLine line)
        {
            if(line.Kind!="got")return null;
            if(q.Source==null)return Teach(topic,line.Text,q.Origin??q.Text);
            var item=FindIdea(q.Source);
            if(item==null)return null;
            if(line.Feedback=="correct")
            {
                item.Idea=line.Text;
                item.Revision++;
                line.GrowthLabel="原来要这样想";
                Understanding=line.Text;
                Gap="";
            }
            else if(line.Feedback=="confirm")line.GrowthLabel="这次我用对了";
            else return null;
            taught.Remove(item);taught.Add(item);
            return item;
        }
        bool LinkApplication(StudyResult r,Question q)
        {
            var item=FindIdea(r.Source);
            if(item==null || q==null || Asked(q.Text) || !r.Structured ||
               Prompts.Quality(q,r.Topic+" "+r.Summary)==0 ||
               !QuestionFusion.Linked(item.Idea,q.Text) ||
               !QuestionFusion.Linked(r.Topic+" "+r.Summary,q.Text,item.Note) ||
               q.Text==item.Origin || item.LastExample==r.Topic+" "+r.Summary)return false;
            q.Source=item.Key;
            q.Revised=item.Revision>0;
            return true;
        }
    }
}
