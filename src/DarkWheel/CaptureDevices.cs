using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace DarkWheel;

// Only active Windows capture endpoints are enumerated. No audio streams are opened.
internal sealed record CaptureChoice(string Id,string Title) {
 public override string ToString()=>Title;
}
internal static class CaptureDevices {
 public const string DefaultInput="@default-input";
 static CaptureChoice[] Defaults()=>new[]{
  new CaptureChoice("",Lang.T("Default communications microphone","Микрофон связи по умолчанию")),
  new CaptureChoice(DefaultInput,Lang.T("Default recording device","Устройство записи по умолчанию"))
 };
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IEnum {
  [PreserveSig]int EnumAudioEndpoints(int flow,uint state,out ICollection collection);
  [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ICollection {
  [PreserveSig]int GetCount(out uint count);
  [PreserveSig]int Item(uint index,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevice {
  [PreserveSig]int Activate(ref Guid iid,uint cls,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object ep);
  [PreserveSig]int OpenPropertyStore(uint mode,out IPropertyStore store);
  [PreserveSig]int GetId(out IntPtr id);
  [PreserveSig]int GetState(out uint state);
 }
 [StructLayout(LayoutKind.Sequential)] struct PropertyKey {
  public Guid Format;public uint Id;
  public PropertyKey(Guid format,uint id){Format=format;Id=id;}
 }
 // This application ships x64. PROPVARIANT is 24 bytes; VT_LPWSTR points to UTF-16 at offset 8.
 [StructLayout(LayoutKind.Explicit,Size=24)]struct PropVariant {
  [FieldOffset(0)]public ushort Type;
  [FieldOffset(8)]public IntPtr Pointer;
 }
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref PropVariant pv);
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPropertyStore {
  [PreserveSig]int GetCount(out uint count);
  [PreserveSig]int GetAt(uint index,out PropertyKey key);
  [PreserveSig]int GetValue(ref PropertyKey key,out PropVariant value);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IVolume {
  [PreserveSig]int RegisterControlChangeNotify(IntPtr p);[PreserveSig]int UnregisterControlChangeNotify(IntPtr p);[PreserveSig]int GetChannelCount(out uint n);
  [PreserveSig]int SetMasterVolumeLevel(float v,ref Guid g);[PreserveSig]int SetMasterVolumeLevelScalar(float v,ref Guid g);[PreserveSig]int GetMasterVolumeLevel(out float v);[PreserveSig]int GetMasterVolumeLevelScalar(out float v);
  [PreserveSig]int SetChannelVolumeLevel(uint c,float v,ref Guid g);[PreserveSig]int SetChannelVolumeLevelScalar(uint c,float v,ref Guid g);[PreserveSig]int GetChannelVolumeLevel(uint c,out float v);[PreserveSig]int GetChannelVolumeLevelScalar(uint c,out float v);
  [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid g);
  [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 static void HR(int hr)=>Marshal.ThrowExceptionForHR(hr);
 static void Release(object? obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
 static string Id(IDevice device){
  IntPtr p=IntPtr.Zero;try{HR(device.GetId(out p));return Marshal.PtrToStringUni(p)??"";}finally{if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);}
 }
 static string Title(IDevice d,string fallback){
  IPropertyStore? store=null;PropVariant v=default;
  try{HR(d.OpenPropertyStore(0,out store));var key=new PropertyKey(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),14);HR(store.GetValue(ref key,out v));return v.Type==31?Marshal.PtrToStringUni(v.Pointer)??fallback:fallback;}
  catch{return fallback;}finally{PropVariantClear(ref v);Release(store);}
 }
 public static List<CaptureChoice> List(string? selected=null){
  var result=new List<CaptureChoice>(Defaults());IEnum? en=null;ICollection? collection=null;
  try{en=(IEnum)new Enumerator();HR(en.EnumAudioEndpoints(1,1,out collection));HR(collection.GetCount(out uint count));for(uint i=0;i<count;i++){
   IDevice? device=null;try{HR(collection.Item(i,out device));string id=Id(device);if(id.Length>0)result.Add(new CaptureChoice(id,Title(device,Lang.T("Microphone","Микрофон")+" "+(i+1))));}catch{}finally{Release(device);}
  }}catch{}finally{Release(collection);Release(en);}
  if(!string.IsNullOrEmpty(selected)&&!result.Exists(c=>string.Equals(c.Id,selected,StringComparison.Ordinal)))result.Add(new CaptureChoice(selected,Lang.T("Selected device unavailable","Выбранное устройство недоступно")));
  return result;
 }
 // Only active capture devices can be selected. A disconnected endpoint fails closed;
 // it does not switch the mute state of another microphone.
 static IDevice Resolve(IEnum en,string? id){
  if(string.IsNullOrEmpty(id)||id==DefaultInput){HR(en.GetDefaultAudioEndpoint(1,id==DefaultInput?1:2,out var device));return device;}
  ICollection? coll=null;
  try{HR(en.EnumAudioEndpoints(1,1,out coll));HR(coll.GetCount(out uint n));for(uint i=0;i<n;i++){
   IDevice? dev=null;try{HR(coll.Item(i,out dev));if(Id(dev)==id){var found=dev;dev=null;return found;}}finally{Release(dev);}
  }}finally{Release(coll);}
  throw new InvalidOperationException(Lang.T("Selected microphone is disconnected.","Выбранный микрофон не подключён."));
 }
 static bool State(string? id,bool toggle){
  IEnum? en=null;IDevice? device=null;object? volume=null;
  try{
   en=(IEnum)new Enumerator();device=Resolve(en,id);var iid=typeof(IVolume).GUID;HR(device.Activate(ref iid,23,IntPtr.Zero,out volume));var ep=(IVolume)volume;HR(ep.GetMute(out var muted));
   if(toggle){var g=Guid.Empty;HR(ep.SetMute(!muted,ref g));HR(ep.GetMute(out muted));}return muted;
  }finally{Release(volume);Release(device);Release(en);}
 }
 public static bool GetMute(string? id)=>State(id,false);
 public static bool Toggle(string? id)=>State(id,true);
}
