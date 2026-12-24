using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using static WeiWen.LabUI;

namespace WeiWen {
internal sealed partial class LabApp {
    [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort Page,Usage;public uint Flags;public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    struct NativeKey {
        public uint Type,Length;
        public IntPtr Device,Param;
        public ushort Code,Flags,Reserved,VirtualKey;
        public uint Message,Extra;
    }
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices(Device[] devices,uint count,uint size);
    [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr h,uint cmd,out NativeKey buffer,ref uint bytes,uint headerSize);
    // Opt-in, foreground only. Bind F8 to the current device for this launch.
    // No device paths, typed characters or unrelated key codes are stored.
    IntPtr pad;
    bool binding,deviceOn;
    double recentKey;
    Button padButton;
    bool Listen(bool on){
        if(deviceOn==on)return true;
        var device=new Device{Page=1,Usage=6,Flags=on?0u:1u,Target=on?new WindowInteropHelper(home).Handle:IntPtr.Zero};
        if(!RegisterRawInputDevices(new[]{device},1,(uint)Marshal.SizeOf<Device>()))return false;
        deviceOn=on;return true;
    }
    void BindDevice(){
        if(binding||pad!=IntPtr.Zero){
            Listen(false);binding=false;pad=IntPtr.Zero;padButton.Content="绑定主试键盘";return;
        }
        if(!Listen(true)){padButton.Content="绑定失败";return;}
        binding=true;padButton.Content="请按 F8 绑定";
    }
    void DeviceAction(IntPtr raw){
        if(!deviceOn)return;
        uint size=(uint)Marshal.SizeOf<NativeKey>();
        if(GetRawInputData(raw,0x10000003,out var k,ref size,(uint)(8+IntPtr.Size*2))!=size||k.Type!=1||k.Device==IntPtr.Zero)return;
        if(k.VirtualKey<119||k.VirtualKey>123||(k.Flags&1)!=0||Keyboard.Modifiers!=ModifierKeys.None)return;
        if(binding&&home.IsActive&&k.VirtualKey==119){
            pad=k.Device;binding=false;padButton.Content="解除键盘绑定";Listen(false);return;
        }
        if(!Active||pad!=k.Device||Now-recentKey<.6)return;
        recentKey=Now;
        switch(k.VirtualKey){
            case 120:SendNow();break;
            case 121:if(paused)Resume();else PauseRun("主试键盘暂停");break;
            case 122:Log("观察标记");break;
            case 123:if(s.Trial)Fast();break;
        }
    }
}
}
