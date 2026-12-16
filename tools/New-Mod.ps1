<#
.SYNOPSIS
    Creates a new mod: src/<Name> (added to the solution), blender/<Name>, and the Unity folder
    unity/S1ModAssets/Assets/Mods/<Name>/Models for its 3D assets.

.EXAMPLE
    .\tools\New-Mod.ps1 -Name BetterDealers -Author "YourName"
#>
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]*$')]
    [string]$Name,
    [string]$Author = 'YourName'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$projectDir = Join-Path $root "src\$Name"
if (Test-Path $projectDir) { throw "src\$Name already exists." }

$csproj = @'
<Project Sdk="Microsoft.NET.Sdk">
  <!--
    Target framework, game references, embedded asset bundles and auto-deploy to the
    game's Mods folder all come from ..\Directory.Build.props and ..\Directory.Build.targets.
  -->
  <PropertyGroup>
    <AssemblyName>__MOD__</AssemblyName>
    <Version>1.0.0</Version>
  </PropertyGroup>
</Project>
'@

$core = @'
using __MOD__;
using MelonLoader;
using Schedule1Mods.Shared;

[assembly: MelonInfo(typeof(Core), Core.ModName, Core.ModVersion, Core.ModAuthor)]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace __MOD__
{
    public sealed class Core : MelonMod
    {
        public const string ModName = "__MOD__";
        public const string ModVersion = "1.0.0";
        public const string ModAuthor = "__AUTHOR__";

        public override void OnInitializeMelon()
        {
            DebuggerWait.WaitIfRequested(LoggerInstance);
            LoggerInstance.Msg($"{ModName} {ModVersion} loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            LoggerInstance.Msg($"Scene initialized: {sceneName}");
        }
    }
}
'@

New-Item -ItemType Directory -Path $projectDir | Out-Null
Set-Content -Path (Join-Path $projectDir "$Name.csproj") -Value $csproj.Replace('__MOD__', $Name) -Encoding UTF8
Set-Content -Path (Join-Path $projectDir 'Core.cs') -Value $core.Replace('__MOD__', $Name).Replace('__AUTHOR__', $Author) -Encoding UTF8

& dotnet sln (Join-Path $root 'Schedule1Mods.sln') add (Join-Path $projectDir "$Name.csproj")
if ($LASTEXITCODE -ne 0) { throw 'dotnet sln add failed.' }

foreach ($dir in (Join-Path $root "blender\$Name"), (Join-Path $root "unity\S1ModAssets\Assets\Mods\$Name\Models")) {
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    New-Item -ItemType File -Force -Path (Join-Path $dir '.gitkeep') | Out-Null
}

Write-Host "Created mod '$Name':"
Write-Host "  src\$Name                                  code (Rider picks it up automatically)"
Write-Host "  blender\$Name                              .blend sources"
Write-Host "  unity\S1ModAssets\Assets\Mods\$Name        prefabs/materials/textures -> $($Name.ToLowerInvariant()).bundle"
