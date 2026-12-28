param()
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$env:DOTNET_CLI_HOME=Join-Path $root '.dotnet'
$env:NUGET_PACKAGES=Join-Path $root '.nuget'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
Set-Location -LiteralPath $root
foreach($rid in @('linux-x64','linux-arm64','osx-x64','osx-arm64','win-x64')){
 dotnet publish -c Release -r $rid --self-contained false -p:UseAppHost=false --configfile (Join-Path $root 'NuGet.Config') -o (Join-Path $root ('dist-v0.1.2-final\'+$rid))
 if($LASTEXITCODE -ne 0){throw "Publish failed for $rid"}
}
