using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
namespace Rockmen {
 // One boundary per independently retryable subsystem; no exception text, paths or credentials in its journal.
 internal sealed class FaultBoundary {
  sealed class Slot {public bool Running;public int Failures;public long RetryAt;}
  readonly object gate=new object();readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>(StringComparer.Ordinal);
  readonly Func<long> milliseconds;readonly Action<string> journal;readonly Action<string,bool> notify;readonly Action<string> probe;readonly Func<string> gameKey;
  internal FaultBoundary(Action<string> journal,Action<string,bool> notify=null,Func<long> clock=null,Action<string> probe=null,Func<string> gameKey=null){this.gameKey=gameKey;this.journal=journal;this.notify=notify;this.probe=probe;var sw=Stopwatch.StartNew();milliseconds=clock??(()=>sw.ElapsedMilliseconds);}
  internal string[] Failed {get{lock(gate){var a=new List<string>();foreach(var s in slots)if(s.Value.Failures!=0)a.Add(s.Key);return a.ToArray();}}}
  internal void Retry(){lock(gate)foreach(var s in slots.Values)s.RetryAt=0;}
  // force means explicit action or essential transport; it never reenters an already running sector.
  internal bool Run(string sector,Action action,bool force=false) {
   Slot slot;lock(gate){if(!slots.TryGetValue(sector,out slot)){slot=new Slot();slots.Add(sector,slot);}if(slot.Running||(!force&&milliseconds()<slot.RetryAt))return false;slot.Running=true;}
   try{if(probe!=null)probe(sector);action();bool restored;lock(gate){restored=slot.Failures!=0;slot.Failures=0;slot.RetryAt=0;}if(restored)Report(sector,null,true);return true;}
   catch(Exception e){bool first;lock(gate){first=slot.Failures==0;slot.Failures=Math.Min(30,slot.Failures+1);slot.RetryAt=milliseconds()+Math.Min(30000,1000L<<(Math.Min(slot.Failures,5)-1));}if(first)Report(sector,e,false);return false;}
   finally{lock(gate)slot.Running=false;}
  }
  void Report(string key,Exception failure,bool recovered){string game=null;try{if(gameKey!=null)game=gameKey();}catch{}DiagnosticReport.Record(recovered?"recovered":"fault",key,game,failure);string line=DateTime.UtcNow.ToString("o")+" ["+DiagnosticReport.Sector(key)+"] "+(recovered?"RECOVERED":"FAULT "+DiagnosticReport.ExceptionClass(failure));try{if(journal!=null)journal(line);}catch{try{Console.Error.WriteLine(line);}catch{}}try{if(notify!=null)notify(key,recovered);}catch{}}
 }
 internal sealed class FaultJournal {
  readonly string path;readonly object gate=new object();
  internal FaultJournal(string directory,string name){path=Safe.Sub(directory,name);}
  internal void Write(string line){lock(gate){Safe.GuardExisting(path);if(File.Exists(path)&&new FileInfo(path).Length>=262144){string old=path+".previous";Safe.GuardExisting(old);if(File.Exists(old))File.Delete(old);File.Move(path,old);}File.AppendAllText(path,line+Environment.NewLine,new UTF8Encoding(false));}}
 }
}
