using System;using System.IO;using System.Collections.Generic;using System.Diagnostics;using System.Windows.Forms;
static class MinimizeTests {
 static void Check(bool okay,string name){if(!okay)throw new Exception(name);}
 static List<AppWindow> One(IntPtr h,uint pid,bool visible,bool minimized){return new List<AppWindow>(){new AppWindow(h,pid,visible,minimized)};}
 internal static void Run(){try{
  var state=new MinimizeLockState();IntPtr h=new IntPtr(1234);
  Check(!state.ShouldLock(One(h,10,false,false)),"unseen hidden window does not lock");
  Check(!state.ShouldLock(One(h,10,true,false)),"visible window establishes baseline");Check(state.ShouldLock(One(h,10,true,true)),"minimize locks");
  state.Reset();state.ShouldLock(One(h,10,true,false));Check(state.ShouldLock(One(h,10,false,false)),"hide to tray locks");
  state.Reset();state.ShouldLock(One(h,10,true,false));Check(state.ShouldLock(new List<AppWindow>()),"closing observed window locks");
  state.Reset();state.ShouldLock(One(h,10,true,false));Check(state.ShouldLock(One(h,11,true,false)),"handle reuse does not inherit unlock");
  Check(AppWindowReader.Scan(new HashSet<uint>()).Count==0,"empty PID allowlist touches no windows");
  using(var target=new Form(){Text="Disposable privacy test"})using(var other=new Form(){Text="Disposable control window"}){
   target.Show();other.Show();Application.DoEvents();NativeWindows.ShowWindow(target.Handle,4);NativeWindows.ShowWindow(other.Handle,4);Application.DoEvents();
   var ids=new HashSet<uint>(){(uint)Process.GetCurrentProcess().Id};var first=AppWindowReader.Scan(ids).Find(w=>w.Handle==target.Handle);Check(first!=null&&first.Visible&&!first.Minimized,"native visible target detected");
   state.Reset();state.ShouldLock(new List<AppWindow>(){first});NativeWindows.ShowWindow(target.Handle,7);Application.DoEvents();var after=AppWindowReader.Scan(ids).Find(w=>w.Handle==target.Handle);Check(after!=null&&after.Minimized&&state.ShouldLock(new List<AppWindow>(){after}),"native minimize transition locks");
   var control=AppWindowReader.Scan(ids).Find(w=>w.Handle==other.Handle);Check(control!=null&&control.Visible&&!control.Minimized,"control window remains unchanged");target.Close();other.Close();
  }
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"minimize-test-results.txt"),"PASS: minimize, hide-to-tray, close, stale-handle transitions; PID allowlist filtering; actual disposable-window minimization detection; control window unaffected. No ChatGPT window was operated on.");
 }catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"minimize-test-error.txt"),ex.ToString());Environment.ExitCode=1;}}
}
