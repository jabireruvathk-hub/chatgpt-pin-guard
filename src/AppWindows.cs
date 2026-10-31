using System;using System.Collections.Generic;using System.Diagnostics;using System.Runtime.InteropServices;
sealed class AppWindow {
 internal IntPtr Handle;internal uint Pid;internal bool Visible,Minimized;
 internal AppWindow(IntPtr handle,uint pid,bool visible,bool minimized){Handle=handle;Pid=pid;Visible=visible;Minimized=minimized;}
}
sealed class MinimizeLockState {
 readonly Dictionary<IntPtr,uint> opened=new Dictionary<IntPtr,uint>();
 internal void Reset(){opened.Clear();}
 internal bool ShouldLock(IList<AppWindow> windows){var present=new Dictionary<IntPtr,AppWindow>();foreach(var w in windows)present[w.Handle]=w;
  foreach(var known in opened){AppWindow current;if(!present.TryGetValue(known.Key,out current)||current.Pid!=known.Value||!current.Visible||current.Minimized)return true;}
  foreach(var w in windows)if(w.Visible&&!w.Minimized)opened[w.Handle]=w.Pid;
  return false;
 }
}
static class AppWindowReader {
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint command);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong32(IntPtr hwnd,int index);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetWindowLong64(IntPtr hwnd,int index);
 internal static List<AppWindow> Scan(HashSet<uint> pids){var result=new List<AppWindow>();NativeWindows.EnumWindows((h,p)=>{uint id;NativeWindows.GetWindowThreadProcessId(h,out id);if(pids.Contains(id)&&NativeWindows.GetWindowTextLength(h)>0&&GetWindow(h,4)==IntPtr.Zero){long style=IntPtr.Size==8?GetWindowLong64(h,-20).ToInt64():GetWindowLong32(h,-20);if((style&0x80)==0)result.Add(new AppWindow(h,id,NativeWindows.Visible(h),IsIconic(h)));}return true;},IntPtr.Zero);return result;}
 internal static bool IsForegroundTarget(HashSet<uint> pids){uint pid;NativeWindows.GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pids.Contains(pid);}
 internal static HashSet<uint> ChatGptPids(){var ids=new HashSet<uint>();int session=Process.GetCurrentProcess().SessionId;foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){try{if(p.SessionId==session)ids.Add((uint)p.Id);}catch{}}return ids;}
}
