using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Linq;
namespace DarkWheel;
internal static class Native {
 [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y;}
 public delegate IntPtr Hook(int code,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int id,Hook cb,IntPtr mod,uint thread);
 [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr wp,IntPtr lp);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string? name);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point pt);
 [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] public static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")] public static extern int SetWindowLong(IntPtr h,int i,int value);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt,uint flags);
 public static double Scale(Point p){try{if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out uint x,out _)==0)return x/96.0;}catch{}return 1;}
 public static int Key(Trigger t)=>t switch{Trigger.RightAlt=>0xA5,Trigger.LeftAlt=>0xA4,Trigger.F8=>0x77,Trigger.F9=>0x78,Trigger.F10=>0x79,_=>0x7B};
 public static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
 public static void Media(byte vk){keybd_event(vk,0,0,UIntPtr.Zero);keybd_event(vk,0,2,UIntPtr.Zero);}
 public static bool Focus(string name){foreach(var p in Process.GetProcessesByName(name)){using(p){try{var h=p.MainWindowHandle;if(h==IntPtr.Zero)continue;ShowWindowAsync(h,9);if(SetForegroundWindow(h))return true;}catch{}}}return false;}
}
internal static class Actions {
 public static bool SafeLink(string target)=>Uri.TryCreate(target,UriKind.Absolute,out var u)&&(u.Scheme=="https"||u.Scheme=="http"||u.Scheme=="steam"||u.Scheme=="discord");
 static void Start(string target,string args="",string workingDirectory=""){var psi=new ProcessStartInfo(target,args){UseShellExecute=true};var wd=Environment.ExpandEnvironmentVariables(workingDirectory);if(Directory.Exists(wd))psi.WorkingDirectory=wd;Process.Start(psi);}
 public static void Run(Slot s,Config config,Action save,Action openSettings){
  switch(s.Kind){
   case ActionKind.None:return;
   case ActionKind.Launch:
    var p=Environment.ExpandEnvironmentVariables(s.Target.Trim());
    if(!File.Exists(p)&&!Directory.Exists(p))throw new FileNotFoundException("File or folder does not exist",p);Start(p,s.Arguments,s.WorkingDirectory);break;
   case ActionKind.Link:if(!SafeLink(s.Target))throw new InvalidOperationException("Allowed links: https, http, steam, discord");Start(s.Target);break;
   case ActionKind.Steam:if(!Native.Focus("steam"))Start("steam://open/main");break;
   case ActionKind.Discord:
    if(!Native.Focus("Discord")){var up=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord","Update.exe");if(File.Exists(up))Start(up,"--processStart Discord.exe");else Start("discord://-/channels/@me");}break;
   case ActionKind.Next:Native.Media(0xB0);break; case ActionKind.Previous:Native.Media(0xB1);break;
   case ActionKind.PlayPause:Native.Media(0xB3);break; case ActionKind.VolumeUp:Microphone.OutputVolume(config.VolumeStep);break; case ActionKind.VolumeDown:Microphone.OutputVolume(-config.VolumeStep);break; case ActionKind.OutputMute:Native.Media(0xAD);break;
   case ActionKind.MicMute:CaptureDevices.Toggle(s.Target);break;
   case ActionKind.Profile:
    var idx=config.Profiles.FindIndex(pf=>string.Equals(pf.Name,s.Target,StringComparison.OrdinalIgnoreCase));if(idx<0)throw new InvalidOperationException("Profile not found");config.Active=idx;save();break;
   case ActionKind.Settings:openSettings();break;
  }
 }
}
internal static class Microphone {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IEnum { [PreserveSig]int EnumAudioEndpoints(int flow,int mask,out IntPtr dev); [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice dev); }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevice { [PreserveSig]int Activate(ref Guid iid,int cls,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object ep); }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IVolume {
 [PreserveSig]int RegisterControlChangeNotify(IntPtr p);[PreserveSig]int UnregisterControlChangeNotify(IntPtr p);[PreserveSig]int GetChannelCount(out uint n);
 [PreserveSig]int SetMasterVolumeLevel(float v,ref Guid g);[PreserveSig]int SetMasterVolumeLevelScalar(float v,ref Guid g);[PreserveSig]int GetMasterVolumeLevel(out float v);[PreserveSig]int GetMasterVolumeLevelScalar(out float v);[PreserveSig]int SetChannelVolumeLevel(uint c,float v,ref Guid g);[PreserveSig]int SetChannelVolumeLevelScalar(uint c,float v,ref Guid g);[PreserveSig]int GetChannelVolumeLevel(uint c,out float v);[PreserveSig]int GetChannelVolumeLevelScalar(uint c,out float v);
 [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool v,ref Guid g);[PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool v);
 }
 public static void Toggle(){object? en=null,dev=null,vol=null;try{en=new Enumerator();var e=(IEnum)en;Marshal.ThrowExceptionForHR(e.GetDefaultAudioEndpoint(1,2,out IDevice d));dev=d;var id=typeof(IVolume).GUID;Marshal.ThrowExceptionForHR(d.Activate(ref id,23,IntPtr.Zero,out object o));vol=o;var v=(IVolume)o;Marshal.ThrowExceptionForHR(v.GetMute(out bool mute));var g=Guid.Empty;Marshal.ThrowExceptionForHR(v.SetMute(!mute,ref g));}finally{foreach(var o in new[]{vol,dev,en})if(o!=null&&Marshal.IsComObject(o))Marshal.FinalReleaseComObject(o);}}
 public static int OutputVolume(int delta=0){
  object? en=null,dev=null,vol=null;
  try{
   en=new Enumerator();var e=(IEnum)en;Marshal.ThrowExceptionForHR(e.GetDefaultAudioEndpoint(0,1,out IDevice d));dev=d;
   var id=typeof(IVolume).GUID;Marshal.ThrowExceptionForHR(d.Activate(ref id,23,IntPtr.Zero,out object o));vol=o;var v=(IVolume)o;
   Marshal.ThrowExceptionForHR(v.GetMasterVolumeLevelScalar(out float scalar));
   int current=Math.Clamp((int)Math.Round(scalar*100),0,100);int next=Math.Clamp(current+delta,0,100);
   if(delta!=0&&next!=current){var g=Guid.Empty;Marshal.ThrowExceptionForHR(v.SetMasterVolumeLevelScalar(next/100f,ref g));}
   return next;
  }finally{foreach(var o in new[]{vol,dev,en})if(o!=null&&Marshal.IsComObject(o))Marshal.FinalReleaseComObject(o);}
 }
}


