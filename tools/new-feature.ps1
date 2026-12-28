<#
.SYNOPSIS
    Creates the guide example of a feature from tools/templates/guide/.
.DESCRIPTION
    The name is the wiki guide in kebab case: Audio-Bus-Settings -> audio-bus-settings.
    Creates minimal-test-projects/<name>/ (example scenes and scripts). Replaces __FEATURE_PASCAL__, __FEATURE_KEBAB__,
    __FEATURE_TITLE__ and __FEATURE_WIKI__ in the copied files.
.EXAMPLE
    ./tools/new-feature.ps1 -Name audio-bus-settings
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-z][a-z0-9]*(-[a-z0-9]+)*$')]
    [string]$Name
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$root = $script:RepoRoot
$guide = Join-Path $root "minimal-test-projects/$Name"
if (Test-Path $guide) { throw "Folder already exists: $guide" }

$words = $Name -split '-' | ForEach-Object { $_.Substring(0, 1).ToUpper() + $_.Substring(1) }
$pascal = $words -join ''
$wiki = $words -join '-'
$title = $words -join ' '

function Copy-Template([string]$From, [string]$To) {
    Copy-Item -Path (Join-Path $root $From) -Destination $To -Recurse
    # UIDs must be unique per project: Godot creates new ones on import
    Get-ChildItem -Path $To -Recurse -File -Filter *.uid | Remove-Item
    $utf8NoBom = New-Object System.Text.UTF8Encoding $false
    Get-ChildItem -Path $To -Recurse -File | Where-Object { $_.Extension -in '.gd', '.cs', '.tscn' } | ForEach-Object {
        $text = [IO.File]::ReadAllText($_.FullName)
        $text = $text -replace ' uid="uid://[a-z0-9]+"', ''
        $text = $text.Replace('__FEATURE_PASCAL__', $pascal).Replace('__FEATURE_KEBAB__', $Name).Replace('__FEATURE_TITLE__', $title)
        $text = $text.Replace('__FEATURE_WIKI__', $wiki)
        [IO.File]::WriteAllText($_.FullName, $text, $utf8NoBom)
    }
}

Copy-Template 'tools/templates/guide' $guide

Write-Host "Created minimal-test-projects/$Name (C# namespace TruelyInteractive.$pascal)" -ForegroundColor Green
Write-Host "Next: Example.gd/.cs from the wiki guide, then tools/run-checks.ps1 -Godot <exe> -Feature $Name"
