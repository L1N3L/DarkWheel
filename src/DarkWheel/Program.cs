using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Forms=System.Windows.Forms;
namespace DarkWheel;
internal sealed class Program:Application {
 Config config=Config.Defaults();
 WheelView view=new();
 Window? overlay;
 Editor? editor;
 Forms.NotifyIcon? tray;
 Mutex? mutex;
 Native.Hook? callback;
 IntPtr hook;
 bool held,escHeld,visible,cancelled,polled;
 DispatcherTimer? keyPoll;
 int heldKey,selected=-1;
 Native.Point origin;
 double dpi=1;
 DispatcherTimer? timer;
 readonly Stopwatch clock=new();
 readonly VolumeRamp volumeRamp=new();
 bool volumeError;double selectedAt,revealStart,profileTransitionStart;readonly ProfileSwipe profileSwipe=new();bool awaitingCenter;readonly HighlightFade fade=new();
 string[] args=Array.Empty<string>();
 [STAThread] public static int Main(string[] a){
  if(a.Contains("--en"))System.Globalization.CultureInfo.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
  if(a.Contains("--self-test"))return SelfTest.Run();
  if(a.Contains("--audio-probe")){var rows=CaptureDevices.List().Select(x=>x.Title);File.WriteAllLines(Path.Combine(Environment.CurrentDirectory,"audio-probe.txt"),rows);return 0;}
  var p=new Program{args=a,ShutdownMode=ShutdownMode.OnExplicitShutdown};p.Run();return 0;
 }
 protected override void OnStartup(StartupEventArgs e){
  base.OnStartup(e);
  if(args.Contains("--preview")||args.Contains("--personal-preview")){bool personal=args.Contains("--personal-preview");var c=personal?Storage.Load():Config.Defaults();if(personal){int iGame=c.Profiles.FindIndex(pf=>pf.Name=="GAMES");if(iGame>=0)c.Active=iGame;}var w=new WheelView{Config=c,Selected=1};w.Cache();var i=Array.IndexOf(args,personal?"--personal-preview":"--preview");var target=i+1<args.Length?args[i+1]:Path.Combine(Environment.CurrentDirectory,"wheel.png");w.RenderPng(target);Shutdown();return;}
  if(args.Contains("--editor-preview")){var ix=Array.IndexOf(args,"--editor-preview");var target=ix+1<args.Length?args[ix+1]:"editor.png";var ed=new Editor(Config.Defaults(),_=>{});ed.Show();ed.Dispatcher.InvokeAsync(()=>{ed.UpdateLayout();var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ed.ActualWidth,(int)ed.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);bmp.Render(ed);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using(var f=File.Create(target))png.Save(f);ed.Close();Shutdown();},DispatcherPriority.ContextIdle);return;}
  mutex=new Mutex(true,"Local\\DarkWheel-Community-1",out bool created);
  if(!created){MessageBox.Show(Lang.T("DarkWheel is already running. Use its tray icon.","DarkWheel уже запущен. Открой значок в трее."),"DarkWheel");Shutdown();return;}
  bool first=!File.Exists(Storage.FilePath);config=Storage.Load();
  view.Config=config;view.Cache();
  tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application,Text="DarkWheel",Visible=true};
  var menu=new Forms.ContextMenuStrip();
  menu.Items.Add(Lang.T("Settings","Настройки"),null,(_,_)=>Dispatcher.BeginInvoke(OpenSettings));
  var profileMenu=new Forms.ToolStripMenuItem(Lang.T("Profiles","Профили"));menu.Items.Add(profileMenu);
  menu.Opening+=(_,_)=>{profileMenu.DropDownItems.Clear();for(int i=0;i<config.Profiles.Count;i++){int index=i;var item=new Forms.ToolStripMenuItem(config.Profiles[i].Name){Checked=i==config.Active};item.Click+=(_,_)=>Dispatcher.BeginInvoke(()=>{Cancel();config.Active=index;Save();view.InvalidateVisual();});profileMenu.DropDownItems.Add(item);}};
  menu.Items.Add(Lang.T("Exit","Выход"),null,(_,_)=>Dispatcher.BeginInvoke(Shutdown));tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.BeginInvoke(OpenSettings);
  callback=Keyboard;hook=Native.SetWindowsHookEx(13,callback,Native.GetModuleHandle(null),0);
  Trace("Hook "+(hook==IntPtr.Zero?"unavailable":"registered"));
  timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};timer.Tick+=(_,_)=>Update();
  keyPoll=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(45)};keyPoll.Tick+=(_,_)=>Poll();keyPoll.Start();
  if(first||args.Contains("--settings"))OpenSettings();
 }
 void Trace(string message){if(!args.Contains("--diagnose"))return;try{Directory.CreateDirectory(Storage.Folder);File.AppendAllText(Path.Combine(Storage.Folder,"diagnostic.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+message+Environment.NewLine);}catch{}}
 bool CanActivate()=>editor?.IsActive!=true&&!Native.Down(0x10)&&!Native.Down(0x5B)&&!Native.Down(0x5C)&&(config.Trigger==Trigger.RightAlt||!Native.Down(0x11));
 void BeginGesture(int key,bool fallback){
  held=true;heldKey=key;cancelled=false;polled=fallback;Native.GetCursorPos(out origin);Trace(fallback?"Polling activation":"Hook activation");ShowWheel();
 }
 void Poll(){
  int key=Native.Key(config.Trigger);
  if(polled){if(Native.Down(0x1B)){cancelled=true;Cancel();}if(held&&!Native.Down(heldKey)){held=false;polled=false;Finish();}return;}
  if(!held&&Native.Down(key)&&CanActivate())BeginGesture(key,true);
 }
 IntPtr Keyboard(int code,IntPtr wp,IntPtr lp){
  if(code<0)return Native.CallNextHookEx(hook,code,wp,lp);
  int vk=Marshal.ReadInt32(lp), flags=Marshal.ReadInt32(lp,8);long msg=wp.ToInt64();
  if(vk==0x12)vk=(flags&1)!=0?0xA5:0xA4;
  bool down=msg==0x100||msg==0x104, up=msg==0x101||msg==0x105;
  int key=Native.Key(config.Trigger);
  if(held&&vk==heldKey){if(up){held=false;polled=false;Dispatcher.BeginInvoke(()=>{Trace("Trigger released");Finish();});}return new IntPtr(1);}
  if(escHeld&&vk==0x1B){if(up)escHeld=false;return new IntPtr(1);}
  if(held&&vk==0x1B&&down){escHeld=true;cancelled=true;Dispatcher.BeginInvoke(Cancel);return new IntPtr(1);}
  if(held&&down&&vk!=heldKey&&vk!=0x11&&vk!=0xA2&&vk!=0xA3){cancelled=true;Dispatcher.BeginInvoke(Cancel);}
  if(vk==key&&down&&!held&&CanActivate()){
   held=true;heldKey=vk;cancelled=false;polled=false;Native.GetCursorPos(out origin);
   Dispatcher.BeginInvoke(()=>{Trace("Hook activation");ShowWheel();});return new IntPtr(1);
  }
  if(vk==key&&down&&args.Contains("--diagnose"))Dispatcher.BeginInvoke(()=>Trace("Trigger seen, activation unavailable"));
  return Native.CallNextHookEx(hook,code,wp,lp);
 }
 void ShowWheel(){
  if(cancelled||visible)return;
  selected=-1;visible=true;Native.GetCursorPos(out var p);dpi=Native.Scale(origin);
  var screen=Forms.Screen.FromPoint(new System.Drawing.Point(origin.X,origin.Y)).WorkingArea;
  var size=Math.Min(config.Diameter,Math.Min(screen.Width,screen.Height)/dpi-10);int pixels=(int)Math.Round(size*dpi);
  int x=config.CursorCenter?Math.Clamp(origin.X-pixels/2,screen.Left,screen.Right-pixels):screen.Left+(screen.Width-pixels)/2;
  int y=config.CursorCenter?Math.Clamp(origin.Y-pixels/2,screen.Top,screen.Bottom-pixels):screen.Top+(screen.Height-pixels)/2;
  // Selection is always relative to the cursor position at key-down.
  view.Config=config;view.TransitionSnapshot=null;view.TransitionProgress=1;view.LiveMotion=true;fade.Reset(config.Current.Slots.Count,0);view.Highlights=fade.Values;view.Selected=-1;view.VolumeText=null;view.Milliseconds=0;view.PreviousSelected=-1;view.Reveal=config.Motion?0:1;view.SelectionProgress=1;selectedAt=0;revealStart=0;profileSwipe.Reset();awaitingCenter=false;view.CenterHint=null;volumeRamp.Reset(0,config.VolumeStep);volumeError=false;
  if(overlay==null){overlay=new Window{Title="DarkWheel Overlay",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,WindowStartupLocation=WindowStartupLocation.Manual,Content=view};overlay.SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(overlay).Handle;Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x08000000|0x80|0x20);};}
  overlay.Width=size;overlay.Height=size;var hwnd=new WindowInteropHelper(overlay).EnsureHandle();Native.SetWindowPos(hwnd,new IntPtr(-1),x,y,pixels,pixels,0x10);overlay.Show();Native.SetWindowPos(hwnd,new IntPtr(-1),x,y,pixels,pixels,0x10);Trace("Overlay shown");clock.Restart();view.InvalidateVisual();timer!.Start();
 }
 static bool IsVolume(ActionKind k)=>k==ActionKind.VolumeUp||k==ActionKind.VolumeDown;
 void Update(bool allowRepeat=true){
  if(!visible)return;
  Native.GetCursorPos(out var p);
  int idx=WheelMath.Select((p.X-origin.X)/dpi,(p.Y-origin.Y)/dpi,config.Current.Slots.Count,config.Deadzone);
  double now=clock.Elapsed.TotalMilliseconds;
  bool dirty=false;
  if(awaitingCenter){if(idx<0){awaitingCenter=false;view.CenterHint=null;profileSwipe.Reset();dirty=true;}else{idx=-1;}}
  if(idx!=selected){
   bool profile=idx>=0&&config.Current.Slots[idx].Kind==ActionKind.Profile;
   if(allowRepeat&&held&&!awaitingCenter&&profileSwipe.Observe(idx,profile,now)){
    var slot=config.Current.Slots[idx];int next=config.Profiles.FindIndex(pf=>string.Equals(pf.Name,slot.Target,StringComparison.OrdinalIgnoreCase));
    if(next>=0){view.TransitionSnapshot=config.Motion?view.CaptureFrame():null;view.TransitionProgress=view.TransitionSnapshot==null?1:0;profileTransitionStart=now;config.Active=next;Save();fade.Reset(config.Current.Slots.Count,now);view.Highlights=fade.Values;selected=-1;awaitingCenter=true;view.Selected=-1;view.PreviousSelected=-1;view.SelectionProgress=1;view.Reveal=config.Motion?0:1;revealStart=now;view.VolumeText=null;view.CenterHint=Lang.T("Return to center","Вернись в центр");volumeRamp.Reset(now,config.VolumeStep);view.InvalidateVisual();return;}
   }
   if(!awaitingCenter)view.CenterHint=profile&&profileSwipe.Armed?Lang.T("Center, then repeat","В центр и снова"):idx<0&&profileSwipe.Returned?Lang.T("Repeat swipe","Повтори свайп"):null;
   view.PreviousSelected=selected;selected=idx;view.Selected=idx;view.SelectionProgress=config.Motion?0:1;selectedAt=now;volumeRamp.Reset(now,config.VolumeStep);volumeError=false;view.VolumeText=null;dirty=true;
   if(idx>=0&&IsVolume(config.Current.Slots[idx].Kind)){try{view.VolumeText=Lang.T("Volume ","Громкость ")+Microphone.OutputVolume()+"%";}catch{volumeError=true;}}
   if(idx>=0&&config.Current.Slots[idx].Kind==ActionKind.MicMute){try{view.CenterHint=CaptureDevices.GetMute(config.Current.Slots[idx].Target)?Lang.T("Mic muted · release","Микр. выкл. · отпусти"):Lang.T("Mic on · release","Микр. вкл. · отпусти");}catch{view.CenterHint=Lang.T("Mic unavailable","Микрофон недоступен");}}
  }
  if(allowRepeat&&held&&idx>=0&&!volumeError&&IsVolume(config.Current.Slots[idx].Kind)){
   var step=volumeRamp.Tick(now);if(step>0){try{int value=Microphone.OutputVolume(config.Current.Slots[idx].Kind==ActionKind.VolumeUp?step:-step);view.VolumeText=Lang.T("Volume ","Громкость ")+value+"%";dirty=true;}catch(Exception ex){volumeError=true;tray?.ShowBalloonTip(2000,"DarkWheel",ex.Message,Forms.ToolTipIcon.Warning);}}
  }
  if(config.Motion){double duration=view.TransitionSnapshot!=null?320:170;double reveal=Math.Clamp((now-revealStart)/duration,0,1);reveal=1-Math.Pow(1-reveal,3);double transition=Math.Clamp((now-selectedAt)/105,0,1);transition=1-Math.Pow(1-transition,2);if(view.Reveal!=reveal||view.SelectionProgress!=transition){view.Reveal=reveal;view.SelectionProgress=transition;dirty=true;}}
  if(view.TransitionSnapshot!=null){double pTransition=Math.Clamp((now-profileTransitionStart)/320,0,1);view.TransitionProgress=pTransition*pTransition*(3-2*pTransition);if(pTransition>=1)view.TransitionSnapshot=null;dirty=true;}
  if(config.Motion){if(fade.Step(selected,config.Current.Slots.Count,now))dirty=true;view.Highlights=fade.Values;if(now-view.Milliseconds>=33)dirty=true;}else view.Highlights=null;
  if(config.IconEffect!=IconEffect.Off&&now-view.Milliseconds>=33)dirty=true;
  bool anim=config.Animate&&config.Current.Slots.Any(s=>view.Arts.TryGetValue(s.Image,out var a)&&a.Frames.Length>1);
  if(dirty||anim){view.Milliseconds=now;view.InvalidateVisual();}
 }
 void Finish(){
  if(!visible||cancelled){Cancel();return;}
  Update(false);
  var s=!awaitingCenter&&selected>=0?config.Current.Slots[selected]:null;
  bool repeated=s!=null&&IsVolume(s.Kind)&&volumeRamp.Repeated;
  Cancel();
  if(s!=null&&!repeated){try{Actions.Run(s,config,Save,OpenSettings);}catch(Exception ex){tray?.ShowBalloonTip(2500,"DarkWheel",ex.Message,Forms.ToolTipIcon.Warning);}}
 }
 void Cancel(){visible=false;timer?.Stop();overlay?.Hide();selected=-1;view.LiveMotion=false;view.TransitionSnapshot=null;view.TransitionProgress=1;view.Highlights=null;view.VolumeText=null;view.CenterHint=null;awaitingCenter=false;profileSwipe.Reset();}
 void Save(){try{Storage.Save(config);}catch(Exception ex){tray?.ShowBalloonTip(2500,"DarkWheel",ex.Message,Forms.ToolTipIcon.Warning);}}
 void OpenSettings(){Cancel();if(editor!=null){editor.Activate();return;}editor=new Editor(Storage.Copy(config),c=>{
  bool? requested=editor?.StartupChoice;config=c;view.Config=c;view.Cache();Save();
  if(requested.HasValue){try{if(StartupRegistration.IsEnabled()!=requested.Value)StartupRegistration.Set(requested.Value);}catch(Exception ex){tray?.ShowBalloonTip(2500,"DarkWheel",ex.Message,Forms.ToolTipIcon.Warning);}}
 },true);editor.Closed+=(_,_)=>editor=null;editor.Show();editor.Activate();}
 protected override void OnExit(ExitEventArgs e){keyPoll?.Stop();timer?.Stop();if(hook!=IntPtr.Zero)Native.UnhookWindowsHookEx(hook);tray?.Dispose();mutex?.Dispose();base.OnExit(e);}
}
internal static class SelfTest {
 public static int Run(){try{
  int checks=0;void Check(bool ok){if(!ok)throw new Exception("Test "+(checks+1));checks++;}
  for(int n=3;n<=8;n++){for(int i=0;i<n;i++){var pt=WheelMath.At(0,100,i*360.0/n);Check(WheelMath.Select(pt.x,pt.y,n,20)==i);}Check(WheelMath.Select(1,1,n,20)==-1);}
  var c=Config.Defaults();Check(c.Profiles.Count==2);Check(c.Current.Slots.Count==6);Check(Storage.Copy(c).Current.Name==c.Current.Name);
  c.Diameter=999;c.Deadzone=-10;c.Active=90;c.Normalize();Check(c.Diameter==740);Check(c.Deadzone==25);Check(c.Active==1);
  Check(Actions.SafeLink("steam://open/main"));Check(Actions.SafeLink("https://example.com"));Check(!Actions.SafeLink("file:///C:/x"));Check(!Actions.SafeLink("cmd://foo"));
  var ramp=new VolumeRamp();ramp.Reset(0);Check(ramp.Tick(0)==0);Check(ramp.Tick(299)==0);Check(ramp.Tick(300)==1);Check(ramp.Tick(599)==0);Check(ramp.Tick(600)==1);Check(ramp.Tick(900)==2);Check(ramp.Tick(1120)==2);Check(ramp.Tick(1340)==2);Check(ramp.Tick(1560)==3);Check(ramp.Tick(1760)==3);Check(ramp.Tick(2500)==4);Check(ramp.Tick(2680)==4);Check(ramp.Repeated);ramp.Reset(9000);Check(!ramp.Repeated&&ramp.Tick(9299)==0);ramp.Reset(0,5);Check(ramp.Tick(300)==5);Check(ramp.Tick(600)==5);ramp.Reset(0,10);Check(ramp.Tick(300)==10);Check(ramp.Tick(600)==0);Check(ramp.Tick(650)==10);var swipe=new ProfileSwipe();Check(!swipe.Observe(2,true,0));Check(swipe.Armed&&!swipe.Returned);Check(!swipe.Observe(-1,false,200)&&swipe.Returned);Check(swipe.Observe(2,true,500));Check(!swipe.Armed);Check(!swipe.Observe(1,true,600));Check(!swipe.Observe(-1,false,700));Check(!swipe.Observe(1,true,4000));swipe.Reset();Check(!swipe.Observe(1,true,5000));Check(!swipe.Observe(3,false,5100));Check(!swipe.Observe(-1,false,5200));Check(!swipe.Observe(1,true,5300));var fade=new HighlightFade();fade.Reset(3,0);Check(fade.Step(0,3,100));double peak=fade.Values[0];Check(peak>0.8&&peak<1);Check(fade.Step(1,3,150));Check(fade.Values[0]>0&&fade.Values[0]<peak);Check(fade.Values[1]>0);double fading=fade.Values[0];fade.Step(2,3,200);Check(fade.Values[0]<fading&&fade.Values[0]>0);Check(fade.Values[1]>0&&fade.Values[2]>0);fade.Reset(6,250);Check(fade.Values.Length==6&&fade.Values.All(v=>v==0));var snapshotView=new WheelView{Config=Config.Defaults()};snapshotView.Measure(new Size(400,400));snapshotView.Arrange(new Rect(0,0,400,400));snapshotView.UpdateLayout();var snap=snapshotView.CaptureFrame();Check(snap!=null&&snap.PixelWidth==400);snapshotView.Config.Active=1;snapshotView.TransitionSnapshot=snap;snapshotView.TransitionProgress=.5;snapshotView.Reveal=.8;snapshotView.InvalidateVisual();var blended=snapshotView.CaptureFrame();Check(blended!=null&&blended.PixelHeight==400);var effectConfig=Config.Defaults();Check(effectConfig.IconEffect==IconEffect.Glow);foreach(var effect in Enum.GetValues<IconEffect>()){effectConfig.IconEffect=effect;var w=new WheelView{Config=effectConfig,LiveMotion=true,Selected=1,Milliseconds=1350};w.Measure(new Size(400,400));w.Arrange(new Rect(0,0,400,400));w.UpdateLayout();Check(w.CaptureFrame()!=null);}Check(!StartupRegistration.SameExecutable("",""));Check(StartupRegistration.SameExecutable(Environment.ProcessPath!,Environment.ProcessPath!));Check(!StartupRegistration.SameExecutable(Environment.ProcessPath!,Path.Combine(Path.GetTempPath(),"different.exe")));Check(!AutoIcon.IsLocalFile("not-an-absolute-path"));checks+=Editor.TestEditor(); var original=Storage.Folder;var testDir=Path.Combine(Path.GetTempPath(),"DarkWheel-Test-"+Guid.NewGuid().ToString("N"));try{Storage.Folder=testDir;Storage.Save(c);Check(Storage.Load().Active==1);c.Active=0;Storage.Save(c);Check(Storage.Load().Active==0);Check(File.Exists(Storage.FilePath+".bak"));var png=Path.Combine(testDir,"test.png");using(var bitmap=new System.Drawing.Bitmap(24,24))bitmap.Save(png,System.Drawing.Imaging.ImageFormat.Png);Check(Art.Load(png).Frames.Length==1);Check(Art.Load(Path.Combine(testDir,"missing.gif")).Frames.Length==0);}finally{Storage.Folder=original;} File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"self-test-result.txt"),$"{checks} checks passed");return 0;
 }catch(Exception e){File.WriteAllText(Path.Combine(Environment.CurrentDirectory,"self-test-result.txt"),e.ToString());return 1;}}
}














