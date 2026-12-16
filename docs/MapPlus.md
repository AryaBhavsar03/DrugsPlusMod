# MapPlus

Additions to Schedule I's phone map. **The features are not decided yet**: the project is set up and builds, nothing else.

## Status

| Phase | State |
|---|---|
| 0. Project set up | **Done**: `src/MapPlus` scaffolded with `tools/New-Mod.ps1`, builds with 0 warnings, wired into the self-test harness |
| 1. Decide features | To do |

## Project

- `src/MapPlus/Core.cs`: the `MelonMod`. No S1API dependency yet; add one only if a feature needs it, because players must then install S1API too.
- `src/MapPlus/Dev/SelfTests.cs`: in-game checks for `tools/Run-SelfTest.ps1 -Mod MapPlus` (the "Pirates 2" test save, saving blocked). For now a smoke test: the player is loaded and the game's map app, map-position conversion and compass exist.
- `blender/MapPlus/` and `unity/S1ModAssets/Assets/Mods/MapPlus/`: empty, ready if MapPlus ever needs 3D assets or sprites (`mapplus.bundle`).
- Changelog: `src/MapPlus/CHANGELOG.md`. Release notes for players will go in `src/MapPlus/RELEASE.md` (packaged as README by `tools/Package-Mod.ps1`).

## Game types to start from (game 0.4.7f12, from the IL2CPP assemblies)

Not measured in-game yet. Probe them before designing a feature, as DrugsPlus did.

| Type | What it is |
|---|---|
| `Il2CppScheduleOne.UI.Phone.Map.MapApp` | The phone's map app (`PlayerSingleton`). `ContentRect` (the scrolling map), `PoIContainer` (marker parent), `BackgroundImage` / `MainMapSprite`, `FocusPosition(Vector2)`, `SetOpen(bool)`, `KeyMoveSpeed`, label fade between `LabelScrollMin` and `LabelScrollMax`. |
| `Il2CppScheduleOne.Map.POI` | A map marker. `UIPrefab` is instantiated into the map's `PoIContainer`; `SetMainText`, `MainTextVisibility`, `AutoUpdatePosition`, `Rotate`, hover/click events. |
| `Il2CppScheduleOne.Map.MapPositionUtility` | World position to map position: `GetMapPosition(Vector3)`, from `OriginPoint`, `EdgePoint` and `MapDimensions`. |
| `Il2CppScheduleOne.UI.Compass.CompassManager` | The HUD compass. `AddElement(Transform, RectTransform, bool)` / `RemoveElement`, `DISTANCE_LABEL_THRESHOLD`, `CompassUIRange`. |
| `Il2CppScheduleOne.UIMapItem`, `UIMapPanel` | Map UI items and panel. |
| `Il2CppScheduleOne.Map.EMapRegion`, `MapRegionData` | The map's regions (Northtown, Westville, ...). |

S1API also has a map marker API: `S1API.Map.MapPOI`, `MapPOIBuilder` and `MapPOIManager` (source in `reference/S1API/S1API/Map`).
