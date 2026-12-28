<#
.SYNOPSIS
    Builds, imports and runs the scenes of ONE Godot project headless. Started by run-checks.ps1.
.DESCRIPTION
    Writes one line per step to -ResultFile: label|kind|language|result|peak MB|scene. Exit code 0 when every step passed.
    An example passes with exit code 0 and without a line starting with ERROR.
    The import must leave the .csproj unchanged. Every scene must finish within -Timeout seconds.
#>
param(
    [Parameter(Mandatory = $true)] [string]$Godot,
    [Parameter(Mandatory = $true)] [string]$ProjectDir,
    [Parameter(Mandatory = $true)] [string]$Label,
    [Parameter(Mandatory = $true)] [string]$ResultFile,
    # comma separated "example=res://path.tscn"
    [Parameter(Mandatory = $true)] [string]$Scenes,
    [int]$Timeout = 120,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$log = Join-Path ([IO.Path]::GetTempPath()) ("run-project-$PID.log")
$failed = $false
Remove-Item $ResultFile -ErrorAction SilentlyContinue

function Add-Result([string]$Kind, [string]$Language, [string]$Result, [double]$PeakMb = 0, [string]$Scene = '-') {
    Add-Content -Path $ResultFile -Value ('{0}|{1}|{2}|{3}|{4}|{5}' -f $Label, $Kind, $Language, $Result, [math]::Round($PeakMb), $Scene)
    if ($Result -ne 'PASSED') { $script:failed = $true }
}

# Windows PowerShell 5.1 has no $IsWindows; pwsh on Linux and macOS sets it to false.
$onWindows = $PSVersionTable.PSEdition -eq 'Desktop' -or $IsWindows

function Get-TreeWorkingSet([int]$RootId) {
    # The console wrapper starts the real engine process: sum the working set of the whole process tree.
    # Linux and macOS have no console wrapper: the engine is the process itself.
    if (-not $onWindows) { return [double](Get-Process -Id $RootId -ErrorAction SilentlyContinue).WorkingSet64 }
    $all = @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, WorkingSetSize)
    $ids = @($RootId)
    $sum = 0
    for ($i = 0; $i -lt $ids.Count; $i++) {
        foreach ($p in $all) {
            if ($p.ProcessId -eq $ids[$i]) { $sum += [double]$p.WorkingSetSize }
            elseif ($p.ParentProcessId -eq $ids[$i] -and $ids -notcontains [int]$p.ProcessId) { $ids += [int]$p.ProcessId }
        }
    }
    return $sum
}

function Invoke-Godot([string[]]$GodotArgs, [string]$Kind) {
    $quoted = $GodotArgs | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }
    $process = Start-Process -FilePath $Godot -ArgumentList $quoted -NoNewWindow -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $handle = $process.Handle  # keeps the exit code available after the process ended
    $peak = 0
    $deadline = (Get-Date).AddSeconds($Timeout)
    while (-not $process.WaitForExit(500)) {
        $peak = [math]::Max($peak, (Get-TreeWorkingSet $process.Id))
        if ((Get-Date) -gt $deadline) { if ($onWindows) { & taskkill /T /F /PID $process.Id | Out-Null } else { $process.Kill($true) }; $process.WaitForExit(); return @{ Result = 'TIMEOUT'; Output = ''; Peak = $peak / 1MB } }
    }
    $output = (@(Get-Content $log, "$log.err" -ErrorAction SilentlyContinue) -join "`n")
    Write-Host $output
    $result = 'PASSED'
    if ($process.ExitCode -ne 0) { $result = "FAILED ($($process.ExitCode))" }
    elseif ($Kind -eq 'example' -and $output -cmatch '(?m)^(SCRIPT )?ERROR') { $result = 'FAILED (ERROR in output)' }
    return @{ Result = $result; Output = $output; Peak = $peak / 1MB }
}

try {
    $csproj = @(Get-ChildItem -Path $ProjectDir -Filter *.csproj)[0].FullName
    if (-not $NoBuild) {
        Write-Host "==> [$Label] dotnet build" -ForegroundColor Cyan
        Push-Location $ProjectDir
        try {
            & dotnet build -nodeReuse:false --nologo -v:minimal
            if ($LASTEXITCODE -ne 0) { Add-Result 'build' '-' "FAILED ($LASTEXITCODE)"; exit 1 }
        }
        finally { Pop-Location }
        Add-Result 'build' '-' 'PASSED'
    }

    # the editor imports the project once, so that script classes are known
    Write-Host "==> [$Label] import" -ForegroundColor Cyan
    $before = (Get-FileHash $csproj).Hash
    $run = Invoke-Godot @('--headless', '--path', $ProjectDir, '--import') 'import'
    if ($run.Result -ne 'PASSED') { Add-Result 'import' '-' $run.Result $run.Peak; exit 1 }
    $csprojResult = if ((Get-FileHash $csproj).Hash -eq $before) { 'PASSED' } else { 'FAILED (csproj changed by --import)' }
    Add-Result 'import' '-' $csprojResult $run.Peak

    foreach ($entry in ($Scenes -split ',' | Where-Object { $_ })) {
        $kind, $scene = $entry -split '=', 2
        $language = if ($scene -match '_cs\.tscn$') { 'cs' } else { 'gd' }
        $file = Join-Path $ProjectDir ($scene -replace '^res://', '')
        $shown = $scene -replace '^res://', ''
        if (-not (Test-Path $file)) { Add-Result $kind $language 'MISSING' 0 $shown; continue }
        Write-Host "==> [$Label] $scene" -ForegroundColor Cyan
        $run = Invoke-Godot @('--headless', '--path', $ProjectDir, $scene) $kind
        Add-Result $kind $language $run.Result $run.Peak $shown
    }
}
finally {
    Remove-Item $log, "$log.err" -ErrorAction SilentlyContinue
}
if ($failed) { exit 1 }
exit 0
