# DrugsPlus

Adds **Percocet** with its own production chain, unlocked in Suburbia through a new supplier, Walter Greene. Requires **S1API** (ifBars fork, 3.2.5+).

```
Poppy Seed --(pot, ~36 h)--> Poppy Plant: 8 pods (12 with PGR), snipped one by one with trimmers --> Fresh Green Pods
Cutting Table ($3,500): lance each pod --> Scored Pods
Drying Rack (the game's, $250): hang them until they go up a quality tier (12 h), the latex darkens --> Dried Pods
Cutting Table: scrape each pod, 4 pods --> 1 Raw Opium Gum
Refinery ($5,000):  4 Raw Opium Gum + Acid, fuelled by Gasoline --> Base Powder
Pill Press ($2,500): Base Powder + Paracetamol --> 4 Percocet --(packaging station)--> baggie / jar
```

The lancing tool and flat scraper are part of the Cutting Table; they are not separate items.

## Status

| Phase | State |
|---|---|
| 0. S1API, project, feasibility spikes | **Done** (all checks pass in-game) |
| 1. Items + Percocet product | **Done**: save/reload verified in-game |
| 2. Poppy plant | **Done**: plants, grows, saves/reloads and harvests in real pots |
| 3. Stations | **Done**, then rebuilt in v2 (below) |
| 4. Walter Greene (supplier) | **Done**: native supplier in Suburbia, shop, unlock and save/reload verified in-game |
| 5. Models + icons | **Done**, then reworked in v2 |
| 6. Polish + release | **Done**: station sounds, release zip |
| **v2** native rework | **Done**: harvestable pods with PGR, drying on the game's rack, Cutting Table, game-style station screens and in-world interactions, stations built from the game's own parts and materials. Verified by the self-test; needs a hands-on playtest. |
| Mixing (0.2.5) | **Done**: Percocet mixes at the game's Mixing Stations into named, priced, tinted opioid mixes, kept apart from cocaine mixes. Verified by the self-test with save/reload; needs a hands-on playtest. |

## IDs (never change once published)

| ID | What |
|---|---|
| `drugsplus:opioid` | product kind (S1API `ProductKind`; compatibility type = the reserved `Heroin` slot, which also holds customers' opioid affinity) |
| `drugsplus:percocet` | the product (console alias `dp_percocet`); native drug type **Cocaine**, the effect chart it mixes on |
| `drugsplus:mix/…` | Percocet's mixes: IDs S1API allocates from the source product and the mix's name (`drugsplus:mix/percocet/<hash>`, and `drugsplus:mix/mix/…` for a mix of a mix) |
| `drugsplus:percocet-mixing` | the mix factory's compatibility identity (version in `Percocet.cs`; bump it when mixes are named or priced differently) |
| `dp_poppy_seed`, `dp_fresh_pods`, `dp_scored_pods`, `dp_cured_pods` (shown as **Dried Pods**), `dp_raw_opium_gum`, `dp_base_powder` | items |
| `dp_curing_table` (shown as **Cutting Table**), `dp_refinery`, `dp_pill_press` | stations |

Products and product kinds must be namespaced (`drugsplus:`), which is an S1API rule. Plain items use the `dp_` prefix. Two IDs keep their pre-v2 names so existing saves keep working.

## Game facts this design relies on (game 0.4.7f12)

From the Phase 0 dump:
- **Suburbia** unlocks at rank **Block Boss I**. Its customers include `karen_kennedy`, `harold_colt`, `jackie_stevenson`, `jack_knight`, `dennis_kennedy`, `carl_bundy`, `alison_knight`, `chris_sullivan`, `hank_stevenson` and `jeremy_wilkinson`.
- **Suppliers** unlock by *recommendation* and connect to 2–4 customers in their region.
- **Oscar's Store** sells the game's production stations (Cauldron $3,000, Lab Oven $1,000, Chemistry Station $1,000, Drying Rack $250, Brick Press $800), plus `acid` ($40) and `gasoline`. The DrugsPlus stations are listed there. **Gas-Mart** sells `paracetamol` ($3) and `gasoline` ($5).
- **Coca chain, the balance reference:** `cocaseed` $150, 36 h, 12 `cocaleaf`; the Cauldron turns 20 leaves + gasoline into 10 `cocainebase`, the Lab Oven turns that into `cocaine` ($80).
- The phone's Product Manager needs S1API `ProductKindMetadata` for a new kind (DrugsPlus registers "Opioids"). Customer opioid affinities are derived from each NPC's ID and re-added on every load.
- Saving a save made with an older game version zips a backup into `Saves\<id>\Backups`; the test harness skips that.

From the v2 probe (`Run-SelfTest.ps1 -Suite probe`, `src/DrugsPlus/Dev/Probe.cs`):
- **Plant harvesting:** the coca and weed prefabs carry one harvestable under **each growth site of the final stage** (coca 20 sites, weed 16). When a plant is fully grown the game switches on `BaseYieldQuantity × YieldMultiplier` random sites (`Plant.ActiveHarvestables` holds their indices) and hides the rest; the trimmers snip them one by one. **PGR** is the only yield additive: ×1.5 (Fertilizer +0.3 quality, Speed Grow +0.5 instant growth).
- `CocaPlant.Harvestable` is a **shared prefab asset**. Editing it changes every coca plant; before v2 DrugsPlus did that by mistake and the game's own coca plants dropped Fresh Green Pods. The poppy now has its own copy (checked by the self-test, `coca.untouched`).
- **Drying Rack:** each hanging batch is a `DryingOperation` (item ID, quantity, start quality, minutes). The rack adds one quality tier every **720 minutes** (`DryingRack.DRY_MINS_PER_TIER`), resetting the minutes; heaters speed it up to ×1.5. Its input takes what `ItemFilter_Dryable` admits: weed, coca leaves and shrooms. Hanging items are drawn from the item's `StoredItem` and its `HangingAlignment` point.
- **Station screens** (`LabOvenCanvas`, `BrickPressCanvas`, `MixingStationInterface`): a shaded title and instructions, `ItemSlotUI` slots with labels, a red error line, a BEGIN button, and a cook-progress panel. Moving items is the game's `ItemUIManager` (drag, shift-click quick move). An `ItemSlot` without an owner works for this. The layout is centred: title block 69 px above the middle, slots 70 px below, BEGIN 205 px below.
- **Station cameras** (`-Suite probe-views`): the screen view (`CameraPosition`) is 1.40-1.60 m up and 0.75-0.92 m in front of the station's centre, looking down only 14-20° (packaging 16°, chemistry 14°, lab oven 19.5°, brick press 17°). Tasks move to steeper views (`CameraPosition_Task`, `_Pouring`, `_Stirring`: 19-55°). During a task the screen is closed, the hotbar is hidden, and the instruction shows at the top of the screen (`HUD.ShowTopScreenText`); Esc ends the task.
- **Packaging Station Mk II** (`-Suite probe-pack`): DROP spawns the product's `FunctionalProduct` at the hopper and lets it fall into the packaging under the nozzle. A packaging packs a product while it is in the trigger in the packaging's middle, slower than `ProductContactMaxVelocity`, for `ProductContactTime` (baggie: 1 m/s, 0.05 s; jar: 0.3 m/s, 0.15 s). It aligns the packed product by the product's `AlignmentPoint`.
- **Mixing** (`-Suite mixing`): BEGIN at a Mixing Station runs a `MixOperation` (product, ingredient, quantity) for `MixTimePerItem` × quantity minutes (Mk I: 60 min for 10). Its output effects come from `EffectMixCalculator.MixProperties` on the product's **drug type's chart** (`MixerMap`). The output is "known" when **any** product has the same drug type and effects (`ProductManager.GetKnownProduct`, used by `MixOperation.IsOutputKnown` and the screen's preview); a known mix goes straight to the output. A new one waits until the player opens the station: its **discovery box** shows and the naming screen opens at once ("New Mix Discovered!", `NewMixScreen`: a random name, the effects, and a market value of the *source product's* price raised by the effects). Calling the box's `Interacted` again then throws (its mix is already taken). Confirming calls `ProductManager.FinishAndNameMix`, and the station outputs the new product by itself. Native mixes are priced from their family's base price, so their value doesn't compound.
- **Customers** rate a product by their affinity for its drug type (`Customer.GetProductEnjoyment`, plus its effects and quality). Consuming a product doesn't change their affinities.
- **Mix colours:** the game tints cocaine mixes from white toward the colour of their lowest-tier effect, 13% per tier (cocaine + Cuke, Energizing tier 2: (228, 255, 217)). S1API's property colours give opioid mixes the same tint.
- **Additives:** Speed Grow advances a plant's growth by 50% at once, PGR multiplies the yield by 1.5, Fertilizer adds 0.3 quality. They apply to every plant the same way, the poppy included.
- **Station parts:** the game's stations stand on a shared **2 × 1 m metal table** (top surface at y 0.97) with **0.47 × 0.57 m steel trays**, and **face +z**. Plain metals and plastics use "WorldspaceUV" materials (`metal_mediumlightgrey_mat`, `metal_mediumgrey_mat`, `metal_mediumdarkgrey_mat`, `metal light black`, `plastic white mat`) that texture by world position. The game's plants use flat, muted colours with smoothness 0.
- **Grow pots:** the plant's origin sits 0.024 m below the soil surface (air pot and moisture-preserving pot alike), and the coca growth stage is scaled 1.2.

From the 0.2.1 probes (`-Suite probe-seed`, `-Suite probe-portrait`):
- **Seed vials:** a seed definition has three vial prefabs: held (`Equippable_Seed`, which **stores its own `SeedDefinition`**, so planting by hand sows and uses up *that* seed), on shelves (`StoredItem`), and the one you open and pour (`FunctionSeedPrefab`). Each is a cap, glass, a wrap-around label (`<x> seed label mat`, a 1024 px texture: band rows 245–517, lettering at the right) and a seed of two materials (`<x> seed mat`, `<x> seed inner mat`). The empty vial thrown away after sowing (`WeedSeed_Trash`) is shared by all seeds and has a blank paper label. The seed icons are 256 px with a tall sprite rect (coca: 73 × 225 at 89, 14).
- **Supplier texts** are shown word for word: the game fills in no placeholders. They highlight with `<h1>…</h>`, e.g. "You can now order `<h1>`weed seeds`</h>` from `<h1>`Albert Hoover`</h>`."
- **Rendering:** the URP asset (`URP_2High`) has three renderers. The main one (0, deferred) runs the game's fog (`ScheduleOneFogFeature`), volumetric fog, Beautify, god rays, SSAO, decals, outlines and more. The fog paints the background even for a solid-colour camera. Renderer 1 is a fog depth renderer and renderer 2 a plain forward renderer. The icon layer is `RuntimePreviewGeneration` (20); "IconGeneration" doesn't exist, and layer 31 is "Sky".
- **Pouring at the game's stations:** acid and gasoline have a `StationItem` prefab: the acid bottle (`Acid_StationItem`: a `PourableModule` with its own `LiquidVolume` liquid) and the gas can (`Gasoline_StationItem`). Each has a `Pour Particles` stream (acid amber, gasoline brown), a `PourPoint` and a looping pour sound (`AudioSourceController`). The player drags and turns them with physics. The module pours only when dragged over a `Fillable` (`OnlyEmptyOverFillable`); tipping it in code does nothing, so the Refinery drives the stream, sound and liquid level itself.
- **The chemistry station's heat step** (measured on its `BunsenBurner` and `BoilingFlask`): the gas dial turns up at 2/s while its handle is held and back down at 2/s when let go. The flask's temperature velocity moves toward 200 × (dial − T/500) at 80 °/s², so it settles at 500 °C × the dial and coasts on after a change. Recipes cook at 250 ± 25 °C, held for 2 s (`UseChemistryStationTask.TEMPERATURE_TIME`), with overheating after 1.25 s above the range. Its readout is a world-space canvas: "250° C", a 0-1 slider with a green `RangeIndicator` and a white marker. The flame goes from orange (low) to blue (full), and the gas sound's pitch rises from 1 to 1.2.
- **Plants:** the coca plant's stages are a branching stem mesh plus separate leaf meshes (`coca leaf mat`, textured), about 1.24 m when ripe. The ripe stage has a leaf at each of its 20 growth sites plus the leaf harvestables, and a red Berries mesh. Each weed stage is one merged mesh (fan leaves fused with the stems).
- **Seed icons** draw the vial narrower than its true proportions: the coca icon's glass is 55 px wide at 225 px tall, where a true render gives 65.
- **NPC avatars:** NPC mugshots are 512 px. There is **no mugshot rig in the world**; S1API improvises one from the character-creator avatar placed in the world, so its captures show the room behind. The applied skin colour is `Avatar.Appearance._appliedSkinColor` (light NPCs use palette values such as (230, 174, 140) and (206, 162, 126)). `AvatarLookController.OverrideLookTarget` points the head and eyes for a frame.

## How the poppy works

- **Poppy Seed** (`dp_poppy_seed`) is a clone of the coca seed definition and **the poppy plant** a clone of the coca plant prefab (`Growing/PoppyPlant.cs`). Planting, watering, growth, quality, additives, harvesting, saving and **botanist employees** all run through the game's own pot code.
- **Its seed vial** (`Growing/PoppySeedVisuals.cs`) is made of copies of the coca seed's held, shelf and pouring vials.
  - **Label:** a POPPY label (`Growing/PoppySeedLabel.cs`). It is built at load from the game's coca label: the band is recoloured poppy red, "COCA" is painted out, and our overlay goes on top (`unity/.../DrugsPlus/Textures/DP_PoppySeedLabelOverlay.png`, drawn by `tools/Make-PoppySeedLabel.ps1`). Only the overlay ships with the mod.
  - **Seed:** slate blue-grey.
  - **Held vial:** it must be our own copy, because the held vial stores its seed. With coca's, planting a Poppy Seed by hand sowed coca and used up no Poppy Seed.
  - **Inventory icon:** rendered from the vial at load (`Content/IsolatedRender.cs`), framed and lit like the game's seed icons (the glass is dimmed to match them). The bundle's packet icon is only a fallback.
- **The plant is the game's coca plant, made a poppy:** each growth stage keeps the coca plant's branching stems and textured leaves, recoloured (green stems; leaves tinted from coca's olive to a poppy's cooler grey-green). As it grows, sprigs open at its branch tips (its highest leaves): nodding buds (`DP_PoppyBud`), then red flowers (`DP_PoppyFlower`), then young pods (`DP_PoppyPodYoung`).
- **Pods you can count:** the ripe coca stage's harvestable leaves and red berries are removed, and its **16 highest growth sites** carry a harvestable **pod on its stalk** (`DP_PodHarvestable`, a copy of the coca harvestable that gives 1 Fresh Green Pod). It stands up from its branch, leaning slightly outward. The game shows exactly what the plant will give: **8 pods, 12 with PGR**. Snip each one with trimmers.

## Drying on the game's rack

Scored Pods hang on the game's own **Drying Rack** (`Growing/DryingRackPatches.cs`):
- The rack's filter admits Scored and Dried Pods.
- They are dry when the rack raises their **quality one tier** (12 in-game hours, less with heaters), as weed gains its tiers: at that moment the batch becomes **Dried Pods** at the new quality (green star → blue, blue → purple, …). Taken down before that, they are still Scored Pods. Heavenly pods can't go higher: they are dry after the same 12 hours.
- Everything else is native: the rack's screen (its progress bar is the time to that tier), heaters, botanists loading it, saving.

## How the stations work

All three are built and behave like the game's own stations:
- **Built from the game's parts** (`Stations/StationModels.cs`, `GameParts.cs`): the game's metal table narrowed to the station's size, the game's steel tray, and the station's own parts on top (`DP_CuttingTable`, `DP_Refinery`, `DP_PillPress` in the bundle). Our metals and plastics are swapped for the game's materials (`Content/GameMaterials.cs`).
- **Buildables:** native, made with S1API's `FurnitureCreator`. Footprints are Cutting Table 3×1, Refinery 3×2 and Pill Press 2×1 (0.5 m cells). They're sold at Oscar's Store, locked until Suburbia's rank.
- **Using one** (`StationManager.cs`): the native "Use …" prompt. The camera moves in front of the station, framed like the game's stations (1.5 m up, about 0.85 m out, looking down 15-17°), and the hotbar shows. The **station screen is a copy of the game's own** (`NativeStationUI.cs`), in the game's place on the screen: drag items into its slots, shift-click to quick-move, take outputs out the same way.
- **BEGIN** starts the station's task, as at the game's stations: the screen and the hotbar go away, the camera moves over the bench (`Anchor_Camera`), and the instructions show at the top of the screen in the game's task text. The task ends by itself when there is nothing left to do, and the screen comes back. **Esc** ends a task early; on the screen, Esc leaves.
- **Contents** are real item slots (`StationSlots.cs`), saved per station GUID (`StationSave.cs`). They show on the bench even when nobody is using the station: pods in the trays, gum in the dish, bottles and cans, bags and pills.
- A station with contents can't be picked up.

| Station | How it works |
|---|---|
| **Cutting Table** | Put Fresh **or** Dried Pods in the input (left tray), press **BEGIN** and **click a pod**: the lancing tool scores it and it moves to the output (right tray) as Scored Pods, or the scraper takes the dark gum off and the husk goes. Both tools rest in their own grooves on the board; the one at work lifts straight up, flies over to the pod above everything, and goes back the same way, so they never touch. Every 4 scraped pods finish a Raw Opium Gum; the lump grows on the right tray meanwhile. The output holds one kind at a time ("Take the … out of the output first"). |
| **Refinery** | Load 4 Raw Opium Gum, Acid and Gasoline, press **BEGIN**, then at the bench: click the gum into the pot, then **hold** the acid and the gasoline to pour them, and **heat the pot like the chemistry station's flask**: hold the burner knob to turn up the gas (let go and it turns down), and get the temperature to **225-275 °C** and keep it there for 2 s, as at the chemistry station. It has the game's inertia (it keeps climbing after you let go), shown on the game's temperature readout above the pot and on the gauge (0-500 °C, its green band straight up). Each second spent overheating costs 40% of the batch (at most half). It then cooks for 120 in-game minutes: flame, a countdown on its timer and the game's cook-progress panel. The powder lands in the output, even if you walk away. |
| **Pill Press** | Load Base Powder and Paracetamol (the hopper fills) and press **BEGIN**. **Drag the lever down**: the ram follows and at the bottom it stamps 4 white pills (1 powder + 1 paracetamol), which slide into the output tray. Keep pulling until the powder or paracetamol runs out. The first press discovers Percocet. |

**Sounds** (`StationSounds.cs`) are the game's own, played through its mixer: the trimmers' snip for lancing and scraping, the Lab Oven button and ding, and the Brick Press slam.

**Packaging:** Percocet goes in the game's baggies (1 tablet) and jars (5) at either packaging station. At the **Mk II**, a light tablet often dropped straight through the packaging's trigger and lay flat on the bottom, unpacked. So a dropped tablet that comes to rest inside a baggie or jar that isn't full is packed there, through the packaging's own `PackProduct` (`Content/PackagingFix.cs`).

## Mixing

Percocet mixes at the game's **Mixing Station** and **Mixing Station Mk II** like the game's own drugs, with any of the game's ingredients (the self-test mixes by hand at a Mk I; the Mk II and chemists run the same game code but are still to be tried hands-on):

- **S1API's mixing profile** (`Content/Percocet.cs`): Percocet uses the game's **cocaine effect chart** (`ProductMixingMap.Cocaine`), so the same ingredient gives the same effects as on cocaine (Cuke: Energizing). For that, Percocet's native drug type is Cocaine. Each new mix is **named by the player** on the game's naming screen and stays an **opioid**: S1API files it under Opioids in the Product Manager (by kind), and it is sold to the same customers, packed by the same rules, and mixable again.
- **Price:** the game's own value for the mix's effects on Percocet's base price (`PercocetPrice`, $175), like the game prices its mixes from the family's base price. Percocet + Cuke is $214 (cocaine + Cuke: $183). A mix of a mix is priced from $175 too, not from the source mix's price.
- **Look:** every mix is the Percocet tablet (the presentation is registered for the whole opioid kind in `ModVisuals.cs`), tinted like the game tints cocaine mixes: a faint colour from its effects, in hand, on shelves, at stations, in packaging and in its icon.
- **What DrugsPlus adds** (`Content/PercocetMixing.cs`), because the game would otherwise treat Percocet as cocaine:
  - **Mixes stay apart from cocaine mixes:** while a mixing station looks up a known mix (`MixOperation.IsOutputKnown` and the screen's preview), only products of the same kind count. Without it, Percocet + Cuke would come out as your cocaine + Cuke mix, and the other way round.
  - **Customers rate Percocet and its mixes by their opioid affinity** (`CustomerAffinities`), not their cocaine one: while a customer rates an opioid, their cocaine affinity reads as their opioid affinity.
  - **The naming screen shows the price the mix will get:** for a mix of a Percocet mix the game's own figure compounds (Percocet + Cuke, then Banana: it would show $351 for a mix that sells for $287).
- **Saves:** S1API stores the mixes (`Modded/CustomProducts.json` in the save) and recreates them on load, with their recipes, price and colour.

## Walter Greene (supplier)

`Npcs/WalterGreene.cs` is an S1API custom NPC with `IsSupplier`. S1API builds the game's own supplier systems around him: meetups, dead drops, debt, a phone shop and a delivery vehicle.

- **Identity:** `walter_greene` (permanent; the supplier's saved stash and shop are derived from it). Region Suburbia, "Timid" voice at a lower pitch.
- **Look:** a retired florist, with grey receding hair, small round glasses, grey moustache, green flannel shirt, brown open vest, green apron and khaki trousers.
  - The appearance is set **before** `base.OnCreated()`: S1API applies it to his world avatar there. With an explicit portrait it is applied nowhere later (only after a generated mugshot), so setting it afterwards left him bald and undressed in the world.
  - S1API's colour setters take a `Color` (or a hex `uint`) and silently ignore a `Color32`.
- **Phone portrait:** `Assets/Portraits/walter_greene.png` (512 px, transparent).
  - It is rendered from his own avatar by `-Suite probe-portrait` (`Dev/PortraitProbe.cs`): face square-on, gaze on the camera, framed and lit like the game's mugshots. The probe also renders a nearby native NPC next to that NPC's own mugshot, for comparison.
  - Copy `walter_portrait.png` from the probe's output after changing his look.
- **Texts:** the recommendation and unlock hint name him outright and highlight like the game's own: "You can now order `<h1>`poppy seeds`</h>` from `<h1>`Walter Greene`</h>`. …"
- **Shop:** Poppy Seeds ($120 each). Order limits $360–$3,600.
- **Unlock:** by **recommendation** from `karen_kennedy`, `harold_colt` or `jackie_stevenson`, so only once Suburbia is unlocked. Customers can recommend from a normalized relationship of **0.50**; a supplier recommendation is guaranteed at **0.60**.
- **Between meetups** he stays hidden at the native suppliers' holding spot (68.1, 0, -182.4).

**Known minor issue:** quitting the game straight from inside a save, with Walter unlocked, sometimes logs three `NullReferenceException`s in `LandVehicle.SetVisible` (the supplier vehicle torn down during app exit). Leaving through the main menu is clean, and play is unaffected.

## Balance (MelonPreferences, `[DrugsPlus]`)

Aimed at roughly the coca chain's value per seed:

| Step | Value |
|---|---|
| Poppy Seed | $120 (Walter) |
| Plant | ~36 h, 8 Fresh Green Pods (12 with PGR) |
| Cutting Table | 1 pod per click. Scraping: 4 Dried Pods give 1 gum (`CuredPodsPerGum`). |
| Drying Rack | until the rack raises their quality one tier (12 in-game hours, less with heaters) |
| Refinery | 4 gum + 1 acid + 1 gasoline (fuel) give 4 Base Powder in 120 min |
| Pill Press | 1 powder + 1 paracetamol give 4 pills |
| Percocet | base price $175 per pill (`PercocetPrice`; a saved 60, the old default, is moved up), addictiveness 0.35 |
| Percocet mixes | the game's value for their effects on $175 (Cuke $214, Banana $210, Cuke then Banana $287) |

That works out to about 8 pills per seed (12 with PGR).

## Models

Generated by Blender scripts into `src/DrugsPlus/Assets/drugsplus.bundle`; see `docs/DrugsPlus-models.md` for the pipeline, the models, the game parts the stations use, and every anchor.

## Release

```powershell
.\tools\Package-Mod.ps1 -Mod DrugsPlus
```

This builds a Release DLL without deploying it and writes `dist/DrugsPlus-<version>.zip`, containing `Mods/DrugsPlus.dll`, `README.md` (from `src/DrugsPlus/RELEASE.md`) and `CHANGELOG.md`.

## Testing

Automated in-game tests run against the test copy **"Pirates 2"** (`Documents\Schedule I test saves\Pirates 2`). That copy is loaded by path, so the game's real save slots are never involved:

```powershell
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus                     # one launch, never saves
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Stages 2           # saves the test copy in stage 1, verifies after reload in stage 2
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Suite mixing       # just the packaging and mixing checks (quick)
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Suite probe        # dumps of the game systems DrugsPlus builds on (probe-rack, probe-parts, ...)
.\tools\Run-SelfTest.ps1 -Mod DrugsPlus -Suite probe-mixes  # every Percocet mix up to 4 ingredients with its price, as mixes.json (the mix chart's data)
```

- The tests are in `src/DrugsPlus/Dev/` (`SelfTests.cs` runs them). They drive the stations the way a player does: slots filled, pods clicked, bench steps, lever pulls.
- Output (results, screenshots, dumps, MelonLoader log) goes to `test-output/DrugsPlus/<timestamp>/`.
- Single-stage runs block saving. Multi-stage runs (test copies only) restore the copy afterwards, and every run reports anything added to the real Saves folder.

**Hands-on checklist** (things only a person can check):
1. Snip a ripe poppy's pods with trimmers; try one with PGR applied.
2. At the Cutting Table, drag pods in from the hotbar, BEGIN, click-lance them, take the Scored Pods out.
3. Hang them on a Drying Rack; wait (or sleep) until they go up a quality tier; take down Dried Pods.
4. Click-scrape them; watch the lump grow into a gum.
5. Refinery: load, BEGIN, click the gum, hold the acid and the gasoline to pour them, hold the knob; come back when it's done.
6. Pill Press: load, BEGIN, drag the lever.
7. Package Percocet at a Packaging Station Mk II: DROP into baggies and jars.
8. Esc ends a task (the screen comes back), and on the screen leaves the station; a station with contents can't be picked up.
9. Mix Percocet at a Mixing Station with an ingredient you've already used on cocaine: it must ask for a new name (not give the cocaine mix). Name it, sell it, then mix that mix again. Try a chemist on a Mixing Station Mk II.
