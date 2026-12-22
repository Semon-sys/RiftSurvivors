using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Adapter for the extra settings rows. The first four rows read and write the persisted
    /// <see cref="GameSettings"/> fields directly; telegraph color keeps its own palette index
    /// because the screen offers more colors than the persisted setting stores.
    /// </summary>
    public static class UiSettings
    {
        /// <summary>Look sensitivity in the UI's fine-grained range (0.02-0.60).</summary>
        public static float Sensitivity
        {
            get => Mathf.Clamp(GameSettings.Sensitivity * 0.14f, 0.02f, 0.60f);
            set => GameSettings.Sensitivity = Mathf.Clamp(value / 0.14f, 0.5f, 3f);
        }

        public static float CameraDistance
        {
            get => Mathf.Clamp(GameSettings.CameraDistance, 4f, 20f);
            set => GameSettings.CameraDistance = Mathf.Clamp(value, 6f, 18f);
        }

        public static bool DamageNumbers
        {
            get => GameSettings.DamageNumbers;
            set => GameSettings.DamageNumbers = value;
        }

        public static bool Speedometer
        {
            get => GameSettings.Speedometer;
            set => GameSettings.Speedometer = value;
        }

        public static int TelegraphColorIndex;

        static readonly string[] TelegraphNames = { "CRIMSON", "AMBER", "MAGENTA", "CYAN", "VIOLET" };
        static readonly Color[] TelegraphColors =
        {
            Palette.Red, Palette.Amber, Palette.Magenta, Palette.Cyan, Palette.Violet
        };

        /// <summary>Color used by enemy attack telegraphs.</summary>
        public static Color TelegraphColor =>
            TelegraphColors[Mathf.Clamp(TelegraphColorIndex, 0, TelegraphColors.Length - 1)];

        public static string ValueLabel(int extraIndex)
        {
            switch (extraIndex)
            {
                case 0: return Sensitivity.ToString("0.00");
                case 1: return DamageNumbers ? "ON" : "OFF";
                case 2: return Speedometer ? "ON" : "OFF";
                case 3: return TelegraphNames[Mathf.Clamp(TelegraphColorIndex, 0, TelegraphNames.Length - 1)];
                default: return "-";
            }
        }

        /// <summary>Adjusts an extra setting by one step; returns true when it changed.</summary>
        public static bool Adjust(int extraIndex, int delta)
        {
            switch (extraIndex)
            {
                case 0:
                    Sensitivity = Mathf.Clamp(Sensitivity + delta * 0.02f, 0.02f, 0.60f);
                    return true;
                case 1:
                    DamageNumbers = !DamageNumbers;
                    return true;
                case 2:
                    Speedometer = !Speedometer;
                    return true;
                case 3:
                    TelegraphColorIndex = (TelegraphColorIndex + delta + TelegraphColors.Length) % TelegraphColors.Length;
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Settings screen. Rows 0-4 are the base <see cref="GameSettings"/> entries and keep raising
    /// the classic row event; the extra rows (mouse sensitivity, camera distance, damage numbers,
    /// debug speedometer, telegraph color) also live in <see cref="GameSettings"/> (via
    /// <see cref="UiSettings"/>) and raise <see cref="ExtraClicked"/>.
    /// </summary>
    public sealed class SettingsView
    {
        public static readonly string[] ExtraLabels =
        {
            "MOUSE SENSITIVITY", "DAMAGE NUMBERS", "DEBUG SPEEDOMETER", "TELEGRAPH COLOR"
        };

        readonly List<Text> _rows = new List<Text>();
        readonly List<Text> _values = new List<Text>();
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        int _selected;
        int _lastPixelScale = -1;

        /// <summary>
        /// Row 3 of the base list is a dormant Pixel Scale entry. The game renders natively,
        /// so the UI shows camera distance there instead; keyboard deltas that the director
        /// still sends to the dormant entry are translated onto the camera distance.
        /// </summary>
        public const int CameraRow = 3;

        /// <summary>Raised with the row index for the base GameSettings rows.</summary>
        public System.Action<int> RowClicked;
        /// <summary>Raised with the full row index for the extra rows.</summary>
        public System.Action<int> ExtraClicked;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("SettingsRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            MakeBackdrop(_root.transform, new Color(0.008f, 0.010f, 0.028f, 0.78f));

            Image ribbon = MakeSliced(_root.transform, "SetRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 424), new Vector2(660, 104));

            Text title = MakeHeadingAt(_root.transform, "SetTitle", "SETTINGS", 46, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 428), new Vector2(1200, 80));
            AddGlow(title, UiTheme.Accent);

            Image panel = MakeSliced(_root.transform, "SettingsPanel", "panel_dark", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1080, 680));

            _rowsRoot = MakeRect("SettingRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            MakeTextAt(_root.transform, "SetHint", "LEFT/RIGHT ADJUST    CLICK TO CHANGE    ESC BACK", 18,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -400), new Vector2(1100, 30));

            EnsureRows(GameSettings.Labels.Length + ExtraLabels.Length);
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeMenuRow(_rowsRoot, "Set" + i, "", 22, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(0, 250 - i * 56), new Vector2(980, 50),
                    "button_cyan", new Color(0.32f, 0.38f, 0.5f, 0.38f), Color.white,
                    () => OnRowClicked(i), TextAnchor.MiddleLeft, 24f);
                _rows.Add(row);

                Text value = MakeText(row.transform.parent, "Value", "", 22, Palette.Cyan,
                    TextAnchor.MiddleRight, _font);
                RectTransform valueRt = (RectTransform)value.transform;
                Stretch(valueRt);
                valueRt.offsetMin = new Vector2(24, 0);
                valueRt.offsetMax = new Vector2(-24, 0);
                value.fontStyle = FontStyle.Bold;
                _values.Add(value);
            }
        }

        void OnRowClicked(int index)
        {
            if (index == CameraRow)
            {
                // The visible row is camera distance, not the dormant pixel scale.
                UiSettings.CameraDistance = Mathf.Clamp(UiSettings.CameraDistance + 1f, 6f, 18f);
                GameSettings.Save();
                _selected = index;
                Render();
                return;
            }

            if (index < GameSettings.Labels.Length)
            {
                _selected = index;
                RowClicked?.Invoke(index);
                return;
            }

            int extra = index - GameSettings.Labels.Length;
            if (!UiSettings.Adjust(extra, 1)) return;
            _selected = index;
            Render();
            ExtraClicked?.Invoke(index);
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int selected)
        {
            int pixel = GameSettings.PixelScale;
            if (_lastPixelScale >= 0 && pixel != _lastPixelScale && selected == CameraRow)
            {
                int delta = Mathf.Clamp(pixel - _lastPixelScale, -1, 1);
                UiSettings.CameraDistance = Mathf.Clamp(UiSettings.CameraDistance + delta, 6f, 18f);
                GameSettings.PixelScale = _lastPixelScale;
                GameSettings.Save();
            }
            _lastPixelScale = GameSettings.PixelScale;

            _selected = selected;
            Render();
        }

        void Render()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                bool selected = i == _selected;
                bool isBase = i < GameSettings.Labels.Length;
                bool cameraRow = isBase && i == CameraRow;

                _rows[i].text = cameraRow
                    ? "CAMERA DISTANCE"
                    : isBase
                        ? GameSettings.Labels[i]
                        : ExtraLabels[i - GameSettings.Labels.Length];
                _values[i].text = cameraRow
                    ? UiSettings.CameraDistance.ToString("0.0") + "m"
                    : isBase
                        ? GameSettings.ValueLabel(i)
                        : UiSettings.ValueLabel(i - GameSettings.Labels.Length);

                // Selected rows sit on molten gold, so their copy flips to ink for contrast.
                _rows[i].color = selected ? UiTheme.Ink : UiTheme.Text;
                _values[i].color = selected ? UiTheme.Ink : Palette.A(UiTheme.Cyan, 0.9f);
                _rows[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;

                var bg = _rows[i].transform.parent.GetComponent<Image>();
                if (bg != null)
                    ApplyArt(bg, selected ? "button_gold" : "button_cyan",
                        selected ? Color.white : new Color(0.32f, 0.38f, 0.5f, 0.38f));
            }
        }
    }
}
