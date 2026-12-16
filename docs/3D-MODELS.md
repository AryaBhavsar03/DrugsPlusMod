# 3D models: Blender → Unity → mod

```
blender/ExampleMod/ExampleModel.blend
   │  tools\Export-BlenderModels.ps1
   ▼
unity/S1ModAssets/Assets/Mods/ExampleMod/Models/ExampleModel.fbx
   │  Unity: S1 Modding > Create Prefabs From Models
   ▼
unity/S1ModAssets/Assets/Mods/ExampleMod/ExampleModel.prefab
   │  Unity: S1 Modding > Build Asset Bundles
   ▼
src/ExampleMod/Assets/examplemod.bundle      (embedded in ExampleMod.dll on the next Rider build)
   │  AssetBundleLoader.LoadEmbedded("examplemod.bundle")
   ▼
in-game: Object.Instantiate(prefab)
```

**The rule:** everything in `Assets/Mods/<ModName>/` in Unity becomes the bundle `<modname>.bundle`, which is copied into `src/<ModName>/Assets/`.

## One-time setup

> **Status on this machine:** done. Unity Hub and Unity 2022.3.62f2 are installed, and the project is already set up (URP on, Linear colour). The steps are kept here for another PC.

### 1. Install Unity 2022.3.62f2

Bundles must be built with the same Unity version as the game, which is **2022.3.62f2**.

1. Install **Unity Hub** from https://unity.com/download and sign in (a free Personal licence is fine).
2. Install the editor from this link, which opens Unity Hub at that exact version: `unityhub://2022.3.62f2/7670c08855a9`.
   You can also find it in the Unity download archive: https://unity.com/releases/editor/archive (2022.3.62f2).
   The default modules are enough. Windows build support is built into the Windows editor.

### 2. Open the Unity project

In Unity Hub choose **Add > Add project from disk** and select `unity/S1ModAssets`. The first open takes a few minutes while Unity downloads URP and imports everything.

### 3. Turn on URP (the game's render pipeline)

Run **S1 Modding > Set Up Project (URP + Linear)**. It creates `Assets/Settings/URP_Asset.asset`, makes it the render pipeline, switches the colour space to Linear, and reimports models so they get URP/Lit materials. It only changes what isn't set yet. `tools\Build-UnityBundles.ps1` (below) does the same thing automatically.

The `S1 Modding` menu comes from `Assets/Editor/S1ModdingMenu.cs`. Unity runs **Check Project Setup** once each time the editor starts and warns in the Console if something is off.

## Building bundles without opening Unity

```powershell
.\tools\Build-UnityBundles.ps1
```

This runs Unity headless and does the setup above if needed, **Create Prefabs From Models** and **Build Asset Bundles**, then prints what each bundle contains. The full log is `unity/S1ModAssets/Logs/batch.log`. Close the Unity editor first if it has the project open, because Unity allows only one instance per project. With that, the whole loop is:

```powershell
.\tools\Export-BlenderModels.ps1
.\tools\Build-UnityBundles.ps1
dotnet build Schedule1Mods.sln      # or Build in Rider
```

## Making a model

1. Model in Blender and save to `blender/<ModName>/<ModelName>.blend`.
   - Use real-world scale: 1 Blender unit is 1 m in-game. Apply scale (Ctrl+A > Scale).
   - Put the origin where the object should touch the ground (usually bottom centre). The example spawner places that point on the surface you look at.
   - Keep poly counts game-friendly: hundreds to a few thousand triangles for props.
   - Use the Principled BSDF with plain colours or image textures. Unity converts base colour, roughness, metallic and normal maps.
2. Export to the Unity project:
   ```powershell
   .\tools\Export-BlenderModels.ps1                 # all mods
   .\tools\Export-BlenderModels.ps1 -Mod ExampleMod  # one mod
   ```
   The export settings live in `tools/blender/export_fbx.py`: FBX, scale "FBX All", -Z forward, Y up, Apply Transform. That keeps models upright and at scale 1 in Unity. You can also run that script from Blender's Text Editor.
3. In Unity, run **S1 Modding > Create Prefabs From Models**. It creates `Assets/Mods/<Mod>/<Model>.prefab` with a mesh collider on every mesh. Open the prefab to tweak materials, scale or colliders.
4. Run **S1 Modding > Build Asset Bundles**. The Console shows where each bundle was copied and what it contains.
5. In Rider, **Build**. The bundle is embedded in the DLL and the DLL is deployed to the game.

Steps 3–4 are what `tools\Build-UnityBundles.ps1` runs. Use the editor when you want to look at or tweak the prefab, and the script when you just want fresh bundles.

## Loading assets in a mod

```csharp
var bundle = AssetBundleLoader.LoadEmbedded("mymod.bundle");             // once, then cache it
var prefab = AssetBundleLoader.LoadAsset<GameObject>(bundle, "MyModel"); // prefab name, no extension
var instance = Object.Instantiate(prefab);
AssetBundleLoader.FixShaders(instance);
```

`LoadAsset` also works for `Texture2D`, `Material`, `AudioClip`, `Sprite` and other assets. If a name isn't found, it logs every asset name in the bundle. See `src/ExampleMod/ModAssets.cs` for a cached, lazily loaded version.

Only prefabs, materials, textures and other non-model files are added to the bundle directly. `.fbx` files get in through the prefabs that use them, so `"MyModel"` always means the prefab.

## Materials

- Use **Universal Render Pipeline/Lit** (or other URP shaders). Built-in "Standard" materials render pink in the game.
- `FixShaders` swaps each material's shader for the game's own loaded copy with the same name. That fixes most pink or black materials caused by shader variants.
- To match the game's look, you can find which shaders the game's own objects use at runtime with `renderer.sharedMaterial.shader.name`, then use the same ones.

## IL2CPP limits

- **No custom scripts in bundles.** A `MonoBehaviour` you wrote in the Unity project won't run in the game. Put behaviour in the mod DLL and add components from code. Custom component classes need `ClassInjector.RegisterTypeInIl2Cpp<T>()`. Unity's built-in components (colliders, lights, rigidbodies, animators, audio sources, particle systems) are fine.
- **Same Unity version.** A bundle from a different editor version may fail to load or render wrong. If the game updates its Unity version, update the editor and rebuild the bundles.
