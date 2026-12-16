using System;
using System.Collections;
using System.Collections.Generic;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Cutting Table. Pods go in the left tray (input slot); the tool in the middle switches by itself: the lancing tool
    /// for Fresh Green Pods, the flat scraper for Dried Pods. Click a pod and the tool works it:
    /// - lancing scores it and moves it to the right tray (output) as Scored Pods (hang those on a Drying Rack);
    /// - scraping takes the dark gum off; the husk is thrown away and the gum lump on the right tray grows. Every
    ///   CuredPodsPerGum pods (4) finish one Raw Opium Gum in the output.
    /// </summary>
    internal sealed class CuttingTableController : IStationController
    {
        public const int Input = 0;
        public const int Output = 1;
        private const int PodLayer = 2; // "Ignore Raycast": the pods' click colliders never get in the game's way

        private StationManager.Runtime _runtime;
        private StationSlots _slots;
        private NativeStationUI _ui;
        private Transform _lance, _scraper, _ready;
        private Pose _lanceRest, _scraperRest;
        private Transform _hovered;
        private bool _busy;

        public StationSlots Slots => _slots;
        public bool Busy => _busy;

        public static string[][] Accepted => new[] { new[] { Ids.FreshPods, Ids.CuredPods }, null };

        public void Open(StationManager.Runtime runtime)
        {
            _runtime = runtime;
            CuttingTableVisuals.ConvertOldState(runtime.State);
            _slots = new StationSlots(runtime.State, Accepted);
            _ui = new NativeStationUI("Cutting Table", new[] { ("Input", -100f), ("Output", 100f) }, false, 250f);
            _ui.Show(_slots.Slots);

            var root = runtime.Root.transform;
            _lance = StationModels.Find(root, "Tool_Lance");
            _scraper = StationModels.Find(root, "Tool_Scraper");
            _ready = StationModels.Find(root, "Anchor_ToolReady");
            if (_lance != null) _lanceRest = new Pose(_lance.localPosition, _lance.localRotation);
            if (_scraper != null) _scraperRest = new Pose(_scraper.localPosition, _scraper.localRotation);
            CuttingTableVisuals.Refresh(runtime, true);
        }

        public void Close()
        {
            _slots?.Save();
            _ui?.Hide();
            _ui?.Destroy();
            if (_lance != null) { _lance.localPosition = _lanceRest.position; _lance.localRotation = _lanceRest.rotation; }
            if (_scraper != null) { _scraper.localPosition = _scraperRest.position; _scraper.localRotation = _scraperRest.rotation; }
            SetCursor(CursorManager.ECursorType.Default);
            if (_runtime?.Root != null)
                CuttingTableVisuals.Refresh(_runtime, false);
        }

        public void Tick()
        {
            if (_slots.Save())
                CuttingTableVisuals.Refresh(_runtime, true);

            var inputId = _slots.Id(Input);
            var problem = Problem();
            _ui.SetInstructions(inputId switch
            {
                Ids.FreshPods => "Click a pod to lance it",
                Ids.CuredPods => $"Click a pod to scrape it ({_runtime.State.Progress}/{GumPods} toward a gum)",
                _ => _runtime.State.Progress > 0
                    ? $"Place Fresh or Dried Pods in the input slot ({_runtime.State.Progress}/{GumPods} toward a gum)"
                    : "Place Fresh or Dried Pods in the input slot",
            });
            _ui.SetError(problem);

            if (!_busy)
                PoseTools(inputId);
            Hover(problem == null && inputId != null && !_busy);
        }

        private static int GumPods => Math.Max(1, Config.CuredPodsPerGum.Value);

        /// <summary>Why the next pod can't be worked (shown as the screen's error), or null.</summary>
        public string Problem()
        {
            var inputId = _slots.Id(Input);
            if (inputId == null)
                return null;
            var quality = _slots.Quality(Input);
            var outputId = _slots.Id(Output);
            if (inputId == Ids.FreshPods)
            {
                if (outputId != null && outputId != Ids.ScoredPods)
                    return $"Take the {Name(outputId)} out of the output first";
                return _slots.CanAdd(Output, Ids.ScoredPods, quality) ? null : "The output is full";
            }

            if (outputId != null && outputId != Ids.RawOpiumGum)
                return $"Take the {Name(outputId)} out of the output first";
            if (_runtime.State.Progress + 1 < GumPods)
                return null;
            return _slots.CanAdd(Output, Ids.RawOpiumGum, LumpQuality(quality)) ? null : "The output is full";
        }

        private EQuality LumpQuality(EQuality pod) => (EQuality)Math.Min(_runtime.State.ProgressQuality, (int)pod);

        private static string Name(string id) => Registry.GetItem(id)?.Name ?? id;

        // ------------------------------------------------------------------------------------------ input

        private void Hover(bool allowed)
        {
            Transform hit = null;
            var mouse = Mouse.current;
            if (allowed && mouse != null && !_ui.PointerOverUI && Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var info, 4f, 1 << PodLayer, QueryTriggerInteraction.Collide) &&
                    info.collider != null && info.collider.transform.IsChildOf(_runtime.Root.transform) &&
                    info.collider.name.StartsWith(CuttingTableVisuals.InputPodPrefix))
                    hit = info.collider.transform.parent; // the pod holder (the collider is its child)
            }

            if (hit != _hovered)
            {
                if (_hovered != null)
                    CuttingTableVisuals.Highlight(_hovered, false);
                _hovered = hit;
                if (_hovered != null)
                    CuttingTableVisuals.Highlight(_hovered, true);
                SetCursor(_hovered != null ? CursorManager.ECursorType.Finger : CursorManager.ECursorType.Default);
            }

            if (_hovered != null && mouse != null && mouse.leftButton.wasPressedThisFrame)
                Work(_hovered);
        }

        /// <summary>Works the given input pod (or the first one) as if clicked. Returns false if it can't right now.</summary>
        public bool Work(Transform pod = null)
        {
            if (_busy || _slots.Id(Input) == null || Problem() != null)
                return false;
            pod ??= CuttingTableVisuals.FirstInputPod(_runtime);
            if (pod == null)
                return false;
            if (_hovered != null)
            {
                CuttingTableVisuals.Highlight(_hovered, false);
                _hovered = null;
            }
            SetCursor(CursorManager.ECursorType.Default);
            _busy = true;
            MelonCoroutines.Start(_slots.Id(Input) == Ids.FreshPods ? Lance(pod) : Scrape(pod));
            return true;
        }

        // ------------------------------------------------------------------------------------------ animations

        private IEnumerator Lance(Transform pod)
        {
            var quality = _slots.Quality(Input);
            pod.SetParent(CuttingTableVisuals.Space(_runtime), true); // keep it while the trays are rebuilt
            pod.name = "DP_WorkingPod";
            var axis = Vector3.ProjectOnPlane(pod.right, Vector3.up).normalized;
            var top = pod.position + Vector3.up * 0.03f;

            // Down to the pod, one smooth score along it (the pod gets its latex lines), back up.
            var tool = _lance;
            var work = Quaternion.LookRotation(-Vector3.up * 0.75f + axis * 0.25f, -axis) * Quaternion.Euler(0f, 180f, 0f);
            yield return MoveTool(tool, Pivot(tool, top - axis * 0.045f + Vector3.up * 0.05f, work), work, 0.18f);
            StationSounds.Play(StationSound.Snip, pod.position);
            yield return MoveTool(tool, Pivot(tool, top - axis * 0.045f, work), work, 0.08f);
            var swapped = false;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                PlaceTip(tool, top + axis * Mathf.Lerp(-0.045f, 0.045f, Smooth(t)) + Vector3.up * (0.004f * Mathf.Sin(t * Mathf.PI)), work);
                if (!swapped && t > 0.45f)
                {
                    CuttingTableVisuals.SetPodModel(pod, Ids.ScoredPods);
                    swapped = true;
                }
                yield return null;
            }
            if (!swapped)
                CuttingTableVisuals.SetPodModel(pod, Ids.ScoredPods);

            // The scored pod goes over to the output tray while the tool goes back to its ready spot.
            var slot = CuttingTableVisuals.OutputSpot(_runtime, Math.Min(_slots.Quantity(Output), CuttingTableVisuals.MaxShown - 1));
            MelonCoroutines.Start(MoveTool(tool, _ready.position, ReadyRotation(), 0.25f));
            yield return Arc(pod, slot.position, slot.rotation, 0.35f, 0.08f);

            _slots.Remove(Input);
            _slots.Add(Output, Ids.ScoredPods, quality);
            Object.Destroy(pod.gameObject);
            Finish();
        }

        private IEnumerator Scrape(Transform pod)
        {
            var quality = _slots.Quality(Input);
            pod.SetParent(_runtime.Root.transform, true);
            pod.name = "DP_WorkingPod";
            var axis = Vector3.ProjectOnPlane(pod.right, Vector3.up).normalized;
            var side = Vector3.Cross(Vector3.up, axis).normalized;
            var top = pod.position + Vector3.up * 0.032f;

            // Two firm passes with the flat scraper; the gum comes off on the second.
            var tool = _scraper;
            var work = Quaternion.LookRotation(-Vector3.up * 0.6f + axis * 0.4f, -axis) * Quaternion.Euler(0f, 180f, 0f);
            yield return MoveTool(tool, Pivot(tool, top - axis * 0.05f + Vector3.up * 0.05f, work), work, 0.18f);
            for (var pass = 0; pass < 2; pass++)
            {
                var offset = side * (pass == 0 ? 0.008f : -0.008f);
                yield return MoveTool(tool, Pivot(tool, top - axis * 0.05f + offset, work), work, 0.08f);
                StationSounds.Play(StationSound.Snip, pod.position);
                for (var t = 0f; t < 1f; t += Time.deltaTime / 0.26f)
                {
                    PlaceTip(tool, top + offset + axis * Mathf.Lerp(-0.05f, 0.05f, Smooth(t)), work);
                    yield return null;
                }
                if (pass == 1)
                    CuttingTableVisuals.SetPodModel(pod, "husk");
                yield return MoveTool(tool, Pivot(tool, top + axis * 0.05f + Vector3.up * 0.04f, work), work, 0.08f);
            }
            MelonCoroutines.Start(MoveTool(tool, _ready.position, ReadyRotation(), 0.25f));

            // The gum goes onto the lump; the husk is swept off the back of the table.
            var state = _runtime.State;
            state.ProgressQuality = (int)LumpQuality(quality);
            state.Progress++;
            _slots.Remove(Input);
            var finished = state.Progress >= GumPods;
            if (finished)
            {
                _slots.Add(Output, Ids.RawOpiumGum, (EQuality)state.ProgressQuality);
                state.Progress = 0;
                state.ProgressQuality = (int)EQuality.Heavenly;
                StationSounds.Play(StationSound.Ding, pod.position);
            }
            _slots.Save();
            CuttingTableVisuals.Refresh(_runtime, true);

            var space = CuttingTableVisuals.Space(_runtime);
            var back = space.TransformPoint(new Vector3(space.InverseTransformPoint(pod.position).x, GameParts.TableTop + 0.01f, -0.3f));
            yield return Arc(pod, back, pod.rotation, 0.3f, 0.03f);
            var start = pod.position;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                pod.position = start + Vector3.down * (0.45f * t * t);
                pod.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, t);
                yield return null;
            }
            Object.Destroy(pod.gameObject);
            Finish();
        }

        private void Finish()
        {
            _slots.Save();
            CuttingTableVisuals.Refresh(_runtime, true);
            _busy = false;
        }

        /// <summary>The tool the input needs waits, raised and angled, in front of the rest; the other lies on the rest.</summary>
        private void PoseTools(string inputId)
        {
            var lanceWanted = inputId == Ids.FreshPods;
            var scrapeWanted = inputId == Ids.CuredPods;
            Ease(_lance, lanceWanted ? Local(_ready.position + Vector3.left * 0.03f) : _lanceRest.position, lanceWanted ? Quaternion.Inverse(CuttingTableVisuals.Space(_runtime).rotation) * ReadyRotation() : _lanceRest.rotation);
            Ease(_scraper, scrapeWanted ? Local(_ready.position + Vector3.right * 0.03f) : _scraperRest.position, scrapeWanted ? Quaternion.Inverse(CuttingTableVisuals.Space(_runtime).rotation) * ReadyRotation() : _scraperRest.rotation);
        }

        private Quaternion ReadyRotation() => CuttingTableVisuals.Space(_runtime).rotation * Quaternion.Euler(-20f, 0f, 0f);

        private Vector3 Local(Vector3 world) => CuttingTableVisuals.Space(_runtime).InverseTransformPoint(world);

        private static void Ease(Transform t, Vector3 localPos, Quaternion localRot)
        {
            if (t == null)
                return;
            var k = 1f - Mathf.Exp(-Time.deltaTime * 10f);
            t.localPosition = Vector3.Lerp(t.localPosition, localPos, k);
            t.localRotation = Quaternion.Slerp(t.localRotation, localRot, k);
        }

        private static IEnumerator MoveTool(Transform tool, Vector3 position, Quaternion rotation, float seconds)
        {
            if (tool == null)
                yield break;
            var p0 = tool.position;
            var r0 = tool.rotation;
            for (var t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
            {
                tool.position = Vector3.Lerp(p0, position, Smooth(t));
                tool.rotation = Quaternion.Slerp(r0, rotation, Smooth(t));
                yield return null;
            }
            tool.position = position;
            tool.rotation = rotation;
        }

        /// <summary>Where the tool's pivot goes so its working end (blades / blade edge) is at <paramref name="tip"/>.
        /// Both tools lie with the working end along their local -z (lancing tool 6.7 cm, scraper 7.1 cm from the pivot).</summary>
        private Vector3 Pivot(Transform tool, Vector3 tip, Quaternion rotation)
        {
            var local = tool == _scraper ? new Vector3(0f, 0.001f, -0.071f) : new Vector3(0f, 0.009f, -0.067f);
            return tip - rotation * local;
        }

        private void PlaceTip(Transform tool, Vector3 tip, Quaternion rotation)
        {
            if (tool == null)
                return;
            tool.rotation = rotation;
            tool.position = Pivot(tool, tip, rotation);
        }

        private static IEnumerator Arc(Transform item, Vector3 to, Quaternion rotation, float seconds, float height)
        {
            var from = item.position;
            var r0 = item.rotation;
            for (var t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
            {
                var s = Smooth(t);
                item.position = Vector3.Lerp(from, to, s) + Vector3.up * (height * Mathf.Sin(s * Mathf.PI));
                item.rotation = Quaternion.Slerp(r0, rotation, s);
                yield return null;
            }
            item.position = to;
            item.rotation = rotation;
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        private static void SetCursor(CursorManager.ECursorType type) => CursorManager.Instance?.SetCursorAppearance(type);
    }

    /// <summary>What lies on a Cutting Table's trays, rebuilt from its saved slots (so it shows when nobody uses it).</summary>
    internal static class CuttingTableVisuals
    {
        public const int MaxShown = 8;
        public const string InputPodPrefix = "DP_InputPod_";
        private const string ContentsName = "DP_TrayContents";

        // 4 x 2 grid on a tray, relative to its anchor (pods lie along x).
        private static readonly Vector2[] Grid =
        {
            new(-0.15f, 0.07f), new(-0.05f, 0.07f), new(0.05f, 0.07f), new(0.15f, 0.07f),
            new(-0.15f, -0.07f), new(-0.05f, -0.07f), new(0.05f, -0.07f), new(0.15f, -0.07f),
        };

        private static readonly Vector2[] GumGrid = { new(-0.03f, 0.07f), new(0.1f, 0.07f), new(-0.03f, -0.08f), new(0.1f, -0.08f) };
        private static readonly Vector2 LumpSpot = new(-0.15f, 0f);

        /// <summary>Saves from before the Cutting Table: whatever was on the old curing table goes into the slots.</summary>
        public static void ConvertOldState(StationState s)
        {
            if (s.Stage == null || s.Stage == TableStage.Empty || s.Count <= 0)
                return;
            var (slot, id) = s.Stage switch
            {
                TableStage.NeedsLancing => (CuttingTableController.Input, Ids.FreshPods),
                TableStage.NeedsScraping => (CuttingTableController.Input, Ids.CuredPods),
                _ => (CuttingTableController.Output, Ids.ScoredPods), // curing: hand them back scored, for the rack
            };
            var target = s.Slot(slot);
            if (target.IsEmpty)
            {
                target.Id = id;
                target.Quantity = s.Count;
                target.Quality = s.Quality;
            }
            else
                s.Pending.Add(new PendingItem { Id = id, Count = s.Count, Quality = s.Quality });
            s.Stage = TableStage.Empty;
            s.Count = 0;
            s.FinishAt = 0;
        }

        public static void Refresh(StationManager.Runtime runtime, bool interactive)
        {
            if (runtime?.Root == null)
                return;
            var root = runtime.Root.transform;
            var space = Space(runtime);
            var old = space.Find(ContentsName);
            if (old != null)
            {
                old.name = ContentsName + "_old";
                Object.Destroy(old.gameObject);
            }
            var contents = new GameObject(ContentsName).transform;
            contents.SetParent(space, false);

            var state = runtime.State;
            ConvertOldState(state);
            var input = state.Slot(CuttingTableController.Input);
            var output = state.Slot(CuttingTableController.Output);
            var inTray = StationModels.Find(root, "Anchor_InTray");
            var outTray = StationModels.Find(root, "Anchor_OutTray");

            if (!input.IsEmpty && inTray != null)
            {
                for (var i = 0; i < Math.Min(input.Quantity, MaxShown); i++)
                {
                    var pod = Pod(contents, input.Id, Spot(inTray, Grid[i], i));
                    if (pod == null)
                        continue;
                    pod.name = InputPodPrefix + i;
                    if (interactive)
                        AddClickCollider(pod);
                }
            }

            if (!output.IsEmpty && outTray != null)
            {
                if (output.Id == Ids.RawOpiumGum)
                {
                    for (var i = 0; i < Math.Min(output.Quantity, GumGrid.Length); i++)
                        Model(contents, "DP_RawOpiumGum", Spot(outTray, GumGrid[i], i + 20));
                }
                else
                {
                    for (var i = 0; i < Math.Min(output.Quantity, MaxShown); i++)
                        Pod(contents, output.Id, Spot(outTray, Grid[i], i + 10));
                }
            }

            if (state.Progress > 0 && outTray != null)
            {
                var lump = Model(contents, "DP_GumLump", Spot(outTray, LumpSpot, 30));
                if (lump != null)
                    lump.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, state.Progress / (float)Math.Max(1, Config.CuredPodsPerGum.Value - 1));
            }
        }

        /// <summary>The station model's own space (where its anchors live). The buildable root can be offset from it.</summary>
        public static Transform Space(StationManager.Runtime runtime)
        {
            var root = runtime.Root.transform;
            var tray = StationModels.Find(root, "Anchor_InTray");
            return tray != null && tray.parent != null ? tray.parent : root;
        }

        public static Transform FirstInputPod(StationManager.Runtime runtime)
        {
            var contents = runtime?.Root != null ? Space(runtime).Find(ContentsName) : null;
            if (contents == null)
                return null;
            for (var i = 0; i < contents.childCount; i++)
            {
                var child = contents.GetChild(i);
                if (child.name.StartsWith(InputPodPrefix))
                    return child;
            }
            return null;
        }

        /// <summary>World pose of output tray spot <paramref name="index"/> (for the pod that is moving there).</summary>
        public static Pose OutputSpot(StationManager.Runtime runtime, int index)
        {
            var tray = StationModels.Find(runtime.Root.transform, "Anchor_OutTray");
            var local = Spot(tray, Grid[Mathf.Clamp(index, 0, Grid.Length - 1)], index + 10);
            return new Pose(tray.parent.TransformPoint(local.position), tray.parent.rotation * local.rotation);
        }

        public static void Highlight(Transform pod, bool on)
        {
            var model = pod.childCount > 0 ? pod.GetChild(0) : pod;
            model.localScale = Vector3.one * (on ? 1.15f : 1f);
            model.localPosition = on ? new Vector3(0f, 0.008f, 0f) : Vector3.zero;
        }

        /// <summary>Swaps a pod's look: an item ID (fresh, scored, dried) or "husk" (scraped clean).</summary>
        public static void SetPodModel(Transform pod, string kind)
        {
            for (var i = pod.childCount - 1; i >= 0; i--)
            {
                if (pod.GetChild(i).GetComponent<Collider>() == null)
                    Object.Destroy(pod.GetChild(i).gameObject);
            }
            var prefab = ModAssets.Prefab(PodModel(kind));
            if (prefab != null)
                Object.Instantiate(prefab, pod, false);
        }

        private static string PodModel(string kind) => kind switch
        {
            Ids.ScoredPods => "DP_Pod_Scored",
            Ids.CuredPods => "DP_Pod_Dried",
            "husk" => "DP_Pod_Husk",
            _ => "DP_Pod_Fresh",
        };

        /// <summary>A pod lying in a tray: a holder (pose, click collider) with the model as its child.</summary>
        private static Transform Pod(Transform parent, string id, Pose localPose)
        {
            var prefab = ModAssets.Prefab(PodModel(id));
            if (prefab == null)
                return null;
            var holder = new GameObject("DP_Pod").transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPose.position;
            holder.localRotation = localPose.rotation;
            Object.Instantiate(prefab, holder, false);
            return holder;
        }

        private static Transform Model(Transform parent, string prefabName, Pose localPose)
        {
            var prefab = ModAssets.Prefab(prefabName);
            if (prefab == null)
                return null;
            var model = Object.Instantiate(prefab, parent, false).transform;
            model.localPosition = localPose.position;
            model.localRotation = localPose.rotation;
            return model;
        }

        private static void AddClickCollider(Transform pod)
        {
            var click = new GameObject(pod.name + "_Click") { layer = 2 };
            click.transform.SetParent(pod, false);
            click.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            var box = click.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.1f, 0.06f, 0.07f);
            // The raycast reports the collider: name it like the pod so it is recognised.
            click.name = pod.name;
        }

        /// <summary>A tray spot (in the station root's space): grid offset, resting just above the tray floor, with a
        /// small turn that is the same every time for the same spot.</summary>
        private static Pose Spot(Transform tray, Vector2 offset, int seed)
        {
            var yaw = ((seed * 37) % 23 - 11) * 1.2f;
            var p = tray.localPosition + new Vector3(offset.x, 0.004f, offset.y);
            return new Pose(p, tray.localRotation * Quaternion.Euler(0f, yaw, 0f));
        }
    }

    /// <summary>What the station manager drives while a station is open.</summary>
    internal interface IStationController
    {
        void Open(StationManager.Runtime runtime);
        void Tick();
        void Close();
    }
}
