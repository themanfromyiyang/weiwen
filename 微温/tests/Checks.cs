using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Diagnostics;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Web.Script.Serialization;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Checks
    {
        static int count;
        static readonly List<string> log=new List<string>();
        static void Report(string s){log.Add(s);Console.WriteLine(s);}
        static void Check(bool value,string name)
        {
            if(!value)throw new Exception("FAILED: "+name);
            count++;Report("PASS  "+name);
        }
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if(args[0]=="--growth-preview"){GrowthPreview();return 0;}
                if(args[0]=="--context"){GrowthChecks();ContextChecks();RollingChecks();return 0;}
                if(args[0]=="--cluster"){ClusterChecks();return 0;}
                if(args[0]=="--menu-film"){Render.BubbleBreathFilm(true);return 0;}
                if(args[0]=="--breath"){Render.BubbleBreathFilm();return 0;}
                if(args[0]=="--gesture"){Motion();BodyChecks();return 0;}
                if(args[0]=="--session"){SessionChecks();return 0;}
                if(args[0]=="--fusion"){FusionChecks();return 0;}
                if(args[0]=="--fusion-film"){Render.FusionFilm();return 0;}
                if(args[0]=="--icon"){Render.Icon();return 0;}
                if(args[0]=="--preview"){Render.Contact();Render.Gravity();Render.CrownReview();return 0;}
                if(args[0]=="--crown"){Render.CrownReview();CrownChecks();return 0;}
                if(args[0]=="--compareA"){CompareA(args[1]);return 0;}
                if(args[0]=="--compareHang"){CompareA(args[1],true);return 0;}
                if(args[0]=="--gaze"){GazeChecks();Render.GazeSheet();return 0;}
                if(args[0]=="--film"){Render.Film(false);return 0;}
                if(args[0]=="--stills"){Render.Film(true);return 0;}
                if(args[0]=="--filmcheck"){Render.FilmCheck();return 0;}
                if(args[0]=="--gravity"){Render.Gravity();return 0;}
                if(args[0]=="--swing"){GravityChecks();return 0;}
                if(args[0]=="--swing-sheet"){Render.GravityPreview(true);return 0;}
                if(args[0]=="--swing-film"){Render.GravityPreview(false);return 0;}
                if(args[0]=="--swing-check"){Render.FilmCheck(true,true);return 0;}
                if(args[0]=="--soft"){Render.SoftPreview();return 0;}
                if(args[0]=="--softcheck"){Render.FilmCheck(true);return 0;}
                if(args[0]=="--motion"){SoftMotionChecks();Skeleton();SuspendChecks();return 0;}
                if(args[0]=="--tips"){TendrilChecks();return 0;}
                if(args[0]=="--body"){BodyChecks();return 0;}
                if(args[0]=="--ask-film"){Render.AskFilm();return 0;}
                if(args[0]=="--body-film"){Render.BodyFilm();return 0;}
                if(args[0]=="--heat"){Render.ThermalReview();ThermalChecks();return 0;}
                if(args[0]=="--models")return ModelMenuSmoke.Run();
                if(args[0]=="--surface")return OnScreen.Run();
                if(args[0]=="--probe")
                {
                    var text=LocalOcr.ReadAsync(File.ReadAllBytes(args[1]),CancellationToken.None).GetAwaiter().GetResult();
                    Report("Concept: "+Prompts.Concept(text));
                    for(int i=0;i<4;i++) Report(Prompts.FromText(text,(Kind)i,i)?.Text??"none");
                    return 0;
                }
                if(args[0]=="--response-preview"){ResponsePreview();return 0;}
                if(args[0]=="--dialogue"){DialogueChecks();FusionChecks();return 0;}
                if(args[0]!="--test")return 2;
                GrowthChecks();ContextChecks();RollingChecks();ClusterChecks();DialogueChecks();
                CrownChecks();SoftMotionChecks();TendrilChecks();GravityChecks();GazeChecks();ThermalChecks();BodyChecks();
                Motion(); Timelines(); Skeleton(); Questions(); Audio(); PreferencesUI(); Visuals(); FogChecks(); SuspendChecks(); Modes();
                CatalogUi();CatalogTransport().GetAwaiter().GetResult();
                Network().GetAwaiter().GetResult();
                Reading().GetAwaiter().GetResult();
                VideoChecks().GetAwaiter().GetResult();
                FusionChecks();SessionChecks();
                Report(count+" assertions passed. No system microphone, external HTTP, or personal screen captures used.");
                File.WriteAllLines(@"build\checks.txt",log,new UTF8Encoding(false));
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }

        static void Motion()
        {
            var meter=new ShakeMeter();
            Rub Trace(double delta,params int[] xs)
            {
                meter.Begin(new Point(0,0),0);Rub r=Rub.Move;int i=0;
                foreach(int x in xs)r=meter.Move(new Point(x,1),++i*delta);
                return r;
            }
            Check(Trace(.025,7,16,30,86,170,390)==Rub.Move,"Fast straight move cannot wake");
            Check(Trace(.03,3,-5,2,-4,6,-3)==Rub.Move,"Mouse jitter ignored");
            Check(Trace(.13,19,34,27,9,1)==Rub.Stir,"Small shake merely stirs");
            Check(Trace(.16,55,-42,44)!=Rub.Wake,"Two ordinary reversals no longer wake");
            Check(Trace(.045,34,-34,34,-34,34,-34,34,-34)!=Rub.Wake,"Fast small shakes cannot wake");
            Check(Trace(.12,400,360,420,370,430)!=Rub.Wake,"A long drag with small corrections cannot wake");
            Check(Trace(.23,110,-90,110,-90)!=Rub.Wake,"Wide but slow shakes cannot wake");
            Check(Trace(.14,100,-80,96,-86)==Rub.Wake && meter.Ready,"Four strong alternating strokes wake on release");
            Check(Trace(.13,75,-75,75,-75,75)==Rub.Wake,"Strong swings can start from the middle");
            meter.Begin(new Point(),0);
            for(int i=1;i<=72;i++)meter.Move(new Point(108*Math.Sin(i*Math.PI/20),0),i*.008);
            Check(meter.Ready,"Dense mouse samples count full swings");
            Check(Trace(.78,55,-42,44)!=Rub.Wake,"Slow drag cannot wake");
            meter.Begin(new Point(0,0),0);meter.Move(new Point(0,-108),.14);meter.Move(new Point(0,84),.28);meter.Move(new Point(0,-92),.42);
            Check(meter.Move(new Point(0,92),.56)==Rub.Wake,"Vertical shake also supported");
        }
        static void Timelines()
        {
            var s=new Session();
            Check(s.Dozing&&!s.Live&&!s.Sharing,"Start asleep, no capture");
            s.Stir(.5);s.Advance(1);Check(s.Phase==Phase.Stirring,"Weak shake opens eyes briefly");
            s.Advance(2.6);Check(s.Phase==Phase.Sleeping,"Weak shake goes back to sleep");
            s.Begin(Mode.Local,3);Check(s.Phase==Phase.Reading && s.Sharing,"Wake goes directly to automatic observation");
            s.Begin(Mode.Demo,3);
            double t=3;
            for(int i=0;i<30;i++)s.Advance(t+=.1);
            Check(s.Heat>.45&&s.Heat<1&&!s.Sharing,"Heat ramps in offline demo");
            s.SetPause(true,t);double h=s.Heat;
            for(int i=0;i<49;i++)s.Advance(t+=.1);
            Check(s.Heat==h,"Heat paused while interrupted");
            s.SetPause(false,t);s.Hurry();Check(s.Advance(t+=.1),"One question triggered at threshold");
            Check(!s.Advance(t+=.1),"No duplicate request while thinking");
            var q=Prompts.Demo(Kind.Cause,0);
            Check(s.Present(q,s.Generation,t),"Question appears");
            s.Listen(t);s.Release(false,t+.4);
            Check(s.Phase==Phase.Asking&&s.Question==q,"Silent release leaves original question");
            s.Listen(t+1);s.Release(true,t+2);
            Check(s.Phase==Phase.Dissolving&&s.Acknowledged,"Voice acknowledgement immediately disperses bubble");
            s.Advance(t+=3.1);Check(s.Phase==Phase.Reading&&s.Question==null&&s.Heat<.25,"Cools and resets after one answer");
            Check(s.NextKind==Kind.WhatIf,"Next strategy differs");
            s.Begin(Mode.Local,t);var id=s.Generation;s.Hurry();s.Advance(t+=.1);s.Sleep(t);
            Check(!s.Present(q,id,t+1)&&!s.Sharing,"Discard stale results after stop");
            s.Begin(Mode.Cloud,t);s.Hurry();s.Advance(t+=.2);
            Check(!s.Present(q,id,t+.1),"Old request cannot enter new session");
            s.Present(q,s.Generation,t);s.Finish(t,false);
            Check(!s.Acknowledged,"Skip never recorded as reply");
        }
        static void Skeleton()
        {
            var m=new Thermal(215);
            var p=Pose.At(1,1,1);p.Look=-.86;
            m.Frame(p,0);var rig=m.Rig;
            bool hits=true;
            for(int i=0;i<4;i++)
            {
                V point=i<2?V.Blend(rig.Limbs[i].Tip,rig.Limbs[i].Middle,.58):rig.Limbs[i].Middle;
                hits &= m.Hit(point.XY)==i;
            }
            Check(hits,"All four seated limbs are individually grabbable");
            Check(m.Hit(rig.Head.XY)==-1&&m.Hit(new Point(9,8))==-2,"Head moves the pet, margins pass clicks through");
            bool sleepHit=true;
            m.Frame(Pose.At(0,.09,0),0);
            for(int k=0;k<4;k++)
            {
                int countPx=0;
                for(int y=80;y<149;y++)for(int x=28;x<141;x++) if(m.Hit(new Point(x,y))==k)countPx++;
                sleepHit &=countPx>94;
            }
            Check(sleepHit,"Resting pose leaves usable hand and foot hit areas");
            for(int i=0;i<4;i++)
            {
                rig.Reset();rig.Update(p,0);
                var tube=rig.Limbs[i];
                V rest=tube.Tip, old=tube.Middle, head=rig.Head, hip=rig.Pelvis;
                double min=1,max=1,jump=0,maxError=0;
                rig.Grab(i,rest.XY);
                for(int f=0;f<270;f++)
                {
                    double theta=f*.037;
                    var target=rest.XY+new Vector(23*Math.Sin(theta),23*Math.Cos(theta))*Smooth(f/19.0);
                    rig.Drag(target);rig.Update(p,1.0/60);
                    jump=Math.Max(jump,(tube.Middle-old).Length);old=tube.Middle;
                    maxError=Math.Max(maxError,(target-rig.Dynamics.Grip.XY).Length);
                    min=Math.Min(min,tube.Stretch);max=Math.Max(max,tube.Stretch);
                }
                Report($"INFO  tube {i} length {min:F2}..{max:F2} max jump {jump:F2} grip error {maxError:F2}");
                // The five-point A legs unfurl as they stretch. Test length change
                // over both compression and extension during the circular drag.
                Check(max-min>.04 && min>.48 && max<1.69 && jump<6 && maxError<1,"Tube "+i+" bends elastically and follows contact");
                Check((tube.Tip-rest).Length>9 && (rig.Pelvis-hip).Length>1 && (rig.Head-head).Length>.6,"Tube "+i+" transmits pull to body and head");
                rig.Release();
                for(int f=0;f<150;f++)rig.Update(p,1.0/60);
                Check((tube.Tip-rest).Length<.025 && !rig.Moving,"Tube "+i+" releases to seated pose");
            }
        }
        static void Questions()
        {
            var text="解 释 深 度 错 觉 （Illusion of Explanatory Depth）\n读的时候很熟悉，自己讲却卡住了。";
            Check(Prompts.Concept(text)=="解释深度错觉","Normalize Windows OCR CJK spacing");
            Check(Prompts.Concept("光合作用是指绿色植物利用光能合成有机物的过程。")=="光合作用","Find definition target");
            Check(Prompts.Concept("Entropy is a measure of uncertainty.")=="Entropy","Short English concept");
            Check(Prompts.FromText("密码 123456789\n验证码 1256",Kind.Cause,0)==null,"Local templates ignore sensitive fields");
            Check(Prompts.FromText("",Kind.Example,0)==null,"No invention when OCR is empty");
            Check(Prompts.FromText("如果土壤缺水，植物会枯萎。",Kind.WhatIf,0).Text.Contains("土壤缺水"),"Extract real condition from reading");
            var qs=Enumerable.Range(0,4).Select(i=>Prompts.FromText(text,(Kind)i,i)).ToArray();
            Check(qs.Select(q=>q.Text).Distinct().Count()==4&&qs.Select(q=>q.Label).Distinct().Count()==4,"Distinct strategies and friend-language questions");
            Check(qs.All(q=>q.Text.EndsWith("？") && !q.Text.Contains("请回答")),"No quiz framing");
        }
        static void Audio()
        {
            var levels=new LevelMeter();for(int f=0;f<8;f++)levels.Feed(.00049,.025);
            Check(!levels.Heard,"Silent intervals ignored");
            levels.Feed(.031,.025);for(int f=0;f<4;f++)levels.Feed(.0008,.025);
            Check(!levels.Heard,"Single simulated click ignored");
            levels.Feed(.023,.025);levels.Feed(.019,.025);levels.Feed(.021,.025);
            Check(levels.Heard&&levels.Level>0,"Brief voiced energy sufficient without content grading");
        }
        static void Invoke(Button b)=>b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        static void PreferencesUI()
        {
            Check(Preferences.Address("https://api.openai.com/v1/").AbsolutePath=="/v1/responses","Normalize base URL");
            Check(Preferences.Address("https://example.test/api/v1/responses").AbsolutePath=="/api/v1/responses","Retain full endpoint");
            bool secured=true;
            foreach(var url in new[]{"http://example.test/","file:///c:/foo","https://user:pass@example.com","https://example.test/?token=test"})
            {
                try {Preferences.Address(url);secured=false;}catch(StudyException){}
            }
            Check(secured,"Disallow insecure or credential-bearing remote URLs");
            var config=new Preferences{ApiKey="placeholder-not-a-real-secret",Source=Mode.Cloud};
            var temporary=Preferences.Decode(config.Encode());
            Check(temporary.ApiKey=="","Do not persist an unremembered credential");
            config.Remember=true;
            var encrypted=config.Encode();
            Check(!Encoding.UTF8.GetString(encrypted).Contains(config.ApiKey) && Preferences.Decode(encrypted).ApiKey==config.ApiKey,"Windows DPAPI round-trip with dummy key");
            var panel=new SettingsPanel(new Preferences());
            Check(panel.Children.OfType<DockPanel>().SelectMany(row=>row.Children.OfType<Button>())
                .Any(button=>Equals(button.Content,"退出 THERMIND")),"Settings offer a THERMIND exit action");
            Preferences received=null;
            panel.Persist=x=>received=x;
            panel.KeyBox.Password="sample-only";Invoke(panel.SaveButton);
            Check(received?.ApiKey=="sample-only" && received.Source==Mode.Cloud,"Settings accept masked manual key and select cloud");
            panel.AddressBox.Text="https://example.test/v1";
            Check(panel.KeyBox.Password.Length==0,"Changing provider never reuses existing key");
            received=null;Invoke(panel.SaveButton);
            Check(received==null&&panel.Notice.Contains("API Key"),"Missing cloud key stays in settings");
            panel.KeyBox.Password="new-dummy";panel.ModelBox.Text="my-sample-model";
            panel.TestConnection=(cfg,ct)=>Task.CompletedTask;
            Invoke(panel.TestButton);Check(panel.Notice.Contains("成功"),"Test button with fake transport");
            Invoke(panel.SaveButton);
            Check(received?.Name=="example.test"&&received?.Model=="my-sample-model","Custom model and provider captured");
            panel.Clear();
        }
    }
}
