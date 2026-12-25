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
    bool binding,deviceOn,padLost;
    readonly System.Collections.Generic.HashSet<ushort> heldPadKeys=new System.Collections.Generic.HashSet<ushort>();
    Button padButton;
    bool Listen(bool on){
        if(!on)heldPadKeys.Clear();
        if(deviceOn==on)return true;
        var device=new Device{Page=1,Usage=6,Flags=on?0x2000u:1u,Target=on?new WindowInteropHelper(home).Handle:IntPtr.Zero};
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
    void PadRemoved(IntPtr device){
        if(device==IntPtr.Zero||device!=pad)return;
        pad=IntPtr.Zero;padLost=true;Listen(false);
        if(padButton!=null)padButton.Content="绑定主试键盘";
        if(!Active)return;
        Log("主试键盘断开","本场请使用控制台按钮，下场重新绑定");
        if(send!=null){send.Content="发送邀请";send.ToolTip="主试键盘已断开，本场请使用面板操作。";}
    }
    void DeviceAction(IntPtr raw){
        if(!deviceOn)return;
        uint size=(uint)Marshal.SizeOf<NativeKey>();
        if(GetRawInputData(raw,0x10000003,out var k,ref size,(uint)(8+IntPtr.Size*2))!=size||k.Type!=1||k.Device==IntPtr.Zero)return;
        PadKey(k,Keyboard.Modifiers);
    }
    void PadKey(NativeKey k,ModifierKeys mods){
        if(k.VirtualKey<119||k.VirtualKey>123||k.Device==IntPtr.Zero)return;
        if((k.Flags&1)!=0){
            if(k.Device==pad)heldPadKeys.Remove(k.VirtualKey);
            return;
        }
        if(mods!=ModifierKeys.None)return;
        if(binding&&home.IsActive&&k.VirtualKey==119){
            pad=k.Device;binding=false;padButton.Content="解除键盘绑定";Listen(false);return;
        }
        // Ignore a held key, not a different action performed immediately after it.
        if(!Active||pad!=k.Device||k.VirtualKey==119||!heldPadKeys.Add(k.VirtualKey))return;
        switch(k.VirtualKey){
            case 120:SendNow();break;
            case 121:if(paused)Resume();else PauseRun("主试键盘暂停");break;
            case 122:if(s.Stage=="interview")LogGuide("访谈标记");else Log("观察标记");break;
            case 123:if(s.Trial)Fast();break;
        }
    }
}
}
