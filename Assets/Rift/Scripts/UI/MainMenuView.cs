using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Main menu: title, best/silver readouts, selected character and the six entries.</summary>
    public sealed class MainMenuView
    {
        public static readonly string[] Labels = { "PLAY", "CHARACTERS", "UNLOCKS", "QUESTS", "SETTINGS", "QUIT" };

        readonly List<Text> _options = new List<Text>();
        GameObject _root;
        Text _best;
        Text _silver;
        Text _character;
        Text _hint;

        /// <summary>Raised with the option index when an entry is clicked.</summary>
        public System.Action<int> OptionClicked;

        public bool IsVisible => _root != null && _root.activeSelf;

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("MenuRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            Text title = MakeTextAt(_root.transform, "Title", Spaced("RIFT SURVIVORS"), 84, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(1600, 110));
            AddGlow(title, Palette.Magenta);

            MakeTextAt(_root.transform, "Sub", Spaced("3D HORDE PROTOCOL"), 28, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1200, 46));

            _best = MakeTextAt(_root.transform, "MenuBest", "BEST KILLS 000", 26, Palette.Amber,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(-260, 190), new Vector2(500, 36));

            _silver = MakeTextAt(_root.transform, "MenuSilver", "SILVER 000", 26, new Color(0.8f, 0.9f, 1f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(260, 190), new Vector2(500, 36));

            for (int i = 0; i < Labels.Length; i++)
            {
                Text option = MakeTextAt(_root.transform, "Main" + i, Labels[i], 38, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 100 - i * 62),
                    new Vector2(700, 52));
                int index = i;
                MakeClickable(option, () => OptionClicked?.Invoke(index));
                _options.Add(option);
            }

            _character = MakeTextAt(_root.transform, "MenuCharacter", "KNIGHT", 24, Palette.Magenta,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -310), new Vector2(800, 30));

            _hint = MakeTextAt(_root.transform, "MenuHint", "ENTER SELECT    ARROWS NAVIGATE    MOUSE CLICK", 22,
                Palette.A(Palette.Cyan, 0.75f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -360), new Vector2(1100, 30));
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int best, int silver, string characterName)
        {
            _best.text = "BEST KILLS " + best.ToString("D3");
            _silver.text = "SILVER " + silver.ToString("D3");
            _character.text = "CHARACTER: " + (characterName ?? "KNIGHT");
        }

        public void SetSelection(int index) => Highlight(_options, index);

        public void Tick()
        {
            if (_hint == null || !IsVisible) return;
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            _hint.color = Palette.A(Palette.Cyan, blink);
        }
    }
}
