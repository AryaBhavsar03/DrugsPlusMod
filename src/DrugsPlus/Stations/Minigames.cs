using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DrugsPlus.Stations
{
    /// <summary>A station minigame drawn in the screen's game area. Coordinates are area-local (centre = 0,0).</summary>
    internal interface IMinigame
    {
        string Title { get; }
        void Build(RectTransform area, Text title);

        /// <summary>Per frame. Returns true when the minigame is finished; <see cref="Score"/> is then final (0-1).</summary>
        bool Tick(Vector2 mouse, bool held, bool pressed, bool released, float dt);

        float Score { get; }
    }

    /// <summary>Lancing: drag a vertical cut down across every pod.</summary>
    internal sealed class LanceMinigame : IMinigame
    {
        private const float PodWidth = 56f;
        private const float PodHeight = 130f;
        private readonly int _count;
        private readonly List<RectTransform> _pods = new();
        private readonly List<bool> _lanced = new();
        private RectTransform _dragLine;
        private Text _title;
        private Vector2 _dragStart;
        private bool _dragging;

        public LanceMinigame(int count) => _count = Math.Max(1, Math.Min(count, 10));

        public string Title => "Lance the pods: drag a cut down across each pod";
        public float Score { get; private set; }

        public void Build(RectTransform area, Text title)
        {
            _title = title;
            var spacing = Mathf.Min(90f, 880f / _count);
            var startX = -spacing * (_count - 1) / 2f;
            for (var i = 0; i < _count; i++)
            {
                var pod = Ui.Rect($"Pod{i}", area, new Vector2(startX + i * spacing, -10f), new Vector2(PodWidth, PodHeight), new Color(0.42f, 0.62f, 0.3f));
                Ui.Rect("Cap", pod, new Vector2(0f, PodHeight / 2f + 8f), new Vector2(PodWidth * 0.8f, 16f), new Color(0.3f, 0.45f, 0.22f));
                _pods.Add(pod);
                _lanced.Add(false);
            }
            _dragLine = Ui.Rect("Cut", area, Vector2.zero, new Vector2(4f, 4f), new Color(0.9f, 0.9f, 0.85f, 0.9f));
            _dragLine.gameObject.SetActive(false);
        }

        public bool Tick(Vector2 mouse, bool held, bool pressed, bool released, float dt)
        {
            if (pressed)
            {
                _dragging = true;
                _dragStart = mouse;
            }

            if (_dragging)
                DrawLine(_dragStart, mouse);

            if (_dragging && released)
            {
                _dragging = false;
                _dragLine.gameObject.SetActive(false);
                TryCut(_dragStart, mouse);
            }

            var done = _lanced.FindAll(x => x).Count;
            _title.text = $"Lance the pods: drag a cut down across each pod ({done}/{_count})";
            if (done < _count)
                return false;
            Score = 1f;
            return true;
        }

        private void TryCut(Vector2 from, Vector2 to)
        {
            var top = Mathf.Max(from.y, to.y);
            var bottom = Mathf.Min(from.y, to.y);
            for (var i = 0; i < _pods.Count; i++)
            {
                if (_lanced[i])
                    continue;
                var pod = _pods[i].anchoredPosition;
                var x = Mathf.Lerp(from.x, to.x, 0.5f);
                var covers = top >= pod.y + PodHeight * 0.35f && bottom <= pod.y - PodHeight * 0.35f;
                var aligned = Mathf.Abs(x - pod.x) <= PodWidth * 0.75f && Mathf.Abs(from.x - to.x) <= PodWidth * 1.2f;
                if (!covers || !aligned)
                    continue;

                _lanced[i] = true;
                _pods[i].GetComponent<Image>().color = new Color(0.66f, 0.74f, 0.52f);
                Ui.Rect("Score", _pods[i], new Vector2(x - pod.x, 0f), new Vector2(5f, PodHeight * 0.8f), new Color(0.95f, 0.93f, 0.82f));
            }
        }

        private void DrawLine(Vector2 from, Vector2 to)
        {
            var delta = to - from;
            _dragLine.gameObject.SetActive(delta.magnitude > 2f);
            _dragLine.anchoredPosition = (from + to) / 2f;
            _dragLine.sizeDelta = new Vector2(delta.magnitude, 4f);
            _dragLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }

    /// <summary>Scraping: drag the scraper along the gum strip, staying on the line. Precision boosts yield.</summary>
    internal sealed class ScrapeMinigame : IMinigame
    {
        private const float BandWidth = 820f;
        private const float BandHeight = 90f;
        private const float Tolerance = 18f;
        private readonly int _passes;
        private readonly List<float> _precisions = new();
        private RectTransform _band;
        private RectTransform _scraper;
        private Text _title;
        private bool _dragging;
        private int _samples;
        private int _onLine;
        private float _minX;
        private float _maxX;

        public ScrapeMinigame(int pods) => _passes = Mathf.Clamp(Mathf.CeilToInt(pods / 2f), 1, 5);

        public string Title => "Scrape the gum: drag along the line from end to end";
        public float Score { get; private set; }

        public void Build(RectTransform area, Text title)
        {
            _title = title;
            _band = Ui.Rect("Gum", area, new Vector2(0f, -20f), new Vector2(BandWidth, BandHeight), new Color(0.32f, 0.2f, 0.1f));
            Ui.Rect("Line", _band, Vector2.zero, new Vector2(BandWidth, 3f), new Color(0.85f, 0.75f, 0.45f, 0.8f));
            Ui.Rect("Start", _band, new Vector2(-BandWidth / 2f + 10f, 0f), new Vector2(6f, BandHeight), new Color(0.9f, 0.9f, 0.9f, 0.6f));
            _scraper = Ui.Rect("Scraper", area, Vector2.zero, new Vector2(16f, 110f), new Color(0.8f, 0.82f, 0.85f));
            _scraper.gameObject.SetActive(false);
        }

        public bool Tick(Vector2 mouse, bool held, bool pressed, bool released, float dt)
        {
            var local = mouse - _band.anchoredPosition;
            if (pressed && Mathf.Abs(local.y) <= BandHeight)
            {
                _dragging = true;
                _samples = _onLine = 0;
                _minX = _maxX = local.x;
            }

            if (_dragging)
            {
                _scraper.gameObject.SetActive(true);
                _scraper.anchoredPosition = mouse;
                _samples++;
                if (Mathf.Abs(local.y) <= Tolerance)
                    _onLine++;
                _minX = Mathf.Min(_minX, local.x);
                _maxX = Mathf.Max(_maxX, local.x);
            }

            if (_dragging && released)
            {
                _dragging = false;
                _scraper.gameObject.SetActive(false);
                var coverage = Mathf.Clamp01((_maxX - _minX) / BandWidth);
                if (coverage >= 0.5f && _samples > 0)
                {
                    _precisions.Add((float)_onLine / _samples * Mathf.Clamp01(coverage / 0.9f));
                    var shade = Mathf.Lerp(0.2f, 0.55f, (float)_precisions.Count / _passes);
                    _band.GetComponent<Image>().color = new Color(shade + 0.12f, shade, shade - 0.08f);
                }
            }

            var average = _precisions.Count > 0 ? Average(_precisions) : 0f;
            _title.text = $"Scrape the gum: pass {Math.Min(_precisions.Count + 1, _passes)}/{_passes}, precision {average:P0}";
            if (_precisions.Count < _passes)
                return false;
            Score = average;
            return true;
        }

        private static float Average(List<float> values)
        {
            var sum = 0f;
            foreach (var v in values)
                sum += v;
            return sum / values.Count;
        }
    }

    /// <summary>Refinery: hold the mouse button to heat; keep the needle in the green band for long enough.</summary>
    internal sealed class TemperatureMinigame : IMinigame
    {
        private const float GaugeHeight = 420f;
        private const float BandLow = 0.55f;
        private const float BandHigh = 0.75f;
        private const float RequiredSeconds = 6f;
        private const float TimeLimit = 30f;
        private RectTransform _needle;
        private Image _band;
        private Text _title;
        private float _level = 0.1f;
        private float _inBand;
        private float _elapsed;

        public string Title => "Hold the mouse button to heat - keep the needle in the green";
        public float Score { get; private set; }

        public void Build(RectTransform area, Text title)
        {
            _title = title;
            var gauge = Ui.Rect("Gauge", area, new Vector2(0f, -20f), new Vector2(90f, GaugeHeight), new Color(0.15f, 0.16f, 0.18f));
            _band = Ui.Rect("Band", gauge, new Vector2(0f, ((BandLow + BandHigh) / 2f - 0.5f) * GaugeHeight),
                new Vector2(90f, (BandHigh - BandLow) * GaugeHeight), new Color(0.2f, 0.6f, 0.3f, 0.8f)).GetComponent<Image>();
            Ui.Rect("Hot", gauge, new Vector2(0f, GaugeHeight * 0.45f), new Vector2(90f, GaugeHeight * 0.1f), new Color(0.7f, 0.15f, 0.1f, 0.8f));
            _needle = Ui.Rect("Needle", gauge, Vector2.zero, new Vector2(130f, 8f), Color.white);
        }

        public bool Tick(Vector2 mouse, bool held, bool pressed, bool released, float dt)
        {
            _elapsed += dt;
            var wobble = Mathf.Sin(_elapsed * 2.7f) * 0.04f;
            _level = Mathf.Clamp01(_level + ((held ? 0.42f : -0.3f) + wobble) * dt);
            var inBand = _level >= BandLow && _level <= BandHigh;
            if (inBand)
                _inBand += dt;

            _needle.anchoredPosition = new Vector2(0f, (_level - 0.5f) * GaugeHeight);
            _band.color = inBand ? new Color(0.3f, 0.85f, 0.4f, 0.9f) : new Color(0.2f, 0.6f, 0.3f, 0.8f);
            _title.text = $"Hold to heat, keep it in the green: {_inBand:0.0}/{RequiredSeconds:0}s";

            if (_inBand >= RequiredSeconds)
            {
                Score = Mathf.Clamp01(RequiredSeconds / _elapsed * 1.5f);
                return true;
            }
            if (_elapsed >= TimeLimit)
            {
                Score = Mathf.Clamp01(_inBand / RequiredSeconds) * 0.5f;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Pill Press: drag the lever all the way down to press one batch. Repeats until the player stops.
    /// Shows the selected stamp die and dye on a preview pill and fills a tray with pressed pills.
    /// </summary>
    internal sealed class LeverMinigame : IMinigame
    {
        private const float Travel = 330f;
        private const int TrayColumns = 8;
        private readonly Func<bool> _canPress;
        private readonly Action _onPress;
        private readonly Func<(string Stamp, Color Color)> _look;
        private RectTransform _handle;
        private RectTransform _tray;
        private Image _preview;
        private Text _previewStamp;
        private Text _title;
        private bool _grabbed;
        private float _position; // 0 = top, 1 = bottom
        private int _presses;
        private int _trayPills;

        public LeverMinigame(Func<bool> canPress, Action onPress, Func<(string Stamp, Color Color)> look = null)
        {
            _canPress = canPress;
            _onPress = onPress;
            _look = look ?? (() => ("", Color.white));
        }

        public string Title => "Pull the lever all the way down to press";
        public float Score => 1f;

        public void Build(RectTransform area, Text title)
        {
            _title = title;
            Ui.Rect("Slot", area, new Vector2(0f, -20f), new Vector2(40f, Travel + 60f), new Color(0.3f, 0.31f, 0.34f));
            _handle = Ui.Rect("Handle", area, new Vector2(0f, -20f + Travel / 2f), new Vector2(170f, 54f), new Color(0.75f, 0.2f, 0.15f));

            Ui.Label("PreviewLabel", "Die and dye", area, new Vector2(300f, 140f), new Vector2(260f, 30f), 18);
            _preview = Ui.Rect("Preview", area, new Vector2(300f, 40f), new Vector2(130f, 130f), Color.white).GetComponent<Image>();
            _previewStamp = Ui.Label("Stamp", "", _preview.transform, Vector2.zero, new Vector2(130f, 130f), 44, TextAnchor.MiddleCenter, FontStyle.Bold);

            Ui.Label("TrayLabel", "Pressed", area, new Vector2(-300f, 140f), new Vector2(260f, 30f), 18);
            _tray = Ui.Rect("Tray", area, new Vector2(-300f, 0f), new Vector2(280f, 220f), new Color(0.2f, 0.21f, 0.23f));
        }

        public bool Tick(Vector2 mouse, bool held, bool pressed, bool released, float dt)
        {
            var top = -20f + Travel / 2f;
            if (pressed && Mathf.Abs(mouse.x - _handle.anchoredPosition.x) <= 100f && Mathf.Abs(mouse.y - _handle.anchoredPosition.y) <= 50f)
                _grabbed = true;
            if (!held)
                _grabbed = false;

            if (_grabbed)
                _position = Mathf.Clamp01((top - mouse.y) / Travel);
            else
                _position = Mathf.MoveTowards(_position, 0f, dt * 2.5f);

            if (_grabbed && _position >= 0.97f)
            {
                _grabbed = false;
                if (_canPress())
                {
                    _onPress();
                    _presses++;
                    AddTrayPills();
                }
            }

            var (stamp, color) = _look();
            _preview.color = color;
            _previewStamp.text = stamp;
            _previewStamp.color = color * 0.55f + new Color(0f, 0f, 0f, 0.45f);
            _handle.anchoredPosition = new Vector2(0f, top - _position * Travel);
            _title.text = _canPress()
                ? $"Pull the lever all the way down to press ({_presses} pressed)"
                : $"Out of Base Powder or Paracetamol ({_presses} pressed)";
            return false;
        }

        private void AddTrayPills()
        {
            var (_, color) = _look();
            for (var i = 0; i < Config.PillsPerPowder.Value && _trayPills < TrayColumns * 6; i++, _trayPills++)
            {
                var column = _trayPills % TrayColumns;
                var row = _trayPills / TrayColumns;
                Ui.Rect("Pill", _tray, new Vector2(-122f + column * 35f, 90f - row * 35f), new Vector2(26f, 26f), color);
            }
        }
    }
}
