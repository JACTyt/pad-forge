<#
.SYNOPSIS
  Computes the version of the next release from git tags (vX.Y.Z) and Directory.Build.props.
.DESCRIPTION
  - Explicit -Version wins (e.g. "1.0.0" or "1.0.0-rc.1").
  - Otherwise the latest stable tag is bumped (patch / minor / major). The <Version> in Directory.Build.props is a
    floor: raise it there (e.g. to 0.3.0) and the next release starts from it.
  - -PreRelease appends "-pre.<N>" (N = -BuildNumber); pre-release tags never count as "latest".
  Prints the version; fails if the tag already exists.
.EXAMPLE
  ./build/next-version.ps1                     # 0.1.0 when there are no tags, then 0.1.1, 0.1.2…
  ./build/next-version.ps1 -Bump minor         # 0.2.0
  ./build/next-version.ps1 -PreRelease -BuildNumber 42   # 0.1.3-pre.42
#>
param(
    [ValidateSet('patch', 'minor', 'major')]
    [string]$Bump = 'patch',
    [string]$Version,
    [switch]$PreRelease,
    [int]$BuildNumber = 0,
    # For tests: use these tags instead of `git tag`.
    [string[]]$Tags
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')

function ConvertTo-SemVer([string]$text) {
    if ($text -match '^v?(\d+)\.(\d+)\.(\d+)$') { return [version]::new([int]$Matches[1], [int]$Matches[2], [int]$Matches[3]) }
    return $null
}

if (-not $PSBoundParameters.ContainsKey('Tags')) { $Tags = @(git -C $root tag --list 'v*') }

if ($Version) {
    $Version = $Version.TrimStart('v')
    if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Not a version: '$Version' (expected X.Y.Z or X.Y.Z-suffix)" }
} else {
    [xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
    $floor = ConvertTo-SemVer ([string]$props.Project.PropertyGroup.Version)
    if (-not $floor) { throw 'Directory.Build.props: <Version> must be X.Y.Z' }

    $latest = $Tags | ForEach-Object { ConvertTo-SemVer $_ } | Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1
    $next = if (-not $latest) { $floor } else {
        switch ($Bump) {
            'major' { [version]::new($latest.Major + 1, 0, 0) }
            'minor' { [version]::new($latest.Major, $latest.Minor + 1, 0) }
            default { [version]::new($latest.Major, $latest.Minor, $latest.Build + 1) }
        }
    }
    if ($floor -gt $next) { $next = $floor }
    $Version = "$($next.Major).$($next.Minor).$($next.Build)"
    if ($PreRelease) { $Version += "-pre.$BuildNumber" }
}

if ($Tags -contains "v$Version") { throw "Tag v$Version already exists" }
$Version
