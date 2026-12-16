# Schedule I Mods

MelonLoader mods for **Schedule I**, with a pipeline for custom 3D models (Blender → Unity asset bundle → embedded in the mod DLL).

| | |
|---|---|
| Game | Schedule I 0.4.7f12, default Steam branch (**IL2CPP**), Unity 2022.3.62f2, URP |
| Loader | MelonLoader 0.7.3 (already installed in the game folder) |
| Mods target | `net6.0`, built with the .NET 10 SDK |
| IDE | JetBrains Rider: open `Schedule1Mods.sln` |

## Layout

```
Schedule1Mods.sln              open this in Rider
src/
  Directory.Build.props        shared settings: game path, references to MelonLoader + game DLLs
  Directory.Build.targets      copies each built mod into <game>\Mods
  Shared/                      helpers compiled into every mod (asset bundle loader, debugger wait)
  ExampleMod/                  sample mod: Harmony patch + F8 spawns a 3D model
blender/<Mod>/*.blend          model sources
unity/S1ModAssets/             Unity 2022.3.62f2 project that packs models into asset bundles
tools/
  New-Mod.ps1                  scaffold a new mod (code + Blender + Unity folders)
  Export-BlenderModels.ps1     export every .blend to FBX inside the Unity project
  Build-UnityBundles.ps1       run Unity headless: set up, make prefabs, build bundles into the mods
  Run-SelfTest.ps1             automated in-game test run on a test save (saving blocked, save verified)
  Package-Mod.ps1              Release build + dist\<Mod>-<version>.zip for players
.run/                          Rider run configurations (launch the game)
docs/3D-MODELS.md              the full 3D model workflow
```

## First run

1. Open `Schedule1Mods.sln` in Rider.
2. **Build** (Ctrl+Shift+B). The build copies `ExampleMod.dll` into the game's `Mods` folder.
3. Pick the **Schedule I** run configuration (top right) and press **Run** (Shift+F10). It builds, then starts the game.
4. In the MelonLoader console you should see `ExampleMod 1.0.0 loaded.` Load a save, look at the floor and press **F8**: a wooden crate (the sample model from `blender/ExampleMod`) appears where you're looking. If the bundle is ever missing, it falls back to a placeholder cube.

Steam must be running. Logs: `<game>\MelonLoader\Latest.log`.

## Everyday loop

Edit code → close the game → Run in Rider (it rebuilds and redeploys) → test.
The DLL is locked while the game runs, so the build warns and skips the copy if the game is still open.

## Debugging with breakpoints

MelonLoader runs IL2CPP mods on .NET (CoreCLR), so Rider's .NET debugger can attach to the game:

- **Anything after start-up:** run the game, then **Run > Attach to Process** (Ctrl+Alt+F5) and pick `Schedule I.exe`.
- **Start-up code (`OnInitializeMelon`):** run **Schedule I (wait for debugger)**. Every mod pauses in `OnInitializeMelon` for up to 90 s until you attach (see `src/Shared/DebuggerWait.cs`).

Symbols are embedded in the DLL, so breakpoints and stack-trace line numbers work without extra files.

## Writing mods

- Game code is in `Il2CppScheduleOne.*` namespaces (MelonLoader adds `Il2Cpp` to the game's namespaces), for example `Il2CppScheduleOne.PlayerScripts.Player.Local`, `Il2CppScheduleOne.Money.MoneyManager`.
- Browse the game's types in Rider: in Solution Explorer open **ExampleMod > Dependencies > Assemblies > Assembly-CSharp** and use the Assembly Explorer, or Ctrl+Click any game type.
- Patch game methods with Harmony (`[HarmonyPatch]` classes are applied automatically). See `src/ExampleMod/Patches/PlayerPatches.cs`.
- Input: the game uses the new Input System, so use `UnityEngine.InputSystem.Keyboard.current`, not `UnityEngine.Input`.
- IL2CPP rules: you can't put your own `MonoBehaviour` scripts in asset bundles. To add a custom component from code, register it with `Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<T>()` first. Il2Cpp collections are `Il2CppSystem.Collections.Generic.List<T>` and similar, not `System.*`.

## Adding a mod

```powershell
.\tools\New-Mod.ps1 -Name MyNewMod -Author "YourName"
```

This creates `src/MyNewMod` (added to the solution, so Rider shows it right away), `blender/MyNewMod/` and `unity/S1ModAssets/Assets/Mods/MyNewMod/`.

## Settings

The game path defaults to the standard Steam library. To change it, or to build without deploying, copy `Local.props.example` to `Local.props` and edit it. Git ignores `Local.props`.

## Troubleshooting

| Problem | Fix |
|---|---|
| Build error "game's assemblies have not been generated" | Start the game once with MelonLoader, close it, build again. |
| Hundreds of errors after a game update | Start the game once so MelonLoader regenerates `MelonLoader\Il2CppAssemblies`, then rebuild. Renamed game methods show up as compile errors. |
| "Could not copy ... into Mods" warning | The game is still running. Close it and build again. |
| Mod not listed in the MelonLoader console | Check that `<game>\Mods\YourMod.dll` exists and that `[assembly: MelonGame("TVGS", "Schedule I")]` is present. |
| Pink or black model in-game | See "Materials" in [docs/3D-MODELS.md](docs/3D-MODELS.md). |
| Want to target the Mono (alternate) Steam branch | This project targets the default IL2CPP branch. Mono mods reference `Schedule I_Data\Managed` and use plain `ScheduleOne.*` namespaces, so they need a separate build setup. |
