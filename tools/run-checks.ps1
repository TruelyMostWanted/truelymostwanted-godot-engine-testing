<#
.SYNOPSIS
    Runs the guide examples (minimal-test-projects/) headless.
.DESCRIPTION
    The examples (minimal-test-projects/<guide>/scenes/example_*.tscn) share ONE project (minimal-test-projects/), built once.
    Selection (at least one):
      -Feature <x>  x is a guide name (settings-servers) or a branch of that name (699-feature-settings-servers).
                    No match: MISSING, exit 1.
      -Guides, -All the examples of every guide.
      -Changed      guides with changes since -Base (default: merge base with origin/main).
    Exit code 0: everything passed; 1: an example failed, a scene did not run (NOT RUN) or MISSING.
.EXAMPLE
    ./tools/run-checks.ps1 -Godot <godot.windows.editor.x86_64.mono.exe> -Feature path-prefixes
.EXAMPLE
    ./tools/run-checks.ps1 -Godot <exe> -Guides
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Godot,
    [string]$Feature = '',
    [switch]$All,
    [switch]$Guides,
    [switch]$Changed,
    [string]$Base = '',
    [int]$Timeout = 120,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$root = $script:RepoRoot
if (-not ($Feature -or $All -or $Guides -or $Changed)) { throw 'Select what to run: -Feature <guide|branch>, -Guides, -All or -Changed.' }
$Godot = Resolve-ConsoleExe $Godot
$watch = [Diagnostics.Stopwatch]::StartNew()

# ---- selection
$guideFolders = @(Get-GuideFolders)
$selectedGuides = @()

if ($Feature) {
    $key = $Feature.Trim() -replace '^\d+-[a-z]+-', ''
    $selectedGuides += @($guideFolders | Where-Object { $_.Name -eq $key })
    if (-not $selectedGuides) { Write-Host "MISSING: no guide for '$Feature'" -ForegroundColor Red; exit 1 }
}
if ($All -or $Guides) { $selectedGuides += $guideFolders }
if ($Changed) {
    if (-not $Base) {
        # Windows PowerShell 5.1 turns git's stderr into a terminating error under Stop: relax it around the native call.
        $ErrorActionPreference = 'Continue'
        $Base = (& git -C $root merge-base HEAD origin/main 2>&1 | Where-Object { $_ -is [string] })
        $ok = ($LASTEXITCODE -eq 0)
        $ErrorActionPreference = 'Stop'
        if (-not $ok -or -not $Base) { $Base = 'HEAD' }
    }
    $files = @(& git -C $root diff --name-only $Base) + @(& git -C $root ls-files -o --exclude-standard)
    $allGuides = @($files | Where-Object { $_ -match '^(Directory\.Build\.props|nuget\.config)' }).Count -gt 0
    foreach ($file in $files) {
        if ($file -match '^minimal-test-projects/([^/]+)/') { $name = $Matches[1]; $selectedGuides += @($guideFolders | Where-Object { $_.Name -eq $name }) }
    }
    if ($allGuides) { $selectedGuides += $guideFolders }
    if (-not $selectedGuides) { Write-Host "Nothing changed since $Base." -ForegroundColor Yellow }
}
$selectedGuides = @($selectedGuides | Sort-Object FullName -Unique)
if (-not $selectedGuides) { exit 0 }

if (-not $NoBuild) {
    Write-Host '==> use-engine' -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot 'use-engine.ps1') -Godot $Godot
}

# ---- one run of the guides project
$scenes = @(foreach ($guide in $selectedGuides) { foreach ($language in @('gd', 'cs')) { "example=res://$($guide.Name)/scenes/example_$language.tscn" } })
$label = 'minimal-test-projects'
$result = Join-Path ([IO.Path]::GetTempPath()) "run-checks-$PID.result"
$psExe = (Get-Process -Id $PID).Path
$arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'run-project.ps1'), '-Godot', $Godot,
    '-ProjectDir', (Join-Path $root $label), '-Label', $label, '-ResultFile', $result, '-Scenes', ($scenes -join ','), '-Timeout', $Timeout)
if ($NoBuild) { $arguments += '-NoBuild' }
& $psExe $arguments

$results = @()
if (Test-Path $result) {
    foreach ($line in Get-Content $result) {
        $part = $line -split '\|'
        $results += [pscustomobject]@{ Project = $part[0]; Kind = $part[1]; Language = $part[2]; Result = $part[3]; PeakMB = $part[4]; Scene = $part[5] }
    }
    Remove-Item $result
}
else { $results += [pscustomobject]@{ Project = $label; Kind = 'run'; Language = '-'; Result = 'FAILED (no result)'; PeakMB = 0; Scene = '-' } }
# A run that stops early leaves out its last scenes and no line says so: compare with the scenes it was given.
$ran = @($results | ForEach-Object { $_.Scene })
foreach ($entry in $scenes) {
    $scene = ($entry -split '=', 2)[1] -replace '^res://', ''
    if ($ran -notcontains $scene) {
        $language = if ($scene -match '_cs\.tscn$') { 'cs' } else { 'gd' }
        $results += [pscustomobject]@{ Project = $label; Kind = 'example'; Language = $language; Result = 'NOT RUN'; PeakMB = 0; Scene = $scene }
    }
}

$results | Format-Table -AutoSize
Write-Host "Total: $([math]::Round($watch.Elapsed.TotalSeconds)) s"
if ($results | Where-Object { $_.Result -ne 'PASSED' }) { exit 1 }
exit 0
