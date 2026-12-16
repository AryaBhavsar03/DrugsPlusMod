<#
.SYNOPSIS
    Builds a mod in Release (without deploying to the game) and packages it as dist\<Mod>-<version>.zip:
        Mods\<Mod>.dll      (asset bundles and portraits are embedded in the DLL)
        README.md           (from src\<Mod>\RELEASE.md, if present)
        CHANGELOG.md        (from src\<Mod>\CHANGELOG.md, if present)
    Players unzip it into the game folder so the DLL lands in <game>\Mods.

.EXAMPLE
    .\tools\Package-Mod.ps1 -Mod DrugsPlus
#>
param(
    [Parameter(Mandatory)] [string]$Mod,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$projectDir = Join-Path $root "src\$Mod"
$project = Join-Path $projectDir "$Mod.csproj"
if (-not (Test-Path $project)) { throw "No project at $project" }

$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '0.0.0' }

& dotnet build $project -c $Configuration -p:DeployToGame=false -nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$dll = Join-Path $projectDir "bin\$Configuration\$Mod.dll"
if (-not (Test-Path $dll)) { throw "Build output not found: $dll" }

$dist = Join-Path $root 'dist'
$staging = Join-Path $dist "$Mod-$version"
$zip = Join-Path $dist "$Mod-$version.zip"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $staging 'Mods') | Out-Null

Copy-Item $dll (Join-Path $staging 'Mods')
foreach ($doc in @(@{ From = 'RELEASE.md'; To = 'README.md' }, @{ From = 'CHANGELOG.md'; To = 'CHANGELOG.md' })) {
    $source = Join-Path $projectDir $doc.From
    if (Test-Path $source) { Copy-Item $source (Join-Path $staging $doc.To) }
}

# Write the zip by hand: Windows PowerShell's Compress-Archive stores "\" in entry names, which mod managers and
# non-Windows tools mis-read. Zip entries must use "/".
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $staging -Recurse -File) {
        $entryName = $file.FullName.Substring($staging.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $archive.Dispose()
}
Write-Host "Packaged $Mod $version -> $zip"
Get-ChildItem $staging -Recurse -File | ForEach-Object { '  {0} ({1:N0} KB)' -f $_.FullName.Substring($staging.Length + 1), ($_.Length / 1KB) }
