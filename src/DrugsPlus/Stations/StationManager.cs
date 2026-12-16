using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Interaction;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using S1API.Building;
using S1API.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Gives placed stations their behaviour: an interaction prompt, a station view (camera on Anchor_Camera,
    /// free cursor, no movement) with the StationScreen, and the minigames. Station contents live in
    /// DrugsPlusStationSave, keyed by the station's GUID, so they survive saving and reloading.
    /// </summary>
    internal static class StationManager
    {
        private const string UiElementName = "DrugsPlusStation";

        internal sealed class Runtime
        {
            public string Guid;
            public StationKind Kind;
            public GameObject Root;
            public Transform CameraAnchor;
            public InteractionPrompt Prompt;
            public StationState State => DrugsPlusStationSave.Get(Guid, Kind);
        }

        private static readonly Dictionary<string, Runtime> Runtimes = new();
        private static Runtime _active;
        private static StationScreen _screen;
        private static IMinigame _minigame;
        private static Action<float> _onMinigameDone;
        private static string _message = "";
        private static float _promptTimer;

        public static IReadOnlyDictionary<string, Runtime> Placed => Runtimes;
        public static Runtime Active => _active;
        public static IMinigame ActiveMinigame => _minigame;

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
            try
            {
                runtime.Prompt = CreatePrompt(runtime);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Could not create the interaction prompt for {kind}: {e.Message}");
            }

            Runtimes[guid] = runtime;
            return runtime;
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
                    TickState(runtime);
                    runtime.Prompt?.SetMessage(PromptText(runtime));
                }
            }

            if (_active != null)
                UpdateActive();
        }

        private static void UpdateActive()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var cancel = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame);

            if (_minigame != null)
            {
                if (cancel)
                {
                    CancelMinigame();
                    return;
                }

                if (mouse != null)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_screen.GameArea, mouse.position.ReadValue(), null, out var local);
                    var left = mouse.leftButton;
                    if (_minigame.Tick(local, left.isPressed, left.wasPressedThisFrame, left.wasReleasedThisFrame, Time.unscaledDeltaTime))
                        FinishMinigame();
                }
            }
            else if (cancel)
            {
                Exit();
                return;
            }

            RefreshScreen();
        }

        // ---------------------------------------------------------------- session

        public static void Enter(Runtime runtime)
        {
            if (_active != null || runtime?.Root == null)
                return;

            _active = runtime;
            _message = "";
            EnterStationView(runtime);
            _screen = new StationScreen(StationDefinitions.NameOf(runtime.Kind));
            if (!InventoryOps.DeliverPending(runtime.State))
                _message = "Your inventory is full; collect the rest later.";
            RefreshScreen();
        }

        public static void Exit()
        {
            if (_active == null)
                return;
            _minigame = null;
            _onMinigameDone = null;
            _screen?.Destroy();
            _screen = null;
            ExitStationView();
            _active = null;
        }

        private static void StartMinigame(IMinigame minigame, Action<float> onDone)
        {
            _minigame = minigame;
            _onMinigameDone = onDone;
            _screen.ShowMinigame(minigame);
        }

        /// <summary>Self-tests only: show a minigame on the open station screen without acting on its result.</summary>
        internal static void DebugStartMinigame(IMinigame minigame)
        {
            if (_screen != null)
                StartMinigame(minigame, _ => { });
        }

        private static void FinishMinigame()
        {
            var score = _minigame.Score;
            var done = _onMinigameDone;
            _minigame = null;
            _onMinigameDone = null;
            _screen.HideMinigame();
            done?.Invoke(score);
        }

        private static void CancelMinigame()
        {
            _minigame = null;
            _onMinigameDone = null;
            _screen.HideMinigame();
        }

        private static void EnterStationView(Runtime runtime)
        {
            var camera = PlayerCamera.Instance;
            if (camera != null)
            {
                if (runtime.CameraAnchor != null)
                    camera.OverrideTransform(runtime.CameraAnchor.position, runtime.CameraAnchor.rotation, 0.3f, false);
                camera.SetCanLook(false);
                camera.FreeMouse(true);
                camera.AddActiveUIElement(UiElementName);
            }
            if (PlayerMovement.Instance != null)
                PlayerMovement.Instance.CanMove = false;
            PlayerInventory.Instance?.SetInventoryEnabled(false);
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
            PlayerInventory.Instance?.SetInventoryEnabled(true);
        }

        // ---------------------------------------------------------------- screen contents

        private static void RefreshScreen()
        {
            if (_screen == null || _active == null)
                return;

            var state = _active.State;
            TickState(_active);
            var actions = new List<StationAction>();
            if (state.Pending.Count > 0)
            {
                var count = state.Pending.Sum(p => p.Count);
                actions.Add(new StationAction($"Collect {count} waiting item(s)", true, () =>
                    _message = InventoryOps.DeliverPending(state) ? "Collected." : "Still no room in your inventory."));
            }

            switch (_active.Kind)
            {
                case StationKind.CuringTable: CuringTableScreen(state, actions); break;
                case StationKind.Refinery: RefineryScreen(state, actions); break;
                default: PillPressScreen(state, actions); break;
            }

            if (_minigame == null)
                _screen.SetActions(actions);
            else
                _screen.SetActions(new List<StationAction>());
        }

        private static void CuringTableScreen(StationState state, List<StationAction> actions)
        {
            var guid = _active.Guid;
            _screen.SetStatus(CuringTableLogic.Status(state));
            var carried = $"You carry: {InventoryOps.Count(Ids.FreshPods)} fresh, {InventoryOps.Count(Ids.ScoredPods)} scored, " +
                          $"{InventoryOps.Count(Ids.CuredPods)} cured pods.";
            _screen.SetInfo($"{_message}\n\nLoad up to {Config.PodsPerBatch.Value} pods. Fresh pods are lanced, then cure for " +
                            $"{Config.CureMinHours.Value:0}-{Config.CureMaxHours.Value:0} in-game hours; cured pods are scraped into " +
                            $"Raw Opium Gum ({Config.CuredPodsPerGum.Value} pods per gum, more with a clean scrape).\n\n{carried}");

            switch (state.Stage)
            {
                case TableStage.Empty:
                    actions.Add(new StationAction("Load pods", CuringTableLogic.NextLoadable() != null, () =>
                        { _message = CuringTableLogic.Load(state, guid) ? "Pods loaded." : "You have no pods."; Click(); }));
                    break;
                case TableStage.NeedsLancing:
                    actions.Add(new StationAction("Lance pods", true, () =>
                        StartMinigame(new LanceMinigame(state.Count), score =>
                        {
                            CuringTableLogic.CompleteLancing(state, guid, score);
                            Click();
                            _message = "Pods scored. Leave them to cure.";
                        })));
                    actions.Add(new StationAction("Take pods back", true, () => { CuringTableLogic.TakeBack(state); _message = "Pods returned."; }));
                    break;
                case TableStage.Curing:
                    actions.Add(new StationAction("Take pods back (stops curing)", true, () => { CuringTableLogic.TakeBack(state); _message = "Scored pods returned."; }));
                    break;
                case TableStage.NeedsScraping:
                    actions.Add(new StationAction("Scrape gum", true, () =>
                        StartMinigame(new ScrapeMinigame(state.Count), precision =>
                        {
                            var gum = CuringTableLogic.CompleteScraping(state, precision);
                            Click();
                            _message = $"Scraped {gum} Raw Opium Gum (precision {precision:P0}).";
                        })));
                    actions.Add(new StationAction("Take pods back", true, () => { CuringTableLogic.TakeBack(state); _message = "Cured pods returned."; }));
                    break;
            }
        }

        private static void RefineryScreen(StationState state, List<StationAction> actions)
        {
            _screen.SetStatus(RefineryLogic.Status(state));
            var carried = $"You carry: {InventoryOps.Count(Ids.RawOpiumGum)} Raw Opium Gum, {InventoryOps.Count(Ids.Game.Acid)} Acid, " +
                          $"{InventoryOps.Count(Ids.Game.Gasoline)} Gasoline.";
            _screen.SetInfo($"{_message}\n\n{RefineryLogic.Requirements} Makes up to {Config.RefineryPowderPerBatch.Value} Base Powder " +
                            $"in {Config.RefineryCookMinutes.Value} in-game minutes; keeping the temperature steady gives the full batch.\n\n{carried}");

            switch (state.Stage)
            {
                case RefineryStage.Empty:
                    var missing = RefineryLogic.Missing();
                    actions.Add(new StationAction(missing ?? "Start refining", missing == null, () =>
                        StartMinigame(new TemperatureMinigame(), score =>
                        {
                            var started = RefineryLogic.Start(state, score);
                            if (started)
                                Click();
                            _message = started
                                ? $"Refining started (temperature control {score:P0})."
                                : "Ingredients went missing; nothing started.";
                        })));
                    break;
                case RefineryStage.Done:
                    actions.Add(new StationAction("Collect Base Powder", true, () => { _message = $"Collected {RefineryLogic.Collect(state)} Base Powder."; Click(); }));
                    break;
            }
        }

        private static void PillPressScreen(StationState state, List<StationAction> actions)
        {
            var available = PillPressLogic.PressesAvailable();
            _screen.SetStatus(available > 0 ? $"Ready - {available} press(es) possible" : "Needs Base Powder and Paracetamol");
            _screen.SetInfo($"{_message}\n\n{PillPressLogic.Requirements}\n\nYou carry: {InventoryOps.Count(Ids.BasePowder)} Base Powder, " +
                            $"{InventoryOps.Count(Ids.Game.Paracetamol)} Paracetamol.");
            actions.Add(new StationAction("Use the press", available > 0, () =>
                StartMinigame(new LeverMinigame(() => PillPressLogic.PressesAvailable() > 0, () =>
                {
                    var pills = PillPressLogic.Press(state);
                    StationSounds.Play(StationSound.Press, _active.Root.transform.position);
                    _message = $"Pressed {pills} Percocet.";
                }, () => (PressCosmetics.StampText(state), PressCosmetics.Dye(state).Color)), _ => { })));
            actions.Add(new StationAction($"Stamp die: {PressCosmetics.DieName(state)}", true, () => PressCosmetics.NextDie(state)));
            actions.Add(new StationAction($"Dye: {PressCosmetics.Dye(state).Name}", true, () => PressCosmetics.NextDye(state)));
        }

        // ---------------------------------------------------------------- prompts

        private static void TickState(Runtime runtime)
        {
            var state = runtime.State;
            var finished = runtime.Kind switch
            {
                StationKind.CuringTable => CuringTableLogic.Tick(state),
                StationKind.Refinery => RefineryLogic.Tick(state),
                _ => false,
            };
            if (finished && runtime.Root != null)
                StationSounds.Play(StationSound.Ding, runtime.Root.transform.position);
        }

        private static void Click() => StationSounds.Play(StationSound.Button, _active?.Root != null ? _active.Root.transform.position : Vector3.zero);

        private static string PromptText(Runtime runtime)
        {
            var state = runtime.State;
            var name = StationDefinitions.NameOf(runtime.Kind);
            if (state.Pending.Count > 0)
                return $"{name}: collect output";
            return runtime.Kind switch
            {
                StationKind.CuringTable => state.Stage switch
                {
                    TableStage.NeedsLancing => $"{name}: lance pods",
                    TableStage.Curing => $"{name}: curing ({GameClock.FormatRemaining(state.FinishAt)})",
                    TableStage.NeedsScraping => $"{name}: scrape gum",
                    _ => $"Use {name}",
                },
                StationKind.Refinery => state.Stage switch
                {
                    RefineryStage.Cooking => $"{name}: refining ({GameClock.FormatRemaining(state.FinishAt)})",
                    RefineryStage.Done => $"{name}: collect powder",
                    _ => $"Use {name}",
                },
                _ => $"Use {name}",
            };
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
