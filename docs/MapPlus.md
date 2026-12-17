# MapPlus

Adds to Schedule I's map. First addition: **Sunset Shores**, a beachfront region on a new peninsula in the bay north of Downtown and Uptown. Requires **S1API** (ifBars fork, 3.2.5+) for the residents.

## Sunset Shores (design, agreed 2026-12-16; reworked 2026-12-17 to the user's sketch)

- **Where:** a rounded peninsula that pops out of the bay between the Downtown wharf and the foot of the Uptown cliffs (behind the Modern Mansion), with water on both sides: a narrow channel off Northtown to the west, open bay to the north and east. A sand beach runs all the way round.
- **Centre:** the **Shore Stop**, a gas station and a hardware store in one building (the Gas-Mart and a Handy Hank's), with four loading docks and one of the game's ATMs inside. Shore Drive loops round it.
- **North tip:** the **Shore Drive Estate**, a traditional shingle-style beach mansion bigger than the Modern Mansion, with a six-space motor court. Empty for now; meant to become a property the player can buy.
- **Outskirts:** nine of the game's own clapboard houses (Suburbia and Westville models, each a different one), turned to face the loop with their backs to the beach and repainted in beach pastels. No modern houses.
  - 5 couple houses (3, 7, 9, 11, 15 Shore Drive): 10 customers.
  - 3 single houses (1, 5, 13 Shore Drive) and the dealer's cabin (2 Sunset Drive).
- **Beach:** palms, shells, starfish, dune grass, sand fences, umbrellas, loungers, towels, surfboards, kayaks, driftwood, the game's rocks on the points, boardwalks, a lifeguard tower, a volleyball net, a fire pit. A park with a gazebo by the wharf.
- **Shops:** "Gas-Mart (Beach)" (code `gas_mart_sunset_shores`, Gas-Mart West stock), clerk Marisol Reyes; "Handy Hank's (Beach)" (code `handy_hanks_sunset_shores`, Hank's Central stock), clerk Wade Pruitt.
- **NPCs:** 13 customers + 1 dealer, all new names and looks (+ the two clerks).
- **Region:** the game's 7th region (`EMapRegion` 6), unlocked at **Kingpin I** (one rank after Uptown's Baron I): the final and richest region.
- **Phone map:** the peninsula, beach, roads and buildings drawn onto the game's map image in its palette.

## Status

| Phase | State |
|---|---|
| 0. Project set up | **Done** |
| 1. Measure the game (probes) | **Done** (game facts below) |
| 2. Land, beach, roads | **Done**: self-test checks ground, beach, the channel being water, roads, player standing on it |
| 3. Houses, estate, store | **Done** (reworked): 9 copied game houses with doors and no overlaps; Shore Stop with canopy, pumps, signs, shelving, docks, ATM (opens); Estate with 6 parking spaces |
| 4. Region + phone map + Contacts tab | **Done**: region lookup, lock below Kingpin I, cartel influence, map art, Contacts tab |
| 5. 13 customers + dealer | **Done**: spawned, configured, dressed, portraits, routines; dealer home resolves; paths to every front door |
| 6. Rework to the sketch | **Done**: peninsula, loop, Shore Stop, Estate, beach dressing, park |
| Next | Hands-on playtest (deals, recruiting Rory, routines over a day, unlocking at Kingpin I); Estate as a property (its parking spaces are in place) |

## Layout (world metres; x east, z north) — `Region/Layout.cs`, `Region/Town.cs`

| What | Where |
|---|---|
| Coast | Catmull-Rom curve through `Layout.CoastPoints`: x 13..156, z 97..225 (waterline); closed through the mainland (no beach there). Northtown's shore is 8-12 m west of it |
| Ground | y -0.05 (the Downtown wharf and roads are at 0); level for 2 m past every sidewalk, then falling away no steeper than 0.75 where the beach comes close (`Layout.RoadVerge`, `Town.RoadEdgeDistance`) |
| Beach | 11.5-22.5 m wide (varies along the coast): one smooth curve from the grass down to the waterline (y -6.5; smoothstep, rounded at the top, flattening at the water), then the seabed (y -10). Every house's whole plot and the Estate stand on level pads (`Layout.AddPad`), with the same 2 m verge and embankment as the roads, so nothing overhangs the sand |
| Roads | the game's 10 m pieces: 6 m of asphalt and a 2 m sidewalk each side (`Town.RoadHalf` 5) |
| Sunset Drive | x 51.5, from a new T on the Downtown waterfront road (z 91) across the wharf; it becomes the loop's west side. The wharf's plank floor is cut away round it (x 46.5..56.5) and the curfew sign (VMS board) that stood in the junction moved onto the deck beside the road |
| Shore Drive (loop) | x 51.5..111.5, z 141..171 (centre lines): a T at the south-west, the game's road bends at the other corners |
| Shore Stop | x 70..103, z 147.6..164.6; Gas-Mart half x 70..87 (front on Sunset Drive across the forecourt and pumps), Handy Hank's half x 87..103 (door on the north side, docks on the south). The block inside the loop is paved sidewalk to sidewalk (`Town.Block`); the dock apron (asphalt, x 86.5..106.5, z 144..154) replaces the loop's north sidewalk there as a driveway and runs on up the east side as a service lane |
| Estate | x 58..104, z 186..205 (house), deck and pool behind to z 211.5; motor court z 176..186 with six spaces along the road (x 60.4..77.2, z 176.2..181.2, in front of the veranda). Floors at y 0.6, 3.9 and 7.2 (local), ceilings under the roofs; stairs hall -> first floor (west side of the centre), landing -> top floor (east side), east wing -> turret room |
| Houses | west of the loop facing east (1, 3, 5), north-west (7), north-east (9), east facing west (11, 13, 15), the cabin by the park (2 Sunset Drive) |
| Park | gazebo at (80, 120), picnic tables, path from Sunset Drive |
| Region bounds | polygon over the peninsula north of Downtown's and Uptown's north edges, out to the channel (the game's polygons come first, so they win where they overlap) |

## Residents — `Npcs/Residents.cs` (IDs permanent)

| Home | Who | Notes |
|---|---|---|
| 1 Shore Drive | Skyler Vance | pro surfer; the region's starting customer |
| 3 Shore Drive | Brooke & Chad Whitmore | influencer; crypto money |
| 5 Shore Drive | Naomi Sterling | cosmetic surgeon |
| 7 Shore Drive | Vanessa & Rafael Delgado | realtor; restaurateur |
| 9 Shore Drive | Harper & Reid Kensington | yoga teacher; app founder |
| 11 Shore Drive | Gloria & Stanley Feldman | retired actress; film producer |
| 13 Shore Drive | Dex Holloway | day trader |
| 15 Shore Drive | Jade & Tyrell Monroe | fashion designer; music producer |
| 2 Sunset Drive | Rory Calloway | **dealer**: $7,500 to sign, 20% cut |
| Shore Stop | Marisol Reyes, Wade Pruitt | clerks (not customers) |

Customers spend $1,400–3,600 a week (Uptown: $1,000–2,000), standards Very High (Skyler: High). Each has three preferred effects, drug affinities, an order day and time, connections (couples, neighbours, the dealer) and a day: beach in the morning, home, the Shore Stop/park/wharf at midday, standing about (talkable) in the afternoon, their back yard in the evening, home overnight. Looks use hair, layers and accessories the game's NPCs mostly do not combine. Portraits: `Assets/Portraits/*.png`, rendered by `-Suite probe-portraits`.

## Deal locations — `Region/DealSpots.cs`

The lifeguard tower, the Shore Stop loading docks, the top of the north boardwalk, the north beach, Sunset Drive park, outside the Estate gate. GUIDs derived from the names.

## How it is built

- **Ground = the game's own terrain.** The bay floor is part of "Main Terrain" (x -230..282, z -270..242, 100 m tall, base y -10), cut with holes where the water is. MapPlus fills the holes and raises the heights in memory at load. `TerrainData.SetHeights/SetHoles/SetAlphamaps` are stripped from the IL2CPP build, so `World/TerrainEditor.cs` goes through what survives:
  - heights: normalized heights halved ([0, 1] packed into [0, 0.5], measured) in a render texture, `CopyActiveRenderTextureToHeightmap`, `SyncHeightmap`.
  - holes: `CopyActiveRenderTextureToTexture(TerrainData.HolesTextureName, ...)` + `SyncTexture`.
  - paint: the splat textures are readable RGBA32: `SetPixels` + `Apply`.
  - sand: a generated texture as a 5th terrain layer, cloned from the grass layer (`TerrainLayer` has no usable constructor).
  - the shape: a signed distance field to the coast curve (0.5 m grid, built once) gives every height and paint sample.
- **Copies of the game's objects** (`World/ObjectCloner.cs`, `World/CopyDrawer.cs`): most of the world is static-batched (renderers draw a slice of a world-space "Combined Mesh"), so a copy gets a batch root (`Renderer.staticBatchRootTransform` = copy pose x original pose⁻¹, including the copy's scale) that carries the original geometry to its new place. Drawn through static batching, copies broke in three ways:
  - the renderer draws a run of neighbouring slices of a combined mesh with the first one's batch root, and the combined meshes mix parts from all over the map, so a copied sidewalk next to a copied shelf item was drawn inside the copied shop and left a gap (the patchy sidewalks along Shore Drive; `-Suite probe-seams` lists such neighbours);
  - copies of the same original share one slice and only one of them drew;
  - the baked occlusion culling judged a copy from its original's spot (the Westville Gas-Mart's front board never drew here).

  So once the region is built, `CopyDrawer.Adopt` switches every copied static-batched part off and `CopyDrawer.Draw` (every frame, from `OnUpdate`) draws it with `Graphics.DrawMesh`: its own sub-meshes of the combined mesh with its batch root's matrix, the most detailed level of any LOD group only, small parts only nearby (35 m for bottles up to 1.2 km for buildings). About 1,000 parts; the self-test times it. To hide a part after that, use `CopyDrawer.Hide` (switching its renderer off does nothing any more).
  - a batch root must carry the copy's scale, and must not sit under an unevenly scaled copy (a child turned differently from such a parent is skewed): scaled rocks and signs drew tens of metres away until this was fixed;
  - copies are made inactive and stripped of networked components (FishNet) and of anything with a baked GUID, pick-up props, parking lots and buildings (`StripGameplay`) before they wake.
- **Roads** (`World/RoadBuilder.cs`): copies of the game's pieces, taken in turn from the complete ones lying square on the grid: a kind's usual make-up is the most common set of drawn parts among its pieces, with where each part sits in the piece (crack decals, low-detail meshes and guard rails left out), and the piece must be level, unscaled and turned a whole number of right angles. Many of the game's straights lack a sidewalk where a plaza meets the road, or carry single sidewalk slabs, ramps or parking lines, and copies of its diagonal pieces came out turned; copying those made the roads look patched (57 of 117 straights, 6 of 12 T-intersections and 5 of 6 bends qualify). `RemoveSidewalk` takes one sidewalk off a placed piece where a driveway crosses it. The self-test checks every straight's sidewalks, that the ground half a metre past every sidewalk is level, and that Sunset Drive crosses the wharf on its own surface (`-Suite probe-seams` photographs the junctions and lists anything drawn in the way).
- **Houses** (`World/HouseCopier.cs`): the game's houses copied whole (porches, dormers, mailboxes; fences hidden), each turned so the side with its door faces the street, its front face on the lot line. Siding, trim and roof materials become tinted copies (`Materials.Tinted`: URP Lit `_BaseColor`, the house pack's blend shader `_Mat1_Color`), the way the game makes its own colour variants ("Walls3 Blue"). The copy keeps its `NPCEnterableBuilding` with a new name and GUID and its own `StaticDoor`. Houses are placed before the land is raised: each one's whole plot (yard things included) becomes a level pad, and afterwards `SettleYards` sets any yard thing (by name: chairs, tables, planters, grills...) that stands on bare ground down onto it (`ObjectCloner.MovePart` gives its static-batched parts a batch root of their own first).
- **Shore Stop** (`World/ShoreStop.cs`, `World/Walls.cs`): the shell is built (`MeshBuilder`: walls with door, window, shopfront and dock openings) in the game's materials; the Downtown Gas-Mart's canopy, supports and pumps are copied as a group (`CloneMoved`), with its pole sign and Handy Hank's sign; its interior shelving is the Downtown Gas-Mart's `Interior` (switched on). The ATM is a copy of the game's with its `ATM` component kept (new GUID, kinematic, not networked; a Harmony prefix skips `ATM.Impacted` for it, since breaking it open is a network call). The loading bays are the game's own (`Gas Station/gas station/LoadingBay`: a painted 2.5 x 5 m bay with a `VehicleDetector`, and two stocked `PalletStand`s): four, one in front of each ground-level dock door, with one detector stretched over all four. Shops load goods too big to carry into a vehicle parked there (`ShopInterface.LoadingBayDetector`; the copied shops pointed at Downtown's until set). Pallet stands keep their visible stock: `StripGameplayParts` removes components only. The hardware hall's side door is by the docks, clear of the (solid) lumber rack.
- **Estate** (`World/Estate.cs`): built with `MeshBuilder` (boxes, gable roofs, cylinders) in the game's house siding and shingles (`Walls1`/`Roofs1`, tinted; UVs in metres so the siding lines tile). A finished, empty interior for a future property: every outside wall is lined with plaster inside (`Outer`), rooms are divided by plastered walls with cased doorways (`Inner`), wooden floors and white ceilings on every storey (`Floor`, `Ceiling`, stairwells cut out), straight stairs with a smooth ramp collider (`Stair`), the front door and the French doors to the deck stand open. `Walls.Build` cuts every opening over a stretch of wall (windows stacked storey above storey); it used to cut only the first, so upper windows showed glass over solid siding.
- **Palms** (`World/Palms.cs`): six low-poly palm meshes (ringed curved trunk, faceted drooping fronds, coconuts, dry fronds) drawn many times, each with a trunk collider. **Beach props** (`World/BeachProps.cs`) are placed along the coast by arc position (`Layout.BeachPoint`) and only where `World/Site.cs` says nothing stands.
- **Navmesh** (`World/RegionNavMesh.cs`): NPCs use `NavMeshAgent`s on a navmesh the game bakes in the editor. MapPlus builds one at load for all 4 agent types from a ground mesh (terrain sources build empty at runtime) and its own objects' colliders, and links it to the game's at Sunset Drive (from the Downtown road over the wharf).
- **Region** (`Region/RegionRegistration.cs`): a `MapRegionData` appended to `Map.Regions` with a `PolygonalZone`, rank Kingpin I, adjacency both ways, deal locations, starting NPC; a cartel influence entry (0.6) kept in the list; unlocked once the player has the rank.
- **Contacts tab** (`Region/ContactsTab.cs`): Harmony prefix on `ContactsApp.Start` adds a 7th tab and container before the game wires them (the game builds its region dictionary itself), so S1API places the residents' circles there. Once S1API has added them, `LayOut` puts them on a 200-unit grid (`Region/ContactsLayout.cs`: neighbours only, couples side by side, as tidy as the game's own regions; the same edges are the residents' relationships), redraws the connection lines the game's way, fills the tab's `RegionUI.npcs` and adds the circles to `ContactsApp.RelationCircles` (the game looks circles up there when a tab opens; without them opening the tab threw).
- **Phone map** (`MapArt/MapPainter.cs`): reads the map image (BC7, not readable) through a render texture, paints the region from the same layout, swaps the sprite. Per-pixel maths in plain C# (`Fast.cs`): under IL2CPP every `Mathf` call is an interop call (7 s → 0.7 s). The Estate's north half is past the map's top edge (z 200.9).

## Game facts (game 0.4.7f12, from `-Suite probe`, `probe-bay`, `probe-parts`, `probe-avatars`)

- **Phone map:** `MapApp.MainMapSprite` "Map_Full", 2048 x 2048 (BC7). Map position = ((x - 10.49) x 5.006, (z + 3.69) x 5.006) from the map centre. Palette: water (51, 66, 77), grass (76, 101, 63), road (73, 73, 73), building (60, 60, 60), plaza (127, 127, 127).
- **Regions:** `Map.Regions` (`MapRegionData`: Region, Name, RankRequirement, StartingNPCs, RegionSprite 1024 x 576, RegionDeliveryLocations, AdjacentRegions, RegionBounds = `PolygonalZone`). Ranks: Northtown Street Rat I, Westville Hoodlum I, Downtown Hustler I, Docks Enforcer I, Suburbia Block Boss I, Uptown Baron I. Cartel influence per region (Uptown default 0.775).
- **Bay:** water y -6.5, seabed y -10 (holes). Downtown wharf deck top y 0.1 at z 97.8..102 (`Region_Uptown/Pier/Floor/Cube`: one plain 50.2 m box, not static, world-space plank material; small static steps up to it from the road), on posts to the seabed; a VMS board (`VMSBoard`, plain MonoBehaviour: the curfew sign) stood at (53.3, 96.3); Northtown waterfront y -4; Uptown plateau y 5 (Modern Mansion at (128, 5, 114)) and 18 further east, cliffs to the water. Downtown waterfront road: z 91.
- **Uptown NPCs** (richest before): spend $1,000–2,000, standards High; dealer Leo Rivers $5,000.
- **Gas-Marts:** "Gas Station" (Downtown) and "Slums Gas Station" (Westville, (-112.8, -4, 65.3), building 16.6 x 24 m, worker stand point local (-4.85, 0.35, -2.25)); shops `UI/Shops/GasStationInterface (Central|West)`, run by cashier NPCs (`Stan`, `Steve` classes).
- **Navmesh:** 4 agent types (Humanoid, Ignore Costs, Big Humanoid, Employee), `NavMeshSurface`s over x -201..219, z -188..188. Runtime `NavMeshBuilder` works; `NavMesh.Triangulate` is stripped.
- **Avatars:** asset paths as in S1API's sources (`Avatar/Hair/<folder>/<Name>`, `Avatar/Layers/Top/...`, `Avatar/Accessories/<Slot>/<Name>/<Name>`). Avatars far from the player draw as grey stand-ins (impostors), so screenshots need the player nearby.
- **IL2CPP pitfalls:** `GetPixels32()` returns a wrapper; pass a managed copy (`Color32[] px = tex.GetPixels32()`) or writes are lost. Struct properties (`RectInt.width`) are interop calls; cache them in loops.
- **Kit** (`-Suite probe-kit`, `probe-kit2`): road pieces under `Map/Hyland Point/Roads`: 116 active "Road straight 10m", 12 "T-Intersection", 6 "Road bend 10m" (joins +x and -z; some carry guard rails), 9 "Road Cap", 3 "X-Intersection", 30/45/20° wedges. Houses: Suburbia `House_A_2, B_7 (+garage), C_1, C_3, D_4 (+garage), E_2, E_6` (URP Lit `Walls1/2/3`, `Roofs1`, `Miscellaneous_E`, `Doors`; colour variants are tints), Westville `SM_House_04, 05, 09, 10, 14, 17` (`M_BlendMaster`), cabins. Downtown Gas-Mart parts under `Region_Downtown/Gas Station/gas station`: `Cover`, `Support (1-2)`, `Platform`, `Bowser (1)`, `Sign (1)`, `Interior` (off until near). Handy Hank's at `Region_Downtown/HardwardStore` (sign `Store/Sign (1)`); shops `UI/Shops/HardwareStoreInterface (Central|North Store)`. ATMs under `Map/Hyland Point/ATMs` (`ATM`: interaction local, break/repair/cash drop are RPCs). No palms in the game. Rocks: ~100 "Rock1-4" under `Map/Hyland Point/Rocks`. Uptown's plateau behind the Modern Mansion is at y ~5 to z ~128, cliffs below.
- **S1API voices:** cold, crackhead, female-1, female-2, goblin, hippie, joel, monotone, redneck, timid, tyler (anything else throws when the NPC is created).
