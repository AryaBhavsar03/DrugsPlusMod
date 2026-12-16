using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using S1API.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DrugsPlus.Stations
{
    /// <summary>Small helpers for building runtime UI from plain UGUI pieces.</summary>
    internal static class Ui
    {
        public static readonly Color PanelColor = new(0.08f, 0.09f, 0.1f, 0.92f);
        public static readonly Color ButtonColor = new(0.2f, 0.45f, 0.3f, 1f);
        public static readonly Color ButtonDisabled = new(0.25f, 0.25f, 0.27f, 1f);

        /// <summary>A solid rectangle centred at <paramref name="position"/> inside <paramref name="parent"/>.</summary>
        public static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        public static Text Label(string name, string text, Transform parent, Vector2 position, Vector2 size, int fontSize,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var label = UIFactory.Text(name, text, parent, fontSize, anchor, style);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            label.raycastTarget = false;
            return label;
        }

        public static UnityAction Action(Action action) => DelegateSupport.ConvertDelegate<UnityAction>(action);
    }

    /// <summary>
    /// The overlay shown while the player uses a station: a side panel with title, status, details and buttons,
    /// plus a central area for minigames. Built at runtime; destroyed when the player leaves.
    /// </summary>
    internal sealed class StationScreen
    {
        private readonly GameObject _root;
        private readonly Text _status;
        private readonly Text _info;
        private readonly Text _hint;
        private readonly RectTransform _buttons;
        private readonly RectTransform _gameArea;
        private string _actionsSignature;

        public StationScreen(string title)
        {
            _root = new GameObject("DP_StationScreen");
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();

            // Side panel (right)
            var panel = Ui.Rect("Panel", _root.transform, new Vector2(650f, 0f), new Vector2(540f, 760f), Ui.PanelColor);
            Ui.Label("Title", title, panel, new Vector2(0f, 330f), new Vector2(500f, 60f), 32, TextAnchor.MiddleCenter, FontStyle.Bold);
            _status = Ui.Label("Status", "", panel, new Vector2(0f, 250f), new Vector2(490f, 90f), 22);
            _info = Ui.Label("Info", "", panel, new Vector2(0f, 120f), new Vector2(490f, 160f), 17, TextAnchor.UpperCenter);
            _info.color = new Color(0.8f, 0.82f, 0.85f);

            var buttonsGo = new GameObject("Buttons");
            buttonsGo.transform.SetParent(panel, false);
            _buttons = buttonsGo.AddComponent<RectTransform>();
            _buttons.anchorMin = _buttons.anchorMax = _buttons.pivot = new Vector2(0.5f, 0.5f);
            _buttons.anchoredPosition = new Vector2(0f, -150f);
            _buttons.sizeDelta = new Vector2(480f, 300f);

            _hint = Ui.Label("Hint", "Esc or right-click to leave", panel, new Vector2(0f, -350f), new Vector2(490f, 40f), 16);
            _hint.color = new Color(0.65f, 0.67f, 0.7f);

            // Minigame area (centre-left)
            _gameArea = Ui.Rect("GameArea", _root.transform, new Vector2(-280f, 0f), new Vector2(1000f, 560f), new Color(0.05f, 0.06f, 0.07f, 0.85f));

            _gameArea.gameObject.SetActive(false);
        }

        public RectTransform GameArea => _gameArea;

        public void SetStatus(string text) => _status.text = text;
        public void SetInfo(string text) => _info.text = text;

        /// <summary>Rebuilds the buttons only when the set of actions changes (so clicks are not lost mid-frame).</summary>
        public void SetActions(IReadOnlyList<StationAction> actions)
        {
            var signature = string.Join("|", actions.Select(a => $"{a.Label}:{a.Enabled}"));
            if (signature == _actionsSignature)
                return;
            _actionsSignature = signature;

            UIFactory.ClearChildren(_buttons);
            for (var i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                var (go, button, label) = UIFactory.ButtonWithLabel($"Button{i}", action.Label, _buttons,
                    action.Enabled ? Ui.ButtonColor : Ui.ButtonDisabled, 460f, 58f);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -i * 70f);
                label.fontSize = 22;
                button.interactable = action.Enabled;
                var callback = action.OnClick;
                button.onClick.AddListener(Ui.Action(() => callback()));
            }
        }

        public void ShowMinigame(IMinigame minigame)
        {
            UIFactory.ClearChildren(_gameArea);
            _gameArea.gameObject.SetActive(true);
            var title = Ui.Label("GameTitle", minigame.Title, _gameArea, new Vector2(0f, 245f), new Vector2(960f, 50f), 22,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            minigame.Build(_gameArea, title);
        }

        public void HideMinigame()
        {
            UIFactory.ClearChildren(_gameArea);
            _gameArea.gameObject.SetActive(false);
        }

        public void Destroy() => Object.Destroy(_root);
    }

    internal readonly struct StationAction
    {
        public StationAction(string label, bool enabled, Action onClick)
        {
            Label = label;
            Enabled = enabled;
            OnClick = onClick;
        }

        public string Label { get; }
        public bool Enabled { get; }
        public Action OnClick { get; }
    }
}
