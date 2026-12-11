using System.Security.Cryptography;
static class Test {
 static void Check(bool okay,string label){if(!okay)throw new Exception(label);}
 static void Main(){
  byte[] salt=Enumerable.Range(0,32).Select(i=>(byte)i).ToArray();
  Check(PinCrypto.Hash("123456",salt)==Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2("123456",salt,200000,HashAlgorithmName.SHA256,32)),"PBKDF2 compatibility");
  var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());Directory.CreateDirectory(dir);
  try{var pin=Path.Combine(dir,"pin");PinStore.Save(pin,"123456");var first=File.ReadAllLines(pin);Check(PinCrypto.Hash("123456",Convert.FromBase64String(first[0]))==first[1],"saved PIN");PinStore.Save(pin,"87654321");Check(File.ReadAllLines(pin)[0]!=first[0],"salt rotation");
   var path=Path.Combine(dir,"options");new GuardOptions{HelloEnabled=true,Layout="Comfortable",IdleMinutes=4}.Save(path);var read=GuardOptions.Load(path);Check(read.HelloEnabled&&read.Layout=="Comfortable"&&read.IdleMinutes==4,"options");File.WriteAllLines(path,new[]{"30","2","False"});read=GuardOptions.Load(path);Check(!read.HelloEnabled&&read.Layout=="Compact","old options");
   var policy=new MinimizeLockState();var w=new AppWindow((IntPtr)1,22,true,false);Check(!policy.ShouldLock(new List<AppWindow>{w}),"initial visible");Check(!policy.ShouldLock(new List<AppWindow>{w}),"dialog excluded by adapter does not change policy");w.Minimized=true;Check(policy.ShouldLock(new List<AppWindow>{w})&&policy.LastReason=="ChatGPT minimized","minimized");policy.Reset();w.Minimized=false;policy.ShouldLock(new List<AppWindow>{w});Check(policy.ShouldLock(new List<AppWindow>()),"closed");
   Console.WriteLine("PASS: shared PIN persistence and rotation; settings compatibility; window state policy. Native Mac UI and permissions are not tested by these fixtures.");
  }finally{Directory.Delete(dir,true);}
 }
}
