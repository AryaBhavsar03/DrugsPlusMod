using System;
using System.Collections;
using System.Linq;
using System.Text;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Tiles;
using Il2CppScheduleOne.Vehicles;
using MapPlus.Region;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.AI;
using Grid = Il2CppScheduleOne.Tiles.Grid;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// The Estate and the Casino for sale: both registered as the game's own property and business, sold through
    /// Ray's own dialogue code, the Estate's loading docks recognizing a van (its storage open to workers through
    /// the dock) and reachable by workers, its building grids, the Casino's office (barricade, laundering station)
    /// and laundering. Stage 1 buys both; with "-Stages 2" stage 2 checks they are still owned after the reload.
    /// "-Suite property" runs only these.
    /// </summary>
    internal static class PropertyTests
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var estate = EstateProperty.Property;
            var casino = CasinoBusiness.Business;
            ctx.Check("estate.property", estate != null && PropertyKit.Find(EstateProperty.Code) == estate && Property.Properties.Contains(estate),
                estate == null ? "not spawned" : $"'{estate.PropertyName}' {estate.GetIl2CppType().Name} price {estate.Price} employees {estate.EmployeeCapacity} owned {estate.IsOwned}");
            ctx.Check("casino.business", casino != null && Business.Businesses.Contains(casino) && casino.LaunderCapacity == CasinoBusiness.LaunderCapacity,
                casino == null ? "not spawned" : $"'{casino.PropertyName}' price {casino.Price} launder {casino.LaunderCapacity} owned {casino.IsOwned}");
            if (estate == null || casino == null)
                yield break;
            var nob = estate.GetComponent<NetworkObject>();
            var cnob = casino.GetComponent<NetworkObject>();
            ctx.Check("estate.networked", nob != null && nob.IsSpawned && !nob.IsSceneObject && nob.IsClientInitialized && cnob.IsSpawned && cnob.IsClientInitialized,
                $"estate object {nob?.ObjectId} prefab {nob?.PrefabId} client {nob?.IsClientInitialized}; casino object {cnob.ObjectId} client {cnob.IsClientInitialized}");
            ctx.Check("estate.points", estate.SpawnPoint != null && estate.InteriorSpawnPoint != null && estate.NPCSpawnPoint != null && estate.EmployeeIdlePoints.Length == EstateProperty.EmployeeCapacity && estate.DisposalArea != null,
                $"idle points {estate.EmployeeIdlePoints.Length}, poi '{estate.PoI?.MainText}'");
            var hall = new Vector3(81f, 1.5f, 192f);
            ctx.Check("estate.bounds", estate.DoBoundsContainPoint(hall) && !estate.DoBoundsContainPoint(new Vector3(81f, 1f, 178f)), "the hall is inside, the court outside");

            // the copied parts the game static-batched (sign, bin, intercom) are drawn where they now stand
            foreach (var (p, who) in new[] { (estate, "estate"), ((Property)casino, "casino") })
            {
                var batched = p.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.isPartOfStaticBatch).ToArray();
                var undrawn = batched.Where(r => r.enabled).Select(r => r.name).ToArray(); // MapPlus draws them: none may draw from its batch as well
                ctx.Check($"{who}.copied_parts_drawn", undrawn.Length == 0, $"{batched.Length} static-batched parts{(undrawn.Length > 0 ? ", also drawn from the batch: " + string.Join(", ", undrawn.Take(5)) : ", all drawn by MapPlus")}");
            }
            Docks(ctx, estate, sb);
            Grids(ctx, estate, sb);
            Office(ctx, sb);
            Choices(ctx);
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>().Where(m => m.name.StartsWith("Loading dock decal")).OrderBy(m => m.name))
            {
                var props = m.shader != null ? Enumerable.Range(0, m.shader.GetPropertyCount()).Select(i => $"{m.shader.GetPropertyName(i)}:{m.shader.GetPropertyType(i)}").ToArray() : new string[0];
                var textures = m.GetTexturePropertyNames().ToArray().Select(t => $"{t}={m.GetTexture(t)?.name} {m.GetTextureScale(t)} {m.GetTextureOffset(t)}");
                sb.AppendLine($"material '{m.name}' shader {m.shader?.name} [{string.Join(", ", props)}] textures [{string.Join("; ", textures)}]");
            }

            // Pictures while still for sale: the posters on Ray's boards, the for-sale signs
            if (ctx.Stage == 1)
            {
                if (Realtor.EstatePoster != null)
                    yield return BayProbe.Shot(ctx, Realtor.EstatePoster.position + new Vector3(-0.3f, 0.1f, 1.6f), Realtor.EstatePoster.position, "realtor_board");
                if (Realtor.CasinoPoster != null)
                    yield return BayProbe.Shot(ctx, Realtor.CasinoPoster.position + new Vector3(-0.3f, 0.1f, 1.6f), Realtor.CasinoPoster.position, "realtor_board_business");
                var sign = estate.ForSaleSign.transform.position;
                yield return BayProbe.Shot(ctx, sign + new Vector3(0.4f, 1.3f, -3.2f), sign + Vector3.up * 0.6f, "estate_for_sale_sign");
                var casinoSign = casino.ForSaleSign != null ? casino.ForSaleSign.transform.position : new Vector3(28.3f, 0.1f, 84.3f);
                yield return BayProbe.Shot(ctx, casinoSign + new Vector3(3.2f, 1.3f, -0.4f), casinoSign + Vector3.up * 0.6f, "casino_for_sale_sign");
                var bin = estate.DisposalArea.transform.position;
                yield return BayProbe.Shot(ctx, bin + new Vector3(3.5f, 2.2f, -4.5f), bin + Vector3.up * 0.7f, "estate_skip_bin");
                var intercom = estate.transform.Find("Content")?.GetChild(0)?.position ?? bin;
                yield return BayProbe.Shot(ctx, intercom + new Vector3(2.4f, 0.1f, 0.3f), intercom, "estate_intercom");
            }

            if (ctx.Stage == 1)
                yield return Buy(ctx, estate, casino);
            else
            {
                ctx.Check("estate.still_owned", estate.IsOwned, "after saving and loading");
                ctx.Check("casino.still_owned", casino.IsOwned, "after saving and loading");
            }

            yield return DockWithVan(ctx, estate, sb);
            yield return Laundering(ctx, casino, sb);
            ctx.WriteFile("property.txt", sb.ToString());

            // Pictures: the docks with the court, the office, the posters
            var g = Layout.GroundY;
            yield return BayProbe.Shot(ctx, new Vector3(81f, g + 9f, 165f), new Vector3(81f, g, 180f), "estate_docks");
            yield return BayProbe.Shot(ctx, new Vector3(66f, g + 2.2f, 172f), new Vector3(74f, g + 0.5f, 180f), "estate_docks_west");
            var o = CasinoBusiness.Office;
            var f = CasinoBusiness.OfficeFloor;
            // the game hides a property's contents while the player is away: stand in the office for its pictures
            PlayerSingleton<PlayerMovement>.Instance.Teleport(new Vector3(o.center.x - 1f, f + 0.2f, o.yMax - 1.2f), true);
            yield return new WaitForSeconds(2.5f);
            var st = casino.BuildableItems.ToArray().FirstOrDefault(b => b != null && b.TryCast<LaunderingStation>() != null);
            var stRenderers = st != null ? st.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            sb.AppendLine($"station before the office shot: culled {casino.IsContentCulled}, item culled {st?.IsCulled}, active {st?.gameObject.activeInHierarchy}, renderers {stRenderers.Count(r => r.enabled && r.gameObject.activeInHierarchy)} of {stRenderers.Length} drawn, player at {Il2CppScheduleOne.PlayerScripts.Player.Local?.transform.position}");
            ctx.WriteFile("property.txt", sb.ToString());
            yield return BayProbe.Shot(ctx, new Vector3(o.center.x + 1.6f, f + 1.7f, o.yMax - 0.5f), new Vector3(o.center.x - 0.5f, f + 0.6f, o.yMin), "casino_office");
            yield return BayProbe.Shot(ctx, new Vector3(11f, f + 1.7f, 95.5f), new Vector3(13.4f, f + 1.2f, 90.9f), "casino_office_door");
        }

        // ------------------------------------------------------------------------------------------ the Estate

        private static void Docks(HarnessContext ctx, Property estate, StringBuilder sb)
        {
            var docks = estate.LoadingDocks;
            var employee = AgentType("Employee");
            ctx.Check("estate.docks", docks.Length == 6 && docks.All(d => d.ParentProperty == estate && d.VehicleDetector != null && d.Parking != null && d.AccessPoints.Length > 0),
                string.Join(", ", docks.Select(d => $"{d.Name} {d.transform.position}")));
            var guids = docks.Select(d => d.GUID.ToString()).Distinct().Count();
            ctx.Check("estate.docks_guids", guids == docks.Length, $"{guids} distinct");
            // workers walk from the hall to the back of every van, and to their idle spots and the bin
            var path = new NavMeshPath();
            var blocked = 0;
            foreach (var d in docks)
                if (!Path(estate.InteriorSpawnPoint.position, d.AccessPoints[0].position, employee, path, sb, d.Name))
                    blocked++;
            ctx.Check("estate.docks_reachable", blocked == 0, $"{docks.Length - blocked} of {docks.Length} access points reached by the Employee agent from the hall");
            var idleOk = estate.EmployeeIdlePoints.Count(p => Path(estate.InteriorSpawnPoint.position, p.position, employee, path, sb, p.name));
            ctx.Check("estate.idle_reachable", idleOk == estate.EmployeeIdlePoints.Length, $"{idleOk} of {estate.EmployeeIdlePoints.Length}");
            ctx.Check("estate.bin_reachable", Path(estate.InteriorSpawnPoint.position, estate.DisposalArea.StandPoint.position, employee, path, sb, "bin")
                && Path(estate.NPCSpawnPoint.position, estate.InteriorSpawnPoint.position, employee, path, sb, "arrival"), "bin and arrival from the road");
            // the court in front of each dock is clear for a van: nothing solid in the bay at bumper height
            var clear = docks.Count(d => !Physics.CheckBox(d.transform.position + d.transform.forward * 2.4f + Vector3.up * 0.9f, new Vector3(1.1f, 0.5f, 2.2f), d.transform.rotation, ~LayerMask.GetMask("Invisible", "Tile", "Ignore Raycast"), QueryTriggerInteraction.Ignore));
            ctx.Check("estate.docks_clear", clear == docks.Length, $"{clear} of {docks.Length} bays clear");
            // and no prop (shrub, lamp: drawn but not solid) stands in a bay or the 4 m in front of it a van drives through
            var props = SunsetShores.Root.GetComponentsInChildren<Renderer>(true).Where(r => r.bounds.size.x < 4f && r.bounds.size.z < 4f && r.bounds.max.y > 0.2f).ToArray();
            var inBays = docks.SelectMany(d =>
            {
                var bay = new Bounds(d.transform.position + d.transform.forward * 4.3f + Vector3.up * 1.2f, new Vector3(2.8f, 2f, 8.6f));
                return props.Where(r => r.bounds.Intersects(bay)).Select(r => $"{d.Name}: {r.name} at {r.bounds.center}");
            }).ToArray();
            ctx.Check("estate.docks_unobstructed", inBays.Length == 0, inBays.Length == 0 ? "nothing in the bays or their approach" : string.Join("; ", inBays.Take(6)));
        }

        private static void Grids(HarnessContext ctx, Property estate, StringBuilder sb)
        {
            var grids = estate.Grids.ToArray();
            var tiles = grids.Sum(gr => gr.Tiles.Count);
            ctx.Check("estate.grids", grids.Length == 8 && tiles > 3000 && grids.All(gr => gr.ParentProperty == estate || gr._parentProperty == estate),
                $"{grids.Length} grids, {tiles} tiles: {string.Join(", ", grids.Select(gr => $"{gr.name} {gr.Tiles.Count}"))}");
            var mask = ~LayerMask.GetMask("Invisible", "Tile", "Ignore Raycast");
            int floating = 0, walled = 0, lookups = 0, sampled = 0;
            foreach (var grid in grids)
                for (var i = 0; i < grid.Tiles.Count; i += 5)
                {
                    var tile = grid.Tiles[i];
                    sampled++;
                    var p = tile.transform.position;
                    if (!Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var hit, 1f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - p.y) > 0.1f)
                    {
                        floating++;
                        sb.AppendLine($"tile {grid.name} {tile.name} at {p}: floor {(hit.collider != null ? hit.point.y.ToString("0.00") + " " + hit.collider.name : "none")}");
                    }
                    if (Physics.CheckBox(p + Vector3.up * 1.1f, new Vector3(0.2f, 0.6f, 0.2f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore))
                    {
                        walled++;
                        var c = Physics.OverlapBox(p + Vector3.up * 1.1f, new Vector3(0.2f, 0.6f, 0.2f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
                        sb.AppendLine($"tile {grid.name} {tile.name} at {p}: in {string.Join(",", c.Select(x => x.name))}");
                    }
                    if (grid.GetTile(new Coordinate(tile.x, tile.y)) == tile)
                        lookups++;
                }
            ctx.Check("estate.grid_tiles_on_floors", floating == 0, $"{sampled - floating} of {sampled} sampled tiles on a floor");
            ctx.Check("estate.grid_tiles_clear", walled == 0, $"{sampled - walled} of {sampled} sampled tiles clear of walls");
            ctx.Check("estate.grid_lookup", lookups == sampled, $"{lookups} of {sampled} found by coordinate");
        }

        /// <summary>A van parked in the first bay: the dock sees it and offers its storage to workers.</summary>
        private static IEnumerator DockWithVan(HarnessContext ctx, Property estate, StringBuilder sb)
        {
            var dock = estate.LoadingDocks[0];
            var manager = NetworkSingleton<VehicleManager>.Instance;
            var code = new[] { "veeper", "bruiser", "shitbox" }.FirstOrDefault(c => manager.GetVehiclePrefab(c) != null);
            if (code == null)
            {
                ctx.Check("estate.dock_van", false, "no van to park");
                yield break;
            }
            // nose first, its front at the kerb (the dock's +z runs from the kerb out to the road)
            var at = dock.transform.position + dock.transform.forward * 2.7f + Vector3.up * 0.6f;
            var van = manager.SpawnAndReturnVehicle(code, at, Quaternion.LookRotation(-dock.transform.forward), false);
            for (var i = 0; i < 20 && dock.DynamicOccupant == null; i++)
                yield return new WaitForSeconds(0.25f);
            var occupant = dock.DynamicOccupant;
            var slots = dock.OutputSlots?.Count ?? 0;
            sb.AppendLine($"van {code} at {van?.transform.position} occupant {occupant?.VehicleCode} in use {dock.IsInUse} input {dock.InputSlots?.Count} output {slots} storage {van?.Storage?.ItemSlots?.Count}");
            ctx.Check("estate.dock_van", occupant != null && occupant == van, $"{dock.Name}: {(occupant != null ? occupant.VehicleCode : "nothing")} parked");
            ctx.Check("estate.dock_van_storage", slots > 0 && slots == (van?.Storage?.ItemSlots?.Count ?? -1), $"{slots} of the van's slots open to workers through the dock");
            yield return BayProbe.Shot(ctx, dock.transform.position + new Vector3(-6f, 4f, -9f), dock.transform.position + dock.transform.forward * 2.5f, "estate_dock_van");
            // (left parked: the run ends soon; a stage 2 load has no van, it is not the player's)
            yield return new WaitForSeconds(0.5f);

            // The bay's paint (a decal), ours against the Barn's
            var barnDock = PropertyKit.Find("bungalow")?.LoadingDocks[0];
            foreach (var (d, who) in new[] { (dock, "ours"), (barnDock, "bungalow") })
            {
                if (d == null)
                    continue;
                foreach (var proj in d.GetComponentsInChildren<UnityEngine.Rendering.Universal.DecalProjector>(true))
                    sb.AppendLine($"decal {who} enabled {proj.enabled} active {proj.gameObject.activeInHierarchy} pos {proj.transform.position} euler {proj.transform.eulerAngles} size {proj.size} pivot {proj.pivot} material {proj.material?.name} shader {proj.material?.shader?.name} draw {proj.drawDistance} fade {proj.fadeFactor} layer {LayerMask.LayerToName(proj.gameObject.layer)}");
                var outline = d.transform.Find("Outline")?.GetComponent<MeshRenderer>();
                sb.AppendLine($"outline {who} enabled {outline?.enabled} active {outline?.gameObject.activeInHierarchy} material {outline?.sharedMaterial?.name}");
                yield return BayProbe.Shot(ctx, d.transform.position + d.transform.forward * 2.2f + Vector3.up * 9f + d.transform.right * 0.01f, d.transform.position + d.transform.forward * 2.2f, $"dock_paint_{who}");
            }
        }

        // ------------------------------------------------------------------------------------------ the Casino

        private static void Office(HarnessContext ctx, StringBuilder sb)
        {
            var grid = CasinoBusiness.OfficeGrid;
            var o = CasinoBusiness.Office;
            ctx.Check("casino.office", o.width > 4f && o.height > 4f && CasinoBusiness.OfficeFloor > 3.5f && grid != null && grid.Tiles.Count >= 60,
                $"x {o.xMin:0.00}..{o.xMax:0.00} z {o.yMin:0.00}..{o.yMax:0.00} floor {CasinoBusiness.OfficeFloor:0.00}, {grid?.Tiles.Count} tiles");
            ctx.Check("casino.barricade_found", CasinoBusiness.Barricade != null && CasinoBusiness.OfficeDoor != null, $"{CasinoBusiness.Barricade?.name}, {CasinoBusiness.OfficeDoor?.name}");
        }

        private static IEnumerator Laundering(HarnessContext ctx, Business casino, StringBuilder sb)
        {
            yield return new WaitForSeconds(1.5f); // the barricade follows ownership once a second
            var f = CasinoBusiness.OfficeFloor;
            var doorX = (CasinoBusiness.DoorGap.x + CasinoBusiness.DoorGap.y) / 2f;
            var landing = new Vector3(doorX, f + 1.3f, CasinoBusiness.OfficeNorth + 2.5f); // straight through the doorway from the landing
            var target = new Vector3(doorX, f + 1.3f, CasinoBusiness.Office.yMax - 0.6f);
            var mask = ~LayerMask.GetMask("Invisible", "Tile", "Ignore Raycast");
            var blocked = Physics.Linecast(landing, target, out var hit, mask, QueryTriggerInteraction.Ignore);
            foreach (var c in Physics.OverlapBox(new Vector3(11.6f, f + 1.4f, 88.5f), new Vector3(3.2f, 1.3f, 3.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
            {
                var box = c.TryCast<BoxCollider>();
                sb.AppendLine($"office collider {c.GetIl2CppType().Name} '{c.name}' parent '{c.transform.parent?.name}' bounds {c.bounds.min}..{c.bounds.max} trigger {c.isTrigger} layer {LayerMask.LayerToName(c.gameObject.layer)}{(box != null ? $" box centre {box.center} size {box.size} scale {c.transform.lossyScale} rot {c.transform.eulerAngles}" : "")}");
            }
            ctx.Check("casino.office_open",casino.IsOwned && !CasinoBusiness.Barricade.activeSelf && !CasinoBusiness.OfficeDoor.activeSelf && !blocked,
                blocked ? $"blocked by {hit.collider.name} at {hit.point}" : "the stair landing sees into the office");

            var station = CasinoBusiness.EnsureStation(MapPlus.Core.Log);
            yield return new WaitForSeconds(1f);
            var stations = casino.BuildableItems.ToArray().Count(b => b != null && b.TryCast<LaunderingStation>() != null);
            var inOffice = station != null && CasinoBusiness.Office.Contains(new Vector2(station.transform.position.x, station.transform.position.z));
            ctx.Check("casino.station", station != null && stations == 1 && inOffice && station.Interface?.Business == casino,
                station == null ? "none" : $"{stations} station(s) at {station.transform.position} rot {station.transform.eulerAngles.y:0}, interface for {station.Interface?.Business?.PropertyName}");

            var zone = GameObject.Find(CasinoBusiness.RootPath)?.GetComponent<TimedAccessZone>();
            ctx.Check("casino.open_for_owner", zone != null && zone.GetIsOpen(), zone == null ? "no zone" : $"hours {zone.OpenTime}-{zone.CloseTime}, open {zone.GetIsOpen()}");

            var before = casino.LaunderingOperations.Count;
            var total = casino.currentLaunderTotal;
            if (ctx.Stage == 1)
            {
                // from across town first (as a check on how the game sends it), then standing at the station as a player would
                casino.StartLaunderingOperation(5000f, 0);
                yield return new WaitForSeconds(1.5f);
                sb.AppendLine($"laundering from afar: operations {before} -> {casino.LaunderingOperations.Count}");
                sb.AppendLine(NetInfo(casino));
                sb.AppendLine(NetInfo(PropertyKit.Find("laundromat")));
                sb.AppendLine(NetInfo(EstateProperty.Property));
                // other objects spawned at runtime, for comparison: the station (the game's prefab), a resident (S1API's)
                var clientSpawned = Il2CppFishNet.InstanceFinder.ClientManager?.Objects?.Spawned;
                foreach (var (what, n) in new[]
                         {
                             ("station", station?.GetComponent<NetworkObject>()),
                             ("rory", Object.FindObjectsOfType<Il2CppScheduleOne.NPCs.NPC>().FirstOrDefault(x => x.ID == "mapplus_rory_calloway")?.GetComponent<NetworkObject>()),
                             ("estate", EstateProperty.Property?.GetComponent<NetworkObject>()),
                             ("casino", casino.GetComponent<NetworkObject>()),
                         })
                    if (n != null)
                        sb.AppendLine($"net {what}: object {n.ObjectId} prefab {n.PrefabId}/{n.SpawnableCollectionId} client {n.IsClientInitialized} in client's spawned {clientSpawned?.ContainsKey(n.ObjectId)} nested {n.IsNested} global {n.IsGlobal} behaviours {n.NetworkBehaviours?.Length} scene '{n.gameObject.scene.name}' active {n.gameObject.activeInHierarchy}");
                if (casino.LaunderingOperations.Count == before)
                {
                    var at = station != null ? station.transform.position + station.transform.forward * 1.2f : casino.InteriorSpawnPoint.position;
                    PlayerSingleton<PlayerMovement>.Instance.Teleport(at + Vector3.up * 0.2f, true);
                    yield return new WaitForSeconds(3f);
                    sb.AppendLine($"after walking up: operations {casino.LaunderingOperations.Count}, total {casino.currentLaunderTotal}");
                    if (casino.LaunderingOperations.Count == before)
                    {
                        casino.StartLaunderingOperation(5000f, 0);
                        yield return new WaitForSeconds(1.5f);
                    }
                    yield return BayProbe.Shot(ctx, at + Vector3.up * 1.5f, station != null ? station.transform.position + Vector3.up * 0.8f : at, "casino_station");
                }
            }
            sb.AppendLine($"laundering: operations {before} -> {casino.LaunderingOperations.Count}, total {total} -> {casino.currentLaunderTotal}, limit {casino.appliedLaunderLimit}");
            ctx.Check("casino.launders", casino.LaunderingOperations.Count >= 1 && casino.currentLaunderTotal >= 5000f && Math.Abs(casino.currentLaunderTotal + casino.appliedLaunderLimit - CasinoBusiness.LaunderCapacity) < 1f,
                $"{casino.LaunderingOperations.Count} operation(s), {casino.currentLaunderTotal} of {CasinoBusiness.LaunderCapacity} in use, taking {(casino.LaunderingOperations.Count > 0 ? casino.LaunderingOperations[0].completionTime_Minutes : -1)} minutes");
        }

        // ------------------------------------------------------------------------------------------ Ray

        private static void Choices(HarnessContext ctx)
        {
            var conversation = Resources.FindObjectsOfTypeAll<Conversation>().FirstOrDefault(c => c.name == Realtor.ConversationName);
            bool Linked(string list, string confirm, string code)
            {
                var node = conversation?.GetDialogueNodeByLabel(list);
                var choice = node?.choices?.ToArray().FirstOrDefault(c => c.ChoiceLabel == code);
                var link = choice != null ? conversation.GetLink(choice.Guid) : null;
                return link != null && link.TargetNodeGuid == conversation.GetDialogueNodeByLabel(confirm)?.Guid;
            }
            ctx.Check("realtor.choices", Linked("PROPERTY_CHOICE", "CONFIRM", EstateProperty.Code) && Linked("BUSINESS_CHOICE", "CONFIRM_BUSINESS", CasinoBusiness.Code), conversation == null ? "no conversation" : "both on Ray's lists");
            ctx.Check("realtor.posters", Realtor.EstatePoster != null && Realtor.CasinoPoster != null && EstateProperty.Property.ListingPoster == Realtor.EstatePoster,
                $"{Realtor.EstatePoster?.position} {Realtor.CasinoPoster?.position}");
        }

        /// <summary>Buys both through Ray's own dialogue handler, the calls his conversation makes.</summary>
        private static IEnumerator Buy(HarnessContext ctx, Property estate, Business casino)
        {
            var ray = Object.FindObjectOfType<Il2CppScheduleOne.NPCs.CharacterClasses.Ray>(true);
            var agent = ray?.GetComponentInChildren<DialogueHandler_EstateAgent>(true);
            if (agent == null)
            {
                ctx.Check("realtor.agent", false, "no Ray");
                yield break;
            }
            var money = NetworkSingleton<MoneyManager>.Instance;
            ctx.Check("realtor.shows", agent.ShouldChoiceBeShown(EstateProperty.Code) && agent.ShouldChoiceBeShown(CasinoBusiness.Code));
            var choiceText = agent.ModifyChoiceText(EstateProperty.Code, "The Shore Drive Estate (<PRICE>)");
            ctx.Check("realtor.price_shown", choiceText.Contains("500,000") && agent.ModifyChoiceText(CasinoBusiness.Code, "The Casino (<PRICE>)").Contains("150,000"), choiceText);
            var balance = money.onlineBalance;
            if (balance < EstateProperty.Price + CasinoBusiness.Price)
            {
                var poor = agent.CheckChoice(EstateProperty.Code, out var reason);
                ctx.Check("realtor.needs_money", !poor || balance >= EstateProperty.Price, $"balance {balance}: {reason}");
                money.CreateOnlineTransaction("MapPlus self-test", EstateProperty.Price + CasinoBusiness.Price + 1000f - balance, 1f, string.Empty);
                yield return new WaitForSeconds(1f);
                balance = money.onlineBalance;
            }
            ctx.Check("realtor.can_buy", agent.CheckChoice(EstateProperty.Code, out var why) && agent.CheckChoice(CasinoBusiness.Code, out why), $"balance {balance} {why}");

            agent.ChoiceCallback(EstateProperty.Code);
            var confirm = agent.ModifyDialogueText("CONFIRM", "So you'd like to purchase <PROPERTY>?");
            agent.DialogueCallback("CONFIRM_BUY");
            yield return new WaitForSeconds(1.5f);
            ctx.Check("estate.bought", estate.IsOwned && Math.Abs(balance - money.onlineBalance - EstateProperty.Price) < 1f && !estate.ForSaleSign.activeSelf,
                $"'{confirm}' owned {estate.IsOwned}, paid {balance - money.onlineBalance}, sign {estate.ForSaleSign.activeSelf}, poster {Realtor.EstatePoster?.gameObject.activeSelf}, poi '{estate.PoI?.MainText}'");
            ctx.Check("estate.poster_taken_down", Realtor.EstatePoster != null && !Realtor.EstatePoster.gameObject.activeSelf);

            balance = money.onlineBalance;
            agent.ChoiceCallback(CasinoBusiness.Code);
            var confirmBusiness = agent.ModifyDialogueText("CONFIRM_BUSINESS", "So you'd like to purchase <BUSINESS>?");
            agent.DialogueCallback("CONFIRM_BUY_BUSINESS");
            yield return new WaitForSeconds(1.5f);
            ctx.Check("casino.bought", casino.IsOwned && Math.Abs(balance - money.onlineBalance - CasinoBusiness.Price) < 1f,
                $"'{confirmBusiness}' owned {casino.IsOwned}, paid {balance - money.onlineBalance}, poster {Realtor.CasinoPoster?.gameObject.activeSelf}");
        }

        // ------------------------------------------------------------------------------------------ helpers

        /// <summary>How the network sees a property: initialized where, global, its observers and whether the local player is one.</summary>
        private static string NetInfo(Property p)
        {
            if (p == null)
                return "net: none";
            var n = p.GetComponent<NetworkObject>();
            var local = Il2CppFishNet.InstanceFinder.ClientManager?.Connection;
            var conditions = n.NetworkObserver?.ObserverConditionsInternal;
            var names = conditions == null ? "-" : string.Join(",", conditions.ToArray().Select(c => c == null ? "null" : c.GetIl2CppType().Name));
            return $"net {p.PropertyCode}: server {n.IsServerInitialized} client {n.IsClientInitialized} global {n.IsGlobal} networked {n.IsNetworked} observers {n.Observers?.Count} local observer {(local != null && n.Observers != null && n.Observers.Contains(local))} override {n.NetworkObserver?.OverrideType} conditions [{names}] prefab {n.PrefabId} scene {n.SceneId}";
        }

        private static int AgentType(string name)
        {
            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var s = NavMesh.GetSettingsByIndex(i);
                if (NavMesh.GetSettingsNameFromID(s.agentTypeID) == name)
                    return s.agentTypeID;
            }
            return 0;
        }

        private static bool Path(Vector3 a, Vector3 b, int agent, NavMeshPath path, StringBuilder sb, string what)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(a, out var ha, 2f, filter) || !NavMesh.SamplePosition(b, out var hb, 1.5f, filter))
            {
                sb.AppendLine($"path {what} {a} -> {b}: an end is off the navmesh");
                return false;
            }
            NavMesh.CalculatePath(ha.position, hb.position, filter, path);
            sb.AppendLine($"path {what} {ha.position} -> {hb.position}: {path.status}");
            return path.status == NavMeshPathStatus.PathComplete;
        }
    }
}
