<#
.SYNOPSIS
    Builds the native class SilentCutscene for the Windows or Linux editor of OUR engine build.
.DESCRIPTION
    1. Dumps api/extension_api.json and api/gdextension_interface.json from the engine (godot-cpp must match the engine).
    2. Builds godot-cpp and src/ with SCons into bin/.
    3. Writes controlling_all_audio_players.gdextension (not committed: without the DLL the editor would print an error for it).
.EXAMPLE
    ./build.ps1 -Godot <engine>/bin/godot.windows.editor.x86_64.mono.console.exe
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Godot,
    [string]$Target = 'template_debug'
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (-not (Test-Path 'godot-cpp')) { git clone --depth 1 https://github.com/godotengine/godot-cpp godot-cpp }
New-Item -ItemType Directory -Force api | Out-Null
# The editor must not import the build files (.obj, .json) of godot-cpp and api.
New-Item -ItemType File -Force godot-cpp/.gdignore, api/.gdignore | Out-Null
Push-Location api
& $Godot --headless --dump-extension-api --dump-gdextension-interface-json | Out-Null
Pop-Location
# Windows PowerShell 5.1 has no $IsWindows; pwsh on Linux sets it to false.
$platform = if ($PSVersionTable.PSEdition -eq 'Desktop' -or $IsWindows) { 'windows' } else { 'linux' }
$extension = if ($platform -eq 'windows') { 'dll' } else { 'so' }
scons platform=$platform arch=x86_64 target=$Target gdextension_dir=api
if ($LASTEXITCODE -ne 0) { throw 'scons failed' }
$library = "res://controlling-all-audio-players/native/bin/controlling_all_audio_players.$platform.$Target.x86_64.$extension"
@"
[configuration]
entry_symbol = "controlling_all_audio_players_init"
compatibility_minimum = "4.5"

[libraries]
$platform.debug.x86_64 = "$library"
$platform.editor.x86_64 = "$library"
"@ | ForEach-Object { [System.IO.File]::WriteAllText("$PWD/controlling_all_audio_players.gdextension", $_, (New-Object System.Text.UTF8Encoding($false))) }
