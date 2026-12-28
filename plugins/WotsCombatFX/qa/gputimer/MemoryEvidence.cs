using System;
using System.IO;
using System.Runtime.InteropServices;
public static class MemoryEvidence {
 [DllImport("LayerMemory",EntryPoint="LayerMemory")]static extern int Query([Out]ulong[] data);
 [StructLayout(LayoutKind.Sequential)]struct ProcessCounters{public uint cb,faults;public UIntPtr peakWs,ws,qp,qpUse,qn,qnUse,page,peakPage,privateBytes;}
 [DllImport("kernel32.dll",EntryPoint="K32GetProcessMemoryInfo",SetLastError=true)]static extern bool ReadProcess(IntPtr handle,ref ProcessCounters ctr,uint cb);
 public static void Snap(string path,string tier,string note){var d=new ulong[3];int n=Query(d);if(n<=0)throw new Exception("DXGI memory query unavailable");
  ProcessCounters c=new ProcessCounters();c.cb=(uint)Marshal.SizeOf(typeof(ProcessCounters));if(!ReadProcess(new IntPtr(-1),ref c,c.cb))throw new Exception("process memory counters unavailable");
  bool head=!File.Exists(path);using(var f=new StreamWriter(path,true)){if(head)f.WriteLine("tier,stage,local_usage_B,nonlocal_usage_B,local_budget_B,process_working_set_B,private_commit_B");f.WriteLine(tier+","+note+","+d[0]+","+d[1]+","+d[2]+","+c.ws.ToUInt64()+","+c.privateBytes.ToUInt64());}
 }
}
