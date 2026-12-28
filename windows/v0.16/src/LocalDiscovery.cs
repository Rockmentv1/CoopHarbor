using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Rockmen {
public sealed class DiscoverySource{public string Game,Kind,Path;}
public sealed class LocalDiscoverySettings{public List<DiscoverySource> Paths=new List<DiscoverySource>();}
public static class LocalDiscovery{
 public static void AddConfigured(DiscoveryScope scope,string game){try{string p=Safe.Sub(Engine.AppDir,@"v0.7\local-discovery.xml");if(!File.Exists(p)||new FileInfo(p).Length>64*1024)return;var doc=Safe.Read<LocalDiscoverySettings>(p);foreach(var x in doc.Paths.Where(x=>x!=null&&x.Game==game).Take(12)){if(String.IsNullOrWhiteSpace(x.Path)||!System.IO.Path.IsPathRooted(x.Path)||x.Path.Any(Char.IsControl))continue;string s=System.IO.Path.GetFullPath(x.Path);if(String.Equals(s.TrimEnd('\\'),System.IO.Path.GetPathRoot(s).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))continue;if(x.Kind=="archive")scope.RescueRoots.Add(s);else if(x.Kind=="network")scope.NetworkRoots.Add(s);}}catch{/* optional local-only path list; never leak or replace owner records */}}
}
}