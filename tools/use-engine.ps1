<#
.SYNOPSIS
    Makes the projects use the .NET packages of an engine build: copies them to the NuGet feed and sets the SDK version.
.DESCRIPTION
    A Mono engine carries its packages in GodotSharp/Tools/nupkgs next to the executable. nuget.config takes the Godot
    packages only from the feed folder (default: ../nuget-local, one level above the repository). This script
      1. copies the packages of the engine to the feed (-Feed),
      2. removes cached copies of a changed package from the NuGet cache,
      3. sets Sdk="Godot.NET.Sdk/<version>" in minimal-test-projects/. Godot checks the
         version in each .csproj when it opens a project and rewrites a file that differs.
    run-checks.ps1 calls it before the build.
.EXAMPLE
    ./tools/use-engine.ps1 -Godot P:/Projects/GitHub/truelymostwanted-godot-engine/bin/godot.windows.editor.x86_64.mono.exe
.EXAMPLE
    ./tools/use-engine.ps1 -Godot <exe> -Feed C:/feeds/godot
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Godot,
    [string]$Feed = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
if (-not $Feed) { $Feed = Join-Path $script:RepoRoot '../nuget-local' }
$Feed = [IO.Path]::GetFullPath($Feed)

$engineDir = if (Test-Path $Godot -PathType Container) { $Godot } else { Split-Path -Parent $Godot }
$nupkgs = Join-Path $engineDir 'GodotSharp/Tools/nupkgs'
if (-not (Test-Path $nupkgs)) { throw "No GodotSharp/Tools/nupkgs next to the engine: $engineDir (not a Mono build?)" }

# Local build folders can keep packages of older versions: the newest one belongs to the engine.
$sdk = @(Get-ChildItem $nupkgs -Filter 'Godot.NET.Sdk.*.nupkg' | Sort-Object LastWriteTime -Descending)
if ($sdk.Count -eq 0) { throw "No Godot.NET.Sdk package in $nupkgs" }
$version = $sdk[0].Name -replace '^Godot\.NET\.Sdk\.(.+)\.nupkg$', '$1'
Write-Host "Engine packages $version from $nupkgs" -ForegroundColor Cyan

New-Item -ItemType Directory -Force $Feed | Out-Null
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }
$pattern = "\.$([regex]::Escape($version))\.s?nupkg$"
foreach ($file in Get-ChildItem $nupkgs -File | Where-Object { $_.Name -match $pattern }) {
    $target = Join-Path $Feed $file.Name
    if (Test-Path $target) {
        if ((Get-FileHash $target).Hash -eq (Get-FileHash $file.FullName).Hash) { continue }
        # Same version, other content: NuGet would keep using the old copy from its cache.
        $id = $file.Name -replace $pattern, ''
        $cached = Join-Path $cache "$($id.ToLowerInvariant())/$($version.ToLowerInvariant())"
        if (Test-Path $cached) { Remove-Item -Recurse -Force $cached; Write-Host "  removed cached $id $version" }
    }
    Copy-Item $file.FullName $target -Force
    Write-Host "  copied $($file.Name)"
}

$csprojs = @(Get-ChildItem -Path (Join-Path $script:RepoRoot 'minimal-test-projects') -Filter *.csproj)
foreach ($csproj in $csprojs) {
    $text = [IO.File]::ReadAllText($csproj.FullName)
    $updated = [regex]::Replace($text, 'Sdk="Godot\.NET\.Sdk/[^"]+"', "Sdk=`"Godot.NET.Sdk/$version`"")
    if ($updated -ne $text) {
        [IO.File]::WriteAllText($csproj.FullName, $updated)
        Write-Host "  $($csproj.Name) now uses Godot.NET.Sdk/$version"
    }
}
