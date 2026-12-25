using System;
using System.IO;
using System.Linq;
using static WeiWen.LabMaterials;

namespace WeiWen {
internal sealed partial class LabApp {
    void CheckGuideData(){
        using(var store=new LabStore(Path.Combine(root,"guide"))){
            // SaveBehaviors writes the production flags into both rounds and responses.
            // A second app object keeps the current test session and its UI untouched.
            var source=new LabApp{db=store,testing=true};
            string Seed(int plan,string states="RRR",string trigger="首次主动回看"){
                var id=store.Create("Guide",plan,true);
                int eventIndex=0;
                for(int i=0;i<4;i++){
                    var round=new LabRound{Code=Plan[plan-1][i],T1=90,T2=new[]{85,75,80,70}[i]};
                    char status=round.Timing()=='0'?'C':states[eventIndex++];
                    if(status!='C'&&status!='N'){
                        round.Trigger=round.Timing()=='X'?"T1 已提交":round.Timing()=='Z'?"视频结束":trigger;
                        round.Eligible=round.SentAt=100;round.Sent=true;
                        if(status=='F')round.Fault="已发送，未检测到气泡展示";
                        else round.Shown=101;
                        round.Skipped=status=='S';
                        round.Delayed=status=='D';
                        if(status=='D'||status=='R'){
                            round.Presses=1;round.Done=true;
                            round.FirstPress=round.Delayed?123:102;round.FirstVoice=round.FirstPress+1;
                            round.LastRelease=round.FirstPress+15;
                        }
                    }
                    source.s=new LabState{Id=id,Plan=plan,N=i+1,R=round};
                    store.Put("rounds",(i+1).ToString(),Fields("round",i+1,"code",round.Code,
                        "title",Titles[round.Unit()],"timing",round.Timing(),"kind",round.Kind(),
                        "prompt",round.Invitation(),"T1",round.T1,"T2",round.T2,"A",70));
                    source.SaveBehaviors();
                }
                return id;
            }
            string Copy(LabInterviewPage page)=>string.Join("\n",page.Title,page.Context,page.Script,page.Probes);
            LabInterviewPage[] Guide(string id,int plan=1)=>LabInterviewGuide.Build(store,id,plan);
            for(int plan=1;plan<=12;plan++){
                var pages=Guide(Seed(plan),plan);
                var codes=Plan[plan-1];
                var control=Array.FindIndex(codes,c=>c[1]=='0')+1;
                string shown=string.Join(",",Enumerable.Range(1,4).Where(n=>n!=control));
                Assert(pages.Select(p=>p.Seconds).SequenceEqual(new[]{15,80,75,55,15})&&
                    pages.All(p=>!string.IsNullOrWhiteSpace(p.Title)&&!string.IsNullOrWhiteSpace(p.Script)),"guide structure P"+plan);
                Assert(string.IsNullOrEmpty(pages[0].RoundKey)&&pages[4].RoundKey==control.ToString(),"guide control P"+plan);
                Assert(pages[2].RoundKey==shown&&pages[3].RoundKey==shown,"guide shown rounds P"+plan);
                foreach(var code in codes.Where(c=>c[1]!='0'))
                    Assert(pages[2].Context.Contains(new LabRound{Code=code}.Invitation()),"guide invitation "+code);
            }

            // P01. The largest adjustment in an unseen or skipped round must not
            // outrank a smaller change in a round with a recorded button press.
            var p01=Seed(1,"RIN");
            var first=Guide(p01);
            Assert(first[1].RoundKey=="2"&&first[2].RoundKey=="2,3"&&first[3].RoundKey=="2,3","untriggered Y");
            Assert(!first.Any(p=>Copy(p).Contains(LabMaterials.Prompts[3][3])),"no invisible Y prompt");
            var skipped=Guide(Seed(1,"RIS"));
            Assert(skipped[1].RoundKey=="2"&&skipped[3].RoundKey=="2,3,4","skip versus no exposure");
            var ignored=Guide(Seed(1,"RII"));
            var delayed=Guide(Seed(1,"RID"));
            var direct=Guide(Seed(1,"RIR"));
            Assert(delayed[1].RoundKey=="4"&&direct[1].RoundKey=="4","largest adjustment among responses");
            Assert(new[]{skipped,ignored,delayed,direct}.Select(g=>g[3].Probes).Distinct().Count()==4,"timing probes follow actual response");
            var paused=Guide(Seed(1,"RIR","首次自主暂停"));
            Assert(paused[3].Probes!=direct[3].Probes,"pause versus rewind");
            var one=Guide(Seed(1,"FIN"));
            Assert(one[1].RoundKey=="3"&&one[2].RoundKey=="3"&&one[3].RoundKey=="3","single visible prompt after fault");
            var none=Guide(Seed(1,"FFN"));
            Assert(none.Skip(2).Take(2).All(p=>string.IsNullOrEmpty(p.RoundKey)&&!string.IsNullOrWhiteSpace(p.Script)),"no-exposure fallback");
            Assert(!LabMaterials.Prompts.SelectMany(ps=>ps).Any(q=>none.Any(p=>Copy(p).Contains(q))),"no prompts after faults");
            Assert(Guide(p01).Select(Copy).SequenceEqual(first.Select(Copy)),"guide respects session ID");

            // Both plans have B0. A later control still cannot be influenced by
            // previous prompts if those prompts never appeared.
            var before=Guide(Seed(3),3)[4];
            var after=Guide(Seed(4),4)[4];
            var noPrior=Guide(Seed(4,"FNR"),4)[4];
            Assert(before.Probes==noPrior.Probes&&before.Probes!=after.Probes,"control probes depend on earlier exposure");

            // The host may see the estimates, but scores and answers must not
            // affect script selection or wording before the interview ends.
            var tie=Seed(1);
            foreach(int i in Enumerable.Range(1,4))store.Put("rounds",i.ToString(),Fields("T2",90));
            var unchanged=Guide(tie);
            Assert(unchanged[1].RoundKey=="2","neutral tie break with no prediction change");
            foreach(int i in Enumerable.Range(1,4))store.Put("rounds",i.ToString(),Fields("A",10,"abs_error",80,"bias",80));
            Assert(Guide(tie).Select(Copy).SequenceEqual(unchanged.Select(Copy)),"outcomes hidden from guide");
            store.Put("rounds","3",Fields("T1",50,"T2",90));
            Assert(Guide(tie)[1].RoundKey=="3","upward adjustments also count");
            const string recorded="保存于本场的气泡原文";
            store.Put("rounds","3",Fields("prompt",recorded));
            Assert(Guide(tie)[2].Context.Contains(recorded),"use saved prompt before current defaults");
            store.Put("rounds","3",Fields("code","BX3"));
            Assert(!Guide(tie).Any(p=>Copy(p).Contains(recorded)),"mismatched row rejected");
            var empty=Guide(store.Create("Guide",1,true));
            Assert(empty.All(p=>string.IsNullOrEmpty(p.RoundKey)&&!string.IsNullOrWhiteSpace(p.Script)),"missing history safe fallback");
            Assert(!string.IsNullOrWhiteSpace(LabInterviewGuide.Debrief(true))&&
                !string.IsNullOrWhiteSpace(LabInterviewGuide.Debrief(false))&&
                LabInterviewGuide.Debrief(true)!=LabInterviewGuide.Debrief(false),"manual and automatic debrief");
        }
        Console.WriteLine("Interview / 12 plans / exposure / timing / missing triggers / neutral estimates OK");
    }
}
}
