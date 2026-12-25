using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using static WeiWen.LabUI;

namespace WeiWen {
internal sealed partial class LabApp {
    // Only an explicitly authorised interview owns this input. A normal stop,
    // pause or shutdown closes the WAV. A later resume always creates a new take.
    Func<Voice> openInterviewInput = OpenMicrophone;
    Voice interviewInput;
    FileStream interviewFile;
    double lastFlush, lastInput;
    string interviewWarning="";
    TextBlock recordingNotice;
    Button stopRecording;
    bool AllowInterview => Active && s.Accepted && s.Record && s.InterviewConsent &&
        !s.InterviewStopped && s.Stage=="interview";
    static Voice OpenMicrophone(){
        var mic=new Voice(true);
        if(mic.Start())return mic;
        mic.Dispose();mic.TakeAudio(false);return null;
    }
    string ConsentSummary => !s.Accepted ? "等待参与者确认参加及两项录音" :
        "讲解录音 "+(s.Record?"已同意":"未授权")+"    ·    访谈录音 "+(s.InterviewStopped?"已停止":s.InterviewConsent?"已同意":"未授权");
    string InterviewStatus {
        get {
            if(!s.InterviewConsent)return "访谈未授权录音";
            if(interviewWarning!="")return interviewWarning;
            if(s.InterviewStopped)return "访谈录音已停止";
            if(interviewInput!=null)return "访谈录音中   ·   "+Clock(Now-interviewStarted);
            return paused?"访谈录音已暂停":"访谈未录音";
        }
    }
    double interviewStarted;
    void InterviewPage(){
        recordingNotice=Txt("",19,Teal,true);
        stopRecording=Soft("停止录音并退出",StopByParticipant,194);
        var controls=Col(Align(recordingNotice),Space(Align(stopRecording),0,16));
        TaskPage("交流与结束说明",Message(s.InterviewDrill?"P01 访谈试跑":"四节微课都已完成，谢谢你！",s.InterviewDrill?"正在测试访谈功能。请确认下方显示录音中后再说话。":"请和实验员聊一聊这次学习的感受。",controls));
        StartInterview();
        RefreshInterview();
    }
    void RefreshInterview(){
        if(recordingNotice==null||s.Stage!="interview")return;
        recordingNotice.Text=InterviewStatus;
        recordingNotice.Foreground=B(interviewInput!=null||interviewWarning!=""?Accent:Teal);
        stopRecording.Visibility=AllowInterview?Visibility.Visible:Visibility.Collapsed;
    }
    void StopByParticipant(){
        if(!AllowInterview||paused)return;
        s.InterviewStopped=true;
        StopInterview();
        Save();
        db.Put("participants","profile",Fields("interview_stopped_s",s.Elapsed));
        Log("参与者停止访谈录音并退出");
        Leave(false,true);
    }
    // After closing the microphone, check the files linked to this run only.
    string RecordingProblem(){
        if(!s.Accepted||!s.Record||!s.InterviewConsent||s.InterviewStopped)
            return "缺少录音同意，或参与者已退出。";
        if(interviewWarning!="")return interviewWarning+"。请检查设备后继续访谈。";
        try{
            string dir=db.RecordingFolder(s.Id);
            bool Saved(string name){
                if(string.IsNullOrEmpty(name)||Path.GetFileName(name)!=name||!name.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))return false;
                using(var f=File.OpenRead(Path.Combine(dir,name)))
                using(var h=new BinaryReader(f)){
                    if(f.Length<=44||h.ReadUInt32()!=0x46464952||h.ReadUInt32()!=f.Length-8||h.ReadUInt32()!=0x45564157)return false;
                    f.Position=36;
                    return h.ReadUInt32()==0x61746164 && h.ReadUInt32()==f.Length-44;
                }
            }
            bool found=false;
            foreach(var row in db.RowsFor(s.Id,"participants"))
                foreach(var pair in row)
                    if(pair.Key.StartsWith("interview",StringComparison.Ordinal)&&pair.Key.EndsWith("_wav",StringComparison.Ordinal)){
                        if(!Saved(pair.Value))return "访谈录音文件不完整。请检查本场录音。";
                        found=true;
                    }
            if(!found)return "未保存访谈录音。请检查设备后继续访谈。";
            foreach(var row in db.RowsFor(s.Id,"responses")){
                if(!row.TryGetValue("presses",out var n)||!int.TryParse(n,out int presses))continue;
                for(int i=1;i<=presses;i++)
                    if(!row.TryGetValue("wav_"+i,out var name)||!Saved(name))
                        return "第 "+row["row_key"]+" 轮第 "+i+" 段讲解录音缺失或不完整，请核查。";
            }
            return "";
        }catch(Exception ex) when(AudioError(ex)){return "无法读取本场录音，请检查录音文件和磁盘。";}
    }
    void StartInterview(){
        if(!AllowInterview||paused||interviewInput!=null)return;
        interviewWarning="";
        try{
            var folder=db.RecordingFolder(s.Id);
            Directory.CreateDirectory(folder);
            var mic=openInterviewInput();
            if(mic==null){InterviewFault("未能打开麦克风");return;}
            interviewInput=mic;
            for(int n=1;n<=10000;n++){
                string path=Path.Combine(folder,n==1?"interview.wav":"interview_"+n.ToString("00")+".wav");
                try{interviewFile=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read);break;}
                catch(IOException) when(File.Exists(path)&&n<10000){}
            }
            lastInput=lastFlush=interviewStarted=Now;
            FlushInterview();
        }catch(Exception ex) when(AudioError(ex)){
            StopInterview("无法创建录音文件");return;
        }
        Log("开始访谈录音",Path.GetFileName(interviewFile.Name));
        LogGuide("访谈录音起点");
    }
    static bool AudioError(Exception e)=>e is IOException||e is UnauthorizedAccessException||
        e is ArgumentException||e is NotSupportedException||e is System.Security.SecurityException;
    void InterviewFault(string why){
        interviewWarning="访谈录音异常 · "+why;
        Log("访谈录音异常",why);
        db.Put("participants","profile",Fields("interview_audio_error",why));
        RefreshInterview();
    }
    void PollInterview(){
        if(interviewInput==null)return;
        if(!AllowInterview||paused){StopInterview();return;}
        interviewInput.Poll();
        if(interviewInput.BufferedBytes>0)lastInput=Now;
        try{
            if(Now-lastFlush>=1)FlushInterview();
        }catch(Exception ex) when(AudioError(ex)){
            StopInterview("写入失败，请检查存储空间");return;
        }
        if(Now-lastInput>2.5)StopInterview("未收到麦克风数据");
    }
    // Keep an independently playable file as the interview progresses, even
    // when a later segment is interrupted. Never buffer a whole interview in RAM.
    void FlushInterview(){
        var f=interviewFile;
        f.Position=Math.Max(44,f.Length);
        interviewInput.DrainPcm(f);
        int length=checked((int)(f.Position-44));
        var header=Voice.Wave(Array.Empty<byte>(),0,interviewInput.SampleRate);
        Buffer.BlockCopy(BitConverter.GetBytes(length+36),0,header,4,4);
        Buffer.BlockCopy(BitConverter.GetBytes(length),0,header,40,4);
        f.Position=0;f.Write(header,0,44);f.Flush(true);
        lastFlush=Now;
    }
    void StopInterview(string problem=null){
        var mic=interviewInput;var file=interviewFile;
        if(mic==null){if(problem!=null)InterviewFault(problem);return;}
        string name=file==null?null:Path.GetFileName(file.Name);
        long count=0;
        try{
            mic.Dispose();
            if(file!=null){
                FlushInterview();
                count=file.Length-44;
            }
        }catch(Exception ex) when(AudioError(ex)){problem="文件可能不完整，请检查录音";}
        finally{
            interviewInput=null;interviewFile=null;
            mic.TakeAudio(false);
            try{file?.Dispose();}catch(IOException){problem="录音文件关闭失败";}
        }
        if(count>0){
            string tag=Path.GetFileNameWithoutExtension(name);
            db.Put("participants","profile",Fields(tag+"_wav",name,tag+"_seconds",count/(2.0*mic.SampleRate),tag+"_sound_detected",mic.Meter.Heard));
            Log("已保存访谈录音",name+(mic.Meter.Heard?"":" · 未检测到明显声音"));
        }else{
            if(file!=null){
                try{if(new FileInfo(file.Name).Length<=44)File.Delete(file.Name);}
                catch(Exception ex) when(AudioError(ex)){}
            }
            if(problem==null)problem="未收到音频，请检查麦克风";
        }
        if(problem!=null)InterviewFault(problem);
    }
}
}
