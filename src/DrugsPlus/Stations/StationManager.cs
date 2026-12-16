using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Interaction;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using MelonLoader;
using S1API.Building;
using S1API.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Gives placed stations their behaviour, the way the game's own stations work: an interaction prompt; using it
    /// moves the camera to the station (Anchor_Camera), frees the cursor and opens the station's game-style screen with
    /// the hotbar. BEGIN starts the station's task (the in-world interactions, run by its controller). Esc ends a
    /// task, or leaves.
    /// Station contents live in DrugsPlusStationSave, keyed by the station's GUID, and show on the station's bench.
    /// </summary>
    internal static class StationManager
    {
        private const string UiElementName = "DrugsPlusStation";

        internal sealed class Runtime
        {
            public string Guid;
            public StationKind Kind;
            public GameObject Root;
            public Transform CameraAnchor; // the task view (Anchor_Camera): over the bench
            public Transform ScreenAnchor; // the station screen's view, like the game's stations
            public InteractionPrompt Prompt;
            public string Shown; // the contents last drawn on the bench
            public StationState State => DrugsPlusStationSave.Get(Guid, Kind);
        }

        private static readonly Dictionary<string, Runtime> Runtimes = new();
        private static Runtime _active;
        private static IStationController _controller;
        private static float _promptTimer;

        public static IReadOnlyDictionary<string, Runtime> Placed => Runtimes;
        public static Runtime Active => _active;
        public static IStationController Controller => _controller;

        public static void Initialize()
        {
            BuildEvents.OnBuildableItemInitialized += OnBuildableInitialized;
        }

        /// <summary>Leaving the Main scene: forget every placed station.</summary>
        public static void Reset()
        {
            Exit();
            Runtimes.Clear();
        }

        private static void OnBuildableInitialized(BuildEventArgs args)
        {
            var kind = StationDefinitions.KindOf(args.ItemId);
            if (kind == null || args.GameObject == null)
                return;
            Register(args.GameObject, kind.Value);
        }

        /// <summary>Attaches behaviour to a placed station (idempotent).</summary>
        public static Runtime Register(GameObject root, StationKind kind)
        {
            var buildable = root.GetComponent<BuildableItem>();
            var guid = buildable != null ? buildable.GUID.ToString() : null;
            if (string.IsNullOrEmpty(guid))
                return null;
            if (Runtimes.TryGetValue(guid, out var existing) && existing.Root != null)
                return existing;

            var runtime = new Runtime
            {
                Guid = guid,
                Kind = kind,
                Root = root,
                CameraAnchor = StationModels.Find(root.transform, "Anchor_Camera"),
            };
            runtime.ScreenAnchor = CreateScreenView(runtime);
            try
            {
                runtime.Prompt = CreatePrompt(runtime);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Could not create the interaction prompt for {kind}: {e.Message}");
            }

            Runtimes[guid] = runtime;
            RefreshVisuals(runtime); // whatever was left on the bench
            return runtime;
        }

        private static IStationController CreateController(StationKind kind) => kind switch
        {
            StationKind.CuringTable => new CuttingTableController(),
            StationKind.Refinery => new RefineryController(),
            _ => new PillPressController(),
        };

        private static string Contents(Runtime runtime)
        {
            var s = runtime.State;
            return $"{s.Stage}|{s.Progress}|" + string.Join(";", (s.Slots ?? new List<SlotState>()).Select(x => x == null ? "" : $"{x.Id}:{x.Quantity}"));
        }

        private static void RefreshVisuals(Runtime runtime)
        {
            runtime.Shown = Contents(runtime);
            try
            {
                switch (runtime.Kind)
                {
                    case StationKind.CuringTable: CuttingTableVisuals.Refresh(runtime, false); break;
                    case StationKind.Refinery: RefineryVisuals.Refresh(runtime, false); break;
                    default: PillPressVisuals.Refresh(runtime, false); break;
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"Could not show the {StationDefinitions.NameOf(runtime.Kind)}'s contents: {e.Message}");
            }
        }

        // ---------------------------------------------------------------- per frame

        public static void Update()
        {
            if (Runtimes.Count == 0)
                return;

            // Forget stations that were picked up or unloaded.
            foreach (var guid in Runtimes.Where(r => r.Value.Root == null).Select(r => r.Key).ToList())
            {
                if (_active?.Guid == guid)
                    Exit();
                Runtimes.Remove(guid);
            }

            _promptTimer -= Time.unscaledDeltaTime;
            if (_promptTimer <= 0f)
            {
                _promptTimer = 0.5f;
                foreach (var runtime in Runtimes.Values)
                {
                    if (runtime != _active)
                    {
                        TickState(runtime);
                        // Saved contents arrive after the station spawns when a save loads: redraw when they change.
                        if (Contents(runtime) != runtime.Shown)
                            RefreshVisuals(runtime);
                    }
                    runtime.Prompt?.SetMessage(PromptText(runtime));
                }
            }

            if (_active == null)
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                // As at the game's stations: Esc during a task goes back to the station's screen; on the screen it leaves.
                if (_controller != null && _controller.InTask)
                    _controller.CancelTask();
                else
                {
                    Exit();
                    return;
                }
            }
            _controller?.Tick();
        }

        // ---------------------------------------------------------------- session

        public static void Enter(Runtime runtime)
        {
            if (_active != null || runtime?.Root == null)
                return;

            _active = runtime;
            _controller = CreateController(runtime.Kind);
            EnterStationView(runtime);
            InventoryOps.DeliverPending(runtime.State);
            try
            {
                _controller.Open(runtime);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Could not open the {StationDefinitions.NameOf(runtime.Kind)}: {e}");
                Exit();
            }
        }

        public static void Exit()
        {
            if (_active == null)
                return;
            try
            {
                _controller?.Close();
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Closing the station failed: {e.Message}");
            }
            _controller = null;
            ExitStationView();
            _active = null;
        }

        /// <summary>
        /// Where the camera sits while the station's screen is open: like the game's stations (measured: 1.4-1.6 m up,
        /// about 0.85 m in front, looking down only 14-20 degrees), so the screen sits over the station the same way.
        /// BEGIN moves to the task view (Anchor_Camera, steeper, over the bench).
        /// </summary>
        private static Transform CreateScreenView(Runtime runtime)
        {
            var task = runtime.CameraAnchor;
            if (task == null || task.parent == null)
                return null;
            var (position, pitch) = runtime.Kind switch
            {
                StationKind.CuringTable => (new Vector3(0f, 1.48f, 0.85f), 17f),
                StationKind.Refinery => (new Vector3(0.02f, 1.52f, 1.1f), 17f),
                _ => (new Vector3(0f, 1.55f, 0.9f), 15f),
            };
            var view = new GameObject("DP_ScreenView").transform;
            view.SetParent(task.parent, false);
            view.localPosition = position;
            var a = pitch * Mathf.Deg2Rad;
            view.localRotation = Quaternion.LookRotation(new Vector3(0f, -Mathf.Sin(a), -Mathf.Cos(a)), Vector3.up);
            return view;
        }

        /// <summary>The station's task started (true) or ended (false): the camera moves between the two views.</summary>
        public static void SetTaskView(bool task)
        {
            var anchor = _active == null ? null : task ? _active.CameraAnchor : _active.ScreenAnchor ?? _active.CameraAnchor;
            if (anchor != null && PlayerCamera.Instance != null)
                PlayerCamera.Instance.OverrideTransform(anchor.position, anchor.rotation, 0.3f, false);
        }

        private static void EnterStationView(Runtime runtime)
        {
            var camera = PlayerCamera.Instance;
            if (camera != null)
            {
                var view = runtime.ScreenAnchor ?? runtime.CameraAnchor;
                if (view != null)
                    camera.OverrideTransform(view.position, view.rotation, 0.3f, false);
                camera.SetCanLook(false);
                camera.FreeMouse(true);
                camera.AddActiveUIElement(UiElementName);
            }
            if (PlayerMovement.Instance != null)
                PlayerMovement.Instance.CanMove = false;
            HUD.Instance?.SetCrosshairVisible(false);

            // As at the game's stations: the hotbar shows so items can be dragged in and out; nothing is held meanwhile.
            var inventory = PlayerInventory.Instance;
            if (inventory != null)
            {
                inventory.SetInventoryEnabled(true);
                inventory.SetEquippingEnabled(false);
            }
        }

        private static void ExitStationView()
        {
            var camera = PlayerCamera.Instance;
            if (camera != null)
            {
                camera.RemoveActiveUIElement(UiElementName);
                camera.StopTransformOverride(0.3f, true, true);
                camera.LockMouse(true);
            }
            if (PlayerMovement.Instance != null)
                PlayerMovement.Instance.CanMove = true;
            HUD.Instance?.SetCrosshairVisible(true);
            var inventory = PlayerInventory.Instance;
            if (inventory != null)
            {
                inventory.SetInventoryEnabled(true);
                inventory.SetEquippingEnabled(true);
            }
        }

        // ---------------------------------------------------------------- stations nobody is using

        /// <summary>The Refinery keeps cooking while nobody is at it: finish batches and show the powder.</summary>
        internal static void TickState(Runtime runtime)
        {
            if (runtime.Kind != StationKind.Refinery || runtime.Root == null)
                return;
            if (RefineryLogic.Tick(runtime.State))
            {
                StationSounds.Play(StationSound.Ding, runtime.Root.transform.position);
                RefineryVisuals.Refresh(runtime, false);
            }
            else if (runtime.State.Stage == RefineryStage.Cooking)
                RefineryVisuals.Animate(runtime, runtime.State, null); // flame and timer
        }

        private static string PromptText(Runtime runtime)
        {
            var state = runtime.State;
            var name = StationDefinitions.NameOf(runtime.Kind);
            if (runtime.Kind == StationKind.Refinery && state.Stage == RefineryStage.Cooking)
                return $"{name} ({GameClock.FormatRemaining(state.FinishAt)})";
            return $"Use {name}";
        }

        private static InteractionPrompt CreatePrompt(Runtime runtime)
        {
            // A dedicated collider child on a layer the game's interaction raycast searches.
            var target = new GameObject("DP_Interact");
            target.transform.SetParent(runtime.Root.transform, false);
            target.layer = InteractableLayer(runtime.Root.layer);
            var box = target.AddComponent<BoxCollider>();
            FitToRenderers(box, runtime.Root.transform);

            return InteractionPrompt.CreateBuilder(target)
                .WithMessage($"Use {StationDefinitions.NameOf(runtime.Kind)}")
                .WithDisplayLocation(box)
                .WithRange(3f)
                .WithPriority(5)
                .OnInteractionStarted(() => Enter(runtime))
                .Build();
        }

        private static int InteractableLayer(int preferred)
        {
            var mask = InteractionManager.Instance != null ? InteractionManager.Instance.Interaction_SearchMask.value : ~0;
            if ((mask & (1 << preferred)) != 0)
                return preferred;
            for (var layer = 0; layer < 32; layer++)
            {
                if ((mask & (1 << layer)) != 0)
                    return layer;
            }
            return preferred;
        }

        /// <summary>Sizes a box collider (in the root's local space) to cover every renderer under it.</summary>
        private static void FitToRenderers(BoxCollider box, Transform root)
        {
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            var any = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                var b = renderer.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    var local = root.InverseTransformPoint(corner);
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                }
                any = true;
            }

            if (!any)
            {
                box.center = new Vector3(0f, 0.5f, 0f);
                box.size = Vector3.one;
                return;
            }
            box.center = (min + max) / 2f;
            box.size = max - min;
        }

        /// <summary>Stations with contents can't be picked up (the contents would be lost).</summary>
        [HarmonyPatch(typeof(BuildableItem), nameof(BuildableItem.CanBeDestroyed))]
        private static class KeepStationsWithContents
        {
            private static void Postfix(BuildableItem __instance, ref string reason, ref bool __result)
            {
                if (!__result || __instance == null)
                    return;
                var guid = __instance.GUID.ToString();
                if (DrugsPlusStationSave.Stations.TryGetValue(guid, out var state) && state != null && !state.IsEmpty)
                {
                    __result = false;
                    reason = "Empty the station first";
                }
            }
        }
    }
}
