# MapPlus

Adds to Schedule I's map. First addition: **Sunset Shores**, a beachfront region on new land in the bay north of Downtown and Uptown. Requires **S1API** (ifBars fork, 3.2.5+) for the residents.

## Sunset Shores (design, agreed 2026-12-16)

- **Where:** the bay between Northtown (west), the Downtown wharf (south) and the Uptown cliffs with the Modern Mansion (east). The new land fills the bay's southern part; its north side is a sand beach facing the open bay.
- **Houses (10):** Malibu-style modern beach houses along Shore Drive, in the game's style.
  - 5 couple houses (3, 7, 9, 13, 17 Shore Drive): 10 customers.
  - 4 small houses (1, 5, 11, 15): 3 single customers and the region's **dealer** at 15.
  - **Shore Drive Estate**, bigger than the game's Modern Mansion (35 x 26 m, 12 m tall): 46 x 22 m, three storeys, 14 m, pool terrace. Empty for now; it could become a buyable property later.
- **Gas-Mart:** a working shop like the game's two: a copy of the building, its own shop (code `gas_mart_sunset_shores`, the Gas-Mart West stock) and a clerk at the counter, Marisol Reyes.
- **NPCs:** 13 customers + 1 dealer, all new names and looks (+ the clerk).
- **Region:** the game's 7th region (`EMapRegion` 6), unlocked at **Kingpin I** (one rank after Uptown's Baron I): the final and richest region.
- **Phone map:** land, beach, roads and buildings drawn onto the game's map image in its palette.

## Status

| Phase | State |
|---|---|
| 0. Project set up | **Done** |
| 1. Measure the game (probes) | **Done** (game facts below) |
| 2. Land, beach, roads | **Done**: self-test checks ground, roads, player standing on it |
| 3. Houses, estate, Gas-Mart | **Done**: 10 NPCEnterableBuildings with working doors; Gas-Mart copy; shop opens |
| 4. Region + phone map + Contacts tab | **Done**: region lookup, lock below Kingpin I, cartel influence, map art, Contacts tab with 14 circles |
| 5. 13 customers + dealer | **Done**: spawned, configured (spending, standards, properties, connections), dressed, portraits, routines; dealer home resolves |
| Next | Hands-on playtest (deals, recruiting Rory, routines over a day, unlocking at Kingpin I); Estate as a property? |

## Layout (world metres; x east, z north) — `Region/Layout.cs`, `Region/SunsetShores.cs`

| What | Where |
|---|---|
| Ground | y -0.05 (the Downtown wharf and roads are at 0); grass ramp from Northtown's waterfront (y -4) at x -7..8 |
| Beach | dune line z ~166 (west) to 185 (east), 21 m of sand to the waterline (y -6.5) |
| Sunset Drive | x 51.5, from a new T on the Downtown waterfront road (z 91) across the wharf to Shore Drive |
| Shore Drive | z 141, x 11.5 (cap) to 161.5 (cap at the Estate gate) |
| Lots | street edge z 146; 1 (x 12-23), 3 (24-38), 5 (39-50), 7 (52-66), 9 (67-81), 11 (82-93), 13 (94-108), 15 (109-120), 17 (121-135), Estate (138-194) |
| Gas-Mart | (28, 122), turned 180 so its pumps face Sunset Drive (kept outside Uptown's region polygon) |
| Region bounds | polygon filling the gap between Northtown's east edge, Downtown's and Uptown's north edges and the bay (the game's polygons come first, so they win where they overlap) |

## Residents — `Npcs/Residents.cs` (IDs permanent)

| Home | Who | Notes |
|---|---|---|
| 1 | Skyler Vance | pro surfer; the region's starting customer |
| 3 | Brooke & Chad Whitmore | influencer; crypto money |
| 5 | Naomi Sterling | cosmetic surgeon |
| 7 | Vanessa & Rafael Delgado | realtor; restaurateur |
| 9 | Harper & Reid Kensington | yoga teacher; app founder |
| 11 | Dex Holloway | day trader |
| 13 | Gloria & Stanley Feldman | retired actress; film producer |
| 15 | Rory Calloway | **dealer**: $7,500 to sign, 20% cut |
| 17 | Jade & Tyrell Monroe | fashion designer; music producer |
| Gas-Mart | Marisol Reyes | clerk (not a customer) |

Customers spend $1,400–3,600 a week (Uptown: $1,000–2,000), standards Very High (Skyler: High). Each has three preferred effects, drug affinities, an order day and time, connections (couples, neighbours, the dealer) and a day: beach in the morning, home, the Gas-Mart/park/wharf at midday, standing about (talkable) in the afternoon, their back deck in the evening, home overnight. Looks use hair, layers and accessories the game's NPCs mostly do not combine. Portraits: `Assets/Portraits/*.png`, rendered by `-Suite probe-portraits`.

## Deal locations — `Region/DealSpots.cs`

Lifeguard tower on the beach, behind the Gas-Mart, Shore Drive turnaround, the beach steps, Sunset Drive park, outside the Estate gate. GUIDs derived from the names.

## How it is built

- **Ground = the game's own terrain.** The bay floor is part of "Main Terrain" (x -230..282, z -270..242, 100 m tall, base y -10), cut with holes where the water is. MapPlus fills the holes and raises the heights in memory at load. `TerrainData.SetHeights/SetHoles/SetAlphamaps` are stripped from the IL2CPP build, so `World/TerrainEditor.cs` goes through what survives:
  - heights: normalized heights halved ([0, 1] packed into [0, 0.5], measured) in a render texture, `CopyActiveRenderTextureToHeightmap`, `SyncHeightmap`.
  - holes: `CopyActiveRenderTextureToTexture(TerrainData.HolesTextureName, ...)` + `SyncTexture`.
  - paint: the splat textures are readable RGBA32: `SetPixels` + `Apply`.
  - sand: a generated texture as a 5th terrain layer, cloned from the grass layer (`TerrainLayer` has no usable constructor).
- **Copies of the game's objects** (`World/ObjectCloner.cs`): most of the world is static-batched (renderers draw a world-space "Combined Mesh"), so a copy gets a batch root (`Renderer.staticBatchRootTransform` = copy pose x original pose⁻¹) and draws in its new place. Copies are made inactive and stripped of networked components (FishNet) and baked-GUID props before they wake. LOD groups on road copies are turned off (they culled the copies).
- **Roads** are copies of the game's 10 m road pieces; **houses** are boxes merged into one mesh per house with the game's flat `WorldspaceUV_New` materials (`World/Kit.cs`, `World/HouseDesigns.cs`), each an `NPCEnterableBuilding` with a copy of the Modern Mansion's glass `StaticDoor` and a stable GUID.
- **Navmesh** (`World/RegionNavMesh.cs`): NPCs use `NavMeshAgent`s on a navmesh the game bakes in the editor. MapPlus builds one at load for all 4 agent types from a ground mesh (terrain sources build empty at runtime) and its own objects' colliders, and links it to the game's at Sunset Drive (from the Downtown road over the wharf), the east corner and the Northtown slope.
- **Region** (`Region/RegionRegistration.cs`): a `MapRegionData` appended to `Map.Regions` with a `PolygonalZone`, rank Kingpin I, adjacency both ways, deal locations, starting NPC; a cartel influence entry (0.6) kept in the list; unlocked once the player has the rank.
- **Contacts tab** (`Region/ContactsTab.cs`): Harmony prefix on `ContactsApp.Start` adds a 7th tab and container before the game wires them (the game builds its region dictionary itself), so S1API places the residents' circles there.
- **Phone map** (`MapArt/MapPainter.cs`): reads the map image (BC7, not readable) through a render texture, paints the region from the same layout, swaps the sprite. Per-pixel maths in plain C# (`Fast.cs`): under IL2CPP every `Mathf` call is an interop call (7 s → 0.7 s).

## Game facts (game 0.4.7f12, from `-Suite probe`, `probe-bay`, `probe-parts`, `probe-avatars`)

- **Phone map:** `MapApp.MainMapSprite` "Map_Full", 2048 x 2048 (BC7). Map position = ((x - 10.49) x 5.006, (z + 3.69) x 5.006) from the map centre. Palette: water (51, 66, 77), grass (76, 101, 63), road (73, 73, 73), building (60, 60, 60), plaza (127, 127, 127).
- **Regions:** `Map.Regions` (`MapRegionData`: Region, Name, RankRequirement, StartingNPCs, RegionSprite 1024 x 576, RegionDeliveryLocations, AdjacentRegions, RegionBounds = `PolygonalZone`). Ranks: Northtown Street Rat I, Westville Hoodlum I, Downtown Hustler I, Docks Enforcer I, Suburbia Block Boss I, Uptown Baron I. Cartel influence per region (Uptown default 0.775).
- **Bay:** water y -6.5, seabed y -10 (holes). Downtown wharf deck y 0 at z 97..104; Northtown waterfront y -4; Uptown plateau y 5 (Modern Mansion at (128, 5, 114)) and 18 further east, cliffs to the water. Downtown waterfront road: z 91.
- **Uptown NPCs** (richest before): spend $1,000–2,000, standards High; dealer Leo Rivers $5,000.
- **Gas-Marts:** "Gas Station" (Downtown) and "Slums Gas Station" (Westville, (-112.8, -4, 65.3), building 16.6 x 24 m, worker stand point local (-4.85, 0.35, -2.25)); shops `UI/Shops/GasStationInterface (Central|West)`, run by cashier NPCs (`Stan`, `Steve` classes).
- **Navmesh:** 4 agent types (Humanoid, Ignore Costs, Big Humanoid, Employee), `NavMeshSurface`s over x -201..219, z -188..188. Runtime `NavMeshBuilder` works; `NavMesh.Triangulate` is stripped.
- **Avatars:** asset paths as in S1API's sources (`Avatar/Hair/<folder>/<Name>`, `Avatar/Layers/Top/...`, `Avatar/Accessories/<Slot>/<Name>/<Name>`). Avatars far from the player draw as grey stand-ins (impostors), so screenshots need the player nearby.
- **IL2CPP pitfalls:** `GetPixels32()` returns a wrapper; pass a managed copy (`Color32[] px = tex.GetPixels32()`) or writes are lost. Struct properties (`RectInt.width`) are interop calls; cache them in loops.
