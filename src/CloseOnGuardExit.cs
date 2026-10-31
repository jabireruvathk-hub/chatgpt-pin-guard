using System;using System.Runtime.InteropServices;using System.Diagnostics;using System.IO;using System.Collections.Generic;
sealed class CloseOnGuardExit:IDisposable {
 [StructLayout(LayoutKind.Sequential)]struct BASIC {public long userTime,jobTime;public uint flags;public UIntPtr minWorking,maxWorking;public uint activeProcesses;public UIntPtr affinity;public uint priority,scheduling;}
 [StructLayout(LayoutKind.Sequential)]struct IO {public ulong readOps,writeOps,otherOps,readBytes,writeBytes,otherBytes;}
 [StructLayout(LayoutKind.Sequential)]struct EXTENDED {public BASIC basic;public IO io;public UIntPtr processMemory,jobMemory,peakProcess,peakJob;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateJobObject(IntPtr attributes,string name);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(IntPtr job,int information,ref EXTENDED value,uint size);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool IsProcessInJob(IntPtr process,IntPtr job,out bool member);
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 IntPtr job;bool armed;internal string Status="End-task protection: Off";DateTime nextCheck;
 internal void SetArmed(bool value){if(job==IntPtr.Zero){if(!value)return;job=CreateJobObject(IntPtr.Zero,null);if(job==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();}var info=new EXTENDED();
  // SILENT_BREAKAWAY keeps unrelated child applications outside this job.
  // No UI, CPU, memory, priority or system-wide restrictions are configured.
  info.basic.flags=value?0x3000u:0x1000u;
  if(!SetInformationJobObject(job,9,ref info,(uint)Marshal.SizeOf(typeof(EXTENDED))))throw new System.ComponentModel.Win32Exception();armed=value;
 }
 internal bool Attach(int pid){IntPtr process=OpenProcess(0x1101,false,pid);if(process==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();try{bool member;if(!IsProcessInJob(process,job,out member))throw new System.ComponentModel.Win32Exception();return member||AssignProcessToJobObject(job,process);}finally{CloseHandle(process);}}
 internal void Update(bool enabled){
  if(DateTime.UtcNow<nextCheck)return;nextCheck=DateTime.UtcNow.AddSeconds(1);
  try{if(enabled!=armed)SetArmed(enabled);if(!enabled){Status="End-task protection: Off";return;}
   int accepted=0,failed=0;int session=Process.GetCurrentProcess().SessionId;
   foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){try{if(p.SessionId!=session)continue;if(Attach(p.Id))accepted++;else failed++;}catch{failed++;}}
   Status=failed>0?"End-task protection: INCOMPLETE (Windows refused attachment)":accepted>0?"End-task protection: Armed ("+accepted+" processes)":"End-task protection: Waiting for ChatGPT";
  }catch(System.ComponentModel.Win32Exception ex){Status="End-task protection: Unavailable ("+ex.NativeErrorCode+")";}
 }
 internal void NormalExit(){SetArmed(false);}
 public void Dispose(){if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}}
}
