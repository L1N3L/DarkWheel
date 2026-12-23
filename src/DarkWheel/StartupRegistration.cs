using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace DarkWheel;

// A user-controlled shortcut in the standard Windows Startup folder, never a service.
// No changes are made unless the user changes the checkbox and saves.
internal static class StartupRegistration {
 sealed record Entry(string Link,string Target);
 static string Executable=>Environment.ProcessPath??throw new InvalidOperationException("Executable path unavailable");
 static string Folder=>Environment.GetFolderPath(Environment.SpecialFolder.Startup);
 static void Release(object? obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
 internal static bool SameExecutable(string first,string second){
  if(string.IsNullOrWhiteSpace(first)||string.IsNullOrWhiteSpace(second))return false;
  try{return string.Equals(Path.GetFullPath(first),Path.GetFullPath(second),StringComparison.OrdinalIgnoreCase);}
  catch{return false;}
 }
 static List<Entry> Entries(){
  var entries=new List<Entry>();
  if(!Directory.Exists(Folder))return entries;
  var type=Type.GetTypeFromProgID("WScript.Shell")??throw new InvalidOperationException("Windows shortcut support unavailable");
  object? shell=null;
  try{
   shell=Activator.CreateInstance(type);dynamic s=shell!;
   foreach(var file in Directory.EnumerateFiles(Folder,"DarkWheel*.lnk",SearchOption.TopDirectoryOnly)){
    object? obj=null;try{obj=s.CreateShortcut(file);dynamic l=obj;string target=(string)l.TargetPath;entries.Add(new Entry(file,target));}finally{Release(obj);}
   }
  }finally{Release(shell);}
  return entries;
 }
 // Null means another version owns a shortcut or startup state cannot be verified.
 public static bool? IsEnabled(){
  try{
   var entries=Entries();
   if(entries.Any(x=>!SameExecutable(x.Target,Executable)))return null;
   return entries.Any(x=>SameExecutable(x.Target,Executable));
  }catch{return null;}
 }
 public static void Set(bool enabled){
  var entries=Entries();if(entries.Any(e=>!SameExecutable(e.Target,Executable)))throw new InvalidOperationException(Lang.T("Another DarkWheel version is registered in Startup.","В автозапуске уже другая версия DarkWheel."));
  bool exists=entries.Count>0;
  if(enabled==exists)return;
  if(!enabled){
   // Remove only named shortcuts that were verified to point at this exact exe.
   foreach(var e in entries)File.Delete(e.Link);
   return;
  }
  Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"DarkWheel.lnk");
  if(File.Exists(path))throw new IOException("Startup shortcut already exists");
  var type=Type.GetTypeFromProgID("WScript.Shell")??throw new InvalidOperationException("Windows shortcut support unavailable");
  object? shell=null,link=null;
  try{
   shell=Activator.CreateInstance(type);dynamic s=shell!;link=s.CreateShortcut(path);dynamic l=link;
   l.TargetPath=Executable;l.Arguments="";l.WorkingDirectory=Path.GetDirectoryName(Executable);l.Description="DarkWheel gesture launcher";l.IconLocation=Executable+",0";l.Save();
  }finally{Release(link);Release(shell);}
  if(IsEnabled()!=true)throw new IOException("Could not verify startup shortcut");
 }
}
