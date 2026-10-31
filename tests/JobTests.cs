using System;using System.Diagnostics;using System.IO;using System.Threading;
class JobTests {
 static void Check(bool okay,string name){if(!okay)throw new Exception(name);}
 static string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
 static Process Start(string args){return Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true});}
 static void Main(string[] args){
  if(args.Length>0&&args[0]=="--spawn") {while(!File.Exists(args[1]))Thread.Sleep(50);using(var child=Start("--dummy")){File.WriteAllText(args[2],child.Id.ToString());Thread.Sleep(60000);}return;}
  if(args.Length>0&&args[0]=="--dummy"){Thread.Sleep(60000);return;}
  if(args.Length>0&&args[0]=="--owner"){
   using(var job=new CloseOnGuardExit()){job.SetArmed(true);using(var ownedDummy=Start("--dummy")){if(!job.Attach(ownedDummy.Id))throw new Exception("Windows refused dummy attachment");File.WriteAllText(args[1],ownedDummy.Id.ToString());if(args.Length>2){job.NormalExit();return;}Thread.Sleep(60000);}}return;
  }
  string dir=Path.Combine(Environment.CurrentDirectory,"work","job-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);Process control=null,owner=null,target=null,released=null;
  try{
   control=Start("--dummy");string ready=Path.Combine(dir,"ready");owner=Start("--owner \""+ready+"\"");DateTime limit=DateTime.UtcNow.AddSeconds(8);while(!File.Exists(ready)&&DateTime.UtcNow<limit){if(owner.HasExited)throw new Exception("Test owner exited before attachment");Thread.Sleep(100);}Check(File.Exists(ready),"Attachment timed out");target=Process.GetProcessById(int.Parse(File.ReadAllText(ready)));owner.Kill();Check(owner.WaitForExit(5000),"Owner did not exit");Check(target.WaitForExit(5000),"Assigned dummy survived forced owner termination");Check(!control.HasExited,"Unrelated control process was affected");
   string second=Path.Combine(dir,"released");using(var graceful=Start("--owner \""+second+"\" --graceful")){Check(graceful.WaitForExit(10000),"Graceful exit timed out");Check(graceful.ExitCode==0,"Graceful owner failed");released=Process.GetProcessById(int.Parse(File.ReadAllText(second)));Check(!released.HasExited,"Normal exit unexpectedly killed attached dummy");}
   string trigger=Path.Combine(dir,"trigger"),childReady=Path.Combine(dir,"child-ready");Process tree=null,childApp=null;
   try{using(var treeJob=new CloseOnGuardExit()){treeJob.SetArmed(true);tree=Start("--spawn \""+trigger+"\" \""+childReady+"\"");Check(treeJob.Attach(tree.Id),"Tree attachment failed");File.WriteAllText(trigger,"go");DateTime until=DateTime.UtcNow.AddSeconds(5);while(!File.Exists(childReady)&&DateTime.UtcNow<until)Thread.Sleep(50);Check(File.Exists(childReady),"Child creation timed out");childApp=Process.GetProcessById(int.Parse(File.ReadAllText(childReady)));treeJob.Dispose();Check(tree.WaitForExit(5000),"Attached parent survived job closure");Check(!childApp.HasExited,"Unrelated descendant inherited termination job");}}
   finally{foreach(var p in new[]{tree,childApp})if(p!=null){try{if(!p.HasExited){p.Kill();p.WaitForExit(3000);}}catch{}p.Dispose();}}
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"job-test-results.txt"),"PASS: forcibly ending the test owner terminates the assigned dummy; an unrelated dummy stays running; a newly spawned descendant escapes the job; a normal disarmed exit leaves the assigned dummy running. No ChatGPT processes were attached or terminated.");
  }catch(Exception ex){File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"job-test-error.txt"),ex.ToString());Environment.ExitCode=1;}
  finally{foreach(var p in new[]{owner,target,released,control})if(p!=null){try{if(!p.HasExited){p.Kill();p.WaitForExit(3000);}}catch{}p.Dispose();}foreach(var path in Directory.GetFiles(dir))File.Delete(path);Directory.Delete(dir);}
 }
}


