// Platform-independent source shared by future desktop hosts. No GUI or native APIs.
using System;using System.IO;using System.Security.Cryptography;

static class PinCrypto {
 internal static string Hash(string pin,byte[] salt) {
  using(var k=new Rfc2898DeriveBytes(pin,salt,200000,HashAlgorithmName.SHA256))return Convert.ToBase64String(k.GetBytes(32));
 }
}

static class AtomicText {
 internal static void Save(string path,string[] lines){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllLines(temp,lines);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
static class PinStore {
 internal static bool Valid(string pin){return System.Text.RegularExpressions.Regex.IsMatch(pin,@"\A[0-9]{6,32}\z");}
 internal static void Save(string path,string pin){if(!Valid(pin))throw new ArgumentException("PIN must contain 6-32 digits.");byte[] salt=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(salt);AtomicText.Save(path,new[]{Convert.ToBase64String(salt),PinCrypto.Hash(pin,salt)});}
}
class GuardOptions {
 internal static bool IsPrivacyEvent(int message,int reason){return (message==0x2B1&&(reason==7||reason==8))||(message==0x218&&(reason==4||reason==7||reason==18));}
 internal int SessionMinutes=30,IdleMinutes=2;internal bool CloseOnEnd=false,HelloEnabled=false;internal string Layout="Compact";
 internal void Validate(){if(Layout!="Compact"&&Layout!="Comfortable")throw new ArgumentException("Unknown layout.");if(SessionMinutes<1||SessionMinutes>480||IdleMinutes<1||IdleMinutes>120)throw new ArgumentException("Access must be 1-480 minutes; idle timeout must be 1-120 minutes.");}
 internal void Save(string path){Validate();AtomicText.Save(path,new[]{SessionMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture),IdleMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture),CloseOnEnd.ToString(),HelloEnabled.ToString(),Layout});}
 internal static GuardOptions Load(string path){var o=new GuardOptions();if(File.Exists(path)){var lines=File.ReadAllLines(path);o.SessionMinutes=int.Parse(lines[0]);o.IdleMinutes=int.Parse(lines[1]);if(lines.Length>2)o.CloseOnEnd=bool.Parse(lines[2]);if(lines.Length>3)o.HelloEnabled=bool.Parse(lines[3]);if(lines.Length>4)o.Layout=lines[4];}o.Validate();return o;}
 internal static string Countdown(TimeSpan remaining){long seconds=Math.Max(0,(long)Math.Ceiling(remaining.TotalSeconds));return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
}
