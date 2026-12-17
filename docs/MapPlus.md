# MapPlus

Adds to Schedule I's map. First addition: **Sunset Shores**, a new beachfront region on new land in the bay north of Downtown and Uptown.

## Sunset Shores (design, agreed 2026-12-16)

- **Where:** the bay between Northtown (west), the Downtown wharf (south) and the Uptown cliffs with the Modern Mansion (east). The new land fills the bay's southern part; its north side is a sand beach facing the open bay.
- **Houses (10):** Malibu-style modern beach houses along the beach, built in the game's style.
  - 5 couple houses (each couple lives together): 10 customers.
  - 4 small single houses: 3 single customers, and the region's **dealer** in the 4th.
  - 1 mega-mansion, bigger than the game's Modern Mansion (35 x 26 m, 12 m tall). Empty for now; it could become a buyable property later.
- **Gas station:** a working Gas-Mart like the game's two (same building, same shop).
- **NPCs:** 13 customers + 1 dealer, all new names and looks.
- **Region:** the game's 7th region, unlocked **one rank after Uptown** (Uptown = Baron I, so Kingpin I), making it the final and richest region.
- **Phone map:** the land, beach, roads and buildings are drawn onto the game's map image in its flat style.

## Status

| Phase | State |
|---|---|
| 0. Project set up | **Done**: `src/MapPlus`, 0 warnings, self-test harness |
| 1. Measure the game (probes) | **Done** (see game facts below) |
| 2. Land, beach, roads | In progress: terrain editing proven in-game |
| 3. Houses, mansion, gas station | To do |
| 4. Region registration + phone map | To do |
| 5. 13 customers + dealer | To do |

## How it is built

- **Ground = the game's own terrain.** The bay floor is part of "Main Terrain" (x -230..282, z -270..242, 100 m tall, base y -10), cut with holes where the water is. MapPlus fills the holes and raises the heights in memory at load, so the new land is real terrain with the game's grass and blends into the existing shores. `TerrainData.SetHeights/SetHoles/SetAlphamaps` are stripped from the IL2CPP build, so `World/TerrainEditor.cs` goes through what survives:
  - heights: write normalized heights into a render texture and `CopyActiveRenderTextureToHeightmap`, then `SyncHeightmap` (updates the collider). Reading `heightmapTexture` gives heights halved ([0, 1] packed into [0, 0.5]); the copy takes plain [0, 1].
  - holes: `CopyActiveRenderTextureToTexture(TerrainData.HolesTextureName, ...)` + `SyncTexture`.
  - paint: the splat textures are readable RGBA32 (`GetAlphamapTexture`): `SetPixels` + `Apply`.
  - sand: the terrain has no sand layer (grass, seabed, dirt, gravel), so `World/SandLayer.cs` generates a sand texture and adds a 5th terrain layer (cloned from the grass layer: `TerrainLayer` has no usable constructor under IL2CPP).
- **Navmesh:** NPCs walk with Unity `NavMeshAgent`s. The game bakes 4 agent types (Humanoid, Ignore Costs, Big Humanoid, Employee) with `NavMeshSurface`s whose volume stops at z 188. Runtime `NavMeshBuilder.BuildNavMeshData` + `NavMesh.AddNavMeshData` work in-game, but terrain sources build empty, so the region's navmesh is built from a mesh made of the raised heights plus the buildings' colliders. `NavMesh.Triangulate` is stripped.
- **Buildings:** the game's buildings use flat-colour `Shader Graphs/WorldspaceUV_New` materials (world-space UVs), so modern box-style houses built from boxes with those same materials match the art style without UV work. Doors, windows, railings, lamps and props are copied from the game's own objects.
- **Roads:** copies of the game's road pieces (`Map/Hyland Point/Roads`: 10 m straights, T and X intersections, bends).

## Game facts (game 0.4.7f12, from `-Suite probe` and `probe-bay`)

- **Phone map:** `MapApp.MainMapSprite` "Map_Full", 2048 x 2048 (BC7, not readable). Map position = `MapPositionUtility.GetMapPosition(world)` = ((x - 10.49) * 5.006, (z + 3.69) * 5.006), relative to the map centre (so texture pixel = 1024 + map position). The map covers world x -194..215, z -208..201. POIs are children of `PoIContainer` at their map position. Map labels: `LabelGroup/Labels/Full Game Labels/Label (n)`, `Text`, OpenSans-SemiBold 24, grey 0.491, scale 0.3.
- **Regions:** `Map.Regions` (`MapRegionData`: Region, Name, RankRequirement, StartingNPCs, RegionSprite 1024 x 576, RegionDeliveryLocations, AdjacentRegions, RegionBounds = `PolygonalZone` under `Map/Region Bounds`). `Map.GetRegionFromPosition` uses the bounds. `EMapRegion` = Northtown 0 .. Uptown 5; `Map.FINAL_REGION` = Uptown. Ranks: Northtown Street Rat I, Westville Hoodlum I, Downtown Hustler I, Docks Enforcer I, Suburbia Block Boss I, Uptown Baron I. Cartel influence per region (`CartelInfluence`, default Uptown 0.775; `INFLUENCE_TO_UNLOCK_NEXT_REGION` 0.3). The region enum is also used by the Contacts app (one `RegionUI` tab per region), cartel activities, dead drops, graffiti and `LevelManager` unlocks.
- **Bay:** water surface y -6.5 (`Map/StylizedWater2_Ocean`, y -6.5), seabed y -10 (holes). Shores: Downtown wharf deck y 0 at z 97..104 (x 27..77); Northtown waterfront y -4 at x -9..1 (coast x -1 at z 121..141, x -15 at z 171); Uptown plateau y 5 (Modern Mansion at (128, 5, 114)) and y 18 further east, with cliffs down to the water at z ~131 (x 111..161) to z ~151 (x 201). The highway to the north island crosses at x -18.5.
- **Uptown NPCs** (the richest so far): customers spend $1,000-2,000 a week, standards High; dealer Leo Rivers, signing fee $5,000, cut 20%.
- **Gas-Marts:** "Gas Station" (Downtown, (15.9, 0, -7.4)) and "Slums Gas Station" (Westville, (-112.8, -4, 65.3)); shops `UI/Shops/GasStationInterface (Central|West)`, codes `gas_mart_central`, `gas_mart_west`, 22 listings.
