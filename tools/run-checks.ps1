<#
.SYNOPSIS
    Runs the unit tests (unit-test-projects/<guide>/) and the guide examples (minimal-test-projects/) headless.
.DESCRIPTION
    Every unit-test project is its own Godot project: it is built and imported alone, then test_gd.tscn and test_cs.tscn run.
    Guide examples (minimal-test-projects/<guide>/scenes/example_*.tscn) share ONE project (minimal-test-projects/), built once.
    Selection (at least one):
      -Feature <x>  x is an issue (699 or #699), a branch (699-feature-name) or a guide name (settings-servers).
                    Runs every unit-test project whose feature.cfg lists the issue, plus the examples of those guides.
                    No match: MISSING, exit 1.
      -All          every unit-test project (use -Jobs to run several at once).
      -Guides       the examples of every guide.
      -Changed      projects and guides with changes since -Base (default: merge base with origin/main).
    A copy of tools/shared/checks (addons/truely_checks) that differs from the source fails the run (DRIFT, exit 1):
    run tools/sync-shared.ps1.
    Exit code 0: everything passed; 1: a check failed, a scene did not run (NOT RUN), DRIFT or MISSING.
.EXAMPLE
    ./tools/run-checks.ps1 -Godot <godot.windows.editor.x86_64.mono.exe> -Feature 15
.EXAMPLE
    ./tools/run-checks.ps1 -Godot <exe> -All -Jobs 4
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Godot,
    [string]$Feature = '',
    [switch]$All,
    [switch]$Guides,
    [switch]$Changed,
    [string]$Base = '',
    [ValidateSet('all', 'test', 'example')]
    [string]$Only = 'all',
    [int]$Jobs = 1,
    [int]$Timeout = 120,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$root = $script:RepoRoot
if (-not ($Feature -or $All -or $Guides -or $Changed)) { throw 'Select what to run: -Feature <issue|branch|guide>, -All, -Guides or -Changed.' }
if ($Jobs -lt 1) { $Jobs = 1 }
$Godot = Resolve-ConsoleExe $Godot
$watch = [Diagnostics.Stopwatch]::StartNew()

# ---- selection
$units = @(Get-UnitTestProjects)
$guideFolders = @(Get-GuideFolders)
$selectedUnits = @()
$selectedGuides = @()
$missing = @()

if ($Feature) {
    $key = $Feature.Trim().TrimStart('#')
    $issue = 0
    if ($key -match '^\d+$') { $issue = [int]$key }
    elseif ($key -match '^(\d+)-[a-z]+-') { $issue = [int]$Matches[1] }
    if ($issue -gt 0) {
        $selectedUnits += @($units | Where-Object { (Get-FeatureIssues $_.FullName) -contains $issue })
    }
    else {
        $selectedUnits += @($units | Where-Object { $_.Name -eq $key })
        $selectedGuides += @($guideFolders | Where-Object { $_.Name -eq $key })
    }
    $selectedGuides += @($guideFolders | Where-Object { $name = $_.Name; @($selectedUnits | Where-Object { $_.Name -eq $name }).Count -gt 0 })
    if (-not $selectedUnits -and -not $selectedGuides) { $missing += "MISSING: no unit-test project or guide for '$Feature'" }
}
if ($All) { $selectedUnits += $units }
if ($Guides) { $selectedGuides += $guideFolders }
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
    $allUnits = @($files | Where-Object { $_ -match '^(tools/shared/checks/|Directory\.Build\.props|nuget\.config)' }).Count -gt 0
    foreach ($file in $files) {
        if ($file -match '^unit-test-projects/([^/]+)/') { $name = $Matches[1]; $selectedUnits += @($units | Where-Object { $_.Name -eq $name }) }
        if ($file -match '^minimal-test-projects/([^/]+)/') { $name = $Matches[1]; $selectedGuides += @($guideFolders | Where-Object { $_.Name -eq $name }) }
    }
    if ($allUnits) { $selectedUnits += $units }
    if (-not $selectedUnits -and -not $selectedGuides) { Write-Host "Nothing changed since $Base." -ForegroundColor Yellow }
}
$selectedUnits = @($selectedUnits | Sort-Object FullName -Unique)
$selectedGuides = @($selectedGuides | Sort-Object FullName -Unique)

# ---- drift check (tools/shared/checks against every copy)
$drift = @()
$sourceHash = Get-TreeHash (Join-Path $root 'tools/shared/checks')
foreach ($project in $selectedUnits) {
    $copy = Join-Path $project.FullName 'addons/truely_checks'
    if (-not (Test-Path $copy) -or (Get-TreeHash $copy) -ne $sourceHash) {
        $drift += "DRIFT: unit-test-projects/$($project.Name)/addons/truely_checks differs from tools/shared/checks (run tools/sync-shared.ps1)"
    }
}

$problems = @($missing) + @($drift)
if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    exit 1
}
if (-not $selectedUnits -and -not $selectedGuides) { exit 0 }

if (-not $NoBuild) {
    Write-Host '==> use-engine' -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot 'use-engine.ps1') -Godot $Godot
}

# ---- one job per project
$kindsUnit = if ($Only -eq 'example') { @() } else { @('test') }
$kindsGuide = if ($Only -eq 'test') { @() } else { @('example') }
$queue = @()
foreach ($project in $selectedUnits) {
    if ($kindsUnit.Count -eq 0) { continue }
    $scenes = @('gd', 'cs') | ForEach-Object { "test=res://scenes/test_$_.tscn" }
    $queue += [pscustomobject]@{ Label = "unit-test-projects/$($project.Name)"; Dir = $project.FullName; Scenes = ($scenes -join ',') }
}
if ($selectedGuides.Count -gt 0 -and $kindsGuide.Count -gt 0) {
    $scenes = foreach ($guide in $selectedGuides) { foreach ($language in @('gd', 'cs')) { "example=res://$($guide.Name)/scenes/example_$language.tscn" } }
    $queue += [pscustomobject]@{ Label = 'minimal-test-projects'; Dir = (Join-Path $root 'minimal-test-projects'); Scenes = ($scenes -join ',') }
}

$psExe = (Get-Process -Id $PID).Path
$runner = Join-Path $PSScriptRoot 'run-project.ps1'
$tmp = [IO.Path]::GetTempPath()
$running = @()
$results = @()
$exit = 0

function Complete-Job($job) {
    $job.Process.WaitForExit()
    Write-Host ''
    Write-Host "##### $($job.Label) ($([math]::Round($job.Watch.Elapsed.TotalSeconds)) s)" -ForegroundColor Cyan
    Write-Host (Get-Content $job.Log -Raw)
    if (Test-Path $job.Result) {
        foreach ($line in Get-Content $job.Result) {
            $part = $line -split '\|'
            $script:results += [pscustomobject]@{ Project = $part[0]; Kind = $part[1]; Language = $part[2]; Result = $part[3]; PeakMB = $part[4]; Scene = $part[5] }
        }
    }
    else { $script:results += [pscustomobject]@{ Project = $job.Label; Kind = 'run'; Language = '-'; Result = 'FAILED (no result)'; PeakMB = 0 } }
    # A run that stops early leaves out its last scenes and no line says so: compare with the scenes it was given.
    $ran = @($script:results | Where-Object { $_.Project -eq $job.Label } | ForEach-Object { $_.Scene })
    foreach ($entry in ($job.Scenes -split ',' | Where-Object { $_ })) {
        $kind, $scene = $entry -split '=', 2
        $scene = $scene -replace '^res://', ''
        if ($ran -notcontains $scene) {
            $language = if ($scene -match '_cs\.tscn$') { 'cs' } else { 'gd' }
            $script:results += [pscustomobject]@{ Project = $job.Label; Kind = $kind; Language = $language; Result = 'NOT RUN'; PeakMB = 0; Scene = $scene }
        }
    }
    Remove-Item $job.Log, "$($job.Log).err", $job.Result -ErrorAction SilentlyContinue
}

$index = 0
$serial = 0
while ($index -lt $queue.Count -or $running.Count -gt 0) {
    while ($index -lt $queue.Count -and $running.Count -lt $Jobs) {
        $item = $queue[$index]
        $index++
        $serial++
        $log = Join-Path $tmp "run-checks-$PID-$serial.log"
        $result = Join-Path $tmp "run-checks-$PID-$serial.result"
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$runner`"", '-Godot', "`"$Godot`"", '-ProjectDir', "`"$($item.Dir)`"",
            '-Label', "`"$($item.Label)`"", '-ResultFile', "`"$result`"", '-Scenes', "`"$($item.Scenes)`"", '-Timeout', $Timeout)
        if ($NoBuild) { $arguments += '-NoBuild' }
        $process = Start-Process -FilePath $psExe -ArgumentList $arguments -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
        $running += [pscustomobject]@{ Label = $item.Label; Scenes = $item.Scenes; Process = $process; Log = $log; Result = $result; Watch = [Diagnostics.Stopwatch]::StartNew() }
    }
    Start-Sleep -Milliseconds 500
    $done = @($running | Where-Object { $_.Process.HasExited })
    foreach ($job in $done) { Complete-Job $job }
    $running = @($running | Where-Object { $done -notcontains $_ })
}

$results | Format-Table -AutoSize
Write-Host "Total: $([math]::Round($watch.Elapsed.TotalSeconds)) s, jobs: $Jobs, projects: $($queue.Count)"
if ($results | Where-Object { $_.Result -ne 'PASSED' }) { exit 1 }
exit 0
