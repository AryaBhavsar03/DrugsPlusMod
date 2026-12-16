using System;
using System.Collections;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace DrugsPlus.Stations
{
    /// <summary>Refinery rules on its slots: Raw Opium Gum + Acid, fuelled by Gasoline, cooks into Base Powder.</summary>
    internal static class RefineryLogic
    {
        public const int Gum = 0, Acid = 1, Fuel = 2, Output = 3;

        public static string[][] Accepted => new[] { new[] { Ids.RawOpiumGum }, new[] { Ids.Game.Acid }, new[] { Ids.Game.Gasoline }, null };

        public static int GumPerBatch => Math.Max(1, Config.RefineryGumPerBatch.Value);

        /// <summary>Why a batch can't start (shown as the screen's error), or null.</summary>
        public static string Problem(StationSlots slots, StationState state)
        {
            if (state.Stage == RefineryStage.Cooking)
                return null;
            if (slots.Quantity(Gum) < GumPerBatch)
                return null; // not loaded yet: the instructions say what to load
            if (slots.Quantity(Acid) < 1 || slots.Quantity(Fuel) < 1)
                return null;
            var outputId = slots.Id(Output);
            if (outputId != null && outputId != Ids.BasePowder)
                return $"Take the {Registry.GetItem(outputId)?.Name} out of the output first";
            return slots.CanAdd(Output, Ids.BasePowder, slots.Quality(Gum), Config.RefineryPowderPerBatch.Value) ? null : "The output is full";
        }

        public static bool Loaded(StationSlots slots) =>
            slots.Quantity(Gum) >= GumPerBatch && slots.Quantity(Acid) >= 1 && slots.Quantity(Fuel) >= 1;

        /// <summary>Takes the inputs and starts cooking. <paramref name="score"/> (0-1) is how well the temperature was
        /// held: a perfect run gives the full batch, a poor one half.</summary>
        public static void Start(StationSlots slots, StationState s, float score)
        {
            s.Quality = (int)slots.Quality(Gum);
            slots.Remove(Gum, GumPerBatch);
            slots.Remove(Acid);
            slots.Remove(Fuel);
            s.Score = score;
            s.Count = Math.Max(1, (int)Math.Round(Config.RefineryPowderPerBatch.Value * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(score))));
            s.Stage = RefineryStage.Cooking;
            s.FinishAt = GameClock.Now + Config.RefineryCookMinutes.Value;
        }

        /// <summary>Finishes a batch whose time is up: the powder goes into the output slot (into <paramref name="slots"/>
        /// if the station is open, else straight into its saved state). Returns true when it finished.</summary>
        public static bool Tick(StationState s, StationSlots slots = null)
        {
            if (s.Stage != RefineryStage.Cooking || GameClock.Now < s.FinishAt)
                return false;
            var quality = (EQuality)s.Quality;
            if (slots != null && slots.CanAdd(Output, Ids.BasePowder, quality, s.Count))
                slots.Add(Output, Ids.BasePowder, quality, s.Count);
            else
            {
                var output = s.Slot(Output);
                if (output.IsEmpty)
                {
                    output.Id = Ids.BasePowder;
                    output.Quantity = s.Count;
                    output.Quality = (int)quality;
                }
                else if (output.Id == Ids.BasePowder && output.Quality == (int)quality)
                    output.Quantity += s.Count;
                else
                    s.Pending.Add(new PendingItem { Id = Ids.BasePowder, Count = s.Count, Quality = (int)quality });
            }
            s.Stage = RefineryStage.Empty;
            s.Count = 0;
            s.FinishAt = 0;
            return true;
        }
    }

    /// <summary>
    /// Refinery. Load the slots (4 Raw Opium Gum, Acid, Gasoline), press BEGIN, then on the bench: click the gum
    /// into the pot, click the acid to pour it, click the gasoline to fill the burner, and hold the burner knob to keep
    /// the gauge needle in the green for a few seconds. Then it cooks on its own (flame, timer on the box); the Base
    /// Powder lands in the output.
    /// </summary>
    internal sealed class RefineryController : IStationController
    {
        private enum Step { Idle, Gum, Acid, Fuel, Heat }

        private const float HeatSeconds = 6f;
        private const float BandLow = 0.55f, BandHigh = 0.78f;

        private StationManager.Runtime _runtime;
        private StationSlots _slots;
        private NativeStationUI _ui;
        private Step _step;
        private bool _busy;
        private float _temperature, _heatTime, _inBand;
        private bool _heating;
        private Transform _hovered;

        public StationSlots Slots => _slots;
        public bool Busy => _busy || _step != Step.Idle;

        public void Open(StationManager.Runtime runtime)
        {
            _runtime = runtime;
            _slots = new StationSlots(runtime.State, RefineryLogic.Accepted);
            _ui = new NativeStationUI("Refinery", new[] { ("Gum", -225f), ("Acid", -75f), ("Gasoline", 75f), ("Output", 225f) }, true, 240f);
            _ui.OnBegin(Begin);
            _ui.Show(_slots.Slots);
            RefineryVisuals.Refresh(runtime, true);
        }

        public void Close()
        {
            if (_step != Step.Idle)
                Cancel();
            _slots?.Save();
            _ui?.Hide();
            _ui?.Destroy();
            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
            if (_runtime?.Root != null)
                RefineryVisuals.Refresh(_runtime, false);
        }

        public void Tick()
        {
            var state = _runtime.State;
            if (RefineryLogic.Tick(state, _slots))
                StationSounds.Play(StationSound.Ding, _runtime.Root.transform.position);
            if (_slots.Save() && _step == Step.Idle && !_busy)
                RefineryVisuals.Refresh(_runtime, true);
            RefineryVisuals.Animate(_runtime, state, _step == Step.Heat ? _temperature : (float?)null);

            if (state.Stage == RefineryStage.Cooking)
            {
                var total = Math.Max(1, Config.RefineryCookMinutes.Value);
                var left = state.FinishAt - GameClock.Now;
                _ui.SetProgress(true, Icon(Ids.RawOpiumGum), Icon(Ids.BasePowder), 1f - left / (float)total);
                _ui.SetInstructions($"Refining {state.Count} Base Powder ({GameClock.FormatRemaining(state.FinishAt)} left)");
                _ui.SetError(null);
                _ui.SetBegin(false, false);
                return;
            }
            _ui.SetProgress(false);

            switch (_step)
            {
                case Step.Idle:
                    var problem = RefineryLogic.Problem(_slots, state);
                    var loaded = RefineryLogic.Loaded(_slots);
                    _ui.SetInstructions(loaded ? "Press BEGIN to start refining"
                        : $"Load {RefineryLogic.GumPerBatch} Raw Opium Gum, 1 Acid and 1 Gasoline");
                    _ui.SetError(problem);
                    _ui.SetBegin(true, loaded && problem == null && !_busy);
                    break;
                case Step.Gum:
                    _ui.SetInstructions("Click the gum to drop it in the pot");
                    _ui.SetBegin(false, false);
                    Pick(RefineryVisuals.GumPrefix, t => MelonCoroutines.Start(GumIntoPot()));
                    break;
                case Step.Acid:
                    PourStep(RefineryVisuals.AcidName, true, Step.Fuel, "Hold the acid to pour it into the pot");
                    break;
                case Step.Fuel:
                    PourStep(RefineryVisuals.FuelName, false, Step.Heat, "Hold the gasoline to fill the burner tank");
                    break;
                case Step.Heat:
                    Heat();
                    break;
            }
        }

        private static Sprite Icon(string id) => Registry.GetItem(id)?.Icon;

        private void Begin()
        {
            if (_step != Step.Idle || !RefineryLogic.Loaded(_slots) || RefineryLogic.Problem(_slots, _runtime.State) != null)
                return;
            StationSounds.Play(StationSound.Button, _runtime.Root.transform.position);
            foreach (var slot in _slots.Slots)
                slot.SetIsRemovalLocked(true);
            _step = Step.Gum;
        }

        private void Cancel()
        {
            if (_pour != null)
            {
                SetStream(_pour, false);
                _pour = null;
                _busy = false;
            }
            _debugHold = false;
            foreach (var slot in _slots.Slots)
                slot.SetIsRemovalLocked(false);
            _step = Step.Idle;
            _heating = false;
            RefineryVisuals.Refresh(_runtime, true);
        }

        // ------------------------------------------------------------------------------------------ steps

        private void Pick(string prefix, Action<Transform> onClick)
        {
            if (_busy)
                return;
            var hit = Raycast(prefix);
            if (hit != _hovered)
            {
                if (_hovered != null) _hovered.localScale = Vector3.one;
                _hovered = hit;
                if (_hovered != null) _hovered.localScale = Vector3.one * 1.08f;
                CursorManager.Instance?.SetCursorAppearance(_hovered != null ? CursorManager.ECursorType.Finger : CursorManager.ECursorType.Default);
            }
            if (_hovered != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                var target = _hovered;
                target.localScale = Vector3.one;
                _hovered = null;
                CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
                onClick(target);
            }
        }

        private Transform Raycast(string prefix)
        {
            var mouse = Mouse.current;
            if (mouse == null || Camera.main == null || _ui.PointerOverUI)
                return null;
            var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out var info, 4f, 1 << RefineryVisuals.ClickLayer, QueryTriggerInteraction.Collide) &&
                info.collider.transform.IsChildOf(_runtime.Root.transform) && info.collider.name.StartsWith(prefix))
                return info.collider.transform.parent;
            return null;
        }

        /// <summary>Self-tests: performs the current step as if the player clicked/held it perfectly.</summary>
        public bool DebugStep()
        {
            if (_busy)
                return false;
            switch (_step)
            {
                case Step.Gum: MelonCoroutines.Start(GumIntoPot()); return true;
                case Step.Acid:
                case Step.Fuel: _debugHold = true; return true; // held until the pour is done
                case Step.Heat: _debugPerfectHeat = true; return true;
                default: Begin(); return _step == Step.Gum;
            }
        }

        private bool _debugPerfectHeat;

        private IEnumerator GumIntoPot()
        {
            _busy = true;
            var lid = RefineryVisuals.Anchor(_runtime, "Pot_Lid");
            var pot = RefineryVisuals.Anchor(_runtime, "Anchor_PotCenter").position;
            yield return Turn(lid, Quaternion.Euler(-105f, 0f, 0f), 0.25f);
            foreach (var lump in RefineryVisuals.Props(_runtime, RefineryVisuals.GumPrefix))
            {
                MelonCoroutines.Start(Fly(lump, pot + Vector3.up * 0.02f, 0.35f, 0.18f, true));
                yield return new WaitForSeconds(0.12f);
            }
            yield return new WaitForSeconds(0.4f);
            _busy = false;
            _step = Step.Acid;
        }

        // ------------------------------------------------------------------------------------------ pouring

        /// <summary>
        /// A pour in progress, done like the game's own stations: the game's acid bottle or gas can (its station item:
        /// model, pour stream, pour sound, and the bottle's liquid level) is lifted beside the target and tips over while
        /// the mouse button is held; past <see cref="PourAngle"/> it streams into the pot (whose liquid rises) or the
        /// burner tank. Let go and it tips back. Once empty it goes back to its spot.
        /// </summary>
        private sealed class Pouring
        {
            public Transform Prop, Fill;
            public Step Next;
            public bool IntoPot, Done, Leaving, SoundOn;
            public Vector3 Home, Axis, SpoutOffset, ReadySpout, PourSpout, LeaveFrom;
            public Quaternion HomeRot, LeaveRot;
            public float Arrive, Leave, Tilt, MaxTilt, Poured, Needed;
            public ParticleSystem Stream;
            public Il2CppScheduleOne.Audio.AudioSourceController Sound;
            public Il2CppScheduleOne.StationFramework.LiquidContainer Bottle;
        }

        private const float PourAngle = 85f;
        private Pouring _pour;
        private bool _debugHold;

        /// <summary>Self-tests: how far the current pour is (0-1), or -1 if none.</summary>
        public float DebugPourProgress => _pour == null ? -1f : Mathf.Clamp01(_pour.Poured / _pour.Needed);

        /// <summary>Self-tests: whether the current pour's stream is running.</summary>
        public bool DebugStreaming => _pour?.Stream != null && _pour.Stream.isEmitting;

        private void PourStep(string propName, bool intoPot, Step next, string instructions)
        {
            if (_pour == null)
            {
                _ui.SetInstructions(instructions);
                if (_debugHold)
                    StartPour(RefineryVisuals.Prop(_runtime, propName), intoPot, next);
                else
                    Pick(propName, t => StartPour(t, intoPot, next));
                return;
            }
            UpdatePour();
        }

        private void StartPour(Transform prop, bool intoPot, Step next)
        {
            var target = RefineryVisuals.Anchor(_runtime, intoPot ? "Anchor_PotCenter" : "Anchor_FuelCap");
            if (prop == null || target == null)
            {
                FinishPour(next);
                return;
            }
            var model = prop.Find("Model");
            var pourPoint = model != null ? StationModels.Find(model, "PourPoint") : null;
            var home = prop.position;
            var toward = Vector3.ProjectOnPlane(target.position - home, Vector3.up);
            toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.ProjectOnPlane(prop.forward, Vector3.up).normalized;
            var module = model != null ? model.GetComponentInChildren<Il2CppScheduleOne.StationFramework.PourableModule>(true) : null;
            var p = new Pouring
            {
                Prop = prop,
                Next = next,
                IntoPot = intoPot,
                Home = home,
                HomeRot = prop.rotation,
                Axis = Vector3.Cross(Vector3.up, toward),
                SpoutOffset = (pourPoint != null ? pourPoint.position : prop.position + Vector3.up * 0.2f) - home,
                // Pot: rim 0.18 above the floor, radius 0.15. Tank cap: on top of the tank.
                ReadySpout = target.position + Vector3.up * (intoPot ? 0.33f : 0.2f) - toward * (intoPot ? 0.24f : 0.16f),
                PourSpout = target.position + Vector3.up * (intoPot ? 0.26f : 0.09f) - toward * (intoPot ? 0.04f : 0.01f),
                MaxTilt = intoPot ? 120f : 112f,
                Needed = intoPot ? 1.8f : 1.5f,
                Stream = model != null ? RefineryVisuals.Stream(model) : null,
                Sound = model != null ? model.GetComponentInChildren<Il2CppScheduleOne.Audio.AudioSourceController>(true) : null,
                Bottle = model != null ? model.GetComponentInChildren<Il2CppScheduleOne.StationFramework.LiquidContainer>(true) : null,
            };
            if (intoPot)
                p.Fill = RefineryVisuals.PotLiquid(_runtime, module != null ? module.LiquidColor : new Color(0.73f, 0.66f, 0.26f));
            _hovered = null;
            _pour = p;
            _busy = true;
        }

        private void UpdatePour()
        {
            var p = _pour;
            var dt = Time.deltaTime;
            var mouse = Mouse.current;
            var held = _debugHold || (mouse != null && mouse.leftButton.isPressed);

            if (p.Arrive < 1f)
            {
                // Lift it from its spot to beside the target, still upright.
                p.Arrive = Mathf.Min(1f, p.Arrive + dt / 0.35f);
                var s = Mathf.SmoothStep(0f, 1f, p.Arrive);
                p.Prop.position = Vector3.Lerp(p.Home, p.ReadySpout - p.SpoutOffset, s) + Vector3.up * (0.08f * Mathf.Sin(s * Mathf.PI));
                p.Prop.rotation = p.HomeRot;
            }
            else if (!p.Leaving)
            {
                // Tip while held (the spout swings over the target), back upright when let go or empty.
                var tipping = held && !p.Done;
                p.Tilt = Mathf.MoveTowards(p.Tilt, tipping ? p.MaxTilt : 0f, (tipping ? 150f : 220f) * dt);
                var k = Mathf.SmoothStep(0f, 1f, p.Tilt / p.MaxTilt);
                var rotation = Quaternion.AngleAxis(p.Tilt, p.Axis) * p.HomeRot;
                p.Prop.rotation = rotation;
                p.Prop.position = Vector3.Lerp(p.ReadySpout, p.PourSpout, k) - rotation * Quaternion.Inverse(p.HomeRot) * p.SpoutOffset;

                var pouring = !p.Done && p.Tilt >= PourAngle;
                SetStream(p, pouring);
                if (pouring)
                    p.Poured += dt;
                var f = Mathf.Clamp01(p.Poured / p.Needed);
                try
                {
                    p.Bottle?.SetLiquidLevel(1f - f, false);
                }
                catch
                {
                    p.Bottle = null;
                }
                if (p.Fill != null)
                    RefineryVisuals.SetPotLiquid(_runtime, p.Fill, f);
                if (f >= 1f)
                    p.Done = true;
                if (p.Done && p.Tilt <= 0f)
                {
                    p.Leaving = true;
                    p.LeaveFrom = p.Prop.position;
                    p.LeaveRot = p.Prop.rotation;
                }
                _ui.SetInstructions(p.Done ? "Done" : pouring ? $"Pouring... {f:P0}" : f > 0f ? $"Keep holding to pour ({f:P0})" : "Hold the mouse button to tip it");
            }
            else
            {
                // Empty: back to its spot.
                p.Leave = Mathf.Min(1f, p.Leave + dt / 0.35f);
                var s = Mathf.SmoothStep(0f, 1f, p.Leave);
                p.Prop.position = Vector3.Lerp(p.LeaveFrom, p.Home, s) + Vector3.up * (0.06f * Mathf.Sin(s * Mathf.PI));
                p.Prop.rotation = Quaternion.Slerp(p.LeaveRot, p.HomeRot, s);
                if (p.Leave >= 1f)
                    FinishPour(p.Next);
            }
            CursorManager.Instance?.SetCursorAppearance(held ? CursorManager.ECursorType.Grab : CursorManager.ECursorType.OpenHand);
        }

        private void FinishPour(Step next)
        {
            if (_pour != null)
                SetStream(_pour, false);
            _pour = null;
            _busy = false;
            _debugHold = false;
            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
            if (next == Step.Heat)
                MelonCoroutines.Start(Turn(RefineryVisuals.Anchor(_runtime, "Pot_Lid"), Quaternion.identity, 0.25f));
            _step = next;
        }

        private static void SetStream(Pouring p, bool on)
        {
            if (p.Stream != null)
            {
                if (on && !p.Stream.isEmitting)
                    p.Stream.Play(true);
                else if (!on && p.Stream.isEmitting)
                    p.Stream.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (p.Sound != null && on != p.SoundOn)
            {
                if (on)
                    p.Sound.Play();
                else
                    p.Sound.Stop();
                p.SoundOn = on;
            }
        }

        /// <summary>Hold the knob: the temperature climbs while held and falls when let go. Score = share of the
        /// heating time the needle spent in the green.</summary>
        private void Heat()
        {
            var mouse = Mouse.current;
            var onKnob = Raycast(RefineryVisuals.KnobName) != null;
            var holding = _debugPerfectHeat
                ? _temperature < (BandLow + BandHigh) / 2f
                : mouse != null && mouse.leftButton.isPressed && (onKnob || _heating);
            if (!_heating && holding)
                _heating = true;
            CursorManager.Instance?.SetCursorAppearance(holding ? CursorManager.ECursorType.Grab : onKnob ? CursorManager.ECursorType.OpenHand : CursorManager.ECursorType.Default);

            var dt = Time.deltaTime;
            _temperature = Mathf.Clamp01(_temperature + (holding ? 0.42f : -0.3f) * dt);
            if (_heating)
            {
                _heatTime += dt;
                if (_temperature >= BandLow && _temperature <= BandHigh)
                    _inBand += dt;
            }
            _ui.SetInstructions(_heating
                ? $"Keep the needle in the green ({Mathf.Max(0f, HeatSeconds - _heatTime):0.0}s)"
                : "Hold the burner knob to heat the pot; keep the needle in the green");

            if (_heatTime < HeatSeconds)
                return;
            var score = Mathf.Clamp01(_inBand / (HeatSeconds * 0.8f));
            foreach (var slot in _slots.Slots)
                slot.SetIsRemovalLocked(false);
            RefineryLogic.Start(_slots, _runtime.State, score);
            _slots.Save();
            _step = Step.Idle;
            _heating = false;
            _debugPerfectHeat = false;
            _temperature = _heatTime = _inBand = 0f;
            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
            StationSounds.Play(StationSound.Button, _runtime.Root.transform.position);
            RefineryVisuals.Refresh(_runtime, true);
            MelonLogger.Msg($"Refinery started: {_runtime.State.Count} Base Powder (temperature {score:P0}).");
        }

        // ------------------------------------------------------------------------------------------ motion

        private static IEnumerator Turn(Transform t, Quaternion localRotation, float seconds)
        {
            if (t == null)
                yield break;
            var from = t.localRotation;
            for (var k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                t.localRotation = Quaternion.Slerp(from, localRotation, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            t.localRotation = localRotation;
        }

        private static IEnumerator Rotate(Transform t, Quaternion rotation, float seconds)
        {
            var from = t.rotation;
            for (var k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                t.rotation = Quaternion.Slerp(from, rotation, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            t.rotation = rotation;
        }

        private static IEnumerator FlyTo(Transform t, Vector3 to, Quaternion rotation, float seconds)
        {
            var from = t.position;
            var r0 = t.rotation;
            for (var k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                var s = Mathf.SmoothStep(0f, 1f, k);
                t.position = Vector3.Lerp(from, to, s) + Vector3.up * (0.06f * Mathf.Sin(s * Mathf.PI));
                t.rotation = Quaternion.Slerp(r0, rotation, s);
                yield return null;
            }
            t.position = to;
            t.rotation = rotation;
        }

        private static IEnumerator Fly(Transform t, Vector3 to, float seconds, float height, bool vanish)
        {
            if (t == null)
                yield break;
            var from = t.position;
            for (var k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                var s = Mathf.SmoothStep(0f, 1f, k);
                t.position = Vector3.Lerp(from, to, s) + Vector3.up * (height * Mathf.Sin(s * Mathf.PI));
                if (vanish && s > 0.7f)
                    t.localScale = Vector3.one * Mathf.Lerp(1f, 0.3f, (s - 0.7f) / 0.3f);
                yield return null;
            }
            if (vanish)
                t.gameObject.SetActive(false);
        }
    }

    /// <summary>What the Refinery shows on its bench (rebuilt from its slots; visible when nobody uses it).</summary>
    internal static class RefineryVisuals
    {
        public const int ClickLayer = 2;
        public const string GumPrefix = "DP_Gum";
        public const string AcidName = "DP_Acid";
        public const string FuelName = "DP_Fuel";
        public const string KnobName = "DP_Knob";
        private const string ContentsName = "DP_BenchContents";

        private static readonly Vector2[] DishSpots = { new(-0.03f, 0.02f), new(0.03f, 0.025f), new(-0.015f, -0.03f), new(0.035f, -0.025f) };
        private static readonly Vector2[] TrayGrid = { new(-0.1f, 0.08f), new(0.05f, 0.08f), new(-0.1f, -0.08f), new(0.05f, -0.08f), new(0.18f, 0.08f), new(0.18f, -0.08f) };
        private static TMP_FontAsset _segmentFont;

        public static Transform Space(StationManager.Runtime runtime)
        {
            var a = StationModels.Find(runtime.Root.transform, "Anchor_PotCenter");
            return a != null && a.parent != null ? a.parent : runtime.Root.transform;
        }

        public static Transform Anchor(StationManager.Runtime runtime, string name) => StationModels.Find(runtime.Root.transform, name);

        public static Transform Prop(StationManager.Runtime runtime, string name)
        {
            var contents = Space(runtime).Find(ContentsName);
            return contents != null ? contents.Find(name) : null;
        }

        public static System.Collections.Generic.List<Transform> Props(StationManager.Runtime runtime, string prefix)
        {
            var list = new System.Collections.Generic.List<Transform>();
            var contents = Space(runtime).Find(ContentsName);
            if (contents == null)
                return list;
            for (var i = 0; i < contents.childCount; i++)
            {
                if (contents.GetChild(i).name.StartsWith(prefix))
                    list.Add(contents.GetChild(i));
            }
            return list;
        }

        public static void Refresh(StationManager.Runtime runtime, bool interactive)
        {
            if (runtime?.Root == null)
                return;
            var space = Space(runtime);
            var old = space.Find(ContentsName);
            if (old != null)
            {
                old.name = ContentsName + "_old";
                Object.Destroy(old.gameObject);
            }
            var contents = new GameObject(ContentsName).transform;
            contents.SetParent(space, false);
            var s = runtime.State;

            var dish = Anchor(runtime, "Anchor_GumDish");
            var gum = s.Slot(RefineryLogic.Gum);
            if (dish != null && !gum.IsEmpty)
            {
                for (var i = 0; i < Math.Min(gum.Quantity, DishSpots.Length); i++)
                {
                    var lump = Holder(contents, $"{GumPrefix}_{i}", dish.localPosition + new Vector3(DishSpots[i].x, 0.002f, DishSpots[i].y), i * 50f);
                    Prefab(lump, "DP_GumLump", 0.6f);
                    if (interactive)
                        Click(lump, $"{GumPrefix}_{i}", new Vector3(0.05f, 0.03f, 0.05f), new Vector3(0f, 0.012f, 0f));
                }
            }

            var acidSpot = Anchor(runtime, "Anchor_AcidSpot");
            if (acidSpot != null && !s.Slot(RefineryLogic.Acid).IsEmpty)
            {
                var acid = Holder(contents, AcidName, acidSpot.localPosition, 20f);
                StationProp(Ids.Game.Acid, acid);
                if (interactive)
                    Click(acid, AcidName, new Vector3(0.12f, 0.28f, 0.12f), new Vector3(0f, 0.12f, 0f));
            }

            var fuelSpot = Anchor(runtime, "Anchor_FuelSpot");
            if (fuelSpot != null && !s.Slot(RefineryLogic.Fuel).IsEmpty)
            {
                var fuel = Holder(contents, FuelName, fuelSpot.localPosition, -30f);
                StationProp(Ids.Game.Gasoline, fuel);
                if (interactive)
                    Click(fuel, FuelName, new Vector3(0.22f, 0.32f, 0.16f), new Vector3(0f, 0.14f, 0f));
            }

            var tray = Anchor(runtime, "Anchor_OutTray");
            var output = s.Slot(RefineryLogic.Output);
            if (tray != null && !output.IsEmpty)
            {
                var prefab = output.Id == Ids.BasePowder ? "DP_BasePowder" : null;
                for (var i = 0; prefab != null && i < Math.Min(output.Quantity, TrayGrid.Length); i++)
                {
                    var bag = Holder(contents, "DP_Powder_" + i, tray.localPosition + new Vector3(TrayGrid[i].x, 0.004f + 0.0f, TrayGrid[i].y), i * 17f - 20f);
                    Prefab(bag, prefab, 1f);
                }
            }

            var knob = Anchor(runtime, "Burner_Knob");
            if (knob != null && interactive && knob.Find(KnobName) == null)
                Click(knob, KnobName, new Vector3(0.07f, 0.07f, 0.06f), Vector3.zero);
            if (knob != null && !interactive)
            {
                var c = knob.Find(KnobName);
                if (c != null)
                    Object.Destroy(c.gameObject);
            }

            EnsureTimer(runtime);
            Animate(runtime, s, null);
        }

        /// <summary>Per frame while open (and on refresh): flame and timer while cooking, needle position.</summary>
        public static void Animate(StationManager.Runtime runtime, StationState s, float? temperature)
        {
            var cooking = s.Stage == RefineryStage.Cooking;
            var flame = Anchor(runtime, "Flame");
            if (flame != null)
            {
                flame.gameObject.SetActive(cooking || temperature > 0.02f);
                var k = 1f + 0.08f * Mathf.Sin(Time.time * 23f) + 0.05f * Mathf.Sin(Time.time * 37f);
                var heat = temperature ?? 1f;
                flame.localScale = new Vector3(1f, Mathf.Max(0.2f, heat) * k, 1f);
                Glow(flame);
            }
            var needle = Anchor(runtime, "Gauge_Needle");
            if (needle != null)
            {
                var t = temperature ?? (cooking ? 0.66f : 0f);
                needle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(110f, -110f, t));
            }
            var knob = Anchor(runtime, "Burner_Knob");
            if (knob != null)
                knob.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -150f, temperature ?? (cooking ? 0.6f : 0f)));
            var timer = Space(runtime).Find("DP_Timer")?.GetComponent<TextMeshPro>();
            if (timer != null)
            {
                var left = Math.Max(0L, s.FinishAt - GameClock.Now);
                timer.text = cooking ? $"{left / 60}:{left % 60:00}" : "--:--";
            }
        }

        private static void Glow(Transform flame)
        {
            foreach (var r in flame.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.material; // own instance
                if (m.IsKeywordEnabled("_EMISSION"))
                    continue;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.08f) * 3f);
            }
        }

        private static void EnsureTimer(StationManager.Runtime runtime)
        {
            var space = Space(runtime);
            if (space.Find("DP_Timer") != null)
                return;
            var anchor = Anchor(runtime, "Anchor_Timer");
            if (anchor == null)
                return;
            var go = new GameObject("DP_Timer");
            go.transform.SetParent(space, false);
            go.transform.localPosition = anchor.localPosition + new Vector3(0f, 0f, 0.0015f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // text faces the player (+z)
            var text = go.AddComponent<TextMeshPro>();
            _segmentFont ??= FindFont("sevegment");
            if (_segmentFont != null)
                text.font = _segmentFont;
            text.fontSize = 0.32f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.33f, 0.2f);
            text.rectTransform.sizeDelta = new Vector2(0.1f, 0.04f);
            text.text = "--:--";
        }

        private static TMP_FontAsset FindFont(string contains)
        {
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name.ToLowerInvariant().Contains(contains))
                    return font;
            }
            return null;
        }

        /// <summary>
        /// The game's own station item for <paramref name="itemId"/> (the acid bottle or gas can the chemistry station
        /// and cauldron use: model, pour stream, pour sound, the bottle's liquid) as a bench prop named "Model". Its
        /// dragging, physics, colliders and own pouring logic are off (the Refinery tips it); the stream and sound
        /// start stopped. Falls back to a plain copy of the item's model.
        /// </summary>
        private static void StationProp(string itemId, Transform holder)
        {
            var prefab = Registry.GetItem(itemId)?.TryCast<StorableItemDefinition>()?.StationItem;
            if (prefab == null)
            {
                GameParts.ItemModel(itemId, holder, "Model");
                return;
            }
            // Built under an inactive parent so nothing auto-plays before it is set up.
            var staging = new GameObject("DP_Staging");
            staging.SetActive(false);
            staging.transform.SetParent(holder, false);
            var copy = Object.Instantiate(prefab.gameObject, staging.transform, false);
            copy.name = "Model";
            foreach (var module in copy.GetComponentsInChildren<Il2CppScheduleOne.StationFramework.PourableModule>(true))
                module.enabled = false;
            foreach (var d in copy.GetComponentsInChildren<Il2CppScheduleOne.PlayerTasks.Draggable>(true))
                d.enabled = false;
            foreach (var c in copy.GetComponentsInChildren<Il2CppScheduleOne.PlayerTasks.DraggableConstraint>(true))
                c.enabled = false;
            foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }
            foreach (var c in copy.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
            foreach (var a in copy.GetComponentsInChildren<AudioSource>(true))
                a.playOnAwake = false;
            var pourable = copy.GetComponentInChildren<Il2CppScheduleOne.StationFramework.PourableModule>(true);
            foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>(true))
            {
                // (The game's Unity build strips playOnAwake and the emission shortcuts: only the modules' rateOverTime
                // and startColor are there. Anything auto-playing is stopped right after the copy goes live.)
                var emission = ps.emission;
                var rate = emission.rateOverTime;
                if (rate.m_ConstantMax < 1f && rate.m_Mode == ParticleSystemCurveMode.Constant)
                    emission.rateOverTime = new ParticleSystem.MinMaxCurve(60f);
                if (pourable != null)
                {
                    var main = ps.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(pourable.PourParticlesColor);
                }
            }
            copy.transform.SetParent(holder, false);
            Object.Destroy(staging);
            foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>(true))
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // A full bottle (the liquid's own setup runs on its first frame).
            var liquid = copy.GetComponentInChildren<Il2CppScheduleOne.StationFramework.LiquidContainer>(true);
            if (liquid != null)
                MelonCoroutines.Start(FillNextFrame(liquid));
        }

        private static IEnumerator FillNextFrame(Il2CppScheduleOne.StationFramework.LiquidContainer liquid)
        {
            yield return null;
            yield return null;
            try
            {
                if (liquid != null)
                    liquid.SetLiquidLevel(1f, false);
            }
            catch
            {
                // the bottle shows the level it was made with
            }
        }

        /// <summary>The pour stream of a station prop (its PourableModule's particles).</summary>
        public static ParticleSystem Stream(Transform model)
        {
            var pourable = model.GetComponentInChildren<Il2CppScheduleOne.StationFramework.PourableModule>(true);
            var particles = pourable?.PourParticles;
            if (particles != null && particles.Length > 0 && particles[0] != null)
                return particles[0];
            return model.GetComponentInChildren<ParticleSystem>(true);
        }

        /// <summary>The liquid surface in the pot (hidden until something is poured in).</summary>
        public static Transform PotLiquid(StationManager.Runtime runtime, Color colour)
        {
            var space = Space(runtime);
            var contents = space.Find(ContentsName) ?? space;
            var existing = contents.Find("DP_PotLiquid");
            if (existing != null)
                return existing;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "DP_PotLiquid";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(contents, false);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                var material = new Material(shader);
                material.SetColor("_BaseColor", colour);
                material.SetFloat("_Smoothness", 0.85f);
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>Raises the pot's liquid to <paramref name="fraction"/> of a pour (a few centimetres deep when done).</summary>
        public static void SetPotLiquid(StationManager.Runtime runtime, Transform liquid, float fraction)
        {
            var pot = Anchor(runtime, "Anchor_PotCenter");
            if (liquid == null || pot == null)
                return;
            liquid.gameObject.SetActive(fraction > 0.01f);
            var depth = Mathf.Lerp(0.004f, 0.07f, fraction);
            liquid.localPosition = pot.localPosition + Vector3.up * (-0.01f + depth / 2f); // the pot's floor is 1 cm below the anchor
            liquid.localScale = new Vector3(0.255f, depth / 2f, 0.255f);                  // the unit cylinder is 2 m tall
        }

        private static Transform Holder(Transform parent, string name, Vector3 localPosition, float yaw)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPosition;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return holder;
        }

        private static void Prefab(Transform holder, string prefabName, float scale)
        {
            var prefab = ModAssets.Prefab(prefabName);
            if (prefab == null)
                return;
            var model = Object.Instantiate(prefab, holder, false).transform;
            model.localScale = Vector3.one * scale;
        }

        private static void Click(Transform holder, string name, Vector3 size, Vector3 center)
        {
            var click = new GameObject(name) { layer = ClickLayer };
            click.transform.SetParent(holder, false);
            click.transform.localPosition = center;
            var box = click.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
        }
    }
}
