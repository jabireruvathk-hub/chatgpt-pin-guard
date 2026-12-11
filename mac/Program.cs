using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.Platform.Storage;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml.Linq;

static class Program {
 [STAThread]public static void Main(string[] args){if(!OperatingSystem.IsMacOS())throw new PlatformNotSupportedException("This build is for macOS.");if(args.Contains("--native-probe")){using var target=new MacTarget();Console.WriteLine("Native probe: Accessibility="+target.Trusted+", idle seconds="+target.IdleSeconds);return;}
 using var singleton=AcquireInstance();if(singleton==null)return;Build().StartWithClassicDesktopLifetime(args);}
 static FileStream? AcquireInstance(){string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"DesktopPrivacy");Directory.CreateDirectory(dir);try{return new FileStream(Path.Combine(dir,"instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException){Console.Error.WriteLine("Desktop Privacy is already running. Use its menu-bar icon.");return null;}}
 static AppBuilder Build()=>AppBuilder.Configure<PrivacyApp>().UsePlatformDetect();
}
sealed class PrivacyApp:Application {
 public override void Initialize(){Styles.Add(new FluentTheme());RequestedThemeVariant=ThemeVariant.Default;}
 public override void OnFrameworkInitializationCompleted(){if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop){desktop.ShutdownMode=ShutdownMode.OnExplicitShutdown;desktop.MainWindow=new GuardWindow(desktop);}base.OnFrameworkInitializationCompleted();}
}
sealed class GuardWindow:Window {
 readonly IClassicDesktopStyleApplicationLifetime lifetime;
 readonly MacTarget target=new();readonly MinimizeLockState windowState=new();
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"DesktopPrivacy");
 string PinFile=>Path.Combine(folder,"pin.config");string OptionsFile=>Path.Combine(folder,"settings.config");
 GuardOptions options=new();string[]? credential;bool unlocked,quitting,busy,setup,started;int failures,generation;DateTime retry,expires,lastTick;string reason="Locked on startup";
 readonly TextBox pin=new(){PasswordChar='●',MaxLength=32,Watermark="Guard PIN",FontSize=20};
 readonly TextBox repeat=new(){PasswordChar='●',MaxLength=32,Watermark="Repeat your PIN"};
 readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,MinHeight=52};
 readonly TextBlock appLabel=new(){TextWrapping=TextWrapping.Wrap,FontSize=11};
 readonly TextBlock badge=new(){Text="LOCKED",FontSize=12,FontWeight=FontWeight.Bold};
 readonly Button unlock=new(){HorizontalAlignment=HorizontalAlignment.Stretch,Height=46};
 readonly Button hello=new(){Content="Use device authentication",HorizontalAlignment=HorizontalAlignment.Stretch};
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
 TrayIcon? tray;readonly CancellationTokenSource shutdown=new();
 public GuardWindow(IClassicDesktopStyleApplicationLifetime desktop){
  lifetime=desktop;Title="Desktop Privacy · Mac beta";Width=400;Height=600;CanResize=false;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontSize=14;
  Directory.CreateDirectory(folder);
  try{options=GuardOptions.Load(OptionsFile);if(File.Exists(PinFile)){credential=File.ReadAllLines(PinFile);if(credential.Length!=2||Convert.FromBase64String(credential[0]).Length!=32||Convert.FromBase64String(credential[1]).Length!=32)throw new Exception("Invalid PIN file");}}
  catch(Exception e){status.Text="Configuration error: "+e.Message;throw new InvalidOperationException("Repair the local configuration before starting the guard.",e);}
  setup=credential==null;
  try{string theme=File.ReadAllText(Path.Combine(folder,"theme.config")).Trim();Application.Current!.RequestedThemeVariant=theme=="Light"?ThemeVariant.Light:theme=="Dark"?ThemeVariant.Dark:ThemeVariant.Default;}catch{}
  try{string selected=File.ReadAllText(Path.Combine(folder,"app-path.config")).Trim();target.Select(selected);}catch{foreach(var path in new[]{"/Applications/ChatGPT.app","/Applications/ChatGPT Classic.app",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Applications/ChatGPT.app")})if(Directory.Exists(path)){target.Select(path);break;}}
  var reveal=new Button(){Content="Hold Show",HorizontalAlignment=HorizontalAlignment.Right};
  reveal.PointerPressed+=(s,e)=>{pin.PasswordChar=repeat.PasswordChar='\0';e.Pointer.Capture(reveal);};
  reveal.PointerReleased+=(s,e)=>{Mask();e.Pointer.Capture(null);};reveal.PointerExited+=(s,e)=>Mask();reveal.PointerCaptureLost+=(s,e)=>Mask();reveal.LostFocus+=(s,e)=>Mask();
  reveal.KeyDown+=(s,e)=>{if(e.Key==Key.Space){pin.PasswordChar=repeat.PasswordChar='\0';e.Handled=true;}};reveal.KeyUp+=(s,e)=>Mask();Deactivated+=(s,e)=>Mask();
  unlock.Click+=(s,e)=>UnlockPin();pin.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)UnlockPin();};hello.Click+=async(s,e)=>await AuthenticateDevice();
  var choose=Button("Choose ChatGPT app",async()=>await ChooseApp());
  var settings=Button("Settings",()=>{ShowSettings();return Task.CompletedTask;});
  var lockNow=Button("Lock now",()=>{Lock("Locked manually");return Task.CompletedTask;});
  var quit=Button("Exit guard",()=>{PromptExit();return Task.CompletedTask;});
  var content=new StackPanel{Spacing=14,Margin=new Thickness(24),Children={new TextBlock{Text="DESKTOP PRIVACY",FontWeight=FontWeight.Bold,FontSize=13},badge,new TextBlock{Text="Your space. Kept private.",FontSize=22,FontWeight=FontWeight.Bold},status,pin,repeat,reveal,unlock,hello,new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Children={lockNow,settings,quit}},appLabel,choose,Button("Open Accessibility settings",()=>{MacTarget.Start("/usr/bin/open","x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility");return Task.CompletedTask;}),new TextBlock{Text="Early Mac beta · Accessibility access required.\nPolling may briefly expose a reopened window.",FontSize=11,TextWrapping=TextWrapping.Wrap}}};
  Content=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
  ApplySize();Render();
  using(var image=Assembly.GetExecutingAssembly().GetManifestResourceStream("DesktopPrivacy.icon.png")){if(image!=null){Icon=new WindowIcon(image);tray=new TrayIcon{Icon=Icon,ToolTipText="Desktop Privacy · Locked"};var menu=new NativeMenu();var open=new NativeMenuItem("Open Desktop Privacy");open.Click+=(s,e)=>BringForward();menu.Add(open);var item=new NativeMenuItem("Lock now");item.Click+=(s,e)=>Lock("Locked from menu bar");menu.Add(item);var exit=new NativeMenuItem("Exit (requires PIN)");exit.Click+=(s,e)=>PromptExit();menu.Add(exit);tray.Menu=menu;tray.Clicked+=(s,e)=>BringForward();TrayIcon.SetIcons(Application.Current!,new TrayIcons{tray});}}
  Closing+=(s,e)=>{if(!quitting){e.Cancel=true;Mask();Hide();}};
  Opened+=(s,e)=>{if(started)return;started=true;lastTick=DateTime.UtcNow;timer.Tick+=(s,e)=>Tick();timer.Start();if(Environment.GetCommandLineArgs().Contains("--startup")&&!setup)Hide();};
 }
 static Button Button(string text,Func<Task> action){var b=new Button{Content=text};b.Click+=async(s,e)=>{try{await action();}catch(Exception ex){Console.Error.WriteLine(ex.Message);}};return b;}
 void Mask(){pin.PasswordChar=repeat.PasswordChar='●';}
 void BringForward(){Show();WindowState=WindowState.Normal;Activate();pin.Focus();}
 void ApplySize(){Width=options.Layout=="Comfortable"?460:400;Height=options.Layout=="Comfortable"?690:600;}
 void Render(){badge.Text=setup?"SETUP":unlocked?"UNLOCKED":"LOCKED";repeat.IsVisible=setup;unlock.Content=setup?"Create PIN":$"Unlock ChatGPT · {options.SessionMinutes} min";unlock.IsEnabled=!unlocked;hello.IsVisible=!setup;hello.IsEnabled=options.HelloEnabled&&!unlocked&&!busy;appLabel.Text=target.AppPath.Length==0?"Choose your installed ChatGPT app first.":target.AppPath;status.Text=setup?"Create a PIN of 6–32 digits and repeat it.":reason+".\nEnter your guard PIN to continue.";}
 bool Verify(string text){if(DateTime.UtcNow<retry){status.Text="Wait before trying again.";return false;}if(credential==null)return false;bool valid=false;try{valid=CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(PinCrypto.Hash(text,Convert.FromBase64String(credential[0]))),Convert.FromBase64String(credential[1]));}catch{valid=false;}if(!valid){if(++failures>=5){retry=DateTime.UtcNow.AddSeconds(60);failures=0;}status.Text="Incorrect PIN. Five failures cause a 60-second wait.";}else failures=0;return valid;}
 void UnlockPin(){try{if(target.AppPath.Length==0)throw new Exception("Choose your installed ChatGPT app first.");if(!target.Trusted)throw new Exception("Enable Desktop Privacy in Accessibility settings first.");string text=pin.Text??"";if(setup){if(!PinStore.Valid(text)||text!=repeat.Text)throw new Exception("Both PIN entries must match and contain 6–32 digits.");PinStore.Save(PinFile,text);credential=File.ReadAllLines(PinFile);setup=false;repeat.Text="";Lock("PIN created");return;}pin.Text="";if(Verify(text))UnlockAccess();}catch(Exception e){status.Text=e.Message;}}
 void UnlockAccess(){if(!target.Trusted){status.Text="Accessibility permission is required.";return;}generation++;unlocked=true;expires=DateTime.UtcNow.AddMinutes(options.SessionMinutes);windowState.Reset();Mask();pin.Text="";Render();try{target.Restore();windowState.ShouldLock(target.Snapshot().Windows);Hide();}catch(Exception e){Lock("Could not restore ChatGPT");status.Text=e.Message;}}
 void Lock(string cause){generation++;unlocked=false;reason=cause;windowState.Reset();Mask();pin.Text="";Render();}
 void Tick(){if(setup||target.AppPath.Length==0)return;var now=DateTime.UtcNow;try{
  if(unlocked&&(now-lastTick).TotalSeconds>5)Lock("Sleep, resume or delayed monitoring");
  var snapshot=target.Snapshot();if(unlocked){if(now>=expires)Lock("Access time expired");else if(target.IdleSeconds>=options.IdleMinutes*60)Lock("Locked after inactivity");else if(windowState.ShouldLock(snapshot.Windows))Lock(windowState.LastReason);else{if(tray!=null)tray.ToolTipText="Desktop Privacy · "+GuardOptions.Countdown(expires-now)+" left";return;}}
  if(tray!=null)tray.ToolTipText="Desktop Privacy · Locked";
  if(snapshot.Windows.Any(w=>w.Visible)){bool requested=snapshot.Foreground;if(!target.Hide())throw new Exception("Could not hide ChatGPT. Protection needs attention.");if(requested)BringForward();}
 }catch(Exception e){if(unlocked)Lock("Window monitoring unavailable");status.Text="PROTECTION NEEDS ATTENTION\n"+e.Message;}finally{lastTick=now;}}
 async Task ChooseApp(){if(!setup){status.Text="Change the protected app through Settings with your PIN.";return;}try{var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{Title="Choose ChatGPT.app",AllowMultiple=false,FileTypeFilter=[new FilePickerFileType("Mac application"){AppleUniformTypeIdentifiers=["com.apple.application-bundle"],Patterns=["*.app"]}]});if(files.Count>0){target.Select(files[0].Path.LocalPath);AtomicText.Save(Path.Combine(folder,"app-path.config"),[target.AppPath]);Render();}}catch(Exception e){status.Text=e.Message;}}
 async Task AuthenticateDevice(){if(busy||!options.HelloEnabled||setup||unlocked)return;int expected=generation;busy=true;hello.IsEnabled=false;try{var helper=Path.Combine(AppContext.BaseDirectory,"DeviceAuth");var process=new Process{StartInfo=new ProcessStartInfo(helper){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true}};using(process){process.Start();using var timeout=CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);timeout.CancelAfter(TimeSpan.FromMinutes(2));try{await process.WaitForExitAsync(timeout.Token);}catch{if(!process.HasExited)process.Kill();throw;}if(expected!=generation){status.Text="Lock state changed. Unlock again.";return;}if(process.ExitCode==0)UnlockAccess();else status.Text="Device authentication canceled or unavailable. Use your guard PIN.";}}catch{status.Text="Device authentication could not finish. Use your guard PIN.";}finally{busy=false;hello.IsEnabled=options.HelloEnabled&&!unlocked;}}
 void ShowSettings(){if(setup){status.Text="Create your PIN first.";return;}var dialog=new Window{Title="Desktop Privacy · Settings",Width=420,Height=560,CanResize=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var session=new NumericUpDown{Minimum=1,Maximum=480,Value=options.SessionMinutes};var idle=new NumericUpDown{Minimum=1,Maximum=120,Value=options.IdleMinutes};var layout=new ComboBox{ItemsSource=new[]{"Compact","Comfortable"},SelectedItem=options.Layout};var theme=new ComboBox{ItemsSource=new[]{"System","Light","Dark"},SelectedIndex=0};var auth=new CheckBox{Content="Allow device authentication",IsChecked=options.HelloEnabled};var login=new CheckBox{Content="Start at login",IsChecked=File.Exists(LoginFile)};var current=new TextBox{PasswordChar='●',Watermark="Current guard PIN"};var next=new TextBox{PasswordChar='●',Watermark="New PIN (optional)"};var again=new TextBox{PasswordChar='●',Watermark="Repeat new PIN"};var error=new TextBlock{TextWrapping=TextWrapping.Wrap};var save=new Button{Content="Save and lock"};
  save.Click+=(s,e)=>{try{if(!Verify(current.Text??""))throw new Exception("Current guard PIN incorrect or retry delay active.");if((next.Text??"").Length>0|| (again.Text??"").Length>0){if(!PinStore.Valid(next.Text??"")||next.Text!=again.Text)throw new Exception("New PIN entries must match and contain 6–32 digits.");PinStore.Save(PinFile,next.Text!);credential=File.ReadAllLines(PinFile);}var updated=new GuardOptions{SessionMinutes=(int)(session.Value??30),IdleMinutes=(int)(idle.Value??2),Layout=layout.SelectedItem?.ToString()??"Compact",HelloEnabled=auth.IsChecked==true};updated.Validate();SetLogin(login.IsChecked==true);updated.Save(OptionsFile);options=updated;Application.Current!.RequestedThemeVariant=theme.SelectedIndex==1?ThemeVariant.Light:theme.SelectedIndex==2?ThemeVariant.Dark:ThemeVariant.Default;AtomicText.Save(Path.Combine(folder,"theme.config"),[theme.SelectedItem?.ToString()??"System"]);ApplySize();Lock("Settings updated");dialog.Close();}catch(Exception ex){error.Text=ex.Message;}finally{current.Text="";}};
  var changeApp=Button("Change protected ChatGPT app",async()=>{if(!Verify(current.Text??"")){error.Text="Enter your current guard PIN first.";return;}try{var chosen=await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{Title="Choose ChatGPT.app",FileTypeFilter=[new FilePickerFileType("Mac application"){AppleUniformTypeIdentifiers=["com.apple.application-bundle"],Patterns=["*.app"]}]});if(chosen.Count>0){target.Select(chosen[0].Path.LocalPath);AtomicText.Save(Path.Combine(folder,"app-path.config"),[target.AppPath]);Lock("Protected app changed");}}catch(Exception ex){error.Text=ex.Message;}current.Text="";});
  dialog.Content=new ScrollViewer{Content=new StackPanel{Margin=new Thickness(20),Spacing=10,Children={new TextBlock{Text="Access minutes / idle minutes"},session,idle,layout,theme,auth,new TextBlock{Text="Device authentication accepts this Mac account's Touch ID or login password. Off by default.",TextWrapping=TextWrapping.Wrap,FontSize=11},login,current,next,again,changeApp,error,save}}};dialog.ShowDialog(this);
 }
 string LoginFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library/LaunchAgents/io.github.jabireruvathkhub.desktopprivacy.plist");
 void SetLogin(bool enable){if(!enable){if(File.Exists(LoginFile))File.Delete(LoginFile);return;}string path=AppContext.BaseDirectory.TrimEnd('/');int index=path.IndexOf(".app/Contents/MacOS",StringComparison.Ordinal);if(index<0)throw new Exception("Start at login requires the installed .app bundle.");path=path[..(index+4)];Directory.CreateDirectory(Path.GetDirectoryName(LoginFile)!);var document=new XDocument(new XDeclaration("1.0","UTF-8",null),new XElement("plist",new XAttribute("version","1.0"),new XElement("dict",new XElement("key","Label"),new XElement("string","io.github.jabireruvathkhub.desktopprivacy"),new XElement("key","ProgramArguments"),new XElement("array",new[]{"/usr/bin/open","-a",path,"--args","--startup"}.Select(a=>new XElement("string",a))),new XElement("key","RunAtLoad"),new XElement("true"))));AtomicText.Save(LoginFile,[document.ToString()]);}
 void PromptExit(){if(setup){quitting=true;timer.Stop();shutdown.Cancel();tray?.Dispose();target.Dispose();lifetime.Shutdown();return;}BringForward();var dialog=new Window{Title="Exit guard",Width=340,Height=200,CanResize=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};var entered=new TextBox{PasswordChar='●',Watermark="Guard PIN"};var error=new TextBlock{TextWrapping=TextWrapping.Wrap};var exit=new Button{Content="Verify PIN and exit"};exit.Click+=(s,e)=>{if(!Verify(entered.Text??"")){entered.Text="";error.Text="PIN incorrect or retry delay active.";return;}try{target.Restore();}catch{}quitting=true;timer.Stop();shutdown.Cancel();tray?.Dispose();target.Dispose();dialog.Close();lifetime.Shutdown();};dialog.Content=new StackPanel{Margin=new Thickness(20),Spacing=10,Children={entered,error,exit}};dialog.ShowDialog(this);}
}
