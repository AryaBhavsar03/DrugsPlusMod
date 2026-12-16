<#
.SYNOPSIS
    Regenerates every DrugsPlus model and icon and exports them to the Unity project:
      1. tools/blender/drugsplus/build_models.py  -> blender/DrugsPlus/<Name>.blend
      2. tools/blender/drugsplus/render_icons.py  -> unity/S1ModAssets/Assets/Mods/DrugsPlus/Icons/DP_<Name>_Icon.png
      3. tools/Export-BlenderModels.ps1 -Mod DrugsPlus -> unity/S1ModAssets/Assets/Mods/DrugsPlus/Models/<Name>.fbx
    Then run tools/Build-UnityBundles.ps1 (from your own terminal) to build drugsplus.bundle into src/DrugsPlus/Assets.

.EXAMPLE
    .\tools\Build-DrugsPlusModels.ps1
    .\tools\Build-DrugsPlusModels.ps1 -Models DP_PillPress,DP_Refinery
#>
param(
    # Only rebuild these models (icons are re-rendered for the item models among them).
    [string[]]$Models,
    [string]$Blender
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$scripts = Join-Path $PSScriptRoot 'blender\drugsplus'

if (-not $Blender) {
    $Blender = Get-ChildItem 'C:\Program Files\Blender Foundation\*\blender.exe' -ErrorAction SilentlyContinue |
        Sort-Object { [version](($_.Directory.Name -replace '[^0-9.]', '').Trim('.')) } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Blender -or -not (Test-Path $Blender)) { throw "blender.exe not found. Pass it with -Blender." }

function Invoke-Blender([string]$Script, [string[]]$Arguments) {
    $output = & $Blender --background --factory-startup --python (Join-Path $scripts $Script) -- @Arguments 2>&1
    $output | Where-Object { $_ -match '^\[(build_models|render_icons)\]' } | ForEach-Object { Write-Host $_ }
    $errors = $output | Where-Object { $_ -match 'Traceback|Error:' }
    if ($LASTEXITCODE -ne 0 -or $errors) { $errors | ForEach-Object { Write-Host $_ -ForegroundColor Red }; throw "Blender failed running $Script" }
}

Invoke-Blender 'build_models.py' $Models
$iconModels = 'DP_PoppySeedPacket', 'DP_FreshPods', 'DP_ScoredPods', 'DP_CuredPods', 'DP_RawOpiumGum', 'DP_BasePowder'
$icons = if ($Models) { $Models | Where-Object { $iconModels -contains $_ } } else { $iconModels }
if ($icons) { Invoke-Blender 'render_icons.py' $icons }
& (Join-Path $PSScriptRoot 'Export-BlenderModels.ps1') -Mod DrugsPlus
Write-Host "Done. Next: .\tools\Build-UnityBundles.ps1 (from your own terminal), then build the solution."
