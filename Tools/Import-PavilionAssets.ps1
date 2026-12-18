[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [string]$SmartCityProject
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SmartCityProject).Path
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if ($source -eq $project -or -not (Test-Path -LiteralPath (Join-Path $project 'Assets/PavilionLab/RgbdCapture.cs'))) {
    throw 'Expected distinct SmartCity2026 and Pavilion Lab Unity project folders.'
}

$folders = @('Assets/Lite3RobotModule', 'Assets/SceneCandidates/Pavilion')
$files = @(
    'Assets/Lite3RobotModule.meta',
    'Assets/SceneCandidates.meta',
    'Assets/SceneCandidates/Pavilion.meta',
    'Assets/SceneCandidates/Prepared.meta',
    'Assets/SceneCandidates/Prepared/ExhibitionPavilion.unity',
    'Assets/SceneCandidates/Prepared/ExhibitionPavilion.unity.meta'
)

foreach ($relative in ($folders + $files)) {
    if (-not (Test-Path -LiteralPath (Join-Path $source $relative))) {
        throw "Missing source resource: $relative. Pass the SmartCity2026 UnityProject folder, not its parent."
    }
}

foreach ($relative in ($folders + $files)) {
    $from = Join-Path $source $relative
    $to = Join-Path $project $relative
    if (Test-Path -LiteralPath $to) {
        Write-Output "Keeping existing $relative"
        continue
    }
    if (-not $PSCmdlet.ShouldProcess($to, 'Copy licensed local resource')) { continue }
    $parent = Split-Path -Parent $to
    if (-not (Test-Path -LiteralPath $parent)) {
        New-Item -Path $parent -ItemType Directory | Out-Null
    }
    Copy-Item -LiteralPath $from -Destination $to -Recurse
    Write-Output "Imported $relative"
}
