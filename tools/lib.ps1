# Helpers shared by the scripts in tools/. Dot-source it: . (Join-Path $PSScriptRoot 'lib.ps1')
# Works in Windows PowerShell 5.1 and pwsh. ASCII only (5.1 reads a file without BOM as ANSI).

$script:RepoRoot = Split-Path -Parent $PSScriptRoot

function Get-GuideFolders {
    $root = Join-Path $script:RepoRoot 'minimal-test-projects'
    if (-not (Test-Path $root)) { return @() }
    return @(Get-ChildItem -Path $root -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'scenes') })
}

function Resolve-ConsoleExe([string]$Godot) {
    # On Windows the editor exe is a GUI program (no exit code, no wait): use the console wrapper next to it.
    if (-not (Test-Path $Godot)) { throw "Godot executable not found: $Godot" }
    if ($Godot -match '\.exe$' -and $Godot -notmatch '[._]console\.exe$') {
        $candidates = @(($Godot -replace '\.exe$', '.console.exe'), ($Godot -replace '\.exe$', '_console.exe'))
        $console = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $console) { throw "Console executable not found next to the editor: $($candidates -join ' or ')" }
        return $console
    }
    return $Godot
}
