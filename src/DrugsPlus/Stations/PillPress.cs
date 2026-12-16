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
    /// <summary>Pill Press rules on its slots: each press turns 1 Base Powder + 1 Paracetamol into Percocet pills.</summary>
    internal static class PillPressLogic
    {
        public const int Powder = 0, Filler = 1, Output = 2;

        public static string[][] Accepted => new[] { new[] { Ids.BasePowder }, new[] { Ids.Game.Paracetamol }, null };

        public static int Pills => Math.Max(1, Config.PillsPerPowder.Value);

        public static bool Loaded(StationSlots slots) => slots.Quantity(Powder) >= 1 && slots.Quantity(Filler) >= 1;

        public static string Problem(StationSlots slots)
        {
            if (!Loaded(slots))
                return null;
            var outputId = slots.Id(Output);
            if (outputId != null && outputId != Ids.Percocet)
                return $"Take the {Registry.GetItem(outputId)?.Name} out of the output first";
            return slots.CanAdd(Output, Ids.Percocet, slots.Quality(Powder), Pills) ? null : "The output is full";
        }

        public static int Press(StationSlots slots)
        {
            if (!Loaded(slots) || Problem(slots) != null)
                return 0;
            var quality = slots.Quality(Powder);
            slots.Remove(Powder);
            slots.Remove(Filler);
            slots.Add(Output, Ids.Percocet, quality, Pills);
            Percocet.EnsureDiscovered();
            return Pills;
        }
    }

    /// <summary>
    /// Pill Press. Load Base Powder and Paracetamol (the hopper fills) and press BEGIN: the screen goes away and you
    /// drag the lever down. The ram comes down with it and at the bottom the press stamps a batch of white pills, which
    /// slide into the output tray. Keep pulling while there is powder and paracetamol; the screen comes back when they
    /// run out (or the output is full), or with Esc.
    /// </summary>
    internal sealed class PillPressController : IStationController
    {
        private const float PressAngle = 62f, MaxAngle = 70f, RamTravel = 0.085f;
        private static readonly Color PillWhite = new(0.95f, 0.95f, 0.92f);

        private StationManager.Runtime _runtime;
        private StationSlots _slots;
        private NativeStationUI _ui;
        private Transform _lever, _ram;
        private Quaternion _leverRest;
        private Vector3 _ramRest;
        private bool _dragging, _pressedThisPull, _busy, _endRequested;
        private float _angle, _dragStartY;
        private int _session; // bumped on close: a press in progress stops redrawing the bench

        public StationSlots Slots => _slots;
        public bool Busy => _busy || _dragging || _angle > 0.5f;
        public bool InTask => _ui != null && _ui.InTask;

        public void Open(StationManager.Runtime runtime)
        {
            _runtime = runtime;
            _slots = new StationSlots(runtime.State, PillPressLogic.Accepted);
            _ui = new NativeStationUI("Pill Press", new[] { ("Base Powder", -160f), ("Paracetamol", 0f), ("Output", 160f) }, true);
            _ui.OnBegin(() => Begin());
            _ui.Show(_slots.Slots);
            _lever = StationModels.Find(runtime.Root.transform, "Lever");
            _ram = StationModels.Find(runtime.Root.transform, "Ram");
            if (_lever != null) _leverRest = _lever.localRotation;
            if (_ram != null) _ramRest = _ram.localPosition;
            PillPressVisuals.Refresh(runtime, true);
        }

        public void Close()
        {
            _session++;
            _busy = false;
            _dragging = false;
            _slots?.Save();
            _ui?.Hide();
            _ui?.Destroy();
            _angle = 0f;
            Pose();
            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
            if (_runtime?.Root != null)
                PillPressVisuals.Refresh(_runtime, false);
        }

        public void Tick()
        {
            if (_slots.Save() && !_busy)
                PillPressVisuals.Refresh(_runtime, true);

            var problem = PillPressLogic.Problem(_slots);
            var ready = PillPressLogic.Loaded(_slots) && problem == null;
            if (InTask)
            {
                var idle = !_busy && !_dragging && _angle < 0.5f;
                if (idle && (_endRequested || !ready))
                    EndTask();
                else
                {
                    _ui.SetInstructions("Drag the lever down to press");
                    if (_endRequested)
                        SpringBack();
                    else
                        Lever(ready);
                    return;
                }
            }

            _ui.SetInstructions(ready ? "Press BEGIN to start pressing" : "Load Base Powder and Paracetamol");
            _ui.SetError(problem);
            _ui.SetBegin(true, ready && !_busy);
            SpringBack();
        }

        /// <summary>BEGIN: the screen goes away and the lever can be pulled. False if the press isn't loaded.</summary>
        public bool Begin()
        {
            if (InTask || _busy || !PillPressLogic.Loaded(_slots) || PillPressLogic.Problem(_slots) != null)
                return false;
            StationSounds.Play(StationSound.Button, _runtime.Root.transform.position);
            _endRequested = false;
            _ui.BeginTask("Drag the lever down to press");
            return true;
        }

        public void CancelTask()
        {
            if (!InTask)
                return;
            _dragging = false;
            if (_busy || _angle > 0.5f)
                _endRequested = true; // once the lever is back up
            else
                EndTask();
        }

        private void EndTask()
        {
            _endRequested = false;
            _dragging = false;
            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Default);
            _ui.EndTask();
        }

        private void SpringBack()
        {
            _angle = Mathf.MoveTowards(_angle, 0f, Time.deltaTime * 260f);
            Pose();
        }

        private void Lever(bool ready)
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            if (!_dragging)
            {
                var over = !_busy && OverLever();
                CursorManager.Instance?.SetCursorAppearance(over ? CursorManager.ECursorType.OpenHand : CursorManager.ECursorType.Default);
                if (over && mouse.leftButton.wasPressedThisFrame)
                {
                    _dragging = true;
                    _pressedThisPull = false;
                    _dragStartY = mouse.position.ReadValue().y;
                }
                else
                {
                    SpringBack();
                    return;
                }
            }

            CursorManager.Instance?.SetCursorAppearance(CursorManager.ECursorType.Grab);
            // Pull down: about a quarter of the screen height takes the lever all the way.
            var pulled = (_dragStartY - mouse.position.ReadValue().y) / (Screen.height * 0.25f);
            var limit = ready || _pressedThisPull ? MaxAngle : PressAngle * 0.5f; // unloaded: it only gives a little
            _angle = Mathf.Clamp(pulled * MaxAngle, 0f, limit);
            Pose();
            if (!_pressedThisPull && ready && _angle >= PressAngle)
            {
                _pressedThisPull = true;
                MelonCoroutines.Start(Stamp());
            }
            if (!mouse.leftButton.isPressed)
                _dragging = false;
        }

        /// <summary>Self-tests: one full pull of the lever.</summary>
        public IEnumerator DebugPull()
        {
            if (!PillPressLogic.Loaded(_slots) || PillPressLogic.Problem(_slots) != null)
                yield break;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                _angle = Mathf.Lerp(0f, MaxAngle, t);
                Pose();
                yield return null;
            }
            yield return Stamp();
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                _angle = Mathf.Lerp(MaxAngle, 0f, t);
                Pose();
                yield return null;
            }
        }

        private bool OverLever()
        {
            var mouse = Mouse.current;
            if (_lever == null || Camera.main == null || _ui.PointerOverUI)
                return false;
            var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            return Physics.Raycast(ray, out var info, 4f, 1 << PillPressVisuals.ClickLayer, QueryTriggerInteraction.Collide) &&
                   info.collider.name == PillPressVisuals.LeverName && info.collider.transform.IsChildOf(_runtime.Root.transform);
        }

        /// <summary>Lever down = turned about its local x (its arm points toward the player); the ram follows it.</summary>
        private void Pose()
        {
            if (_lever != null)
                _lever.localRotation = _leverRest * Quaternion.Euler(_angle, 0f, 0f);
            if (_ram != null)
                _ram.localPosition = _ramRest + Vector3.down * (RamTravel * Mathf.Clamp01(_angle / PressAngle));
        }

        private IEnumerator Stamp()
        {
            _busy = true;
            var session = _session;
            var pills = PillPressLogic.Press(_slots);
            StationSounds.Play(StationSound.Press, _runtime.Root.transform.position);
            _slots.Save();
            if (pills > 0)
            {
                var spawned = PillPressVisuals.SpawnPressedPills(_runtime, pills, PillWhite);
                yield return new WaitForSeconds(0.45f);
                yield return PillPressVisuals.SlideToTray(_runtime, spawned);
            }
            if (session != _session)
                yield break; // closed meanwhile: Close already redrew the bench
            PillPressVisuals.Refresh(_runtime, true);
            _busy = false;
        }
    }

    /// <summary>What the Pill Press shows on its bench (rebuilt from its slots; visible when nobody uses it).</summary>
    internal static class PillPressVisuals
    {
        public const int ClickLayer = 2;
        public const string LeverName = "DP_LeverGrip";
        private const string ContentsName = "DP_BenchContents";

        private static readonly Vector2[] PileSpots = { new(-0.06f, 0.05f), new(0.05f, 0.05f), new(-0.06f, -0.05f), new(0.05f, -0.05f), new(0f, 0f) };

        public static Transform Space(StationManager.Runtime runtime)
        {
            var a = StationModels.Find(runtime.Root.transform, "Anchor_Die");
            return a != null && a.parent != null ? a.parent : runtime.Root.transform;
        }

        private static Transform Anchor(StationManager.Runtime runtime, string name) => StationModels.Find(runtime.Root.transform, name);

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

            var powder = s.Slot(PillPressLogic.Powder);
            var filler = s.Slot(PillPressLogic.Filler);
            var powderSpot = Anchor(runtime, "Anchor_PowderSpot");
            if (powderSpot != null && !powder.IsEmpty)
                Model(contents, "DP_BasePowder", powderSpot.localPosition, 15f);
            var fillerSpot = Anchor(runtime, "Anchor_FillerSpot");
            if (fillerSpot != null && !filler.IsEmpty)
            {
                var box = new GameObject("DP_Filler").transform;
                box.SetParent(contents, false);
                box.localPosition = fillerSpot.localPosition;
                box.localRotation = Quaternion.Euler(0f, -12f, 0f);
                GameParts.ItemModel(Ids.Game.Paracetamol, box, "Model");
            }
            Anchor(runtime, "Hopper_Fill")?.gameObject.SetActive(!powder.IsEmpty && !filler.IsEmpty);

            var tray = Anchor(runtime, "Anchor_OutTray");
            var output = s.Slot(PillPressLogic.Output);
            if (tray != null && !output.IsEmpty && output.Id == Ids.Percocet)
            {
                var piles = Math.Min(PileSpots.Length, (output.Quantity + PillPressLogic.Pills - 1) / PillPressLogic.Pills);
                for (var i = 0; i < piles; i++)
                    Model(contents, "DP_PercPillPile", tray.localPosition + new Vector3(PileSpots[i].x, 0.004f, PileSpots[i].y), i * 40f, 1.6f);
            }

            var lever = Anchor(runtime, "Lever");
            if (lever != null)
            {
                var grip = lever.Find(LeverName);
                if (interactive && grip == null)
                {
                    var click = new GameObject(LeverName) { layer = ClickLayer };
                    click.transform.SetParent(lever, false);
                    // the grip ball, 30 cm along the arm (25 degrees up, toward the player)
                    click.transform.localPosition = new Vector3(-0.02f, 0.3f * Mathf.Sin(25f * Mathf.Deg2Rad), 0.3f * Mathf.Cos(25f * Mathf.Deg2Rad));
                    var box = click.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(0.09f, 0.09f, 0.12f);
                }
                else if (!interactive && grip != null)
                    Object.Destroy(grip.gameObject);
            }
        }

        /// <summary>Freshly pressed pills on the die.</summary>
        public static List<Transform> SpawnPressedPills(StationManager.Runtime runtime, int count, Color dye)
        {
            var list = new List<Transform>();
            var die = Anchor(runtime, "Anchor_Die");
            var space = Space(runtime);
            if (die == null)
                return list;
            for (var i = 0; i < Math.Min(count, 4); i++)
            {
                var a = (45f + i * 90f) * Mathf.Deg2Rad;
                var pill = Model(space, "DP_PercPill", die.localPosition + new Vector3(0.028f * Mathf.Cos(a), 0.0005f, 0.028f * Mathf.Sin(a)), i * 30f, 1.8f);
                if (pill == null)
                    continue;
                pill.name = "DP_PressedPill";
                foreach (var r in pill.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var m = r.material;
                    if (m.HasProperty("_BaseColor"))
                        m.SetColor("_BaseColor", dye);
                }
                list.Add(pill);
            }
            return list;
        }

        public static IEnumerator SlideToTray(StationManager.Runtime runtime, List<Transform> pills)
        {
            var tray = Anchor(runtime, "Anchor_OutTray");
            if (tray == null)
                yield break;
            var target = tray.parent.TransformPoint(tray.localPosition + new Vector3(0f, 0.01f, 0f));
            var starts = new List<Vector3>();
            foreach (var p in pills)
                starts.Add(p.position);
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                var s = Mathf.SmoothStep(0f, 1f, t);
                for (var i = 0; i < pills.Count; i++)
                {
                    if (pills[i] != null)
                        pills[i].position = Vector3.Lerp(starts[i], target + new Vector3(i * 0.012f - 0.018f, 0f, 0f), s) + Vector3.up * (0.05f * Mathf.Sin(s * Mathf.PI));
                }
                yield return null;
            }
            foreach (var p in pills)
            {
                if (p != null)
                    Object.Destroy(p.gameObject);
            }
        }

        private static Transform Model(Transform parent, string prefabName, Vector3 localPosition, float yaw, float scale = 1f)
        {
            var prefab = ModAssets.Prefab(prefabName);
            if (prefab == null)
                return null;
            var model = Object.Instantiate(prefab, parent, false).transform;
            model.localPosition = localPosition;
            model.localRotation = Quaternion.Euler(0f, yaw, 0f);
            model.localScale = Vector3.one * scale;
            return model;
        }
    }
}
