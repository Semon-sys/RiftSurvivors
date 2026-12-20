using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Settings that <see cref="GameSettings"/> does not own yet. Values live here until the
    /// settings system grows fields for them; the settings screen exposes them through events.
    /// </summary>
    public static class UiSettings
    {
        public static float Sensitivity = 0.14f;
        public static float CameraDistance = 10f;
        public static bool DamageNumbers = true;
        public static bool Speedometer = true;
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
                case 1: return CameraDistance.ToString("0.0") + "m";
                case 2: return DamageNumbers ? "ON" : "OFF";
                case 3: return Speedometer ? "ON" : "OFF";
                case 4: return TelegraphNames[Mathf.Clamp(TelegraphColorIndex, 0, TelegraphNames.Length - 1)];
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
                    CameraDistance = Mathf.Clamp(CameraDistance + delta, 4f, 20f);
                    return true;
                case 2:
                    DamageNumbers = !DamageNumbers;
                    return true;
                case 3:
                    Speedometer = !Speedometer;
                    return true;
                case 4:
                    TelegraphColorIndex = (TelegraphColorIndex + delta + TelegraphColors.Length) % TelegraphColors.Length;
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Settings screen. Rows 0-4 are the existing <see cref="GameSettings"/> entries and keep raising
    /// the classic row event; the extra rows (sensitivity, camera distance, toggles, telegraph color)
    /// are stored in <see cref="UiSettings"/> and raise <see cref="ExtraClicked"/>.
    /// </summary>
    public sealed class SettingsView
    {
        public static readonly string[] ExtraLabels =
        {
            "LOOK SENSITIVITY", "CAMERA DISTANCE", "DAMAGE NUMBERS", "SPEEDOMETER", "TELEGRAPH COLOR"
        };

        readonly List<Text> _rows = new List<Text>();
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        int _selected;

        /// <summary>Raised with the row index for the base GameSettings rows.</summary>
        public System.Action<int> RowClicked;
        /// <summary>Raised with the full row index for the extra rows.</summary>
        public System.Action<int> ExtraClicked;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("SettingsRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            Text title = MakeTextAt(_root.transform, "SetTitle", Spaced("SETTINGS"), 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Violet);

            _rowsRoot = MakeRect("SettingRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            MakeTextAt(_root.transform, "SetHint", "LEFT/RIGHT ADJUST    CLICK TO CHANGE    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -345), new Vector2(1100, 30));

            EnsureRows(GameSettings.Labels.Length + ExtraLabels.Length);
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeTextAt(_rowsRoot, "Set" + i, "", 28, Color.white, TextAnchor.MiddleCenter,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(0, 180 - i * 52), new Vector2(1100, 44));
                int index = i;
                MakeClickable(row, () => OnRowClicked(index));
                _rows.Add(row);
            }
        }

        void OnRowClicked(int index)
        {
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
            _selected = selected;
            Render();
        }

        void Render()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].text = i < GameSettings.Labels.Length
                    ? GameSettings.Labels[i] + "   <  " + GameSettings.ValueLabel(i) + "  >"
                    : ExtraLabels[i - GameSettings.Labels.Length] + "   <  "
                        + UiSettings.ValueLabel(i - GameSettings.Labels.Length) + "  >";
            }
            Highlight(_rows, _selected);
        }
    }
}
