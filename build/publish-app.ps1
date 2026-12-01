<#
.SYNOPSIS
  Publishes the installed layout: PadForge.exe (UI) + PadForge.Agent.exe (background agent) sharing one
  self-contained .NET runtime in a single folder. Used by the installer.
.EXAMPLE
  ./build/publish-app.ps1 -Version 0.2.0      # -> artifacts/app/
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\artifacts\app'),
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')

if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
    $Version = $props.Project.PropertyGroup.Version
}
if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }

foreach ($project in 'src\PadForge.App\PadForge.App.csproj', 'src\PadForge.Agent\PadForge.Agent.csproj') {
    dotnet publish (Join-Path $root $project) -c Release -r win-x64 --self-contained true `
        -p:Version=$Version -p:DebugType=none -o $Output
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $project failed ($LASTEXITCODE)" }
}

Get-ChildItem $Output -Filter *.pdb | Remove-Item
$size = (Get-ChildItem $Output -Recurse | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Published {0} files, {1:N1} MB -> {2}" -f (Get-ChildItem $Output -Recurse -File).Count, $size, $Output)
