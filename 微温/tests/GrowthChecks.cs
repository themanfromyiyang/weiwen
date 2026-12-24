using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void GrowthPreview()
        {
            const int width=480,height=520;
            var lesson=new Lesson();
            var idea=lesson.Teach("浮力","我记住了，密度小的东西能浮起来。","为什么冰能浮起来？");
            var sheet=Render.Paint(width*3,height,1,d=>{
                for(int i=0;i<3;i++)
                {
                    var state=new Session();
                    var prefs=new Preferences{Source=Mode.Cloud,Dialogue=true};
                    var work=new Rect(0,0,width,height);
                    var art=new StageArt(state,prefs,new Point(366,455),work){AllowHint=false};
                    state.Begin(Mode.Cloud,0);state.StartQuestion(.1);
                    var q=new Question(Kind.Cause,i==2?"潜艇进水后，平均密度变大，就能往下沉了吗？":"铁的密度比水大，那铁船也应该沉下去吗？")
                        {Source=idea.Key,Revised=idea.Revision>0};
                    state.Present(q,state.Generation,.2,"浮力");
                    for(int f=5;f<155;f++)
                    {
                        if(f==67)art.Over=ActionId.Talk;
                        if(i==1 && f==102){state.Listen(4.08);state.Digest(4.08);}
                        if(i==1 && f==110)
                        {
                            var line=new ResponseLine("got","噢，要看整艘船的平均密度，船里的空气也得算进去。"){Feedback="correct"};
                            lesson.Learn(q,"铁船",line);
                            state.Respond(line,4.4);
                        }
                        art.Update(f*.04,false);
                        if(f==100 || f==111)Render.Paint(width,height,1,art.Paint);
                    }
                    d.PushTransform(new TranslateTransform(i*width,0));
                    d.PushClip(new RectangleGeometry(work));
                    d.DrawRectangle(new SolidColorBrush(i==1?Color.FromRgb(57,51,75):Color.FromRgb(44,42,62)),null,work);
                    art.Paint(d);
                    d.Pop();d.Pop();
                }
            });
            File.WriteAllBytes(Render.PreviewPrefix+"学习成长.png",Render.Png(sheet));
        }
        static void GrowthChecks()
        {
            var lesson=new Lesson();
            var original=new Question(Kind.Cause,"冰为什么能浮起来？");
            var idea=lesson.Learn(original,"浮力",new ResponseLine("got","密度小就能浮起来。"));
            var json=new JavaScriptSerializer();
            StudyResult Example(string source,string topic,string question)
            {
                var data=new {source,topic,question,summary=topic+"的浮力",kind="cause",
                    gap="密度和浮力",ask=true,disposition="ready",timing="boundary",is_learning=true};
                return OpenAiReader.Parse(json.Serialize(new {status="completed",output=new[]{new {type="message",
                    content=new[]{new {type="output_text",text=json.Serialize(data)}}}}}));
            }
            string trial="铁船的密度比水大，怎么还能浮起来？";
            Check(idea.Origin==original.Text && lesson.Recall("固体密度",new string[0]).Contains(idea.Key)
                && lesson.Recall("固体密度",new[]{idea.Key})=="","Teach and recall with provenance, skipping pending items");
            Check(lesson.Choose(Example("99.0","铁船",trial))==null &&
                lesson.Choose(Example(idea.Key,"铁船","密度小就能浮起来吗？"))==null,"Reject invented sources and mere restatements");
            var q=lesson.Choose(Example(idea.Key,"铁船",trial));
            Check(q!=null && q.Source==idea.Key && q.Label=="用你教的试试","A new example visibly references the lesson");
            var before=idea.Key;
            lesson.Learn(q,"铁船",new ResponseLine("unsure","再看看。"){Feedback="correct"});
            Check(before==idea.Key,"Uncertain feedback leaves the idea intact");
            var fix=new ResponseLine("got","要比较整个物体的平均密度和水的密度。"){Feedback="correct"};
            lesson.Learn(q,"铁船",fix);
            Check(idea.Key!=before && lesson.FindIdea(before)==null && !lesson.Context().Contains("密度小就能浮起来。")
                && lesson.Learn(q,"铁船",fix)==null,"A correction replaces the active rule and invalidates stale feedback");
            var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".bin");
            try
            {
                var journal=new Journal();
                journal.Items.Add(new Entry{Growth=lesson.Growth()});
                journal.Write(path);
                lesson.Load(Journal.Read(path).Items[0]);
            }
            finally{if(File.Exists(path))File.Delete(path);}
            var next=lesson.Choose(Example(idea.Key,"潜艇","潜艇进水后平均密度变大，就会下沉吗？"));
            Check(next!=null && next.Revised && lesson.FindIdea(next.Source).Origin==original.Text,
                "Encrypted restore retains revision and transfers to a different example");
            var yes=new ResponseLine("got","潜艇进水会增大平均密度。"){Feedback="confirm"};
            Check(lesson.Learn(next,"潜艇",yes).Idea==fix.Text && lesson.Growth().Length==1 &&
                yes.GrowthLabel!=null,"Confirmation preserves the corrected rule");
            lesson.Clear();
            Check(lesson.FindIdea(idea.Key)==null,"No cross-lesson transfer");
        }
    }
}
