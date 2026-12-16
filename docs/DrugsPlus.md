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
| 3. Stations + minigames | next |
| 4. Walter Greene (supplier) | |
| 5. Models + icons | separate session (`docs/DrugsPlus-models.md`) |
| 6. Polish + release | |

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
- **Suppliers** unlock by *recommendation* and connect to 2â€“4 customers in their region. For example, Salvador Moreno (Docks, sells `cocaseed`) connects to `javier_perez`, `mac_cooper` and `kelly_reynolds`. Walter will connect to 3 Suburbia customers.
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
- Visuals use the `DP_PoppyPlant_Stage1..4` models from `drugsplus.bundle` when they exist. Until then they are tinted coca meshes with simple pods and flowers.
- **Manual check:** harvest a mature poppy with trimmers yourself. The trimmer task can't be driven from code, so the automated test checks the harvest result instead.

## Starting balance (tunable; Phase 1 moves these into MelonPreferences)

These are aimed at roughly the coca chain's value per seed, about $450â€“500:

| Step | Value |
|---|---|
| Poppy Seed | $120 (Walter) |
| Plant | ~36 h, 8 Fresh Green Pods |
| Table | 10 pods per batch, cure 4â€“6 h. Scraping: 4 cured pods give 1 gum, up to Ã—1.5 with precise scraping. |
| Refinery | 4 gum + 1 acid + 1 gasoline (fuel) give 4 Base Powder |
| Pill Press | 1 powder + 1 paracetamol give 4 pills |
| Percocet | base price $60 per pill, addictiveness 0.35 |

That works out to about 8 pills per seed. The plan's first guess of a $35 seed was far below the coca chain's value per seed, so it is raised here.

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
