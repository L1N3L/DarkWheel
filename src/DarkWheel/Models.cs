using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
namespace DarkWheel;
public enum ActionKind { None, Launch, Link, Steam, Discord, Next, Previous, PlayPause, VolumeUp, VolumeDown, OutputMute, MicMute, Profile, Settings }
public enum IconEffect { Off, Glow, Sheen, Rainbow }
public enum Trigger { RightAlt, LeftAlt, F8, F9, F10, F12 }
public sealed class Slot {
 public string Label {get;set;}="";
 public ActionKind Kind {get;set;}
 public string Target {get;set;}="";
 public string Arguments {get;set;}="";
 public string WorkingDirectory {get;set;}="";
 public string Image {get;set;}="";
 public bool AutoImage {get;set;}
 public override string ToString()=>Label;
}
public sealed class Profile {
 public string Name {get;set;}="Default";
 public List<Slot> Slots {get;set;}=new();
 public override string ToString()=>Name;
}
public sealed class Config {
 public int Version {get;set;}=1;
 public Trigger Trigger {get;set;}=Trigger.RightAlt;
 public int Active {get;set;}
 public string Accent {get;set;}="#E7E7E7";
 public bool Gothic {get;set;}=true;
 public bool Animate {get;set;}=true;
 public bool Motion {get;set;}=true;
 public IconEffect IconEffect {get;set;}=IconEffect.Glow;
 public bool CursorCenter {get;set;}=true;
 public int Diameter {get;set;}=520;
 public int Deadzone {get;set;}=65;
 public int VolumeStep {get;set;}=5;
 public List<Profile> Profiles {get;set;}=new();
 public Profile Current => Profiles[Math.Clamp(Active,0,Profiles.Count-1)];
 public static Config Defaults()=>new(){Profiles=new(){
 new(){Name="QUICK ACCESS", Slots=new(){S("Steam",ActionKind.Steam),S("Discord",ActionKind.Discord),S("Music",ActionKind.Profile,"MUSIC"),S("Settings",ActionKind.Settings),S("Mic mute",ActionKind.MicMute),S("Play / pause",ActionKind.PlayPause)}},
 new(){Name="MUSIC", Slots=new(){S("Volume +",ActionKind.VolumeUp),S("Next track",ActionKind.Next),S("Play / pause",ActionKind.PlayPause),S("Volume −",ActionKind.VolumeDown),S("Previous",ActionKind.Previous),S("Quick access",ActionKind.Profile,"QUICK ACCESS")}}
 }};
 public static Slot S(string label,ActionKind kind=ActionKind.None,string target="")=>new(){Label=label,Kind=kind,Target=target};
 public void Normalize(){
  if(!Enum.IsDefined(Trigger))Trigger=Trigger.RightAlt;if(!Enum.IsDefined(IconEffect))IconEffect=IconEffect.Glow;
  Diameter=Math.Clamp(Diameter,340,740); Deadzone=Math.Clamp(Deadzone,25,150);if(VolumeStep!=1&&VolumeStep!=2&&VolumeStep!=5&&VolumeStep!=10)VolumeStep=5;
  if(Profiles==null || Profiles.Count==0){Profiles=Defaults().Profiles;Active=0;}
  Profiles=Profiles.Where(p=>p!=null).Take(20).ToList();
  if(Profiles.Count==0) Profiles=Defaults().Profiles;
  foreach(var p in Profiles){p.Name=Short(p.Name,40,"Profile");p.Slots=(p.Slots??new()).Where(s=>s!=null).Take(8).ToList();while(p.Slots.Count<3)p.Slots.Add(S("Empty"));
   foreach(var s in p.Slots){s.Label=Short(s.Label,30,"Empty");s.Target??="";s.Arguments??="";s.WorkingDirectory??="";s.Image??="";if(!Enum.IsDefined(s.Kind))s.Kind=ActionKind.None;}}
  Active=Math.Clamp(Active,0,Profiles.Count-1);
  try{var col=(System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(Accent);col.A=255;Accent=col.ToString();}catch{Accent="#FFE7E7E7";}
 }
 static string Short(string? s,int len,string fallback)=>string.IsNullOrWhiteSpace(s)?fallback:s.Trim()[..Math.Min(s.Trim().Length,len)];
}
public static class Storage {
 public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DarkWheel");
 public static string FilePath=>Path.Combine(Folder,"settings.json");
 public static readonly JsonSerializerOptions Json=new(){WriteIndented=true,Converters={new JsonStringEnumConverter()},IgnoreReadOnlyProperties=true};
 public static Config Load(){try{if(File.Exists(FilePath)){var x=JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath),Json)??Config.Defaults();x.Normalize();return x;}}catch{}return Config.Defaults();}
 public static Config Copy(Config c)=>JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(c,Json),Json)!;
 public static void Save(Config c){c.Normalize();Directory.CreateDirectory(Folder);var tmp=FilePath+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(c,Json));if(File.Exists(FilePath))File.Replace(tmp,FilePath,FilePath+".bak",true);else File.Move(tmp,FilePath);}
 public static string ImportImage(string path){
  var ext=Path.GetExtension(path).ToLowerInvariant();if(ext!=".png"&&ext!=".jpg"&&ext!=".jpeg"&&ext!=".gif"&&ext!=".ico"&&ext!=".bmp")throw new InvalidOperationException("PNG, JPG, GIF, ICO or BMP only");
  if(new FileInfo(path).Length>8*1024*1024)throw new InvalidOperationException("Image limit: 8 MB");
  var dir=Path.Combine(Folder,"Images");Directory.CreateDirectory(dir);var f=Path.Combine(dir,Guid.NewGuid().ToString("N")+ext);File.Copy(path,f);return f;
 }
}
public static class WheelMath {
 public static int Select(double dx,double dy,int n,double dead){if(n<1||Math.Sqrt(dx*dx+dy*dy)<dead)return -1;var a=(Math.Atan2(dy,dx)*180/Math.PI+90+360)%360;return (int)Math.Floor((a+180.0/n)/(360.0/n))%n;}
 public static (double x,double y) At(double center,double radius,double degrees){double a=(degrees-90)*Math.PI/180;return(center+radius*Math.Cos(a),center+radius*Math.Sin(a));}
}
public static class Lang {
 public static bool Ru=>CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
 public static string T(string en,string ru)=>Ru?ru:en;
}

public sealed class VolumeRamp {
 double start,next;int baseStep=1;
 public bool Repeated {get;private set;}
 public void Reset(double now,int step=1){start=now;next=now+300;Repeated=false;baseStep=Math.Clamp(step,1,10);}
 public int Tick(double now){
  if(now<next)return 0;
  double elapsed=now-start;int step=Math.Max(baseStep,elapsed>=2500?4:elapsed>=1500?3:elapsed>=750?2:1);
  double delay=elapsed>=2500?180:elapsed>=1500?200:elapsed>=750?220:300;
  next=now+Math.Max(delay,step*33.34);Repeated=true;return step;
 }
}



public sealed class ProfileSwipe {
 int armed=-1;bool returned;double expires;
 public bool Armed=>armed>=0;
 public bool Returned=>returned;
 public void Reset(){armed=-1;returned=false;expires=0;}
 public bool Observe(int idx,bool profile,double now){
  if(armed>=0&&now>expires)Reset();
  if(idx<0){if(armed>=0)returned=true;return false;}
  if(!profile){Reset();return false;}
  if(armed==idx&&returned){Reset();return true;}
  if(armed!=idx){armed=idx;returned=false;expires=now+2500;}
  return false;
 }
}
public sealed class HighlightFade {
 public double[] Values {get;private set;}=Array.Empty<double>();
 double last;
 public void Reset(int count,double now){Values=new double[count];last=now;}
 public bool Step(int selected,int count,double now){
  if(Values.Length!=count)Reset(count,now);
  double dt=Math.Clamp(now-last,0,100);last=now;bool changed=false;
  for(int i=0;i<Values.Length;i++){
   double target=i==selected?1:0;double old=Values[i];
   double value=target+(old-target)*Math.Exp(-dt/(target>old?55:155));
   if(Math.Abs(value-target)<0.008)value=target;
   if(Math.Abs(value-old)>0.0001){Values[i]=value;changed=true;}
  }return changed;
 }
}


