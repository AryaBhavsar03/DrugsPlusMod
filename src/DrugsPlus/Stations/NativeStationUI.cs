using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Items;
using Il2CppScheduleOne.UI.Stations;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// A station screen that is the game's own: a copy of the Lab Oven's interface (same canvas, fonts, shaded panels,
    /// item slots, error text and BEGIN button) with its logic removed. The slots are bound to the station's ItemSlots,
    /// so items move between the hotbar and the station exactly as at any game station: drag and drop, shift-click to
    /// quick-move, right-click to split. It sits where the game's station screens do (the Lab Oven's own layout).
    ///
    /// BEGIN starts the station's task, as at the game's stations: the screen and the hotbar go away, the task's
    /// instructions show at the top of the screen (the game's task text), and the screen comes back when the task ends.
    /// </summary>
    internal sealed class NativeStationUI
    {
        private readonly GameObject _root;
        private readonly Canvas _canvas;
        private readonly GameObject _container;
        private readonly TextMeshProUGUI _instructions;
        private readonly TextMeshProUGUI _error;
        private readonly Button _begin;
        private readonly TextMeshProUGUI _beginLabel;
        private readonly GameObject _progress;
        private readonly Image _progressFill;
        private readonly Image _progressFrom;
        private readonly Image _progressTo;
        private Action _onBegin;
        private ItemSlot[] _slots = new ItemSlot[0];
        private string _taskText;

        public ItemSlotUI[] SlotUIs { get; }
        public bool Valid => _root != null;

        public bool InTask { get; private set; }

        /// <param name="slots">Label and x position (pixels from the centre) of each slot, in station slot order.</param>
        public NativeStationUI(string title, (string Label, float X)[] slots, bool beginButton)
        {
            var template = LabOvenCanvas.Instance;
            if (template == null)
            {
                MelonLogger.Warning("The game's Lab Oven interface was not found; the station has no screen.");
                SlotUIs = new ItemSlotUI[0];
                return;
            }

            // Copy it under an inactive holder so none of its components wake up as the Lab Oven's screen.
            var holder = new GameObject("DP_StationUIHolder");
            holder.SetActive(false);
            _root = Object.Instantiate(template.gameObject, holder.transform);
            _root.name = "DrugsPlusStationInterface";
            Object.DestroyImmediate(_root.GetComponent<LabOvenCanvas>());
            var screen = _root.GetComponent<UIScreen>();
            if (screen != null)
                Object.DestroyImmediate(screen);
            _root.transform.SetParent(template.transform.parent, false);
            Object.Destroy(holder);

            _canvas = _root.GetComponent<Canvas>();
            _container = Find("Container")?.gameObject;
            Text("Container/Top/Title").text = title;
            _instructions = Text("Container/Top/Instructions");
            _error = Text("Container/Top/Instructions/Error");
            _progress = Find("Container/CookProgress")?.gameObject;
            _progressFrom = Find("Container/CookProgress/Ingredient")?.GetComponent<Image>();
            _progressTo = Find("Container/CookProgress/Product")?.GetComponent<Image>();
            _progressFill = Find("Container/CookProgress/Arrow/ArrowFill")?.GetComponent<Image>();

            // Slots: the oven's two, plus copies of its ingredient slot for any more.
            var ingredient = Find("Container/Item Slots/IngredientSlotUI");
            var output = Find("Container/Item Slots/OutputSlotUI");
            var uis = new List<ItemSlotUI>();
            for (var i = 0; i < slots.Length; i++)
            {
                Transform slot;
                if (i == slots.Length - 1 && output != null)
                    slot = output;
                else if (i == 0)
                    slot = ingredient;
                else
                {
                    slot = Object.Instantiate(ingredient.gameObject, ingredient.parent, false).transform;
                    slot.name = $"SlotUI_{i}";
                }
                var rect = slot.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(slots[i].X, rect.anchoredPosition.y);
                var label = slot.Find("Label")?.GetComponent<TextMeshProUGUI>();
                if (label != null)
                    label.text = slots[i].Label;
                uis.Add(slot.GetComponent<ItemSlotUI>());
            }
            if (slots.Length == 1 && output != null)
                output.gameObject.SetActive(false);
            SlotUIs = uis.ToArray();

            // Widen the shaded panel behind the slots to fit them.
            var shade = Find("Container/Item Slots/Shade")?.GetComponent<RectTransform>();
            if (shade != null && slots.Length > 0)
            {
                var span = slots.Max(s => s.X) - slots.Min(s => s.X);
                shade.sizeDelta = new Vector2(Mathf.Max(shade.sizeDelta.x, span + 220f), shade.sizeDelta.y);
            }

            // BEGIN: a fresh click event (the copied one still points at the destroyed Lab Oven screen) and no
            // controller-prompt triggers of the oven's.
            var beginTransform = Find("Container/BeginButton");
            if (beginTransform != null)
            {
                _begin = beginTransform.GetComponent<Button>();
                foreach (var trigger in beginTransform.GetComponents<UITrigger>())
                    Object.DestroyImmediate(trigger);
                _begin.onClick = new Button.ButtonClickedEvent();
                _begin.onClick.AddListener((UnityEngine.Events.UnityAction)(System.Action)(() => _onBegin?.Invoke()));
                _beginLabel = beginTransform.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.name == "Text (TMP)");
                beginTransform.gameObject.SetActive(beginButton);
            }


            var raycaster = _root.GetComponent<GraphicRaycaster>();
            if (raycaster != null && ItemUIManager.Instance != null)
                ItemUIManager.Instance.AddRaycaster(raycaster);
            Hide();
        }

        public void OnBegin(Action action) => _onBegin = action;

        /// <summary>Shows the screen with its slots bound, and lets items move between them and the player's inventory.</summary>
        public void Show(ItemSlot[] slots)
        {
            if (!Valid)
                return;
            _slots = slots ?? new ItemSlot[0];
            for (var i = 0; i < SlotUIs.Length && i < _slots.Length; i++)
                SlotUIs[i]?.AssignSlot(_slots[i]);
            if (_canvas != null)
                _canvas.enabled = true;
            _root.SetActive(true);
            _container?.SetActive(true);

            var ui = ItemUIManager.Instance;
            if (ui != null && PlayerInventory.Instance != null)
            {
                var station = new Il2CppSystem.Collections.Generic.List<ItemSlot>();
                foreach (var slot in _slots)
                    station.Add(slot);
                ui.SetDraggingEnabled(true);
                ui.EnableQuickMove(PlayerInventory.Instance.GetAllInventorySlots(), station);
            }
        }

        public void Hide()
        {
            if (!Valid)
                return;
            if (InTask)
            {
                InTask = false;
                HideTaskText();
                PlayerInventory.Instance?.SetInventoryEnabled(true);
            }
            foreach (var slotUi in SlotUIs)
                slotUi?.ClearSlot();
            _container?.SetActive(false);
            if (_canvas != null)
                _canvas.enabled = false;
            var ui = ItemUIManager.Instance;
            if (ui != null)
            {
                ui.DisableQuickMove();
                ui.SetDraggingEnabled(false);
            }
        }

        /// <summary>BEGIN pressed: the screen and the hotbar go away while the player works the station.</summary>
        public void BeginTask(string instructions)
        {
            if (!Valid || InTask)
                return;
            InTask = true;
            _container?.SetActive(false);
            if (_canvas != null)
                _canvas.enabled = false;
            var ui = ItemUIManager.Instance;
            if (ui != null)
            {
                ui.DisableQuickMove();
                ui.SetDraggingEnabled(false);
            }
            PlayerInventory.Instance?.SetInventoryEnabled(false);
            StationManager.SetTaskView(true);
            _taskText = null;
            SetInstructions(instructions);
        }

        /// <summary>The task is over (done or cancelled): back to the station's screen.</summary>
        public void EndTask()
        {
            if (!Valid || !InTask)
                return;
            InTask = false;
            HideTaskText();
            PlayerInventory.Instance?.SetInventoryEnabled(true);
            StationManager.SetTaskView(false);
            Show(_slots);
        }

        private void HideTaskText()
        {
            _taskText = null;
            HUD.Instance?.HideTopScreenText();
        }

        public void Destroy()
        {
            if (_root != null)
                Object.Destroy(_root);
        }

        /// <summary>The screen's instruction line; during a task, the game's task text at the top of the screen.</summary>
        public void SetInstructions(string text)
        {
            if (InTask)
            {
                if (text != _taskText)
                {
                    _taskText = text;
                    HUD.Instance?.ShowTopScreenText(text);
                }
                return;
            }
            if (_instructions != null && _instructions.text != text)
                _instructions.text = text;
        }

        public void SetError(string text)
        {
            if (_error == null)
                return;
            text ??= "";
            if (_error.text != text)
                _error.text = text;
            // The error sits on top of the instructions (as in the game): hide the instructions while it shows.
            if (_instructions != null)
                _instructions.color = new Color(1f, 1f, 1f, string.IsNullOrEmpty(text) ? 1f : 0f);
        }

        public void SetBegin(bool visible, bool interactable, string label = "BEGIN")
        {
            if (_begin == null)
                return;
            _begin.gameObject.SetActive(visible);
            _begin.interactable = interactable;
            if (_beginLabel != null && _beginLabel.text != label)
                _beginLabel.text = label;
        }

        /// <summary>The oven's "cooking" panel: ingredient icon, filling arrow, product icon. Hides the slots while shown.</summary>
        public void SetProgress(bool visible, Sprite from = null, Sprite to = null, float fill = 0f)
        {
            if (_progress == null)
                return;
            _progress.SetActive(visible);
            Find("Container/Item Slots")?.gameObject.SetActive(!visible);
            if (!visible)
                return;
            if (_progressFrom != null) _progressFrom.sprite = from;
            if (_progressTo != null) _progressTo.sprite = to;
            if (_progressFill != null) _progressFill.fillAmount = Mathf.Clamp01(fill);
        }

        /// <summary>True while the mouse is over one of this screen's slots or buttons (clicks there are UI, not world).</summary>
        public bool PointerOverUI => ItemUIManager.Instance != null && (ItemUIManager.Instance.IsHoveringSlot || ItemUIManager.Instance.IsCurrentlyDragging);

        private Transform Find(string path) => _root != null ? _root.transform.Find(path) : null;

        private TextMeshProUGUI Text(string path) => Find(path)?.GetComponent<TextMeshProUGUI>();
    }
}
