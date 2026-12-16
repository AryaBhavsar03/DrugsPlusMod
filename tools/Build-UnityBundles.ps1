<#
.SYNOPSIS
    Runs the Unity project (unity/S1ModAssets) headless: sets up URP if needed, creates prefabs
    for new models, and builds every mod's asset bundle into src/<Mod>/Assets/.
    Same as the "S1 Modding" menu items, without opening the editor.

    Close the Unity editor first if it has this project open (Unity allows one instance per project).

.EXAMPLE
    .\tools\Build-UnityBundles.ps1               # set up + prefabs + bundles
    .\tools\Build-UnityBundles.ps1 -ImportOnly   # just open/import the project and quit
#>
param(
    [switch]$ImportOnly,
    # Path to Unity.exe (default: the version in ProjectVersion.txt, installed by Unity Hub).
    [string]$Unity
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'unity\S1ModAssets'
$versionLine = Select-String -Path (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)'
$version = $versionLine.Matches[0].Groups[1].Value

if (-not $Unity) { $Unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe" }
if (-not (Test-Path $Unity)) { throw "Unity $version not found at '$Unity'. Install it with Unity Hub, or pass -Unity." }

$lockFile = Join-Path $project 'Temp\UnityLockfile'
if (Test-Path $lockFile) {
    try { [IO.File]::Open($lockFile, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw 'The Unity editor has this project open. Close it, or use the S1 Modding menu inside Unity instead.' }
}

$logDir = Join-Path $project 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir 'batch.log'

$arguments = "-batchmode -nographics -quit -projectPath `"$project`" -logFile `"$log`""
if (-not $ImportOnly) { $arguments += ' -executeMethod S1Modding.Editor.S1ModdingMenu.BatchBuild' }

Write-Host "Running Unity $version headless. Full log: $log"
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru -NoNewWindow

Get-Content $log | Where-Object { $_ -match '\[S1 Modding\]|error CS\d+|Scripts have compiler errors|^\w*Exception: |No valid Unity Editor license' } |
    Select-Object -Last 40 | ForEach-Object { Write-Host $_ }

if ($process.ExitCode -ne 0) {
    Write-Host "Unity exited with code $($process.ExitCode). See $log" -ForegroundColor Red
    exit $process.ExitCode
}
Write-Host 'Unity finished successfully.' -ForegroundColor Green
