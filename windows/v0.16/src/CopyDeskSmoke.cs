using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.IO.Compression;
using System.Text;
using System.Xml.Serialization;
using System.Collections.Generic;
namespace Rockmen {
internal static class CopyDeskSmoke {
 internal static int Run(){string dir=Safe.Sub(Engine.AppDir,@"v0.16\tests\desk-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(dir);string receipt=Safe.Sub(dir,"result.txt");try{
 var i=FeatureSmoke.Fixture(dir,"valheim","demo");var ix=new BackupIndex{GameKey="valheim",World="DemoWorld",Name="synthetic",CreatedUtc=DateTime.UtcNow.ToString("o")};string path=Safe.Sub(i.Backups,"synthetic.zip");using(var z=ZipFile.Open(path,ZipArchiveMode.Create)){foreach(var name in new[]{"data/players/test.txt","data/world.bin"}){byte[] bytes=Encoding.UTF8.GetBytes("SYNTHETIC-"+name);using(var ms=new MemoryStream(bytes)){ix.Files.Add(new EntryHash{Path=name,Length=bytes.Length,Hash=Safe.Hash(ms)});}using(var s=z.CreateEntry(name).Open())s.Write(bytes,0,bytes.Length);}using(var s=z.CreateEntry("ROCKMEN-MANIFEST.xml").Open())new XmlSerializer(typeof(BackupIndex)).Serialize(s,ix);}
 string original=Safe.Hash(path);using(var main=new MainWindow(true)){main.Show();main.ShowSmokeState(i);main.SmokeAdvanced(false);Application.DoEvents();var btn=main.Controls.Find("openBackupCenter",true).Single() as Button;if(btn==null||!btn.Visible||!btn.Enabled)throw new IOException("home button unavailable");
 using(var t=new System.Windows.Forms.Timer{Interval=80}){DateTime end=DateTime.UtcNow.AddSeconds(12);int phase=0;Exception problem=null;
 t.Tick+=(a,b)=>{var w=Application.OpenForms.OfType<CopyDeskWindow>().FirstOrDefault();try{if(DateTime.UtcNow>end)throw new IOException("copy desk timed out");if(w==null)return;if(phase==0){if(w.recent.Items.Count!=1)throw new IOException("history mismatch");phase++;w.StartSelectedForSmoke();}else if(w.snap!=null){w.search.Text="players";if(w.entries.Items.Count!=1)throw new IOException("filter failed");w.ActionAt(0);if(!w.notes.Text.Contains("players"))throw new IOException("folder sizes failed");phase++;t.Stop();w.Close();}}catch(Exception ex){problem=ex;t.Stop();if(w!=null)w.Close();}};
 t.Start();btn.PerformClick();if(problem!=null)throw problem;if(phase!=2)throw new IOException("backup center did not complete");}main.Close();}if(Safe.Hash(path)!=original)throw new IOException("original ZIP changed");File.WriteAllText(receipt,"PASS: real binary, offscreen MainWindow selected fixture -> visible backup center button -> modal -> selected ZIP -> asynchronous verification -> search -> size breakdown -> Close. Source unchanged. No game or user server.",Encoding.UTF8);return 0;
 }catch(Exception e){File.WriteAllText(receipt,"FAIL: "+e);return 1;}}
}

}