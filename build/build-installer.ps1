<#
.SYNOPSIS
  Builds the PadForge installer: publishes the app (UI + agent) and compiles installer/PadForge.iss.
  Inno Setup is taken from the Tools.InnoSetup NuGet package into artifacts/tools (no system install needed).
.EXAMPLE
  ./build/build-installer.ps1 -Version 0.2.0   # -> artifacts/PadForge-0.2.0-setup-win-x64.exe
#>
param(
    [string]$Version,
    [string]$InnoVersion = '6.7.3',
    [switch]$SkipPublish
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$artifacts = Join-Path $root 'artifacts'
$appDir = Join-Path $artifacts 'app'

if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
    $Version = $props.Project.PropertyGroup.Version
}

if (-not $SkipPublish) { & (Join-Path $PSScriptRoot 'publish-app.ps1') -Output $appDir -Version $Version }
if (-not (Test-Path (Join-Path $appDir 'PadForge.Agent.exe'))) { throw "Published app not found in $appDir" }

$innoDir = Join-Path $artifacts "tools\innosetup-$InnoVersion"
$iscc = Join-Path $innoDir 'tools\ISCC.exe'
if (-not (Test-Path $iscc)) {
    New-Item -ItemType Directory -Force $innoDir | Out-Null
    $nupkg = Join-Path $innoDir 'innosetup.zip'
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/tools.innosetup/$InnoVersion/tools.innosetup.$InnoVersion.nupkg" -OutFile $nupkg
    Expand-Archive $nupkg -DestinationPath $innoDir -Force
    Remove-Item $nupkg
}

# VersionInfoVersion must be numeric: drop any pre-release suffix (0.2.0-beta.1 -> 0.2.0).
$numericVersion = ($Version -split '[-+]')[0]
& $iscc "/DAppVersion=$Version" "/DAppNumericVersion=$numericVersion" "/DSourceDir=$appDir" "/DOutputDir=$artifacts" /Q `
    (Join-Path $root 'installer\PadForge.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

Get-ChildItem $artifacts -Filter "PadForge-$Version-setup-*.exe" | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
