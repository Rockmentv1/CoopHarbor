[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$AppBinary,
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [Parameter(Mandatory=$true)][string]$PreviewDirectory,
 [string]$IconPath,
 [string]$AppConfig,
 [string]$LicensePath,
 [ValidatePattern('^[0-9]{1,4}\.[0-9]{1,4}(\.[0-9]{1,4})?$')][string]$Version='0.1',
 [ValidateLength(1,100)][string]$Publisher='Макс Ефримов',
 [switch]$Fixture
)
$ErrorActionPreference='Stop'
function Full([string]$path) { [System.IO.Path]::GetFullPath($path) }
function Sha([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function Q([string]$value) { ConvertTo-Json -InputObject $value -Compress }
function FileOnly([string]$path) {
 $f=Get-Item -LiteralPath $path
 if($f.PSIsContainer -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Not a regular file: $path"}
 $f.FullName
}
$AppBinary=FileOnly (Full $AppBinary)
if(!$IconPath){$IconPath=Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\rockmen.ico'}
$IconPath=FileOnly (Full $IconPath)
$sourceTemplate=FileOnly (Join-Path (Split-Path -Parent $PSScriptRoot) 'Rockmen.exe.config')
if(!$AppConfig){$AppConfig=$AppBinary+'.config'}
$AppConfig=FileOnly (Full $AppConfig)
if((Sha $AppConfig) -ne (Sha $sourceTemplate)){throw 'Executable config must exactly match the versioned source template.'}
if(!$Fixture -and $AppConfig -ne ($AppBinary+'.config')){throw 'Production setup must use the exact sibling of the final EXE.'}
if(!$LicensePath){
 $draftLicense=Join-Path $PSScriptRoot 'docs-draft\LICENSE'
 if(Test-Path -LiteralPath $draftLicense){$LicensePath=$draftLicense}
 else{$LicensePath=Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'LICENSE'}
}
$LicensePath=FileOnly (Full $LicensePath)
$licenseText=[IO.File]::ReadAllText($LicensePath)
if(!$licenseText.Contains('MIT License') -or !$licenseText.Contains("Copyright (c) 2026 $Publisher") -or !$licenseText.Contains('THE SOFTWARE IS PROVIDED "AS IS"')){
 throw 'Expected complete MIT license with correct copyright.'
}
$OutputDirectory=Full $OutputDirectory
if(Test-Path -LiteralPath $OutputDirectory){throw 'Choose a new output directory; previous releases are not overwritten.'}
$parent=Get-Item -LiteralPath (Split-Path -Parent $OutputDirectory)
if(!$parent.PSIsContainer -or ($parent.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid output parent.'}
$source=FileOnly (Join-Path $PSScriptRoot 'Setup.cs')
$handoff=FileOnly (Join-Path (Split-Path -Parent $PSScriptRoot) 'src\UpdateHandoff.cs')
$localeSource=FileOnly (Join-Path (Split-Path -Parent $PSScriptRoot) "src\Localization.cs")
$localeDir=Join-Path (Split-Path -Parent $PSScriptRoot) "src\locales"
$localeResources=@(Get-ChildItem -LiteralPath $localeDir -Filter "*.tsv" -File|ForEach-Object { "/resource:"+$_.FullName+",CoopHarbor.Locale."+$_.Name })
$compile=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $compile)){ $compile=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$compile=FileOnly $compile
[void](New-Item -ItemType Directory -Path $OutputDirectory)
$v=@($Version.Split('.'))
while($v.Length -lt 4){$v+=@('0')}
$fileVersion=$v -join '.'
$appName="CoopHarbor-v$Version.exe"
$appSha=Sha $AppBinary
$PreviewDirectory=Full $PreviewDirectory
$previewDir=Get-Item -LiteralPath $PreviewDirectory
if(!$previewDir.PSIsContainer -or ($previewDir.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid preview directory.'}
$previewHashFile=FileOnly (Join-Path $PreviewDirectory 'app-sha256.txt')
if(([IO.File]::ReadAllText($previewHashFile)).Trim() -ne $appSha){throw 'Preview source application does not match app binary.'}
if(!$Fixture){
 $appMetadata=[Diagnostics.FileVersionInfo]::GetVersionInfo($AppBinary)
 if($appMetadata.FileVersion -ne $fileVersion -or $appMetadata.ProductName -ne 'CoopHarbor'){throw 'Production app version or product metadata does not match setup.'}
 $captureReceipt=FileOnly (Join-Path $PreviewDirectory 'result.txt')
 $captureText=[IO.File]::ReadAllText($captureReceipt)
 if(!$captureText.Contains('24 actual game layout views') -or !$captureText.Contains('PASS:') -or !$captureText.Contains('Public-safe neutral artwork only')){throw 'Production preview capture lacks successful application UI test receipt.'}
}
$previewHashes=[ordered]@{}
$previewResources=@()
foreach($game in @('valheim','asa','7dtd','pz')){
 foreach($theme in @('Light','Dark')){
  foreach($layout in @('Tiles','List','Focus')){
   $key="$game-$theme-$layout"
   $file=FileOnly (Join-Path $PreviewDirectory ($key+'.png'))
   $previewHashes[$key]=Sha $file
   $previewResources+=@("/resource:$file,RockmenPreview.$key")
  }
 }
}
if(!$Fixture -and ($previewHashes.Values|Sort-Object -Unique|Measure-Object).Count -lt 6){throw 'Repeated placeholder previews cannot be used in a production build.'}
$iconSha=Sha $IconPath
$configSha=Sha $AppConfig
$licenseSha=Sha $LicensePath
$gen=Join-Path $OutputDirectory 'SetupPayload.g.cs'
$maintenance=Join-Path $OutputDirectory 'CoopHarbor-Maintenance.exe'
$installer=Join-Path $OutputDirectory ("CoopHarbor-"+$Version+"-windows-x64"+$(if($Fixture){'-FIXTURE'})+".exe")
function Write-Constants([string]$maintSha) {
 $lines=@(
 'namespace RockmenSetup { internal static class ReleaseInfo {',
 ('public const string Publisher = '+(Q $Publisher)+';'),
 ('public const string Copyright = '+(Q "Copyright (c) 2026 $Publisher")+';'),
 ('public const string Version = '+(Q $Version)+';'),
 ('public const string AssemblyVersion = '+(Q $fileVersion)+';'),
 ('public const string AppName = '+(Q $appName)+';'),
 ('public const string AppHash = '+(Q $appSha)+';'),
 ('public const string IconHash = '+(Q $iconSha)+';'),
 ('public const string ConfigHash = '+(Q $configSha)+';'),
 ('public const string LicenseHash = '+(Q $licenseSha)+';'),
 ('public const string MaintenanceHash = '+(Q $maintSha)+';'),
 ('public static readonly System.Collections.Generic.Dictionary<string,string> PreviewHashes = new System.Collections.Generic.Dictionary<string,string> {'+((@($previewHashes.GetEnumerator())|ForEach-Object {"{"+(Q $_.Key)+","+(Q $_.Value)+"}"}) -join ",")+"};"),
 '} }'
 )
 [IO.File]::WriteAllLines($gen,$lines,(New-Object Text.UTF8Encoding($true)))
}
$common=@('/nologo','/target:winexe','/platform:anycpu','/optimize+','/utf8output','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Xml.dll',"/win32icon:$IconPath")
Write-Constants ''
& $compile @common '/define:MAINTENANCE' "/out:$maintenance" $source $handoff $localeSource @localeResources $gen
if($LASTEXITCODE -ne 0){throw "Maintenance build failed: $LASTEXITCODE"}
Write-Constants (Sha $maintenance)
$flags=@()
if($Fixture){$flags+=@('/define:RELEASE_QA')}
& $compile @common @flags @previewResources "/out:$installer" "/resource:$AppBinary,RockmenPayload.App" "/resource:$IconPath,RockmenPayload.Icon" "/resource:$AppConfig,RockmenPayload.Config" "/resource:$LicensePath,RockmenPayload.License" "/resource:$maintenance,RockmenPayload.Maintenance" $source $handoff $localeSource @localeResources $gen
if($LASTEXITCODE -ne 0){throw "Installer build failed: $LASTEXITCODE"}
$verify=Start-Process -FilePath $installer -ArgumentList '--verify-bundle' -PassThru -Wait -WindowStyle Hidden
if($verify.ExitCode -ne 0){throw "Embedded bundle verification failed: $($verify.ExitCode)"}
$actual=[Diagnostics.FileVersionInfo]::GetVersionInfo($installer)
if($actual.CompanyName -cne $Publisher -or $actual.FileVersion -ne $fileVersion){throw 'Installer publisher or version metadata mismatch.'}
$mode='PASS: embedded payload SHA-256 (EXE, config, MIT, icon, maintenance), 24 PNG screenshot integrity and matching app SHA, publisher and version metadata'
if($Fixture){
 $fixturePath=Join-Path $OutputDirectory ('rockmen-setup-fixture-'+[guid]::NewGuid().ToString('N'))
 $self=Start-Process -FilePath $installer -ArgumentList @('--qa-files',('"' + $fixturePath + '"')) -PassThru -Wait -WindowStyle Hidden
 if($self.ExitCode -ne 0){throw "Fixture self-test failed: $($self.ExitCode)"}
 $mode+='; new files, idempotent install, auxiliary config/MIT removal/restoration, owned-only removal, unknown data untouched, overwrite refused, failure/retry and foreign shortcut/maintenance preservation; 24 game/theme/layout combinations; initial v01 preference contract; repair and uninstall preserve modified user settings; 24 real installer screenshot selections; consented side-by-side migration, invalid target refusal, prior worlds and options preserved'
}
[IO.File]::WriteAllLines((Join-Path $OutputDirectory 'Installer-Verification.txt'),@(
 $mode,
 ('App SHA-256: '+$appSha),
 ('App config SHA-256: '+$configSha),
 ('MIT LICENSE SHA-256: '+$licenseSha),
 ('Installer SHA-256: '+(Sha $installer)),
 ('Publisher metadata: '+$actual.CompanyName),
 ('File version: '+$actual.FileVersion),
 'Unsigned: publisher metadata does not constitute a Windows code signature.',
 'No actual installation, uninstallation, shortcut or registry write was performed by this build.'
),(New-Object Text.UTF8Encoding($true)))
Write-Output $mode
Write-Output ('Installer SHA-256: '+(Sha $installer))
Write-Output $installer