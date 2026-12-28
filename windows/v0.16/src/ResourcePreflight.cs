using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Runtime.InteropServices;
namespace Rockmen {
internal static class ResourcePreflight{
 [StructLayout(LayoutKind.Sequential)]sealed class Status{public uint Length=(uint)Marshal.SizeOf(typeof(Status)),Load;public ulong Total,Available,TotalPage,AvailablePage,Virtual,AvailableVirtual,Extended;}
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]static extern bool GlobalMemoryStatusEx([In,Out]Status b);
 internal static ulong FreeRam(){var s=new Status();if(!GlobalMemoryStatusEx(s))throw new IOException("Windows не подтвердил доступную память.");return s.Available;}
 internal static ulong PzInitialRam(string stock){var lines=stock.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);foreach(string l in lines){if(l.IndexOf("zombie.network.GameServer",StringComparison.Ordinal)<0)continue;var m=Regex.Matches(l,@"(?i)(?:^|\s)-Xms([0-9]+)([kmg])(?=\s|$)");if(m.Count>1)throw new IOException("Неоднозначный размер начальной памяти в штатном запуске Zomboid.");if(m.Count==0)return 0;ulong v=UInt64.Parse(m[0].Groups[1].Value,CultureInfo.InvariantCulture);char suffix=Char.ToLowerInvariant(m[0].Groups[2].Value[0]);return checked(v*(suffix=='g'?1073741824UL:suffix=='m'?1048576UL:1024UL));}return 0;}
 internal static void BeforeLaunch(Instance i){if(i.Settings.GameKey!="pz")return;if(new FileInfo(i.Exe).Length>1024*1024)throw new IOException("Штатный BAT Zomboid слишком велик.");ulong requested=PzInitialRam(File.ReadAllText(i.Exe));if(requested!=0&&FreeRam()<checked(requested+3UL*1073741824UL))throw new IOException("Zomboid требует "+Safe.Size((long)requested)+" начальной памяти по штатному скрипту. Освободите RAM; дополнительно оставляем 3 ГиБ. Сам BAT не меняется.");}
}
}