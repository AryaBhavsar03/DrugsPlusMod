<#
.SYNOPSIS
    Runs a mod's automated in-game self-test (see src/Shared/DevHarness.cs) against one save, safely.

    1. Builds and deploys the mods (unless -NoBuild).
    2. Backs up the save to Documents\Schedule I save backups\ and fingerprints every file in it.
    3. Writes <game>\UserData\S1SelfTest.json and starts the game. The mod loads the save, runs its tests with
       saving blocked, writes result.json + screenshots to test-output\<Mod>\<timestamp>\, and quits.
    4. Verifies the save is byte-for-byte unchanged; if not, restores it from the backup.

    By default it uses the test copy "Pirates 2" (Documents\Schedule I test saves\Pirates 2), loaded by path,
    so none of the game's five real save slots is involved. -Slot uses a real slot instead.

    Run it from a normal PowerShell window (not a sandboxed shell): the game writes to AppData\LocalLow.

.EXAMPLE
    .\tools\Run-SelfTest.ps1 -Mod DrugsPlus
    .\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Slot 4
#>
param(
    [Parameter(Mandatory)] [string]$Mod,
    # A save folder outside the game's slots (loaded by path). Default: the "Pirates 2" test copy.
    [string]$SavePath = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Schedule I test saves\Pirates 2'),
    # Use one of the game's real save slots (1-5) instead of -SavePath.
    [ValidateRange(0, 5)] [int]$Slot = 0,
    # Launch the game this many times in a row (stage 1, 2, ...). With more than one stage the tests may save
    # the game (to check save/load); only allowed on a test copy, which is restored afterwards.
    [ValidateRange(1, 5)] [int]$Stages = 1,
    # Leave the save through the main menu before quitting (catches teardown errors players would see).
    [switch]$ExitToMenu,
    # Test suite to run: full (default), or one the mod defines (DrugsPlus: probe = read-only dumps of game systems).
    [string]$Suite = 'full',
    [int]$TimeoutSec = 420,
    [switch]$NoBuild,
    [string]$GamePath = 'C:\Program Files (x86)\Steam\steamapps\common\Schedule I'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $GamePath 'Schedule I.exe'
$trigger = Join-Path $GamePath 'UserData\S1SelfTest.json'

if (Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Schedule I is already running. Close it first.' }
if ($Stages -gt 1 -and $Slot -gt 0) { throw 'Multi-stage runs save the game, so they only run on a test copy (-SavePath), never a real slot.' }

if (-not $NoBuild) {
    & dotnet build (Join-Path $root 'Schedule1Mods.sln') -c Debug -v:minimal -nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}

# --- Locate and back up the save ---
if ($Slot -gt 0) {
    $savesRoot = Join-Path $env:USERPROFILE 'AppData\LocalLow\TVGS\Schedule I\Saves'
    $slotDir = Get-ChildItem $savesRoot -Directory | ForEach-Object { Join-Path $_.FullName "SaveGame_$Slot" } |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $slotDir) { throw "Save slot $Slot not found under $savesRoot." }
    $harnessSlot = $Slot
    $harnessPath = $null
    $label = "slot$Slot"
} else {
    if (-not (Test-Path (Join-Path $SavePath 'Game.json'))) { throw "No save at $SavePath (Game.json missing)." }
    $slotDir = (Resolve-Path $SavePath).Path
    $harnessSlot = 6   # outside the game's real slots 1-5
    $harnessPath = $slotDir
    $label = (Split-Path $slotDir -Leaf) -replace '[^\w.-]', '_'
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupDir = Join-Path ([Environment]::GetFolderPath('MyDocuments')) "Schedule I save backups\$stamp-$label"
New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
Copy-Item -Path (Join-Path $slotDir '*') -Destination $backupDir -Recurse -Force

function Get-Fingerprint([string]$dir) {
    Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object {
        '{0}|{1}' -f $_.FullName.Substring($dir.Length), (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    }
}
$before = Get-Fingerprint $slotDir

# Snapshot the real Saves folder too, so anything a run adds there (e.g. game backups) gets reported.
$realSaves = Join-Path $env:USERPROFILE 'AppData\LocalLow\TVGS\Schedule I\Saves'
function Get-RealSavesListing { Get-ChildItem $realSaves -Recurse -Depth 2 -Force | Where-Object { $_.Name -notin 'WriteTest.txt', 'steam_autocloud.vdf' } | ForEach-Object FullName | Sort-Object }
$realBefore = Get-RealSavesListing
Write-Host "Backed up $slotDir ($($before.Count) files) to $backupDir"

# --- Trigger and launch, once per stage ---
$outDir = Join-Path $root "test-output\$Mod\$stamp"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$stageDirs = @()
try {
    for ($stage = 1; $stage -le $Stages; $stage++) {
        $stageDir = if ($Stages -gt 1) { Join-Path $outDir "stage$stage" } else { $outDir }
        New-Item -ItemType Directory -Force -Path $stageDir | Out-Null
        $stageDirs += $stageDir
        @{ mod = $Mod; slot = $harnessSlot; savePath = $harnessPath; outDir = $stageDir; stage = $stage
           allowSave = ($Stages -gt 1); quitWhenDone = $true; exitToMenuFirst = [bool]$ExitToMenu; suite = $Suite; maxSeconds = $TimeoutSec - 30 } |
            ConvertTo-Json | Set-Content -Path $trigger -Encoding UTF8

        $resultFile = Join-Path $stageDir 'result.json'
        Write-Host "Starting Schedule I (self-test of $Mod on $slotDir, stage $stage of $Stages)..."
        Start-Process -FilePath $exe -WorkingDirectory $GamePath | Out-Null
        $deadline = (Get-Date).AddSeconds($TimeoutSec)
        while ((Get-Date) -lt $deadline -and -not (Test-Path $resultFile)) { Start-Sleep -Seconds 3 }

        $exitDeadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $exitDeadline -and (Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue)) { Start-Sleep -Seconds 2 }
        $still = Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue
        if ($still) { Write-Host 'Game did not quit by itself; stopping it.'; $still | Stop-Process -Force; Start-Sleep -Seconds 3 }
        Copy-Item (Join-Path $GamePath 'MelonLoader\Latest.log') (Join-Path $stageDir 'MelonLoader.log') -ErrorAction SilentlyContinue
        if (-not (Test-Path $resultFile)) { break }
    }
}
finally {
    Remove-Item $trigger -ErrorAction SilentlyContinue
}

# --- Verify the save was not touched ---
$after = Get-Fingerprint $slotDir
if (Compare-Object $before $after) {
    Write-Host "The save changed during the run; restoring it from $backupDir" -ForegroundColor Yellow
    Remove-Item (Join-Path $slotDir '*') -Recurse -Force
    Copy-Item -Path (Join-Path $backupDir '*') -Destination $slotDir -Recurse -Force
    if (Compare-Object $before (Get-Fingerprint $slotDir)) { throw "Restore did not match the backup. Backup: $backupDir" }
    Write-Host 'Restored.'
} else {
    Write-Host "Save unchanged."
}

$added = Compare-Object $realBefore (Get-RealSavesListing) | Where-Object SideIndicator -eq '=>' | ForEach-Object InputObject
if ($added) { Write-Host "WARNING: the run added to the real Saves folder:`n  $($added -join "`n  ")" -ForegroundColor Yellow }
else { Write-Host 'Real Saves folder: nothing added.' }

# --- Report ---
$allPassed = $true
foreach ($stageDir in $stageDirs) {
    $resultFile = Join-Path $stageDir 'result.json'
    if ($Stages -gt 1) { Write-Host "--- $(Split-Path $stageDir -Leaf)" }
    if (-not (Test-Path $resultFile)) {
        Write-Host "No result.json: the test did not finish. See $stageDir\MelonLoader.log" -ForegroundColor Red
        $allPassed = $false
        continue
    }
    $result = Get-Content $resultFile -Raw | ConvertFrom-Json
    foreach ($r in $result.results) {
        $color = if ($r.passed) { 'Green' } else { 'Red' }
        Write-Host ("{0} {1} {2}" -f ($(if ($r.passed) { 'PASS' } else { 'FAIL' })), $r.name, $r.detail) -ForegroundColor $color
    }
    if (-not $result.passed) { $allPassed = $false }
}
Write-Host "Output: $outDir"
if ($allPassed -and $stageDirs.Count -eq $Stages) { exit 0 } else { exit 1 }
