using System;
using System.Runtime.InteropServices;

namespace WeiWen
{
    // A local level meter, deliberately without a transcript, a file writer or a speech service.
    internal sealed class LevelMeter
    {
        public bool Heard {get;private set;}
        public double Level {get;private set;}
        double activity;
        public void Feed(double rms,double seconds)
        {
            Level=Math.Max(Level*.62,Math.Min(1,Math.Sqrt(Math.Max(0,rms-.0016)*12.8)));
            // Two or three short buffers are sufficient. A single mechanical click should not dismiss a question.
            if(rms>.0055) activity+=seconds;
            else activity=Math.Max(0,activity-seconds*.55);
            if(activity>=.065) Heard=true;
        }
    }

    internal sealed class Voice : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack=2)]
        struct Format
        {
            public ushort Tag,Channels;
            public uint SamplesPerSec,BytesPerSec;
            public ushort Align,Bits,Extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public IntPtr Data;
            public uint Size,Recorded;
            public IntPtr User;
            public uint Flags,Loops;
            public IntPtr Next,Reserved;
        }
        [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr inst,uint flags);
        [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr handle,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr handle,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr handle,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr handle);
        const int Count=7;
        static readonly int HeaderSize=Marshal.SizeOf(typeof(Header));
        readonly IntPtr[] headers=new IntPtr[Count], samples=new IntPtr[Count];
        int prepared, rate, size, index;
        IntPtr device=IntPtr.Zero;
        readonly System.IO.MemoryStream pcm;
        public Voice(bool record=false){if(record)pcm=new System.IO.MemoryStream();}
        // Optional streaming sink for long local recordings in the experiment.
        internal int SampleRate => rate;
        internal int BufferedBytes => pcm==null?0:(int)pcm.Length;
        internal void DrainPcm(System.IO.Stream output)
        {
            if(BufferedBytes==0)return;
            output.Write(pcm.GetBuffer(),0,BufferedBytes);
            Array.Clear(pcm.GetBuffer(),0,BufferedBytes);
            pcm.SetLength(0);
        }
        public byte[] TakeAudio(bool send)
        {
            if(pcm==null)return null;
            try {return send && pcm.Length>0?Wave(pcm.GetBuffer(),(int)pcm.Length,rate):null;}
            finally {Array.Clear(pcm.GetBuffer(),0,(int)pcm.Length);pcm.Dispose();}
        }
        internal static byte[] Wave(byte[] data,int count,int hz)
        {
            var bytes=new byte[44+count];
            using(var w=new System.IO.BinaryWriter(new System.IO.MemoryStream(bytes)))
            {
                w.Write(0x46464952);w.Write(count+36);w.Write(0x45564157);w.Write(0x20746d66);
                w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(hz);w.Write(hz*2);
                w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(count);w.Write(data,0,count);
            }
            return bytes;
        }
        public readonly LevelMeter Meter=new LevelMeter();
        public bool Opened=>device!=IntPtr.Zero;
        public bool Start()
        {
            if(Opened) return true;
            try
            {
                foreach(uint hz in new uint[] {16000,48000,44100})
                {
                    var f=new Format{Tag=1,Channels=1,SamplesPerSec=hz,BytesPerSec=hz*2,Align=2,Bits=16};
                    if(waveInOpen(out var dev,0xFFFFFFFF,ref f,IntPtr.Zero,IntPtr.Zero,0)==0)
                    {
                        device=dev; rate=(int)hz; break;
                    }
                }
                if(!Opened) return false;
                size=(rate/40)*2;
                for(int i=0;i<Count;i++)
                {
                    samples[i]=Marshal.AllocHGlobal(size);
                    headers[i]=Marshal.AllocHGlobal(HeaderSize);
                    var h=new Header{Data=samples[i],Size=(uint)size};
                    Marshal.StructureToPtr(h,headers[i],false);
                    if(waveInPrepareHeader(device,headers[i],HeaderSize)!=0) throw new InvalidOperationException();
                    prepared++;
                    if(waveInAddBuffer(device,headers[i],HeaderSize)!=0) throw new InvalidOperationException();
                }
                if(waveInStart(device)!=0) throw new InvalidOperationException();
                return true;
            }
            catch { Dispose(); return false; }
        }
        unsafe void Inspect(int i,int bytes)
        {
            int total=Math.Min(bytes,size)/2;
            if(total==0) return;
            if(pcm!=null)
            {
                int pos=(int)pcm.Length;
                pcm.SetLength(pos+total*2);
                Marshal.Copy(samples[i],pcm.GetBuffer(),pos,total*2);
            }
            short* input=(short*)samples[i].ToPointer();
            double energy=0, sum=0;
            for(int j=0;j<total;j++)
            {
                double sample=input[j]/32768.0; input[j]=0;
                sum+=sample; energy+=sample*sample;
            }
            double mean=sum/total;
            Meter.Feed(Math.Sqrt(Math.Max(0,energy/total-mean*mean)),total/(double)rate);
        }
        public void Poll()
        {
            if(!Opened) return;
            for(int n=0;n<Count;n++)
            {
                var h=Marshal.PtrToStructure<Header>(headers[index]);
                if((h.Flags&1)==0) break; // WHDR_DONE
                Inspect(index,(int)h.Recorded);
                if(waveInAddBuffer(device,headers[index],HeaderSize)!=0) {Dispose();break;}
                index=(index+1)%Count;
            }
        }
        public unsafe void Dispose()
        {
            if(!Opened) return;
            waveInReset(device);
            for(int j=0;j<prepared;j++)
            {
                int i=(index+j)%prepared;
                var h=Marshal.PtrToStructure<Header>(headers[i]);
                if((h.Flags&1)!=0)Inspect(i,(int)h.Recorded);
            }
            for(int i=0;i<Count;i++)
            {
                if(i<prepared)
                {
                    if(waveInUnprepareHeader(device,headers[i],HeaderSize)!=0) continue;
                }
                if(headers[i]!=IntPtr.Zero) {Marshal.FreeHGlobal(headers[i]);headers[i]=IntPtr.Zero;}
                if(samples[i]!=IntPtr.Zero)
                {
                    byte* p=(byte*)samples[i].ToPointer();
                    for(int j=0;j<size;j++) p[j]=0;
                    Marshal.FreeHGlobal(samples[i]);samples[i]=IntPtr.Zero;
                }
            }
            waveInClose(device);device=IntPtr.Zero;prepared=0;index=0;
        }
    }
}
