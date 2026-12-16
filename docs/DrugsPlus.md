# DrugsPlus

Adds **Percocet** with its own production chain, unlocked in Suburbia through a new supplier, Walter Greene. Requires **S1API** (ifBars fork, 3.2.5+).

```
Poppy Seed --(pot, ~36 h)--> Poppy Plant --(trimmers)--> Fresh Green Pods
Curing & Scraping Table ($3,500): lance --> Scored Pods --(cure 4-6 h)--> Cured Pods --scrape--> Raw Opium Gum
Refinery ($5,000):  Raw Opium Gum + Acid, fuelled by Gasoline --> Base Powder
Pill Press ($2,500): Base Powder + Paracetamol --> Percocet --(packaging station)--> baggie / jar
```

The lancing tool and flat scraper are part of the table; they are not separate items.

## Status

| Phase | State |
|---|---|
| 0. S1API, project, feasibility spikes | **Done** (all checks pass in-game) |
| 1. Items + Percocet product | **Done**: placeholder visuals; save/reload verified in-game |
| 2. Poppy plant | **Done**: plants, grows, saves/reloads and harvests in real pots; placeholder visuals |
| 3. Stations + minigames | **Done**: placement, screens, minigames and the full chain verified in-game; placeholder models; needs a hands-on playtest |
| 4. Walter Greene (supplier) | **Done**: native supplier in Suburbia, shop, unlock and save/reload verified in-game |
| 5. Models + icons | **Done**: 17 generated models and 6 icons in `drugsplus.bundle`, loaded and checked in-game (`docs/DrugsPlus-models.md`) |
| 6. Polish + release | **Done**: press dies/dyes, station sounds, model wiring, release zip; needs a hands-on playtest |

## IDs (never change once published)

| ID | What |
|---|---|
| `drugsplus:opioid` | product kind (S1API `ProductKind`; native compatibility type = the reserved `Heroin` slot) |
| `drugsplus:percocet` | the product (console alias `dp_percocet`) |
| `dp_poppy_seed`, `dp_fresh_pods`, `dp_scored_pods`, `dp_cured_pods`, `dp_raw_opium_gum`, `dp_base_powder` | items (Phase 1/2) |
| `dp_curing_table`, `dp_refinery`, `dp_pill_press` | stations (Phase 3) |

Products and product kinds must be namespaced (`drugsplus:`), which is an S1API rule. Plain items use the `dp_` prefix.

## Game facts this design relies on (from the Phase 0 dump, game 0.4.7f12)

- **Suburbia** unlocks at rank **Block Boss I**. Its customers include `karen_kennedy`, `harold_colt`, `jackie_stevenson`, `jack_knight`, `dennis_kennedy`, `carl_bundy`, `alison_knight`, `chris_sullivan`, `hank_stevenson` and `jeremy_wilkinson`.
- **Suppliers** unlock by *recommendation* and connect to 2–4 customers in their region. For example, Salvador Moreno (Docks, sells `cocaseed`) connects to `javier_perez`, `mac_cooper` and `kelly_reynolds`. Walter will connect to 3 Suburbia customers.
- **Oscar's Store** sells the game's production stations (Cauldron $3,000, Lab Oven $1,000, Chemistry Station $1,000, Drying Rack $250, Brick Press $800), plus `acid` ($40) and `gasoline`. The DrugsPlus stations are listed there.
- **Gas-Mart** sells `paracetamol` ($3) and `gasoline` ($5).
- **Coca chain, the balance reference:**
  - `cocaseed` costs $150. The coca plant grows for 36 h and yields 12 `cocaleaf` (a quality item).
  - The Cauldron takes 20 leaves + gasoline and makes 10 `cocainebase`; the Lab Oven turns that into `cocaine` (base price $80).
- Customer preferences are stored per native drug type. Almost no customer has a `Heroin` entry yet, so DrugsPlus adds opioid affinities at load.
- The phone's Product Manager needs S1API `ProductKindMetadata` (name, colour, icon, visibility) for a new kind. Without it, discovering Percocet logs a `NullReferenceException` in `ProductManagerApp.CreateEntry`. DrugsPlus registers an "Opioids" section, which fixes this.
- Customer opioid affinities are derived from each NPC's ID, so they are identical on every load and every peer. The game does not save them, so DrugsPlus re-adds them on each load. Entries the game already defines are left alone.
- Saving a save made with an older game version makes the game zip a backup into `Saves\<id>\Backups`. The test harness skips that (`SaveManager.CreateSaveBackup`), so test runs never write to the real Saves folder.

## How the poppy works

- **Poppy Seed** (`dp_poppy_seed`) is a clone of the coca seed definition. **The poppy plant** is a clone of the coca plant prefab (`Growing/PoppyPlant.cs`). So planting, watering, growth, quality, trimmer harvesting, saving and **botanist employees** all run through the game's own pot code. In testing, a botanist harvested a ready poppy by himself.
- The clone uses its own growth time and yield (from config), the harvest label "pods" and its own visuals. A Harmony postfix on `CocaPlant.GetHarvestedProduct` makes the harvest **Fresh Green Pods** at the plant's quality.
- Visuals use the `DP_PoppyPlant_Stage1..4` models from `drugsplus.bundle` (sprout, leafy stalk, flowering, mature with pods). Without the bundle they fall back to tinted coca meshes with simple pods and flowers.
- **Manual check:** harvest a mature poppy with trimmers yourself. The trimmer task can't be driven from code, so the automated test checks the harvest result instead.

## How the stations work

- **Buildables:** each station is a native buildable made with S1API's `FurnitureCreator` (`Stations/StationDefinitions.cs`), so placement, footprint, saving and multiplayer replication are the game's.
  - **Footprints:** table 4x2, Refinery 3x2, Press 2x2 (0.5 m cells).
  - **Where to buy:** Oscar's Store, locked until Suburbia's rank (Block Boss I).
- **Behaviour:** `Stations/StationManager.cs` attaches to every placed or loaded station through `BuildEvents.OnBuildableItemInitialized`:
  - the native "Use …" prompt, which also shows the status, e.g. "curing (2h 10m)"
  - a station view: the camera moves to `Anchor_Camera`, the cursor is freed, and movement and the hotbar are disabled (Esc or right-click leaves)
  - the station screen (`StationScreen.cs`) and its minigames (`Minigames.cs`)
- **Inventory:** stations take inputs straight from the hotbar and give outputs back. Output that doesn't fit waits on the station ("Collect"). Quality is the count-weighted average of the inputs and carries through to the pills.
- **Saving:** state (stage, count, quality, finish time) is saved per station GUID through an S1API `Saveable` (`StationSave.cs`). Timers use absolute in-game minutes, so they survive sleeping and time skips.
- **Pickup:** a station with contents can't be picked up.

| Station | Flow |
|---|---|
| Curing & Scraping Table | **Load pods.** It takes the most advanced pods you carry: cured, then scored, then fresh. **Lance** (drag a cut down each pod), then **cure** for 4–6 h, then **scrape** (drag along the gum line; precision gives ×1 to ×1.5 gum). "Take pods back" returns them as the item for their current stage. |
| Refinery | Needs 4 gum + 1 acid + 1 gasoline. The **temperature** minigame comes first, then the inputs are taken and it cooks for 120 min, then **Collect**. A steady temperature gives the full batch; a poor run gives half. |
| Pill Press | **Pull the lever** all the way down. Each pull uses 1 Base Powder + 1 Paracetamol and makes 4 Percocet. The first press discovers Percocet and lists it for sale. **Stamp die** (Plain, DP, Star, Leaf) and **dye** (White, Pale blue, Yellow, Pink) are cosmetic and saved per press: they show on the preview pill and the tray of pressed pills. |

**Sounds** (`StationSounds.cs`) are borrowed from the game's own stations and play through the game's mixer, so the volume settings apply:
- the Brick Press slam on each lever pull
- the Lab Oven button on load, lance, scrape, start and collect
- the Lab Oven ding when curing or refining finishes near you

**Hands-on checklist** (the automated test drives the logic and screens, not the mouse):
1. Buy each station at Oscar's Store, or use `give dp_curing_table 1`, `give dp_refinery 1`, `give dp_pill_press 1`. Place them.
2. Look at each one, check the "Use …" prompt appears, and press E.
3. Play every minigame with the mouse.
4. Check that Esc and right-click leave cleanly, without the pause menu opening.
5. Try to pick up a station that still has contents.

## Walter Greene (supplier)

`Npcs/WalterGreene.cs` is an S1API custom NPC with `IsSupplier`. S1API builds the game's own supplier systems around him: meetups, dead drops, debt, a phone shop and a delivery vehicle.

- **Identity:** `walter_greene` (permanent; the supplier's saved stash and shop are derived from it). Region Suburbia, "Timid" voice at a lower pitch.
- **Look:** a retired florist, with grey receding hair, small round glasses, grey moustache, green flannel shirt, brown open vest, green apron and khaki trousers.
- **Phone portrait:** `Assets/Portraits/walter_greene.png`, embedded and set with `WithIcon`. S1API's generated portrait misses clothing on this game version.
- **Shop:** Poppy Seeds ($120 each). Order limits $360–$3,600.
- **Unlock:** by **recommendation**, like the game's suppliers. He is connected to `karen_kennedy`, `harold_colt` and `jackie_stevenson`, so he can only be reached once Suburbia is unlocked (Block Boss I). The recommending customer texts: "You should meet my neighbour Walter Greene. Retired florist, grows these lovely 'ornamental' poppies…"
- **Between meetups:** like the native suppliers he stays hidden, parked at their holding spot (68.1, 0, -182.4). For a meetup the game warps him to a supplier stand point.

**Hands-on checklist:**
1. On a save before Suburbia, check Walter can't be contacted.
2. Reach Suburbia and build relationships with Karen Kennedy, Harold Colt or Jackie Stevenson until one recommends him.
3. Order seeds by dead drop and by meetup.
4. Check his portrait in the phone.

The test unlocks Walter exactly as play does, through Karen Kennedy's `Customer.RecommendSupplier`. In the game, customers can recommend once your relationship is at least **0.50** (normalized), and a supplier recommendation is guaranteed at **0.60**. The game triggers it after a well-received deal.

**Known minor issue:** shutting the game down straight from inside a save, with Walter unlocked, sometimes logs three `NullReferenceException`s in `LandVehicle.SetVisible`. That looks like the S1API supplier delivery vehicle being torn down during app exit. Leaving through the main menu is clean (tested with `Run-SelfTest.ps1 -ExitToMenu`), and play is unaffected.

## Starting balance (tunable; Phase 1 moves these into MelonPreferences)

These are aimed at roughly the coca chain's value per seed, about $450–500:

| Step | Value |
|---|---|
| Poppy Seed | $120 (Walter) |
| Plant | ~36 h, 8 Fresh Green Pods |
| Table | 10 pods per batch, cure 4–6 h. Scraping: 4 cured pods give 1 gum, up to ×1.5 with precise scraping. |
| Refinery | 4 gum + 1 acid + 1 gasoline (fuel) give 4 Base Powder |
| Pill Press | 1 powder + 1 paracetamol give 4 pills |
| Percocet | base price $60 per pill, addictiveness 0.35 |

That works out to about 8 pills per seed. The plan's first guess of a $35 seed was far below the coca chain's value per seed, so it is raised here.

## Models (Phase 5) and how they plug in

The models are generated by Blender scripts and built into `src/DrugsPlus/Assets/drugsplus.bundle`, which is embedded on the next build; `docs/DrugsPlus-models.md` covers the pipeline, the models and their anchors. With the bundle present:
- the poppy plant uses `DP_PoppyPlant_Stage1..4` (`Growing/PoppyPlant.cs`)
- the stations use `DP_CuringTable`, `DP_Refinery` and `DP_PillPress`, keeping their `Anchor_*` points (`Stations/StationModels.cs`)
- the six chain items get their `DP_*_Icon` sprites (`Content/ModVisuals.cs`)
- Percocet uses `DP_PercPillPile` loose, held and inside baggies and jars, with a generated icon (`Content/ModVisuals.cs`)

Without the bundle every one of these keeps its placeholder. The pod, gum and powder world models still use coca leaf and cocaine base meshes; only their icons change.

## Release

```powershell
.\tools\Package-Mod.ps1 -Mod DrugsPlus
```

This builds a Release DLL without deploying it and writes `dist/DrugsPlus-<version>.zip`, containing `Mods/DrugsPlus.dll`, `README.md` (from `src/DrugsPlus/RELEASE.md`) and `CHANGELOG.md`. Players unzip it into the game folder.

## Testing

Automated in-game tests run against the test copy **"Pirates 2"** (`Documents\Schedule I test saves\Pirates 2`, a copy of slot 5). That copy is loaded by path, so the game's real save slots are never involved:

```powershell
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus            # one launch, never saves
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Stages 2  # saves the test copy in stage 1, verifies after reload in stage 2
```

- The tests themselves are in `src/DrugsPlus/Dev/SelfTests.cs`.
- Output (results, screenshots, data dumps, MelonLoader log) goes to `test-output/DrugsPlus/<timestamp>/`.
- Single-stage runs block saving. Multi-stage runs (test copies only) restore the copy afterwards, and every run reports anything added to the real Saves folder.

For manual testing, enable the console and use `give dp_percocet 5`, `give dp_test_bench 1` and so on.
