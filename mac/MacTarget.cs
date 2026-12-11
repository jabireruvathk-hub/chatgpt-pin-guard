using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;

// All native calls are scoped to the one app explicitly selected by the user.
sealed class MacTarget : IDisposable {
 static MacTarget(){NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");}
 const string ObjC="/usr/lib/libobjc.A.dylib",CF="/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation",AX="/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
 [DllImport(ObjC)]static extern IntPtr objc_getClass(string name);
 [DllImport(ObjC)]static extern IntPtr sel_registerName(string name);
 [DllImport(ObjC,EntryPoint="objc_msgSend")]static extern IntPtr Send(IntPtr obj,IntPtr sel);
 [DllImport(ObjC,EntryPoint="objc_msgSend")]static extern IntPtr SendArg(IntPtr obj,IntPtr sel,IntPtr arg);
 [DllImport(ObjC,EntryPoint="objc_msgSend")]static extern IntPtr SendString(IntPtr obj,IntPtr sel,[MarshalAs(UnmanagedType.LPUTF8Str)]string text);
 [DllImport(CF)]static extern IntPtr CFStringCreateWithCString(IntPtr allocator,[MarshalAs(UnmanagedType.LPUTF8Str)]string text,uint encoding);
 [DllImport(CF)][return:MarshalAs(UnmanagedType.I1)]static extern bool CFStringGetCString(IntPtr value,byte[] buffer,nint size,uint encoding);
 [DllImport(CF)]static extern void CFRelease(IntPtr value);
 [DllImport(CF)]static extern IntPtr CFRetain(IntPtr value);
 [DllImport(CF)]static extern nint CFArrayGetCount(IntPtr array);
 [DllImport(CF)]static extern IntPtr CFArrayGetValueAtIndex(IntPtr array,nint index);
 [DllImport(CF)][return:MarshalAs(UnmanagedType.I1)]static extern bool CFBooleanGetValue(IntPtr value);
 [DllImport(CF)][return:MarshalAs(UnmanagedType.I1)]static extern bool CFEqual(IntPtr a,IntPtr b);
 [DllImport(AX)][return:MarshalAs(UnmanagedType.I1)]static extern bool AXIsProcessTrusted();
 [DllImport(AX)]static extern IntPtr AXUIElementCreateApplication(int pid);
 [DllImport(AX)]static extern int AXUIElementCopyAttributeValue(IntPtr element,IntPtr attribute,out IntPtr value);
 [DllImport(AX)]static extern int AXUIElementSetAttributeValue(IntPtr element,IntPtr attribute,IntPtr value);
 [DllImport(AX)]static extern int AXUIElementSetMessagingTimeout(IntPtr element,float seconds);
 [DllImport(AX)]static extern double CGEventSourceSecondsSinceLastEventType(int state,uint type);
 readonly List<(IntPtr Element,IntPtr Id)> tracked=new();long nextId;int trackedPid;
 public string AppPath {get;private set;}="";
 string bundleId="";
 static IntPtr S(string text)=>SendString(objc_getClass("NSString"),sel_registerName("stringWithUTF8String:"),text);
 static IntPtr Msg(IntPtr obj,string selector)=>Send(obj,sel_registerName(selector));
 static IntPtr Msg(IntPtr obj,string selector,IntPtr arg)=>SendArg(obj,sel_registerName(selector),arg);
 static string Text(IntPtr str)=>str==IntPtr.Zero?"":Marshal.PtrToStringUTF8(Msg(str,"UTF8String"))??"";
 public bool Trusted=>AXIsProcessTrusted();
 public double IdleSeconds=>CGEventSourceSecondsSinceLastEventType(1,uint.MaxValue);
 public void Select(string path){
  path=Path.GetFullPath(path.TrimEnd('/'));
  if(!Directory.Exists(path)||!Path.GetFileName(path).StartsWith("ChatGPT",StringComparison.OrdinalIgnoreCase)||!path.EndsWith(".app",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose the installed ChatGPT .app bundle.");
  var bundle=Msg(objc_getClass("NSBundle"),"bundleWithPath:",S(path));var id=Text(Msg(bundle,"bundleIdentifier"));
  if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("This app has no bundle identifier.");
  Reset();AppPath=path;bundleId=id;
 }
 IntPtr Running(){if(bundleId.Length==0)return IntPtr.Zero;var apps=Msg(objc_getClass("NSRunningApplication"),"runningApplicationsWithBundleIdentifier:",S(bundleId));var count=(long)Msg(apps,"count");for(long i=0;i<count;i++){var app=Msg(apps,"objectAtIndex:",(IntPtr)i);string path=Text(Msg(Msg(app,"bundleURL"),"path"));if(string.Equals(path,AppPath,StringComparison.Ordinal))return app;}return IntPtr.Zero;}
 static IntPtr Attribute(IntPtr element,string name){var key=CFStringCreateWithCString(IntPtr.Zero,name,0x08000100);try{int error=AXUIElementCopyAttributeValue(element,key,out var value);if(error!=0||value==IntPtr.Zero)throw new InvalidOperationException("macOS refused window access ("+error+"). Check Accessibility permission.");return value;}finally{CFRelease(key);}}
 static string StringAttribute(IntPtr element,string name){var value=Attribute(element,name);try{var bytes=new byte[512];return CFStringGetCString(value,bytes,bytes.Length,0x08000100)?Encoding.UTF8.GetString(bytes).TrimEnd('\0'):"";}finally{CFRelease(value);}}
 static bool BoolAttribute(IntPtr element,string name){var value=Attribute(element,name);try{return CFBooleanGetValue(value);}finally{CFRelease(value);}}
 List<IntPtr> StandardWindows(int pid){var app=AXUIElementCreateApplication(pid);try{AXUIElementSetMessagingTimeout(app,.3f);var array=Attribute(app,"AXWindows");try{var windows=new List<IntPtr>();for(nint i=0;i<CFArrayGetCount(array);i++){var w=CFArrayGetValueAtIndex(array,i);if(StringAttribute(w,"AXSubrole")=="AXStandardWindow")windows.Add(CFRetain(w));}return windows;}finally{CFRelease(array);}}finally{CFRelease(app);}}
 public (List<AppWindow> Windows,bool Foreground) Snapshot(){
  if(!Trusted)throw new InvalidOperationException("Protection needs Accessibility permission. Open macOS settings below, enable Desktop Privacy, then restart it if required.");
  var app=Running();if(app==IntPtr.Zero){Reset();return(new(),false);}int pid=(int)Msg(app,"processIdentifier");if(pid!=trackedPid){Reset();trackedPid=pid;}
  bool visible=Msg(app,"isHidden")==IntPtr.Zero,front=Msg(app,"isActive")!=IntPtr.Zero;var native=StandardWindows(pid);var snapshots=new List<AppWindow>();var seen=new HashSet<IntPtr>();
  try{foreach(var window in native){var known=tracked.Find(x=>CFEqual(x.Element,window));if(known.Element==IntPtr.Zero){known=(CFRetain(window),(IntPtr)(++nextId));tracked.Add(known);}seen.Add(known.Id);snapshots.Add(new AppWindow(known.Id,(uint)pid,visible,BoolAttribute(window,"AXMinimized")));}
   foreach(var old in tracked.ToArray())if(!seen.Contains(old.Id)){CFRelease(old.Element);tracked.Remove(old);}
   return(snapshots,front);
  }finally{foreach(var window in native)CFRelease(window);}
 }
 public bool Hide(){var app=Running();return app==IntPtr.Zero||Msg(app,"hide")!=IntPtr.Zero;}
 public void Restore(){var app=Running();if(app==IntPtr.Zero){Start("/usr/bin/open","-a",AppPath);return;}
  var windows=StandardWindows((int)Msg(app,"processIdentifier"));try{if(windows.Count>0){var key=CFStringCreateWithCString(IntPtr.Zero,"AXMinimized",0x08000100);try{var library=NativeLibrary.Load(CF);var no=Marshal.ReadIntPtr(NativeLibrary.GetExport(library,"kCFBooleanFalse"));int error=AXUIElementSetAttributeValue(windows[0],key,no);if(error!=0)throw new InvalidOperationException("Could not restore ChatGPT ("+error+").");}finally{CFRelease(key);}}}finally{foreach(var window in windows)CFRelease(window);}
  Msg(app,"unhide");Msg(app,"activateWithOptions:",(IntPtr)3);
 }
 public static void Start(string executable,params string[] arguments){var info=new ProcessStartInfo(executable){UseShellExecute=false};foreach(var arg in arguments)info.ArgumentList.Add(arg);Process.Start(info)?.Dispose();}
 void Reset(){foreach(var item in tracked)CFRelease(item.Element);tracked.Clear();trackedPid=0;}
 public void Dispose()=>Reset();
}

