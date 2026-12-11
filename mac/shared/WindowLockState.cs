// Native adapters supply window snapshots; this policy has no operating-system calls.
using System;using System.Collections.Generic;
sealed class AppWindow {
 internal IntPtr Handle;internal uint Pid;internal bool Visible,Minimized;
 internal AppWindow(IntPtr handle,uint pid,bool visible,bool minimized){Handle=handle;Pid=pid;Visible=visible;Minimized=minimized;}
}
sealed class MinimizeLockState {
 internal string LastReason="ChatGPT window closed";
 readonly Dictionary<IntPtr,uint> opened=new Dictionary<IntPtr,uint>();
 internal void Reset(){opened.Clear();}
 internal bool ShouldLock(IList<AppWindow> windows){var present=new Dictionary<IntPtr,AppWindow>();foreach(var w in windows)present[w.Handle]=w;
  foreach(var known in opened){AppWindow current;if(!present.TryGetValue(known.Key,out current)||current.Pid!=known.Value){LastReason="ChatGPT window closed";return true;}if(current.Minimized){LastReason="ChatGPT minimized";return true;}if(!current.Visible){LastReason="ChatGPT hidden to tray";return true;}}
  foreach(var w in windows)if(w.Visible&&!w.Minimized)opened[w.Handle]=w.Pid;
  return false;
 }
}
