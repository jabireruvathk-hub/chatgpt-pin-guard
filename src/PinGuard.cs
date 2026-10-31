using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

static class Program {
 [STAThread] static void Main(string[] args) {
  try{NativeWindows.SetProcessDPIAware();}catch{}
  Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length>0 && args[0]=="--minimize-test"){MinimizeTests.Run();return;}
  if(args.Length>0 && args[0]=="--feature-test"){try{FeatureTests.Run();}catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"feature-tests-error.txt"),ex.ToString());Environment.Exit(1);}return;}
  if(args.Length>0 && args[0]=="--settings-preview") {
   Application.EnableVisualStyles();using(var f=new SettingsDialog(new GuardOptions(),true,true,true)){f.Show();Application.DoEvents();using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings.png"));}f.Dispose();}return;
  }
  if(args.Length>0 && args[0]=="--preview") {
   Application.EnableVisualStyles();using(var f=new Guard(true)){f.Show();Application.DoEvents();foreach(string mode in new[]{"Light","Dark","System"}){f.PreviewTheme(mode);Application.DoEvents();using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-"+mode.ToLowerInvariant()+".png"));}}f.Dispose();}return;
  }
  if(args.Length>0 && args[0]=="--window-test") {
   using(var f=new Form()) {
    f.Show();Application.DoEvents();IntPtr h=f.Handle;NativeWindows.ShowWindow(h,5);
    if(!NativeWindows.Visible(h))Environment.Exit(2);
    NativeWindows.ShowWindow(h,0);if(NativeWindows.Visible(h))Environment.Exit(3);
    NativeWindows.ShowWindow(h,9);if(!NativeWindows.Visible(h))Environment.Exit(4);
    f.Close();
   }
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window-test.txt"),"PASS: native window hide and restore, without terminating its process.");return;
  }
  if(args.Length>0 && args[0]=="--self-test") {
   byte[] salt=new byte[32]; using(var r=RandomNumberGenerator.Create())r.GetBytes(salt);
   string a=Hash("12345678",salt),b=Hash("12345678",salt),c=Hash("87654321",salt);
   if(a!=b || a==c) Environment.Exit(1);
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"self-test.txt"),"PASS: PIN derivation, correct PIN and incorrect PIN checks.");return;
  }
  bool first; using(var mutex=new Mutex(true,"Local\\ChatGPTPinGuard",out first)) {
   if(!first){MessageBox.Show("PIN Guard is already running. Double-click its system tray icon (check the hidden icons arrow).");return;}
   Application.EnableVisualStyles();Application.Run(new Guard(false,args.Length>0 && args[0]=="--startup"));
  }
 }
 internal static string Hash(string pin,byte[] salt) {
  using(var k=new Rfc2898DeriveBytes(pin,salt,200000,HashAlgorithmName.SHA256))return Convert.ToBase64String(k.GetBytes(32));
 }
}
static class NativeWindows {
 [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window,int id);
 [DllImport("wtsapi32.dll",SetLastError=true)] internal static extern bool WTSRegisterSessionNotification(IntPtr window,uint flags);
 [DllImport("wtsapi32.dll")] internal static extern bool WTSUnRegisterSessionNotification(IntPtr window);
 [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
 [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
 internal delegate bool Visitor(IntPtr window,IntPtr param);
 [DllImport("user32.dll")] internal static extern bool EnumWindows(Visitor callback,IntPtr param);
 [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll",EntryPoint="IsWindowVisible")] internal static extern bool Visible(IntPtr window);
 [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
 [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowTextLength(IntPtr window);
 [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
}
class Guard:Form {
 GuardOptions options=new GuardOptions();MinimizeLockState minimizeState=new MinimizeLockState();CloseOnGuardExit safety=new CloseOnGuardExit();ToolStripMenuItem safetyItem;
 readonly string optionsFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.config");
 Button settingsButton=new SoftButton();ToolStripMenuItem countdownItem;bool hotkeyReady,sessionReady;
 const int LockHotkey=0x5047;
 static Icon LoadIcon(int size){using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("GuardIcon"))return new Icon(stream,size,size);}
 internal static readonly string UiFont=ChooseFont();
 static string ChooseFont(){using(var fonts=new System.Drawing.Text.InstalledFontCollection()){foreach(var family in fonts.Families)if(family.Name=="Segoe UI Variable Text")return family.Name;}return "Segoe UI";}
 ComboBox theme=new ComboBox();Button[] themeButtons=new Button[3];
 Button startupButton=new SoftButton();bool startupEnabled;readonly bool startupLaunch;
 const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string StartupName="ChatGPT PIN Guard";
 static string StartupCommand(){return "\""+Application.ExecutablePath+"\" --startup";}
 bool ReadStartup(){using(var key=Registry.CurrentUser.OpenSubKey(StartupKey))return key!=null && string.Equals(key.GetValue(StartupName) as string,StartupCommand(),StringComparison.OrdinalIgnoreCase);}
 void ToggleStartup(){
  if(preview)return;
  try{using(var key=Registry.CurrentUser.CreateSubKey(StartupKey)){if(startupEnabled)key.DeleteValue(StartupName,false);else key.SetValue(StartupName,StartupCommand(),RegistryValueKind.String);}startupEnabled=ReadStartup();ApplyTheme();}
  catch(Exception ex){MessageBox.Show(this,"Could not change Windows startup: "+ex.Message);}
 }
 string themeMode="System";bool dark;DateTime themeCheck=DateTime.MinValue;
 readonly string themeFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme.config");
 ContextMenuStrip trayMenu;
 [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO {public uint cbSize; public uint dwTime;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
 readonly string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pin.config");
 TextBox pin=new TextBox(),confirm=new TextBox();Label status=new Label(),detail=new Label(),heading=new Label(),badge=new Label(),confirmLabel=new Label();Button action=new SoftButton(),lockButton=new SoftButton();
 readonly bool preview;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 NotifyIcon tray=new NotifyIcon();
 Dictionary<IntPtr,uint> hidden=new Dictionary<IntPtr,uint>();
 string salt,hash;bool setup,unlocked,exitAllowed;int failures;DateTime retry=DateTime.MinValue,expires;
 public Guard(bool previewMode=false,bool startInTray=false){
  preview=previewMode;startupLaunch=startInTray;
  Text="Desktop Privacy";Icon=LoadIcon(48);ClientSize=new Size(500,798);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  Font=new Font(UiFont,10);BackColor=ColorTranslator.FromHtml("#F3F2EC");ForeColor=ColorTranslator.FromHtml("#182D2A");
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;
  var brand=MakeLabel("DESKTOP PRIVACY",32,26,300,24,10,FontStyle.Bold);Controls.Add(brand);
  badge=MakeLabel("LOCKED",365,26,103,25,9,FontStyle.Bold);badge.TextAlign=ContentAlignment.MiddleRight;badge.ForeColor=ColorTranslator.FromHtml("#42685E");Controls.Add(badge);
  var card=new SoftPanel();card.Name="card";card.SetBounds(24,76,452,490);card.BackColor=Color.White;Controls.Add(card);
  var symbol=new LockSymbol();symbol.SetBounds(28,26,54,54);card.Controls.Add(symbol);
  heading=MakeLabel("Your space.\nKept private.",28,98,396,100,27,FontStyle.Bold);card.Controls.Add(heading);
  status=MakeLabel("Enter your PIN to return to ChatGPT.",28,202,396,46,10,FontStyle.Regular);status.ForeColor=ColorTranslator.FromHtml("#596C66");card.Controls.Add(status);
  var pinLabel=MakeLabel("YOUR PIN",28,254,396,21,8,FontStyle.Bold);card.Controls.Add(pinLabel);
  var pinBox=new SoftPanel();pinBox.Name="input";pinBox.SetBounds(28,281,396,50);pinBox.BackColor=ColorTranslator.FromHtml("#F3F5F2");card.Controls.Add(pinBox);
  pin.SetBounds(15,11,365,30);pin.Font=new Font(UiFont,17);pin.BorderStyle=BorderStyle.None;pin.BackColor=pinBox.BackColor;pin.UseSystemPasswordChar=true;pin.MaxLength=32;pin.AccessibleName="Your PIN";pinBox.Controls.Add(pin);
  confirmLabel=MakeLabel("CONFIRM PIN",28,337,396,19,8,FontStyle.Bold);card.Controls.Add(confirmLabel);
  confirm.SetBounds(28,359,396,28);confirm.Font=new Font(UiFont,14);confirm.UseSystemPasswordChar=true;confirm.MaxLength=32;confirm.AccessibleName="Confirm PIN";card.Controls.Add(confirm);
  action.SetBounds(28,354,396,52);action.BackColor=ColorTranslator.FromHtml("#174E40");action.ForeColor=Color.White;action.Font=new Font(UiFont,11,FontStyle.Bold);action.Click+=(s,e)=>Submit();card.Controls.Add(action);AcceptButton=action;
  lockButton.Text="Lock now";lockButton.SetBounds(28,418,396,38);lockButton.BackColor=Color.White;lockButton.ForeColor=ColorTranslator.FromHtml("#42685E");lockButton.Click+=(s,e)=>Lock();card.Controls.Add(lockButton);
  lockButton.Width=190;settingsButton.Text="Settings";settingsButton.SetBounds(234,418,190,38);settingsButton.Click+=(s,e)=>OpenSettings();card.Controls.Add(settingsButton);
  detail=MakeLabel("30-minute access  /  Locks after 2 minutes idle\nRuns quietly in your system tray",32,584,436,46,9,FontStyle.Regular);detail.ForeColor=ColorTranslator.FromHtml("#596C66");detail.TextAlign=ContentAlignment.MiddleCenter;Controls.Add(detail);
  var tips=new ToolTip();tips.SetToolTip(brand,"Local privacy guard. Someone sharing your Windows account can bypass it using Task Manager or file changes.");
  Controls.Add(MakeLabel("APPEARANCE",32,654,190,24,9,FontStyle.Bold));
  theme.Items.AddRange(new object[]{"Light","Dark","System"});
  for(int i=0;i<3;i++){string choice=theme.Items[i].ToString();var button=new SoftButton();button.SetBounds(32+i*149,684,138,34);button.Font=new Font(UiFont,10);button.AccessibleName="Appearance: "+choice;button.Text=choice;button.Click+=(s,e)=>{theme.SelectedItem=choice;};themeButtons[i]=button;Controls.Add(button);}
  Controls.Add(MakeLabel("Start with Windows",32,750,260,26,10,FontStyle.Regular));
  startupButton.SetBounds(350,742,118,38);startupButton.Font=new Font(UiFont,10,FontStyle.Bold);startupButton.AccessibleName="Start with Windows";startupButton.AccessibleRole=AccessibleRole.CheckButton;startupButton.Click+=(s,e)=>ToggleStartup();Controls.Add(startupButton);
  if(!preview){try{startupEnabled=ReadStartup();}catch{startupButton.Enabled=false;}}
  // Keep settings reachable on smaller screens and at larger Windows text scales.
  AutoScroll=true;AutoScrollMinSize=new Size(500,798);
  int available=Screen.FromControl(this).WorkingArea.Height-80;if(available<ClientSize.Height)ClientSize=new Size(520,Math.Max(400,available));
  if(!preview){try{string saved=File.ReadAllText(themeFile).Trim();if(saved=="Light"||saved=="Dark"||saved=="System")themeMode=saved;}catch{}}
  theme.SelectedItem=themeMode;
  theme.SelectedIndexChanged+=(s,e)=>{themeMode=theme.SelectedItem.ToString();ApplyTheme();if(!preview)try{File.WriteAllText(themeFile,themeMode);}catch(Exception ex){MessageBox.Show(this,"Theme changed, but could not be saved: "+ex.Message);}};
  ApplyTheme();
  if(preview){setup=false;Render();return;}
  try{options=GuardOptions.Load(optionsFile);}catch{MessageBox.Show(this,"Saved timeouts could not be read. Using 30 minutes access and 2 minutes idle.");}
  try {if(File.Exists(file)){var lines=File.ReadAllLines(file);salt=lines[0];hash=lines[1];if(Convert.FromBase64String(salt).Length!=32 || Convert.FromBase64String(hash).Length!=32)throw new Exception();}else setup=true;}
  catch {MessageBox.Show("PIN configuration is damaged. Guard will exit; protection is not active.");exitAllowed=true;Shown+=(s,e)=>Close();return;}
  tray.Icon=LoadIcon(16);tray.Text="Desktop Privacy";tray.Visible=true;
  tray.DoubleClick+=(s,e)=>RestoreWindow();
  Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)HideToTray();};
  FormClosing+=(s,e)=>{if(!exitAllowed && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HideToTray();}};
  var menu=new ContextMenuStrip();trayMenu=menu;
  menu.Items.Add("Open Desktop Privacy",null,(s,e)=>RestoreWindow());
  menu.Items.Add("Lock now",null,(s,e)=>{if(!setup)Lock();});
  safetyItem=new ToolStripMenuItem("End-task protection: Off"){Enabled=false};menu.Items.Add(safetyItem);
  menu.Items.Add("Settings",null,(s,e)=>{RestoreWindow();OpenSettings();});
  countdownItem=new ToolStripMenuItem("Locked"){Enabled=false};menu.Items.Add(countdownItem);
  var quit=menu.Items.Add("Exit guard (requires PIN)");quit.Click+=(s,e)=>{if(unlocked){try{safety.NormalExit();RestoreHidden();exitAllowed=true;Close();}catch(Exception ex){MessageBox.Show(this,"Could not safely release ChatGPT: "+ex.Message);}}else{RestoreWindow();MessageBox.Show(this,"Unlock with your PIN first, then choose Exit guard again.");}};
  ContextMenuStrip=menu;tray.ContextMenuStrip=menu;
  FormClosed+=(s,e)=>{safety.Dispose();timer.Stop();timer.Dispose();tray.Visible=false;var oldIcon=tray.Icon;tray.Dispose();if(oldIcon!=null)oldIcon.Dispose();menu.Dispose();};
  ApplyTheme();
  timer.Interval=250;timer.Tick+=(s,e)=>Tick();timer.Start();Render();
  Shown+=(s,e)=>{if(startupLaunch && !setup)HideToTray();};
 }
 internal void PreviewTheme(string mode){theme.SelectedItem=mode;}
 static bool SystemDark(){try{using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))return k!=null && Convert.ToInt32(k.GetValue("AppsUseLightTheme",1))==0;}catch{return false;}}
 void PaintControls(Control parent,Color ink,Color surface,Color input){foreach(Control c in parent.Controls){c.ForeColor=ink;if(c is SoftPanel)c.BackColor=c.Name=="card"?surface:input;else if(c is TextBox)c.BackColor=input;else if(c is LockSymbol){c.BackColor=surface;c.ForeColor=dark?Color.FromArgb(153,220,183):Color.FromArgb(23,78,64);}PaintControls(c,ink,surface,input);}}
 void ApplyTheme(){
  dark=themeMode=="Dark"||(themeMode=="System"&&SystemDark());
  Color ink=ColorTranslator.FromHtml(dark?"#EDF3EF":"#182D2A"),surface=ColorTranslator.FromHtml(dark?"#1D2A26":"#FFFFFF"),input=ColorTranslator.FromHtml(dark?"#293B33":"#F3F5F2"),muted=ColorTranslator.FromHtml(dark?"#B1C4B8":"#596C66");
  BackColor=ColorTranslator.FromHtml(dark?"#111B17":"#F3F2EC");ForeColor=ink;PaintControls(this,ink,surface,input);
  status.ForeColor=detail.ForeColor=muted;badge.ForeColor=dark?Color.FromArgb(153,220,183):Color.FromArgb(66,104,94);
  action.BackColor=ColorTranslator.FromHtml(dark?"#A8DFC0":"#174E40");action.ForeColor=dark?Color.FromArgb(18,48,35):Color.White;
  lockButton.BackColor=settingsButton.BackColor=surface;lockButton.ForeColor=settingsButton.ForeColor=badge.ForeColor;theme.BackColor=input;theme.ForeColor=ink;
  startupButton.Text=startupEnabled?"●  On":"Off";startupButton.BackColor=startupEnabled?action.BackColor:surface;startupButton.ForeColor=startupEnabled?action.ForeColor:ink;startupButton.AccessibleDescription=startupEnabled?"Enabled: starts locked in the tray when you sign in":"Disabled: start the guard manually";
  for(int i=0;i<themeButtons.Length;i++){var b=themeButtons[i];if(b==null)continue;bool selected=themeMode==theme.Items[i].ToString();b.Text=(selected?"●  ":"")+theme.Items[i].ToString();b.BackColor=selected?action.BackColor:surface;b.ForeColor=selected?action.ForeColor:ink;}
  if(trayMenu!=null){trayMenu.BackColor=surface;trayMenu.ForeColor=ink;trayMenu.Renderer=new ToolStripProfessionalRenderer(new ThemeMenuColors(surface,input));foreach(ToolStripItem item in trayMenu.Items)item.ForeColor=ink;}
  if(IsHandleCreated)UpdateCaption();Invalidate(true);
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);UpdateCaption();if(!preview){hotkeyReady=NativeWindows.RegisterHotKey(Handle,LockHotkey,0x4003,0x4B);sessionReady=NativeWindows.WTSRegisterSessionNotification(Handle,0);}}
 protected override void OnHandleDestroyed(EventArgs e){if(!preview){NativeWindows.UnregisterHotKey(Handle,LockHotkey);NativeWindows.WTSUnRegisterSessionNotification(Handle);}base.OnHandleDestroyed(e);}
 protected override void WndProc(ref Message m){
  if(!preview && !setup){
   if(m.Msg==0x312 && m.WParam.ToInt32()==LockHotkey){Lock();return;}
   if(GuardOptions.IsPrivacyEvent(m.Msg,m.WParam.ToInt32()))Lock();
  }
  base.WndProc(ref m);
 }
 void UpdateCaption(){try{int mode=dark?1:0;NativeWindows.DwmSetWindowAttribute(Handle,20,ref mode,4);int bg=ColorTranslator.ToWin32(BackColor),fg=ColorTranslator.ToWin32(ForeColor);NativeWindows.DwmSetWindowAttribute(Handle,35,ref bg,4);NativeWindows.DwmSetWindowAttribute(Handle,36,ref fg,4);}catch{}}
 void HideToTray(){ShowInTaskbar=false;Hide();}
 void RestoreWindow(){ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();pin.Focus();}
 void Render(){
  badge.Text=setup?"SETUP":unlocked?"UNLOCKED":"LOCKED";
  heading.Text=setup?"A little privacy.\nJust for you.":unlocked?"Welcome back.":"Your space.\nKept private.";
  confirmLabel.Visible=setup;
  action.Top=setup?405:354;lockButton.Top=settingsButton.Top=setup?460:418;
  UpdateCountdown();
  status.Text=setup?"Create a PIN (6-32 digits), then repeat it below.":unlocked?"ChatGPT is ready. Your access lasts up to "+options.SessionMinutes+" minutes.":"Enter your PIN to return to ChatGPT.";
  detail.Text="Locks when minimized or after "+options.IdleMinutes+" minutes idle\n"+(preview||hotkeyReady?"Ctrl + Alt + K to lock instantly":"Shortcut unavailable: Ctrl + Alt + K is in use");
  confirm.Visible=setup;pin.Enabled=!unlocked;action.Enabled=!unlocked;action.Text=setup?"Create PIN":"Unlock ChatGPT  →  "+options.SessionMinutes+" min";lockButton.Enabled=!setup;lockButton.Visible=settingsButton.Visible=!setup;
 }
 void Submit(){
  if(DateTime.UtcNow<retry){status.Text="Too many attempts. Wait "+Math.Ceiling((retry-DateTime.UtcNow).TotalSeconds)+" seconds.";return;}
  if(setup){
   if(!System.Text.RegularExpressions.Regex.IsMatch(pin.Text,@"\A[0-9]{6,32}\z")||pin.Text!=confirm.Text){status.Text="Use 6-32 digits; both entries must match.";return;}
   try{PinStore.Save(file,pin.Text);var lines=File.ReadAllLines(file);salt=lines[0];hash=lines[1];}catch(Exception ex){MessageBox.Show("Could not save PIN: "+ex.Message);return;}
   setup=false;pin.Clear();confirm.Clear();Lock();return;
  }
  string failure;if(!CheckPin(pin.Text,out failure)){pin.Clear();status.Text=failure;return;}
  pin.Clear();unlocked=true;expires=DateTime.UtcNow.AddMinutes(options.SessionMinutes);Render();
  minimizeState.Reset();RestoreChatGPT();minimizeState.ShouldLock(AppWindowReader.Scan(AppWindowReader.ChatGptPids()));
 }
 bool CheckPin(string candidate,out string error){
  error="";if(DateTime.UtcNow<retry){error="Too many attempts. Please wait "+Math.Ceiling((retry-DateTime.UtcNow).TotalSeconds)+" seconds.";return false;}
  if(Program.Hash(candidate,Convert.FromBase64String(salt))!=hash){failures++;if(failures>=5){retry=DateTime.UtcNow.AddSeconds(60);failures=0;}error="Incorrect current PIN.";return false;}failures=0;return true;
 }
 void UpdateCountdown(){string text=setup?"Set up your PIN":unlocked?"Unlocked · "+GuardOptions.Countdown(expires-DateTime.UtcNow)+" left":"Locked";tray.Text="Desktop Privacy · "+text;if(countdownItem!=null)countdownItem.Text=text;}
 void OpenSettings(){
  if(setup){MessageBox.Show(this,"Create your PIN first.");return;}
  using(var dialog=new SettingsDialog(options,dark,hotkeyReady,sessionReady)){
   dialog.SaveRequested=()=>{
    string error;if(!CheckPin(dialog.CurrentPin,out error))return error;
    if(dialog.NewPin.Length>0 && (!PinStore.Valid(dialog.NewPin)||dialog.NewPin!=dialog.ConfirmPin))return "New PIN must be 6-32 digits and both entries must match.";
    try{
     var updated=new GuardOptions(){SessionMinutes=dialog.SessionMinutes,IdleMinutes=dialog.IdleMinutes,CloseOnEnd=dialog.CloseOnEnd};
     if(dialog.NewPin.Length>0){PinStore.Save(file,dialog.NewPin);var lines=File.ReadAllLines(file);salt=lines[0];hash=lines[1];}
     updated.Save(optionsFile);options=updated;Lock();return null;
    }catch(Exception ex){return "Could not save settings: "+ex.Message;}
   };
   dialog.ShowDialog(this);
  }
 }
 void Lock(){unlocked=false;minimizeState.Reset();pin.Clear();Render();Tick();}
 void Tick(){
  if(DateTime.UtcNow>=themeCheck){themeCheck=DateTime.UtcNow.AddSeconds(2);if(themeMode=="System"&&dark!=SystemDark())ApplyTheme();}
  if(setup)return;
  safety.Update(options.CloseOnEnd);if(safetyItem!=null)safetyItem.Text=safety.Status;
  UpdateCountdown();
  var ids=AppWindowReader.ChatGptPids();var windows=AppWindowReader.Scan(ids);
  if(unlocked){var info=new LASTINPUTINFO();info.cbSize=(uint)Marshal.SizeOf(info);bool idle=GetLastInputInfo(ref info)&&unchecked((uint)Environment.TickCount-info.dwTime)>=(uint)(options.IdleMinutes*60000);
   if(DateTime.UtcNow>=expires||idle||minimizeState.ShouldLock(windows)){unlocked=false;minimizeState.Reset();pin.Clear();Render();}else return;
  }
  // Only foreground activation of ChatGPT itself can bring up the PIN window.
  // Background windows and other applications never trigger guard activation.
  bool requested=false;foreach(var w in windows)if(w.Visible&&!w.Minimized)requested=true;
  if(requested&&AppWindowReader.IsForegroundTarget(ids)){
   // Recheck immediately before activation, then show the PIN once and hide ChatGPT.
   if(AppWindowReader.IsForegroundTarget(ids))RestoreWindow();
  }
  foreach(var w in windows)if(w.Visible){hidden[w.Handle]=w.Pid;NativeWindows.ShowWindow(w.Handle,0);if(NativeWindows.Visible(w.Handle))status.Text="Could not hide a ChatGPT window. Protection needs attention.";}
 }
 void RestoreHidden(){
  foreach(var item in hidden){uint id;NativeWindows.GetWindowThreadProcessId(item.Key,out id);if(NativeWindows.IsWindow(item.Key)&&id==item.Value)NativeWindows.ShowWindow(item.Key,9);}
  hidden.Clear();
 }
 static Label MakeLabel(string text,int x,int y,int w,int h,float size,FontStyle style){return new Label(){Text=text,Bounds=new Rectangle(x,y,w,h),Font=new Font(UiFont,size,style),BackColor=Color.Transparent,UseCompatibleTextRendering=false};}
 void RestoreChatGPT(){
  HideToTray();RestoreHidden();
  bool found=false;
  var ids=new HashSet<uint>();foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){try{if(p.SessionId==Process.GetCurrentProcess().SessionId)ids.Add((uint)p.Id);}catch{}}
  NativeWindows.EnumWindows((h,param)=>{uint id;NativeWindows.GetWindowThreadProcessId(h,out id);if(ids.Contains(id)&&NativeWindows.Visible(h)&&NativeWindows.GetWindowTextLength(h)>0){NativeWindows.ShowWindow(h,3);NativeWindows.SetForegroundWindow(h);found=true;return false;}return true;},IntPtr.Zero);
  if(found)return;
  try {
   string script="$app = Get-StartApps | Where-Object { $_.Name -eq 'ChatGPT' } | Select-Object -First 1; if ($null -ne $app) { Start-Process explorer.exe -ArgumentList ('shell:AppsFolder\\' + $app.AppID) } else { Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show('ChatGPT shortcut was not found. Open the installed ChatGPT app manually. The guard is unlocked.') | Out-Null }";
   var start=new ProcessStartInfo("powershell.exe","-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script)));
   start.UseShellExecute=false;start.CreateNoWindow=true;start.WindowStyle=ProcessWindowStyle.Hidden;Process.Start(start);
  }catch(Exception ex){RestoreWindow();MessageBox.Show(this,"ChatGPT could not be launched: "+ex.Message);}
 }
}



static class Shapes {
 internal static GraphicsPath Round(Rectangle r,int radius){var p=new GraphicsPath();int d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
}
class SoftPanel:Panel {
 public SoftPanel(){DoubleBuffered=true;}
 protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?Color.White:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=Shapes.Round(new Rectangle(0,0,Width-1,Height-1),14))using(var brush=new SolidBrush(BackColor))e.Graphics.FillPath(brush,path);}
}
class SoftButton:Button {
 bool hover;
 public SoftButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;UseVisualStyleBackColor=false;DoubleBuffered=true;}
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Color fill=Enabled?(hover?ControlPaint.Light(BackColor,.12f):BackColor):Color.FromArgb(219,227,221);using(var path=Shapes.Round(new Rectangle(1,1,Width-3,Height-3),12))using(var b=new SolidBrush(fill))e.Graphics.FillPath(b,path);TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(95,116,106),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(5,5,Width-11,Height-11),ForeColor,fill);}
}
class LockSymbol:Control {
 public LockSymbol(){DoubleBuffered=true;BackColor=Color.White;}
 protected override void OnPaint(PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.Clear(BackColor);using(var bg=new SolidBrush(BackColor.GetBrightness()<.3f?Color.FromArgb(40,65,50):Color.FromArgb(230,239,232)))e.Graphics.FillEllipse(bg,0,0,52,52);using(var pen=new Pen(ForeColor,2)){e.Graphics.DrawArc(pen,18,12,16,20,180,180);using(var path=Shapes.Round(new Rectangle(14,23,24,19),4))e.Graphics.DrawPath(pen,path);e.Graphics.DrawLine(pen,26,30,26,35);}}
}

class ThemeMenuColors:ProfessionalColorTable {
 readonly Color surface,hover;
 internal ThemeMenuColors(Color s,Color h){surface=s;hover=h;UseSystemColors=false;}
 public override Color ToolStripDropDownBackground{get{return surface;}}
 public override Color ImageMarginGradientBegin{get{return surface;}}
 public override Color ImageMarginGradientMiddle{get{return surface;}}
 public override Color ImageMarginGradientEnd{get{return surface;}}
 public override Color MenuItemSelected{get{return hover;}}
 public override Color MenuItemBorder{get{return hover;}}
 public override Color MenuBorder{get{return hover;}}
}



static class AtomicText {
 internal static void Save(string path,string[] lines){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllLines(temp,lines);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
static class PinStore {
 internal static bool Valid(string pin){return System.Text.RegularExpressions.Regex.IsMatch(pin,@"\A[0-9]{6,32}\z");}
 internal static void Save(string path,string pin){if(!Valid(pin))throw new ArgumentException("PIN must contain 6-32 digits.");byte[] salt=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(salt);AtomicText.Save(path,new[]{Convert.ToBase64String(salt),Program.Hash(pin,salt)});}
}
class GuardOptions {
 internal static bool IsPrivacyEvent(int message,int reason){return (message==0x2B1&&(reason==7||reason==8))||(message==0x218&&(reason==4||reason==7||reason==18));}
 internal int SessionMinutes=30,IdleMinutes=2;internal bool CloseOnEnd=false;
 internal void Validate(){if(SessionMinutes<1||SessionMinutes>480||IdleMinutes<1||IdleMinutes>120)throw new ArgumentException("Access must be 1-480 minutes; idle timeout must be 1-120 minutes.");}
 internal void Save(string path){Validate();AtomicText.Save(path,new[]{SessionMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture),IdleMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture),CloseOnEnd.ToString()});}
 internal static GuardOptions Load(string path){var o=new GuardOptions();if(File.Exists(path)){var lines=File.ReadAllLines(path);o.SessionMinutes=int.Parse(lines[0]);o.IdleMinutes=int.Parse(lines[1]);if(lines.Length>2)o.CloseOnEnd=bool.Parse(lines[2]);}o.Validate();return o;}
 internal static string Countdown(TimeSpan remaining){long seconds=Math.Max(0,(long)Math.Ceiling(remaining.TotalSeconds));return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
}
class SettingsDialog:Form {
 CheckBox closeOnEnd=new CheckBox();
 NumericUpDown access=new NumericUpDown(),idle=new NumericUpDown();TextBox current=new TextBox(),next=new TextBox(),repeat=new TextBox();Label message;
 internal bool CloseOnEnd{get{return closeOnEnd.Checked;}}
 internal Func<string> SaveRequested;
 internal string CurrentPin{get{return current.Text;}}internal string NewPin{get{return next.Text;}}internal string ConfirmPin{get{return repeat.Text;}}
 internal int SessionMinutes{get{return (int)access.Value;}}internal int IdleMinutes{get{return (int)idle.Value;}}
 public SettingsDialog(GuardOptions options,bool dark,bool shortcut,bool session){
  Text="PIN Guard · Settings";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);ClientSize=new Size(460,620);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new Font(Guard.UiFont,10);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  Color ink=ColorTranslator.FromHtml(dark?"#EDF3EF":"#182D2A"),surface=ColorTranslator.FromHtml(dark?"#293B33":"#FFFFFF");BackColor=ColorTranslator.FromHtml(dark?"#111B17":"#F3F2EC");ForeColor=ink;
  AddLabel("Make it yours.",28,24,404,46,24,FontStyle.Bold);AddLabel("TIMEOUTS",28,84,404,22,9,FontStyle.Bold);
  AddLabel("Unlocked access (minutes)",28,117,290,28,10,FontStyle.Regular);AddLabel("Lock after PC idle (minutes)",28,157,290,28,10,FontStyle.Regular);
  access.SetBounds(330,116,102,30);access.Minimum=1;access.Maximum=480;access.Value=options.SessionMinutes;access.AccessibleName="Unlocked access in minutes";
  idle.SetBounds(330,156,102,30);idle.Minimum=1;idle.Maximum=120;idle.Value=options.IdleMinutes;idle.AccessibleName="Idle lock in minutes";
  Controls.Add(access);Controls.Add(idle);access.BackColor=idle.BackColor=surface;access.ForeColor=idle.ForeColor=ink;
  AddLabel("CURRENT PIN",28,212,404,23,9,FontStyle.Bold);AddPin(current,28,240,surface,ink,"Current PIN");
  AddLabel("NEW PIN  /  OPTIONAL",28,292,404,23,9,FontStyle.Bold);AddPin(next,28,320,surface,ink,"New PIN (optional)");
  AddLabel("CONFIRM NEW PIN",28,372,404,23,9,FontStyle.Bold);AddPin(repeat,28,400,surface,ink,"Confirm new PIN");
  AddLabel("Saving requires your current PIN and locks ChatGPT.\nLeave both new PIN fields empty to keep your PIN.",28,450,404,42,9,FontStyle.Regular);
  message=AddLabel("",28,496,404,42,9,FontStyle.Regular);message.ForeColor=dark?Color.FromArgb(255,184,160):Color.FromArgb(155,48,36);
  var save=new SoftButton(){Text="Save and lock",Bounds=new Rectangle(28,544,254,46),BackColor=ColorTranslator.FromHtml(dark?"#A8DFC0":"#174E40"),ForeColor=dark?Color.FromArgb(18,48,35):Color.White,Font=new Font(Guard.UiFont,11,FontStyle.Bold)};
  save.Click+=(s,e)=>{if(SaveRequested==null)return;if(next.Text.Length==0&&repeat.Text.Length>0){message.Text="Enter a new PIN or clear its confirmation.";return;}string error=SaveRequested();current.Clear();if(error!=null){message.Text=error;return;}next.Clear();repeat.Clear();DialogResult=DialogResult.OK;Close();};Controls.Add(save);AcceptButton=save;
  var cancel=new SoftButton(){Text="Cancel",Bounds=new Rectangle(294,544,138,46),BackColor=surface,ForeColor=ink};cancel.Click+=(s,e)=>Close();Controls.Add(cancel);CancelButton=cancel;
  string shortcutText=shortcut?"Ctrl + Alt + K · Instant lock":"Shortcut unavailable (already in use)";string sessionText=session?"Locks on Windows lock and sleep":"Session notifications unavailable; sleep and idle lock remain active";
  AddLabel(shortcutText+"\n"+sessionText,28,596,404,45,8,FontStyle.Regular);ClientSize=new Size(460,650);
  foreach(Control control in Controls)if(control.Top>=212)control.Top+=60;
  closeOnEnd.Text="Close ChatGPT if the guard is ended or crashes\nForce-closes attached processes; unsaved work may be lost.";closeOnEnd.SetBounds(28,196,404,60);closeOnEnd.Checked=options.CloseOnEnd;closeOnEnd.Font=new Font(Guard.UiFont,9);closeOnEnd.AccessibleName="Close ChatGPT when the guard is forcibly ended";Controls.Add(closeOnEnd);
  ClientSize=new Size(460,710);
  AutoScroll=true;AutoScrollMinSize=new Size(460,710);int available=Screen.FromControl(this).WorkingArea.Height-80;if(available<ClientSize.Height)ClientSize=new Size(480,Math.Max(400,available));
 }
 Label AddLabel(string text,int x,int y,int w,int h,float size,FontStyle style){var label=new Label(){Text=text,Bounds=new Rectangle(x,y,w,h),BackColor=Color.Transparent,Font=new Font(Guard.UiFont,size,style),UseCompatibleTextRendering=false};Controls.Add(label);return label;}
 void AddPin(TextBox box,int x,int y,Color bg,Color ink,string name){box.SetBounds(x,y,404,34);box.Font=new Font(Guard.UiFont,15);box.UseSystemPasswordChar=true;box.MaxLength=32;box.BackColor=bg;box.ForeColor=ink;box.AccessibleName=name;Controls.Add(box);}
}
static class FeatureTests {
 static void Check(bool value,string name){if(!value)throw new Exception("Failed: "+name);}
 internal static void Run(){string root=Path.Combine(Environment.CurrentDirectory,"work","PinGuardTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string settings=Path.Combine(root,"settings.config"),pin=Path.Combine(root,"pin.config");try{
  var defaults=GuardOptions.Load(settings);Check(defaults.SessionMinutes==30&&defaults.IdleMinutes==2,"default timeouts");
  new GuardOptions(){SessionMinutes=45,IdleMinutes=7,CloseOnEnd=true}.Save(settings);var read=GuardOptions.Load(settings);Check(read.SessionMinutes==45&&read.IdleMinutes==7&&read.CloseOnEnd,"timeout persistence");
  bool rejected=false;try{new GuardOptions(){SessionMinutes=0}.Save(settings);}catch(ArgumentException){rejected=true;}Check(rejected,"invalid timeout rejected");
  Check(GuardOptions.Countdown(TimeSpan.FromSeconds(61))=="01:01"&&GuardOptions.Countdown(TimeSpan.FromSeconds(-1))=="00:00","countdown boundaries");
  Check(GuardOptions.IsPrivacyEvent(0x2B1,7)&&GuardOptions.IsPrivacyEvent(0x218,4)&&GuardOptions.IsPrivacyEvent(0x218,18)&&!GuardOptions.IsPrivacyEvent(0x218,10),"session lock, sleep and resume event handling");
  PinStore.Save(pin,"12345678");var old=File.ReadAllLines(pin);PinStore.Save(pin,"87654321");var updated=File.ReadAllLines(pin);Check(old[0]!=updated[0],"fresh salt on PIN change");Check(Program.Hash("87654321",Convert.FromBase64String(updated[0]))==updated[1]&&Program.Hash("12345678",Convert.FromBase64String(updated[0]))!=updated[1],"old PIN rejected after rotation");
  Check(!PinStore.Valid("123")&&!PinStore.Valid("123456x")&&PinStore.Valid("123456"),"PIN validation");
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"feature-tests.txt"),"PASS: default/custom timeout persistence, invalid timeout rejection, countdown boundaries, session/sleep/resume event classification, atomic PIN rotation with fresh salt, old PIN rejection, PIN validation.");
 }finally{if(File.Exists(settings))File.Delete(settings);if(File.Exists(pin))File.Delete(pin);Directory.Delete(root);}}
}







