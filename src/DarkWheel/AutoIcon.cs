using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
namespace DarkWheel;
// Import only a local icon from the user's selected launcher. The target is not executed.
internal static class AutoIcon {
 internal static bool IsLocalFile(string path){
  try{return Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&File.Exists(path);}catch{return false;}
 }
 public static string? TryImport(string path){
  try{
   path=Environment.ExpandEnvironmentVariables(path);
   if(!IsLocalFile(path))return null;
   if(Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase)){
    if(new FileInfo(path).Length>65536)return null;
    string? icon=File.ReadLines(path).FirstOrDefault(s=>s.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))?[9..].Trim().Trim('"');
    if(string.IsNullOrWhiteSpace(icon))return null;
    path=Environment.ExpandEnvironmentVariables(icon);
    if(!IsLocalFile(path))return null;
   }
   if(Path.GetExtension(path).Equals(".ico",StringComparison.OrdinalIgnoreCase))return Storage.ImportImage(path);
   using var ico=Icon.ExtractAssociatedIcon(path);if(ico==null)return null;
   using var image=ico.ToBitmap();var dir=Path.Combine(Storage.Folder,"Images");Directory.CreateDirectory(dir);
   var destination=Path.Combine(dir,"auto-"+Guid.NewGuid().ToString("N")+".png");image.Save(destination,ImageFormat.Png);return destination;
  }catch{return null;}
 }
}
