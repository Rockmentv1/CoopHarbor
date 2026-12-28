using System.Runtime.InteropServices;
namespace CoopHarbor.CrossPlatform;
record DiagnosticRecord(long Sequence,string Code,string Component,string Utc);
record DiagnosticReport(string Version,string Runtime,string Os,string Architecture,string Mode,int MaximumRecords,DiagnosticRecord[] Events);
sealed class DiagnosticBuffer {
 readonly object gate=new();
 readonly Queue<DiagnosticRecord> events=new();
 readonly int capacity;
 long seq;
 static readonly HashSet<string> Codes=new(StringComparer.Ordinal){"started","request_ok","request_rejected","unsupported_target","invalid_request","internal_error","probe_ok","probe_failed"};
 static readonly HashSet<string> Components=new(StringComparer.Ordinal){"service","status","planner","diagnostics","process","cli"};
 public DiagnosticBuffer(int maximum=100){if(maximum<1||maximum>200)throw new ArgumentOutOfRangeException(nameof(maximum));capacity=maximum;}
 public void Add(string code,string component){
  // Never accept free-form text. Caller supplies only known categorical codes.
  if(!Codes.Contains(code)||!Components.Contains(component))return;
  lock(gate){while(events.Count>=capacity)events.Dequeue();events.Enqueue(new(++seq,code,component,DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")));}
 }
 public DiagnosticReport Snapshot(){
  var p=PlatformInfo.Current();
  lock(gate)return new("0.1.2-cp",RuntimeInformation.FrameworkDescription,p.Os,p.Architecture,"read-only-planner",capacity,events.ToArray());
 }
}
