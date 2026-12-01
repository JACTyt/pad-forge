<#
.SYNOPSIS
  Builds the portable PadForge: one self-contained PadForge.exe + portable.txt (data stays next to the exe).
.EXAMPLE
  ./build/publish-portable.ps1                 # -> artifacts/portable/
  ./build/publish-portable.ps1 -Zip            # also artifacts/PadForge-<version>-portable-win-x64.zip
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\artifacts\portable'),
    [switch]$Zip,
    # Overrides <Version> from Directory.Build.props (CI passes the tag, e.g. 0.2.0).
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$project = Join-Path $root 'src\PadForge.App\PadForge.App.csproj'

if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }

if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
    $Version = $props.Project.PropertyGroup.Version
}

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:Version=$Version `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $Output
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

# Native debug symbols shipped by SkiaSharp/HarfBuzz packages (~100 MB) are not needed by users.
Get-ChildItem $Output -Filter *.pdb | Remove-Item

Set-Content -Path (Join-Path $Output 'portable.txt') -Encoding utf8 -Value @'
PadForge portable mode: profiles, settings and logs are stored in the "data" folder next to PadForge.exe.
Delete this file to use %APPDATA%\PadForge instead.
'@

if ($Zip) {
    $zipPath = Join-Path (Split-Path $Output -Parent) "PadForge-$Version-portable-win-x64.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath }
    Compress-Archive -Path (Join-Path $Output '*') -DestinationPath $zipPath
    Write-Host "Zip: $zipPath"
}

Get-ChildItem $Output | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
