using System;
using System.IO;
namespace WeiWen;
internal sealed partial class Companion {
    void TestStudy(){
        using var log=new StreamWriter("study-test.txt");
        void Verify(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            log.WriteLine("PASS "+name);
        }
        simulatedAccess=false;
        Start(Mode.Local);
        Verify(state.Dozing&&!busy&&!requestedPermission,"no permission blocks capture without requests");
        Start(Mode.Demo);
        Verify(state.Live&&!state.Sharing,"offline demo available with permission denied");
        simulatedAccess=true;
        Start(Mode.Local);
        simulatedAccess=false;
        Study(Now+1);
        for(int i=0;i<60;i++)Study(Now+2+i);
        Verify(state.Dozing&&!busy&&!requestedPermission,"revocation stops session with no retry");
        simulatedAccess=true;
        Verify(Apple.TestCallbacks(),"copied block id and expired callback");
        const string text="认知负荷理论\n工作记忆容量有限，复杂的界面会让学习者无法集中注意力。";
        Start(Mode.Local);
        var t=Now;
        SwitchSource(new Apple.Source(40,101,0),t);
        for(int i=0;i<1300;i++){
            if(i%30==0)Accept(text,t+i*.1);
            Study(t+i*.1);
            if(i==590)Verify(state.Turn==0,"no early auto question");
            if(i==650)Verify(state.Turn==1,"static reading 60 seconds");
        }
        Verify(state.Live&&state.Bubbles.Count>0,"valid static content after 120 seconds");
        Start(Mode.Local);t=Now;
        SwitchSource(new Apple.Source(40,101,0),t);
        Accept(text,t);
        SwitchSource(new Apple.Source(40,102,0),t+1);
        Verify(content.Length==0&&state.Elapsed==0,"same app changed window");
        Accept(text,t+2);Study(t+12);
        Verify(state.Paused,"expired scan cannot trigger");
        Study(t+123);Verify(state.Dozing,"no valid source timeout");
        Start(Mode.Demo);Ask();Study(Now);
        var question=state.Active;
        Act(ActionId.Skip);Study(Now);
        Verify(question!=null&&state.Active==question&&entry.Pending.Length==1&&state.CanAnswer(question),"defer preserves question");
        var saved=entry;
        Start(Mode.Demo,saved);
        Verify(state.Active?.Question.Text==question.Question.Text,"restore deferred question");
        Act(ActionId.Silent);Study(Now+2);
        Verify(state.Bubbles.Count==0,"explicit completion removes question");
        Sleep();entries.Clear();sleeping=null;
    }
}
