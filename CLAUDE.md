# Schedule I mods: notes for Claude

- Game: Schedule I, default Steam branch = **IL2CPP**, Unity 2022.3.62f2, URP. Installed at `C:\Program Files (x86)\Steam\steamapps\common\Schedule I` with MelonLoader 0.7.3.
- Mods are MelonLoader `MelonMod`s targeting `net6.0`. All shared build logic lives in `src/Directory.Build.props` / `.targets`: references come from `<game>\MelonLoader\net6` and `<game>\MelonLoader\Il2CppAssemblies`, and every build copies the DLL into `<game>\Mods`. Use `dotnet build -p:DeployToGame=false` to build without deploying.
- Game namespaces carry the `Il2Cpp` prefix (`Il2CppScheduleOne.PlayerScripts.Player`). Use `Il2CppSystem.*` collections when calling game APIs.
- To look up game types or method signatures, read the generated assemblies with Mono.Cecil from `<game>\MelonLoader\net6\Mono.Cecil.dll` (it loads in Windows PowerShell) rather than guessing. Then confirm with a build.
- Input: `UnityEngine.InputSystem.Keyboard.current`, not legacy `UnityEngine.Input`.
- `src/Shared/*.cs` is compiled into every mod as internal types (namespace `Schedule1Mods.Shared`).
- 3D pipeline: `blender/<Mod>/*.blend` → `tools/Export-BlenderModels.ps1` → `unity/S1ModAssets/Assets/Mods/<Mod>/` → `tools/Build-UnityBundles.ps1` (Unity 2022.3.62f2 headless: URP setup, prefabs, bundles; or the "S1 Modding" menu in the editor) → `src/<Mod>/Assets/<mod>.bundle` (embedded resource, loaded with `AssetBundleLoader`). Details in `docs/3D-MODELS.md`.
- Unity is at `C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe` and licensed through Unity Hub. Run it from the user's terminal, not a sandboxed shell, because it writes to AppData. Headless runs fail if the editor already has the project open.
- New mods: `tools/New-Mod.ps1 -Name X`.
- **S1API** 3.2.5 (ifBars fork) is installed in the game (`Mods/S1API.*.dll` + `Plugins/S1APILoader.MelonLoader.dll`). DrugsPlus references `<game>\Mods\S1API.Il2Cpp.MelonLoader.dll`. Its MIT source, including `docs/*.md`, is cloned read-only in `reference/S1API` (git-ignored). Read the docs there and check signatures against the DLL; the docs sometimes run ahead of the release.
- **In-game self-tests:** run `tools/Run-SelfTest.ps1 -Mod <Mod>` from the user's terminal. It uses `src/Shared/DevHarness.cs` plus the mod's `Dev/SelfTests.cs`, and loads the test save "Pirates 2" (`Documents\Schedule I test saves\Pirates 2`) by path, with saving blocked. Never point tests at the user's real slots without asking.
- **DrugsPlus** design, IDs, game facts and balance: `docs/DrugsPlus.md`. The plan's phases are tracked there.
- Release zips: `tools/Package-Mod.ps1 -Mod <Mod>` writes `dist/` (git-ignored). Self-test options: `-Stages 2` (save/reload, test copies only), `-ExitToMenu` (leave through the main menu).
