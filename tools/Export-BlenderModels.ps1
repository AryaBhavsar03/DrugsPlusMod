<#
.SYNOPSIS
    Exports every blender/<ModName>/*.blend to unity/S1ModAssets/Assets/Mods/<ModName>/Models/*.fbx.

.EXAMPLE
    .\tools\Export-BlenderModels.ps1
    .\tools\Export-BlenderModels.ps1 -Mod ExampleMod
    .\tools\Export-BlenderModels.ps1 -Blender "D:\Blender\blender.exe"
#>
param(
    # Only export this mod's folder (default: all of them).
    [string]$Mod,
    # Path to blender.exe (default: newest install under C:\Program Files\Blender Foundation).
    [string]$Blender
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sourceRoot = Join-Path $root 'blender'
$unityMods = Join-Path $root 'unity\S1ModAssets\Assets\Mods'
$exportScript = Join-Path $PSScriptRoot 'blender\export_fbx.py'

if (-not $Blender) {
    $Blender = Get-ChildItem 'C:\Program Files\Blender Foundation\*\blender.exe' -ErrorAction SilentlyContinue |
        Sort-Object { [version](($_.Directory.Name -replace '[^0-9.]', '').Trim('.')) } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Blender -or -not (Test-Path $Blender)) {
    throw "blender.exe not found. Pass it with -Blender 'C:\path\to\blender.exe'."
}

$modDirs = Get-ChildItem $sourceRoot -Directory | Where-Object { -not $Mod -or $_.Name -eq $Mod }
if (-not $modDirs) { throw "No mod folders found in $sourceRoot$(if ($Mod) { " matching '$Mod'" })." }

$count = 0
foreach ($modDir in $modDirs) {
    foreach ($blend in Get-ChildItem $modDir.FullName -Filter *.blend) {
        $out = Join-Path $unityMods "$($modDir.Name)\Models\$($blend.BaseName).fbx"
        Write-Host "Exporting $($modDir.Name)/$($blend.Name) -> $out"
        & $Blender $blend.FullName --background --factory-startup --python $exportScript -- $out | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $out)) { throw "Blender failed to export $($blend.FullName)" }
        $count++
    }
}
Write-Host "Exported $count model(s). In Unity: S1 Modding > Create Prefabs From Models, then S1 Modding > Build Asset Bundles."
