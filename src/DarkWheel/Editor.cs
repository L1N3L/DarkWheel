using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;
using System.Windows.Threading;
namespace DarkWheel;
internal sealed class Editor:Window {
 readonly Config draft;
 readonly Action<Config> apply;
 readonly WheelView preview=new();
 readonly ComboBox profiles=new(),kinds=new(),trigger=new(),volumeStep=new(),profileTarget=new(),iconEffect=new(),micTarget=new();
 readonly TextBox name=new(),label=new(),target=new(),arguments=new(),workingDirectory=new(),accent=new();
 readonly Slider diameter=new(){Minimum=340,Maximum=740,TickFrequency=20,IsSnapToTickEnabled=true},dead=new(){Minimum=25,Maximum=150,TickFrequency=5,IsSnapToTickEnabled=true};
 readonly CheckBox gothic=new(),animate=new(),cursor=new(),motion=new(),startup=new();
 public bool? StartupChoice=>startup.IsEnabled&&startup.Visibility==Visibility.Visible?startup.IsChecked:null;
 readonly TextBlock status=new(),targetHelp=new(),sizeText=new(),sectorTitle=new(),imageName=new(),profileSummary=new();
 readonly StackPanel targetBox=new(),profileBox=new(),launchTools=new(),micBox=new();
 readonly Image iconPreview=new(){Width=64,Height=64,Stretch=Stretch.Uniform};
 readonly Expander advanced=new(){Header=Lang.T("Advanced launch settings","Дополнительные параметры")};
 readonly Grid pages=new(),sectorPage=new(),settingsPage=new();
 Button? sectorsTab,settingsTab,add,remove,rotateLeft,rotateRight;
 bool loading;
 int selectedIndex;int dragSource=-1;Point dragStart;const string SectorFormat="DarkWheel.Sector.Index";
 Slot? selected;
 Profile Profile=>draft.Current;
 sealed record Option(ActionKind Kind,string Title){public override string ToString()=>Title;}
 sealed record EffectOption(IconEffect Effect,string Title){public override string ToString()=>Title;}
 static string T(string en,string ru)=>Lang.T(en,ru);
 static Brush B(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
 static readonly Brush Panel=B("#18181B"),Field=B("#27272A"), Ink=B("#F2F2F2"),Muted=B("#A1A1AA");
 public Editor(Config c,Action<Config> save,bool showStartup=false){
  draft=c;draft.Normalize();apply=save;Title="DarkWheel · "+T("Editor","Редактор");Width=1060;Height=740;MinWidth=820;MinHeight=610;Background=B("#0E0E10");Foreground=Ink;FontFamily=new FontFamily("Segoe UI");FontSize=14;WindowStartupLocation=WindowStartupLocation.CenterScreen;
  var root=new Grid{Margin=new Thickness(25)};root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Content=root;
  var header=new DockPanel{Margin=new Thickness(0,0,0,18),LastChildFill=true};
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(tabs,Dock.Right);header.Children.Add(tabs);sectorsTab=Button(T("Wheel","Колесо"),()=>Page(false));settingsTab=Button(T("Settings","Настройки"),()=>Page(true));tabs.Children.Add(sectorsTab);tabs.Children.Add(settingsTab);
  var title=new StackPanel();title.Children.Add(new TextBlock{Text="✦   DARKWHEEL",FontFamily=new FontFamily("Georgia"),FontSize=30,FontWeight=FontWeights.Bold,Foreground=Ink});title.Children.Add(new TextBlock{Text=T("YOUR SHORTCUTS · YOUR RULES","ТВОИ ДЕЙСТВИЯ · ТВОИ ПРАВИЛА"),FontSize=11,Foreground=Muted,Margin=new Thickness(2,5,0,0)});header.Children.Add(title);root.Children.Add(header);
  Grid.SetRow(pages,1);root.Children.Add(pages);pages.Children.Add(sectorPage);pages.Children.Add(settingsPage);
  sectorPage.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});sectorPage.RowDefinitions.Add(new RowDefinition());
  var profileBar=new Border{Background=Panel,Padding=new Thickness(12),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,12)};sectorPage.Children.Add(profileBar);
  var pg=new Grid();pg.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(190)});pg.ColumnDefinitions.Add(new ColumnDefinition());pg.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});profileBar.Child=pg;
  var pp=new StackPanel();Add(pp,T("PROFILE","ПРОФИЛЬ"),profiles,0);pg.Children.Add(pp);var pn=new StackPanel{Margin=new Thickness(14,0,12,0)};Add(pn,T("Profile name","Название профиля"),name,0);Grid.SetColumn(pn,1);pg.Children.Add(pn);
  var pb=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom};Grid.SetColumn(pb,2);pg.Children.Add(pb);pb.Children.Add(Button(T("+ Profile","+ Профиль"),NewProfile));pb.Children.Add(Button(T("Copy","Копия"),DuplicateProfile));pb.Children.Add(Button(T("Remove","Удалить"),RemoveProfile));
  var body=new Grid();Grid.SetRow(body,1);sectorPage.Children.Add(body);body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.35,GridUnitType.Star)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  var wheelCard=MakeCard(body,0);var wheelGrid=new Grid();wheelCard.Child=wheelGrid;wheelGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});wheelGrid.RowDefinitions.Add(new RowDefinition());wheelGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var wheelLabel=new StackPanel();wheelLabel.Children.Add(Caption(T("YOUR WHEEL","ТВОЁ КОЛЕСО")));wheelLabel.Children.Add(new TextBlock{Text=T("Click or drag sectors; drop a shortcut or image","Кликни или перетащи сектор; накинь ярлык или картинку"),Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,3)});wheelGrid.Children.Add(wheelLabel);
  preview.Config=draft;preview.LiveMotion=true;preview.CenterHint=T("Click a sector","Нажми сектор");preview.Cache();preview.Cursor=Cursors.Hand;preview.AllowDrop=true;preview.Focusable=true;Grid.SetRow(preview,1);wheelGrid.Children.Add(preview);
  var wheelButtons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};Grid.SetRow(wheelButtons,2);wheelGrid.Children.Add(wheelButtons);add=Button(T("+ Sector","+ Сектор"),AddSlot);remove=Button(T("− Remove","− Удалить"),RemoveSlot);rotateLeft=Button("↶",()=>MoveSlot(-1));rotateRight=Button("↷",()=>MoveSlot(1));rotateLeft.ToolTip=T("Move counterclockwise","Переместить против часовой");rotateRight.ToolTip=T("Move clockwise","Переместить по часовой");foreach(var b in new[]{add,remove,rotateLeft,rotateRight})wheelButtons.Children.Add(b);
  var detailCard=MakeCard(body,1);var detail=new StackPanel();detailCard.Child=new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};detail.Children.Add(Caption(T("SELECTED SECTOR","ВЫБРАННЫЙ СЕКТОР")));sectorTitle.FontSize=22;sectorTitle.FontWeight=FontWeights.SemiBold;sectorTitle.Margin=new Thickness(0,4,0,4);detail.Children.Add(sectorTitle);
  Add(detail,T("Label","Название"),label);Add(detail,T("What should it do?","Что должно происходить?"),kinds);
  detail.Children.Add(targetBox);Add(targetBox,T("Target","Куда запускать"),target);targetBox.Children.Add(launchTools);var browse=new WrapPanel();browse.Children.Add(Button(T("Browse file…","Выбрать файл…"),PickTarget));browse.Children.Add(Button(T("Start menu…","Из меню Пуск…"),PickInstalled));launchTools.Children.Add(browse);var advPanel=new StackPanel();Add(advPanel,T("Launch arguments","Аргументы запуска"),arguments);Add(advPanel,T("Working directory (optional)","Рабочая папка (необязательно)"),workingDirectory);advanced.Foreground=Muted;advanced.Content=advPanel;launchTools.Children.Add(advanced);
  detail.Children.Add(profileBox);Add(profileBox,T("Go to profile","Перейти в профиль"),profileTarget);
  detail.Children.Add(micBox);Add(micBox,T("Microphone to mute","Какой микрофон выключать"),micTarget);micBox.Children.Add(Button(T("Refresh devices","Обновить список"),()=>{LoadMicChoices((micTarget.SelectedItem as CaptureChoice)?.Id??selected?.Target??"");Commit();}));
  targetHelp.Foreground=Muted;targetHelp.TextWrapping=TextWrapping.Wrap;targetHelp.Margin=new Thickness(0,7,0,4);detail.Children.Add(targetHelp);
  detail.Children.Add(Caption(T("SECTOR IMAGE","КАРТИНКА СЕКТОРА"),12));var iconRow=new DockPanel{Margin=new Thickness(0,8,0,0)};var iconBorder=new Border{Background=Field,CornerRadius=new CornerRadius(8),Width=72,Height=72,Padding=new Thickness(4),Child=iconPreview,Margin=new Thickness(0,0,10,0)};DockPanel.SetDock(iconBorder,Dock.Left);iconRow.Children.Add(iconBorder);var imgButtons=new StackPanel();imageName.Foreground=Muted;imageName.FontSize=12;imageName.TextWrapping=TextWrapping.Wrap;imgButtons.Children.Add(imageName);var ib=new WrapPanel();ib.Children.Add(Button(T("Choose image…","Выбрать…"),PickImage));ib.Children.Add(Button(T("Clear","Убрать"),()=>{if(selected==null)return;selected.Image="";selected.AutoImage=false;ReloadImage();}));imgButtons.Children.Add(ib);iconRow.Children.Add(imgButtons);detail.Children.Add(iconRow);
  detail.Children.Add(new TextBlock{Text=T("PNG · JPG · GIF · ICO  |  Drop an image directly on the wheel","PNG · JPG · GIF · ICO  |  Можно перетащить картинку на колесо"),FontSize=11,Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
  BuildSettings();startup.Visibility=showStartup?Visibility.Visible:Visibility.Collapsed;
  bool? state=showStartup?StartupRegistration.IsEnabled():null;startup.IsEnabled=state.HasValue;startup.IsChecked=state??false;
  if(showStartup&&!state.HasValue)startup.ToolTip=T("Another version is registered, or startup status is unavailable.","В автозапуске другая версия или статус недоступен.");
  var foot=new DockPanel{LastChildFill=true,Margin=new Thickness(0,13,0,0)};Grid.SetRow(foot,2);root.Children.Add(foot);var buttons=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(buttons,Dock.Right);foot.Children.Add(buttons);buttons.Children.Add(Button(T("Cancel","Отмена"),Close));var saveBtn=Button(T("Save & apply","Сохранить"),()=>{Commit();draft.Normalize();if(draft.Profiles.GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)){status.Text=T("Profile names must be unique.","Имена профилей должны быть уникальными.");return;}apply(Storage.Copy(draft));Close();});saveBtn.Background=B("#E7E7E7");saveBtn.Foreground=B("#111113");buttons.Children.Add(saveBtn);status.Foreground=Muted;status.TextWrapping=TextWrapping.Wrap;status.VerticalAlignment=VerticalAlignment.Center;foot.Children.Add(status);
  foreach(var k in Enum.GetValues<ActionKind>())kinds.Items.Add(new Option(k,ActionTitle(k)));
  foreach(var op in new[]{new EffectOption(IconEffect.Off,T("None","Без эффекта")),new EffectOption(IconEffect.Glow,T("Soft glow","Мягкое свечение")),new EffectOption(IconEffect.Sheen,T("Accent sheen","Цветной блик")),new EffectOption(IconEffect.Rainbow,T("Slow RGB","Медленное RGB"))})iconEffect.Items.Add(op);foreach(var key in Enum.GetValues<Trigger>())trigger.Items.Add(key);foreach(var step in new[]{1,2,5,10})volumeStep.Items.Add(step);
  loading=true;trigger.SelectedItem=draft.Trigger;volumeStep.SelectedItem=draft.VolumeStep;iconEffect.SelectedItem=iconEffect.Items.Cast<EffectOption>().First(x=>x.Effect==draft.IconEffect);accent.Text=draft.Accent;diameter.Value=draft.Diameter;dead.Value=draft.Deadzone;gothic.IsChecked=draft.Gothic;animate.IsChecked=draft.Animate;motion.IsChecked=draft.Motion;cursor.IsChecked=draft.CursorCenter;loading=false;
  profiles.SelectionChanged+=(_,_)=>{if(loading||profiles.SelectedIndex<0)return;Commit();draft.Active=profiles.SelectedIndex;LoadProfile();};
  name.LostKeyboardFocus+=(_,_)=>Commit();
  foreach(var tx in new[]{label,target,arguments,workingDirectory})tx.TextChanged+=(_,_)=>Commit();
  accent.TextChanged+=(_,_)=>Commit();
  kinds.SelectionChanged+=(_,_)=>{if(!loading){if(SelectedKind==ActionKind.MicMute)LoadMicChoices(selected?.Kind==ActionKind.MicMute?selected.Target:"");Commit();Help();}};micTarget.SelectionChanged+=(_,_)=>Commit();profileTarget.SelectionChanged+=(_,_)=>Commit();trigger.SelectionChanged+=(_,_)=>Commit();volumeStep.SelectionChanged+=(_,_)=>Commit();iconEffect.SelectionChanged+=(_,_)=>Commit();
  foreach(var ch in new[]{gothic,animate,cursor,motion}){ch.Checked+=(_,_)=>Commit();ch.Unchecked+=(_,_)=>Commit();}
  diameter.ValueChanged+=(_,_)=>Commit();dead.ValueChanged+=(_,_)=>Commit();
  preview.MouseLeftButtonDown+=(_,e)=>{dragStart=e.GetPosition(preview);int i=Hit(dragStart);dragSource=i;if(i>=0){Commit();LoadSlot(i);}};
  preview.MouseLeftButtonUp+=(_,_)=>dragSource=-1;
  preview.MouseMove+=(_,e)=>{if(dragSource<0||e.LeftButton!=MouseButtonState.Pressed){dragSource=-1;return;}var at=e.GetPosition(preview);if(Math.Abs(at.X-dragStart.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(at.Y-dragStart.Y)<SystemParameters.MinimumVerticalDragDistance)return;int srcIndex=dragSource;dragSource=-1;var data=new DataObject(SectorFormat,srcIndex);DragDrop.DoDragDrop(preview,data,DragDropEffects.Move);preview.Selected=selectedIndex;preview.InvalidateVisual();};
  preview.DragOver+=(_,e)=>{int i=Hit(e.GetPosition(preview));if(e.Data.GetDataPresent(SectorFormat)){e.Effects=i>=0?DragDropEffects.Move:DragDropEffects.None;if(i>=0){preview.Selected=i;preview.InvalidateVisual();}e.Handled=true;return;}e.Effects=i>=0&&(e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.Text))?DragDropEffects.Copy:DragDropEffects.None;if(i>=0&&i!=selectedIndex){Commit();LoadSlot(i);}e.Handled=true;};
  preview.Drop+=(_,e)=>{int i=Hit(e.GetPosition(preview));if(i<0)return;if(e.Data.GetData(SectorFormat) is int from){SwapSectors(from,i);e.Handled=true;return;}Commit();LoadSlot(i);try{if(e.Data.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)DropPath(files[0],true);else if(e.Data.GetData(DataFormats.Text) is string link&&Actions.SafeLink(link.Trim()))SetLink(link.Trim(),link.Trim());else status.Text=T("Drop a file, shortcut, image or supported link.","Перетащи файл, ярлык, картинку или поддерживаемую ссылку.");}catch(Exception ex){status.Text=ex.Message;}e.Handled=true;};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(67)};var sw=System.Diagnostics.Stopwatch.StartNew();timer.Tick+=(_,_)=>{if(sectorPage.Visibility==Visibility.Visible&&(draft.IconEffect!=IconEffect.Off||draft.Motion||draft.Animate&&draft.Current.Slots.Any(s=>preview.Arts.TryGetValue(s.Image,out var a)&&a.Frames.Length>1))){preview.Milliseconds=sw.Elapsed.TotalMilliseconds;preview.InvalidateVisual();}};timer.Start();Closed+=(_,_)=>timer.Stop();
  ReloadProfiles();Page(false);
 }
 void BuildSettings(){
  settingsPage.ColumnDefinitions.Add(new ColumnDefinition());settingsPage.ColumnDefinitions.Add(new ColumnDefinition());
  var a=new StackPanel();MakeCard(settingsPage,0).Child=new ScrollViewer{Content=a,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};a.Children.Add(Caption(T("BEHAVIOR","УПРАВЛЕНИЕ")));
  Add(a,T("Activation key","Клавиша вызова"),trigger);Add(a,T("Wheel size","Размер колеса"),diameter);Add(a,T("Center dead zone","Мёртвая зона"),dead);sizeText.Foreground=Muted;a.Children.Add(sizeText);Add(a,T("Volume step (%)","Шаг громкости (%)"),volumeStep);
  cursor.Content=T("Open at cursor","Открывать у курсора");cursor.Foreground=Ink;cursor.Margin=new Thickness(0,12,0,0);a.Children.Add(cursor);startup.Content=T("Start DarkWheel with Windows","Запускать DarkWheel вместе с Windows");startup.Foreground=Ink;startup.Margin=new Thickness(0,12,0,0);a.Children.Add(startup);
  a.Children.Add(new TextBlock{Text=T("Hold the key and swipe. Double swipe on a profile to enter it without releasing. Esc cancels.","Зажми клавишу и направь мышь. Двойной свайп по профилю открывает его без отпускания. Esc отменяет."),TextWrapping=TextWrapping.Wrap,Foreground=Muted,Margin=new Thickness(0,16,0,0)});
  var b=new StackPanel();MakeCard(settingsPage,1).Child=new ScrollViewer{Content=b,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};b.Children.Add(Caption(T("APPEARANCE","ОФОРМЛЕНИЕ")));b.Children.Add(Caption(T("Accent color","Цвет выделения"),12));var swatches=new WrapPanel{Margin=new Thickness(0,8,0,0)};foreach(string hex in new[]{"#E7E7E7","#B9B9B9","#B8734F","#9B7DEA","#85C8E8","#D56B77"}){var button=new Button{Width=38,Height=38,Margin=new Thickness(0,0,7,5),Background=B(hex),BorderBrush=B("#66666A"),ToolTip=hex};button.Click+=(_,_)=>{accent.Text=hex;Commit();};swatches.Children.Add(button);}b.Children.Add(swatches);Add(b,T("Custom HEX color","Свой цвет HEX"),accent);Add(b,T("Built-in icon animation","Анимация встроенных иконок"),iconEffect);b.Children.Add(new TextBlock{Text=T("Glow and sheen use your accent. RGB shifts slowly. Personal pictures are unchanged.","Свечение и блик берут твой цвет. RGB плавно переливается. Личные картинки не меняются."),Foreground=Muted,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,6,0,4)});gothic.Content=T("Gothic ornaments","Готические орнаменты");animate.Content=T("Animate GIFs","Анимировать GIF");motion.Content=T("Smooth transitions","Плавные переходы");foreach(var ch in new[]{gothic,animate,motion}){ch.Foreground=Ink;ch.Margin=new Thickness(0,14,0,0);b.Children.Add(ch);}
 }
 void Page(bool settings){Commit();sectorPage.Visibility=settings?Visibility.Collapsed:Visibility.Visible;settingsPage.Visibility=settings?Visibility.Visible:Visibility.Collapsed;if(sectorsTab!=null&&settingsTab!=null){sectorsTab.Background=settings?Field:B("#E7E7E7");sectorsTab.Foreground=settings?Ink:B("#111113");settingsTab.Background=settings?B("#E7E7E7"):Field;settingsTab.Foreground=settings?B("#111113"):Ink;}status.Text=settings?T("Changes apply when you save.","Изменения вступят в силу после сохранения."):T("Click a sector to edit. Drag a shortcut or image onto it.","Кликни по сектору или перетащи на него ярлык/картинку.");}
 static Border MakeCard(Grid body,int col){var b=new Border{Background=Panel,Padding=new Thickness(16),CornerRadius=new CornerRadius(10),Margin=new Thickness(col==0?0:6,0,col==0?6:0,0)};Grid.SetColumn(b,col);body.Children.Add(b);return b;}
 static TextBlock Caption(string s,int top=0)=>new(){Text=s,Foreground=Muted,FontSize=11,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,top,0,4)};
 static void Add(StackPanel panel,string title,Control control,int top=10){panel.Children.Add(Caption(title,top));control.Margin=new Thickness(0,0,0,2);control.Padding=new Thickness(7);control.Foreground=Ink;control.Background=Field;control.BorderBrush=B("#414145");if(control is ComboBox cb){cb.Template=ComboTemplate();cb.ItemContainerStyle=new Style(typeof(ComboBoxItem));cb.ItemContainerStyle.Setters.Add(new Setter(Control.BackgroundProperty,Field));cb.ItemContainerStyle.Setters.Add(new Setter(Control.ForegroundProperty,Ink));cb.ItemContainerStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,5,8,5)));}panel.Children.Add(control);}
 static ControlTemplate ComboTemplate() => (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBox">
  <Grid>
   <ToggleButton Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}">
    <ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border Background="#27272A" BorderBrush="#414145" BorderThickness="1" CornerRadius="3"><Grid><Path Data="M 0 0 L 4 4 8 0" Stroke="#D4D4D8" StrokeThickness="1.5" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,10,0"/></Grid></Border></ControlTemplate></ToggleButton.Template>
   </ToggleButton>
   <ContentPresenter Margin="9,7,26,7" VerticalAlignment="Center" IsHitTestVisible="False" Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"/>
   <Popup x:Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
    <Border Background="#27272A" BorderBrush="#626269" BorderThickness="1" MinWidth="{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="270"><ScrollViewer VerticalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer></Border>
   </Popup>
  </Grid>
 </ControlTemplate>
 """);
 static Button Button(string text,Action action){var b=new Button{Content=text,Background=Field,Foreground=Ink,BorderBrush=B("#49494D"),Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,5,6,0),MinWidth=32};b.Click+=(_,_)=>action();return b;}
 static string ActionTitle(ActionKind k)=>k switch{ActionKind.None=>T("No action","Нет действия"),ActionKind.Launch=>T("Open app / file / folder","Открыть программу / файл / папку"),ActionKind.Link=>T("Open link / Steam game","Открыть ссылку / Steam-игру"),ActionKind.Steam=>T("Open Steam","Открыть Steam"),ActionKind.Discord=>T("Open Discord","Открыть Discord"),ActionKind.Next=>T("Next track","Следующий трек"),ActionKind.Previous=>T("Previous track","Предыдущий трек"),ActionKind.PlayPause=>T("Play / pause","Пауза / воспроизведение"),ActionKind.VolumeUp=>T("Volume up","Увеличить громкость"),ActionKind.VolumeDown=>T("Volume down","Уменьшить громкость"),ActionKind.OutputMute=>T("Mute speakers","Выключить звук"),ActionKind.MicMute=>T("Mute microphone","Выключить микрофон"),ActionKind.Profile=>T("Switch profile","Переключить профиль"),ActionKind.Settings=>T("Open settings","Открыть настройки"),_=>k.ToString()};
 ActionKind SelectedKind=>kinds.SelectedItem is Option op?op.Kind:ActionKind.None;
 void SetKind(ActionKind kind)=>kinds.SelectedItem=kinds.Items.Cast<Option>().First(x=>x.Kind==kind);
 int Hit(Point pt){double scale=Math.Min(preview.ActualWidth,preview.ActualHeight)/520;if(scale<=0)return -1;double x=(pt.X-preview.ActualWidth/2)/scale,y=(pt.Y-preview.ActualHeight/2)/scale,r=Math.Sqrt(x*x+y*y);return r>239||r<100?-1:WheelMath.Select(x,y,Profile.Slots.Count,100);}
 void ReloadProfiles(){loading=true;profiles.ItemsSource=null;profiles.ItemsSource=draft.Profiles;profiles.SelectedIndex=draft.Active;loading=false;LoadProfile();}
 void LoadProfile(){loading=true;selected=null;name.Text=Profile.Name;loading=false;LoadSlot(0);}
 void LoadSlot(int index){
  loading=true;selectedIndex=Math.Clamp(index,0,Profile.Slots.Count-1);selected=Profile.Slots[selectedIndex];label.Text=selected.Label;SetKind(selected.Kind);target.Text=selected.Target;arguments.Text=selected.Arguments;workingDirectory.Text=selected.WorkingDirectory;
  profileTarget.ItemsSource=draft.Profiles.Where(p=>p!=Profile).Select(p=>p.Name).ToList();profileTarget.SelectedItem=selected.Target;if(selected.Kind==ActionKind.MicMute)LoadMicChoices(selected.Target);
  preview.Selected=selectedIndex;sectorTitle.Text=selected.Label;loading=false;Help();ReloadImage();
  if(add!=null)add.IsEnabled=Profile.Slots.Count<8;if(remove!=null)remove.IsEnabled=Profile.Slots.Count>3;
 }
 void LoadMicChoices(string targetId){
  bool previous=loading;loading=true;
  try{var choices=CaptureDevices.List(targetId);micTarget.ItemsSource=choices;micTarget.SelectedItem=choices.FirstOrDefault(c=>c.Id==targetId)??choices[0];}
  finally{loading=previous;}
 }
 void ReloadImage(){if(selected==null)return;if(!string.IsNullOrWhiteSpace(selected.Image)&&!preview.Arts.ContainsKey(selected.Image))preview.Arts[selected.Image]=Art.Load(selected.Image);imageName.Text=string.IsNullOrWhiteSpace(selected.Image)?T("Default symbol","Стандартная иконка"):Path.GetFileName(selected.Image);iconPreview.Source=preview.Arts.TryGetValue(selected.Image,out var art)?art.At(0,false):null;preview.InvalidateVisual();}
 void Commit(){
  if(loading||selected==null)return;loading=true;
  var oldName=Profile.Name;var newName=name.Text.Trim();if(newName.Length>0&&newName!=oldName){Profile.Name=newName[..Math.Min(40,newName.Length)];foreach(var s in draft.Profiles.SelectMany(p=>p.Slots))if(s.Kind==ActionKind.Profile&&s.Target==oldName)s.Target=Profile.Name;profiles.Items.Refresh();}
  selected.Label=string.IsNullOrWhiteSpace(label.Text)?"Empty":label.Text.Trim()[..Math.Min(30,label.Text.Trim().Length)];var kind=SelectedKind;
  if(kind==ActionKind.Profile&&profileTarget.SelectedItem==null&&profileTarget.Items.Count>0)profileTarget.SelectedIndex=0;
  selected.Kind=kind;selected.Target=kind==ActionKind.Profile?(profileTarget.SelectedItem as string??""):kind==ActionKind.MicMute?((micTarget.SelectedItem as CaptureChoice)?.Id??""):target.Text.Trim();selected.Arguments=arguments.Text;selected.WorkingDirectory=workingDirectory.Text;sectorTitle.Text=selected.Label;
  if(trigger.SelectedItem is Trigger key)draft.Trigger=key;if(volumeStep.SelectedItem is int step)draft.VolumeStep=step;if(iconEffect.SelectedItem is EffectOption effect)draft.IconEffect=effect.Effect;try{var col=(Color)ColorConverter.ConvertFromString(accent.Text);if(col.A==255)draft.Accent=accent.Text;}catch{}
  draft.Diameter=(int)diameter.Value;draft.Deadzone=(int)dead.Value;draft.Gothic=gothic.IsChecked==true;draft.Animate=animate.IsChecked==true;draft.Motion=motion.IsChecked==true;draft.CursorCenter=cursor.IsChecked==true;
  sizeText.Text=$"{draft.Diameter}px  ·  {draft.Deadzone}px";preview.InvalidateVisual();loading=false;
 }
 void Help(){
  var k=SelectedKind;targetBox.Visibility=k==ActionKind.Launch||k==ActionKind.Link?Visibility.Visible:Visibility.Collapsed;launchTools.Visibility=k==ActionKind.Launch?Visibility.Visible:Visibility.Collapsed;profileBox.Visibility=k==ActionKind.Profile?Visibility.Visible:Visibility.Collapsed;micBox.Visibility=k==ActionKind.MicMute?Visibility.Visible:Visibility.Collapsed;
  targetHelp.Text=k switch{ActionKind.Launch=>T("Drag a shortcut or use Browse / Start menu.","Перетащи ярлык или выбери файл либо программу из Пуска."),ActionKind.Link=>T("https://, steam://, discord://","https://, steam://, discord://"),ActionKind.Profile=>T("Double swipe to enter without releasing.","Двойной свайп для перехода без отпускания Alt."),ActionKind.MicMute=>T("Choose the input used by your voice app. If disconnected, no other microphone is muted.","Выбери вход, который использует голосовое приложение. Если он отключён, другой микрофон не затрагивается."),ActionKind.VolumeUp or ActionKind.VolumeDown=>T("Tap for the configured step; hold to accelerate.","Тап на выбранный шаг, удержание с ускорением."),_=>T("Ready. No extra setup needed.","Готово. Дополнительные настройки не нужны.")};
 }
 void NewProfile(){Commit();if(draft.Profiles.Count>=20)return;draft.Profiles.Add(new Profile{Name=Unique("Profile"),Slots=Enumerable.Range(1,6).Select(i=>Config.S("Slot "+i)).ToList()});draft.Active=draft.Profiles.Count-1;ReloadProfiles();}
 string Unique(string basis){int n=2;string s=basis;while(draft.Profiles.Any(p=>string.Equals(p.Name,s,StringComparison.OrdinalIgnoreCase)))s=basis+" "+n++;return s;}
 void DuplicateProfile(){Commit();if(draft.Profiles.Count>=20)return;var cp=Storage.Copy(draft).Current;cp.Name=Unique(cp.Name+" copy");draft.Profiles.Add(cp);draft.Active=draft.Profiles.Count-1;ReloadProfiles();}
 void RemoveProfile(){Commit();if(draft.Profiles.Count<2)return;draft.Profiles.RemoveAt(draft.Active);draft.Active=Math.Clamp(draft.Active,0,draft.Profiles.Count-1);ReloadProfiles();}
 void AddSlot(){Commit();if(Profile.Slots.Count>=8)return;Profile.Slots.Add(Config.S("Slot "+(Profile.Slots.Count+1)));LoadSlot(Profile.Slots.Count-1);}
 void RemoveSlot(){Commit();if(Profile.Slots.Count<=3)return;int i=selectedIndex;Profile.Slots.RemoveAt(i);LoadSlot(Math.Min(i,Profile.Slots.Count-1));}
 void MoveSlot(int d)=>SwapSectors(selectedIndex,(selectedIndex+d+Profile.Slots.Count)%Profile.Slots.Count);
 void SwapSectors(int src,int dest){if(src<0||src>=Profile.Slots.Count||dest<0||dest>=Profile.Slots.Count)return;Commit();(Profile.Slots[src],Profile.Slots[dest])=(Profile.Slots[dest],Profile.Slots[src]);LoadSlot(dest);status.Text=T("Sectors swapped. Save to apply.","Секторы поменялись местами. Сохрани изменения.");}
 void PickTarget(){var dlg=new OpenFileDialog{Filter=T("Programs and shortcuts|*.exe;*.lnk;*.url|All files|*.*","Программы и ярлыки|*.exe;*.lnk;*.url|Все файлы|*.*")};if(dlg.ShowDialog(this)==true)DropPath(dlg.FileName,false);}
 void PickImage(){var dlg=new OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg;*.gif;*.ico;*.bmp"};if(dlg.ShowDialog(this)==true){try{SetImage(dlg.FileName);}catch(Exception ex){status.Text=ex.Message;}}}
 void SetImage(string path){if(selected==null)return;var art=Art.Load(path);if(art.Frames.Length==0)throw new InvalidOperationException(T("Cannot read image","Не удалось прочитать картинку"));selected.Image=Storage.ImportImage(path);selected.AutoImage=false;ReloadImage();status.Text=T("Image added.","Картинка добавлена.");}
 void SetLink(string url,string title){if(selected==null)return;selected.Kind=ActionKind.Link;selected.Target=url;selected.Arguments="";selected.WorkingDirectory="";selected.Label=title;LoadSlot(selectedIndex);status.Text=T("Link added. Save to apply.","Ссылка добавлена. Сохрани изменения.");}
 void DropPath(string path,bool imageAllowed){
  if(selected==null||(!File.Exists(path)&&!Directory.Exists(path)))return;
  string ext=Path.GetExtension(path).ToLowerInvariant();
  if(imageAllowed&&new[]{".png",".jpg",".jpeg",".gif",".ico",".bmp"}.Contains(ext)){SetImage(path);return;}
  string title=Directory.Exists(path)?Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)):Path.GetFileNameWithoutExtension(path);
  if(ext==".url"&&new FileInfo(path).Length<64*1024){var url=File.ReadLines(path).FirstOrDefault(s=>s.StartsWith("URL=",StringComparison.OrdinalIgnoreCase))?[4..].Trim();if(url!=null&&Actions.SafeLink(url)){SetLink(url,title);AssignAutoIcon(path);return;}}
  selected.Label=title;selected.Kind=ActionKind.Launch;selected.Target=path;selected.Arguments="";selected.WorkingDirectory="";
  if(ext==".lnk"){object? shell=null,lnk=null;try{var type=Type.GetTypeFromProgID("WScript.Shell");if(type!=null){shell=Activator.CreateInstance(type);dynamic s=shell!;lnk=s.CreateShortcut(path);dynamic l=lnk;string p=Environment.ExpandEnvironmentVariables((string)l.TargetPath);if(File.Exists(p)||Directory.Exists(p)){selected.Target=p;selected.Arguments=(string)l.Arguments;selected.WorkingDirectory=(string)l.WorkingDirectory;}}}catch{}finally{foreach(var obj in new[]{lnk,shell})if(obj!=null&&System.Runtime.InteropServices.Marshal.IsComObject(obj))System.Runtime.InteropServices.Marshal.FinalReleaseComObject(obj);}}
  LoadSlot(selectedIndex);AssignAutoIcon(selected.Target);status.Text=T("Shortcut added. Save to apply.","Ярлык добавлен. Сохрани изменения.");
 }
 void AssignAutoIcon(string path){
  if(selected==null||(!string.IsNullOrEmpty(selected.Image)&&!selected.AutoImage))return;
  var icon=AutoIcon.TryImport(path);
  if(icon!=null){selected.Image=icon;selected.AutoImage=true;ReloadImage();}
  else if(selected.AutoImage){selected.Image="";selected.AutoImage=false;ReloadImage();}
 }
 void PickInstalled(){
  var entries=new List<string>();foreach(var dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)}){try{if(Directory.Exists(dir))entries.AddRange(Directory.EnumerateFiles(dir,"*.lnk",SearchOption.AllDirectories));}catch{}}
  entries=entries.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Path.GetFileNameWithoutExtension).ToList();
  var w=new Window{Title=T("Installed apps","Приложения из меню Пуск"),Width=480,Height=540,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B("#121214"),Foreground=Ink};var p=new DockPanel{Margin=new Thickness(12)};w.Content=p;
  var search=new TextBox{Background=Field,Foreground=Ink,BorderBrush=B("#414145"),Padding=new Thickness(7),Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(search,Dock.Top);p.Children.Add(search);
  var list=new ListBox{Background=Panel,Foreground=Ink,BorderBrush=B("#414145")};void Refresh()=>list.ItemsSource=entries.Where(x=>Path.GetFileNameWithoutExtension(x).Contains(search.Text,StringComparison.CurrentCultureIgnoreCase)).Select(x=>new AppEntry(x)).ToList();search.TextChanged+=(_,_)=>Refresh();
  var use=Button(T("Use selected","Выбрать"),()=>{if(list.SelectedItem is AppEntry entry){DropPath(entry.Path,false);w.Close();}});DockPanel.SetDock(use,Dock.Bottom);p.Children.Add(use);p.Children.Add(list);list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is AppEntry entry){DropPath(entry.Path,false);w.Close();}};Refresh();w.ShowDialog();
 }
 sealed record AppEntry(string Path){public override string ToString()=>System.IO.Path.GetFileNameWithoutExtension(Path);}
 internal static int TestEditor(){
  var draft=Config.Defaults();var ed=new Editor(draft,_=>{});int checks=0;void Check(bool ok){if(!ok)throw new InvalidOperationException("Editor smoke test "+(checks+1));checks++;}
  try{
   var before=draft.Current.Slots.Count;ed.AddSlot();Check(draft.Current.Slots.Count==before+1);
   ed.label.Text="Custom";ed.SetKind(ActionKind.Launch);ed.target.Text="example.exe";ed.Commit();Check(draft.Current.Slots.Last().Label=="Custom");Check(draft.Current.Slots.Last().Kind==ActionKind.Launch);Check(draft.Current.Slots.Last().Target=="example.exe");Check(ed.targetBox.Visibility==Visibility.Visible);
   ed.MoveSlot(-1);Check(draft.Current.Slots[before-1].Label=="Custom");ed.RemoveSlot();Check(draft.Current.Slots.Count==before);Check(draft.Current.Slots.All(s=>s.Label!="Custom"));var first=draft.Current.Slots[0];var third=draft.Current.Slots[2];ed.SwapSectors(0,2);Check(ReferenceEquals(draft.Current.Slots[2],first));Check(ReferenceEquals(draft.Current.Slots[0],third));ed.SwapSectors(2,0);Check(ReferenceEquals(draft.Current.Slots[0],first));
   int n=draft.Profiles.Count;ed.DuplicateProfile();Check(draft.Profiles.Count==n+1);Check(draft.Current.Name.EndsWith("copy"));ed.name.Text="Custom profile";ed.Commit();Check(draft.Current.Name=="Custom profile");ed.RemoveProfile();Check(draft.Profiles.Count==n);
   ed.NewProfile();Check(draft.Profiles.Count==n+1);Check(draft.Current.Slots.Count==6);ed.trigger.SelectedItem=Trigger.F9;ed.Commit();Check(draft.Trigger==Trigger.F9);ed.volumeStep.SelectedItem=10;ed.Commit();Check(draft.VolumeStep==10);ed.iconEffect.SelectedItem=ed.iconEffect.Items.Cast<EffectOption>().First(x=>x.Effect==IconEffect.Sheen);ed.Commit();Check(draft.IconEffect==IconEffect.Sheen);
   ed.SetKind(ActionKind.MicMute);Check(ed.targetBox.Visibility==Visibility.Collapsed);Check(ed.micBox.Visibility==Visibility.Visible);Check(ed.micTarget.Items.Count>=2);ed.micTarget.SelectedIndex=1;ed.Commit();Check(draft.Current.Slots[0].Target==CaptureDevices.DefaultInput);ed.SetLink("steam://rungameid/2138720","Rematch");Check(draft.Current.Slots[0].Kind==ActionKind.Link);Check(draft.Current.Slots[0].Target=="steam://rungameid/2138720");var oldFolder=Storage.Folder;var temp=Path.Combine(Path.GetTempPath(),"DarkWheel-Editor-"+Guid.NewGuid().ToString("N"));try{Directory.CreateDirectory(temp);Storage.Folder=temp;var shortcut=Path.Combine(temp,"Test Game.url");File.WriteAllText(shortcut,"[InternetShortcut]\nURL=steam://rungameid/4262460");ed.DropPath(shortcut,true);Check(draft.Current.Slots[0].Kind==ActionKind.Link&&draft.Current.Slots[0].Target=="steam://rungameid/4262460");Check(draft.Current.Slots[0].Label=="Test Game");var doc=Path.Combine(temp,"Test.txt");File.WriteAllText(doc,"test");ed.DropPath(doc,true);Check(draft.Current.Slots[0].Kind==ActionKind.Launch&&draft.Current.Slots[0].Target==doc);var png=Path.Combine(temp,"test.png");using(var bitmap=new System.Drawing.Bitmap(24,24))bitmap.Save(png,System.Drawing.Imaging.ImageFormat.Png);ed.DropPath(png,true);Check(draft.Current.Slots[0].Kind==ActionKind.Launch);Check(File.Exists(draft.Current.Slots[0].Image));}finally{Storage.Folder=oldFolder;}
   return checks;
  }finally{ed.Close();}
 }
}



