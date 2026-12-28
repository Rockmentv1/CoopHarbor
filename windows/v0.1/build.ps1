param([switch]$Test,[switch]$UISmoke,[switch]$DiscoveryReport)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot; $dir=$PSScriptRoot
$c=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $c)){throw 'Компилятор .NET Framework 4.x не найден.'}
$src=Get-ChildItem -LiteralPath (Join-Path $dir 'src') -Filter '*.cs' | ForEach-Object FullName
$refs=@('/nologo','/platform:anycpu','/optimize+','/utf8output','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
$out=Join-Path $root 'CoopHarbor-v0.1.2.exe';$icon=Join-Path $dir 'assets\rockmen.ico';if(Test-Path -LiteralPath $icon){$refs+=("/win32icon:"+$icon)}

$localeDir=Join-Path $dir "src\locales"
$localeResources=@(Get-ChildItem -LiteralPath $localeDir -Filter "*.tsv" -File|ForEach-Object { "/resource:"+$_.FullName+",CoopHarbor.Locale."+$_.Name })
& $c @refs @localeResources /target:winexe "/out:$out" $src
if($LASTEXITCODE -ne 0){throw "Ошибка компиляции: $LASTEXITCODE"};[IO.File]::Copy((Join-Path $dir "Rockmen.exe.config"),($out+".config"),$true)
if($Test){
 $mockDir=Join-Path $dir 'tests\mock'; if(!(Test-Path -LiteralPath $mockDir)){New-Item -ItemType Directory -Path $mockDir | Out-Null}
 $mock=Join-Path $mockDir 'steamcmd.exe'
 & $c /nologo /target:exe "/out:$mock" (Join-Path $dir 'tests\MockSteam.cs')
 if($LASTEXITCODE -ne 0){throw 'Mock compile failed'}
 $t=Join-Path $dir 'tests\Rockmen.Tests-v0.1.2.exe'
 & $c @refs @localeResources /target:exe /main:Rockmen.Tests "/out:$t" $src (Join-Path $dir 'tests\Tests.cs') (Join-Path $dir 'tests\SevenNativeTests.cs')
 if($LASTEXITCODE -ne 0){throw "Ошибка компиляции тестов: $LASTEXITCODE"}
 [IO.File]::Copy((Join-Path $dir "Rockmen.exe.config"),($t+".config"),$true)
 & $t
 if($LASTEXITCODE -ne 0){throw "Тесты не пройдены: $LASTEXITCODE"}
}
if($UISmoke){
 foreach($a in @('--ui-smoke','--ui-smoke-features','--ui-smoke-lifecycle','--ui-smoke-steady','--ui-smoke-themes','--ui-smoke-compat','--ui-smoke-asa','--ui-smoke-simple','--ui-smoke-copydesk','--ui-smoke-help','--ui-smoke-faults','--ui-smoke-appearance','--ui-smoke-diagnostics','--ui-smoke-updater','--ui-smoke-localization')){
  $p=Start-Process -FilePath $out -ArgumentList $a -WindowStyle Hidden -Wait -PassThru
  if($p.ExitCode -ne 0){throw "UI smoke $a не пройден: $($p.ExitCode)"}
 }
}
if($DiscoveryReport){
 $p=Start-Process -FilePath $out -ArgumentList '--discover-report' -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode -ne 0){throw "Discovery report не пройден: $($p.ExitCode)"}
}
Get-FileHash -LiteralPath $out -Algorithm SHA256 | Format-List
