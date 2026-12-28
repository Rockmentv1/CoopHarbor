using System;
using System.Diagnostics;
using System.Threading;
public static class MockSteam {
 public static int Main(string[] args) {
  if(args.Length==1&&args[0]=="--parent"){
   Console.WriteLine("[ 93%] Downloading update (43,472 of 43,472 KB)...");
   Console.WriteLine("[ 100%] Download Complete.");
   Console.WriteLine("[----] Applying update...");
   Console.WriteLine("[----] Update complete, launching...");
   Console.Out.Flush();
   var si=new ProcessStartInfo{FileName=Process.GetCurrentProcess().MainModule.FileName,Arguments="--child",UseShellExecute=false,CreateNoWindow=true};
   Process.Start(si).Dispose();return 7;
  }
  if(args.Length==1&&(args[0]=="--child"||args[0]=="--app")){
   Thread.Sleep(1500);
   Console.WriteLine(" Update state (0x61) downloading, progress: 10.00 (100 / 1000)");
   Thread.Sleep(1100);Console.WriteLine(" Update state (0x61) downloading, progress: 50.00 (500 / 1000)");
   Thread.Sleep(1100);Console.WriteLine(" Update state (0x81) verifying update, progress: 100.00 (1000 / 1000)");
   Console.WriteLine("Success! App '896660' fully installed.");Console.Out.Flush();return 0;
  }
  return 3;
 }
}