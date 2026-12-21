using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Main menu: title banner, best/silver chips, selected character and the six chunky entries.</summary>
    public sealed class MainMenuView
    {
        public static readonly string[] Labels = { "PLAY", "CHARACTERS", "UNLOCKS", "QUESTS", "SETTINGS", "QUIT" };

        readonly List<Text> _options = new List<Text>();
        readonly List<Image> _optionBgs = new List<Image>();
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
            var backdrop = _root.AddComponent<Image>();
            backdrop.color = new Color(0.008f, 0.010f, 0.028f, 0.66f);
            backdrop.raycastTarget = false;

            // Ribbon title.
            Image ribbon = MakeSliced(_root.transform, "TitleRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 376), new Vector2(960, 150));

            Text title = MakeHeadingAt(_root.transform, "Title", Spaced("RIFT SURVIVORS"), 82, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 388), new Vector2(1600, 110));
            AddGlow(title, Palette.Magenta);

            MakeHeadingAt(_root.transform, "Sub", Spaced("3D HORDE PROTOCOL"), 28, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 278), new Vector2(1200, 46));

            // Best / silver chips.
            _best = MakeChip(_root.transform, "MenuBest", "icon_boss", Palette.Amber,
                new Vector2(-250, 214), new Vector2(380, 46), font);
            _silver = MakeChip(_root.transform, "MenuSilver", "icon_silver", new Color(0.82f, 0.90f, 1f),
                new Vector2(250, 214), new Vector2(380, 46), font);

            for (int i = 0; i < Labels.Length; i++)
            {
                int index = i;
                Text option = MakeMenuRow(_root.transform, "Main" + i, Labels[i], 32, font,
                    new Vector2(0.5f, 0.5f), new Vector2(0, 128 - i * 64), new Vector2(560, 54),
                    "button_cyan", new Color(0.60f, 0.70f, 0.86f, 0.88f), Color.white,
                    () => OptionClicked?.Invoke(index));
                _options.Add(option);
                _optionBgs.Add(option.transform.parent.GetComponent<Image>());
            }

            _character = MakeTextAt(_root.transform, "MenuCharacter", "KNIGHT", 26, Palette.Magenta,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -276), new Vector2(900, 32));
            AddDepth(_character, new Color(0.05f, 0.01f, 0.04f, 0.9f));

            _hint = MakeTextAt(_root.transform, "MenuHint", "ENTER SELECT    ARROWS NAVIGATE    MOUSE CLICK", 22,
                Palette.A(Palette.Cyan, 0.75f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -336), new Vector2(1100, 30));

            SetSelection(0);
        }

        /// <summary>Framed chip with a leading icon and a right-aligned-free readout.</summary>
        Text MakeChip(Transform parent, string name, string icon, Color accent, Vector2 position, Vector2 size, Font font)
        {
            Image chip = MakeSliced(parent, name, "panel_dark", Color.white);
            Anchor(chip.rectTransform, new Vector2(0.5f, 0.5f), position, size);

            MakeIcon(chip.transform, "Icon", icon, accent, new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(32, 32));

            Text text = MakeText(chip.transform, "Value", "", 24, Color.white, TextAnchor.MiddleLeft, font);
            RectTransform rt = (RectTransform)text.transform;
            Stretch(rt);
            rt.offsetMin = new Vector2(50, 0);
            rt.offsetMax = new Vector2(-16, 0);
            return text;
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int best, int silver, string characterName)
        {
            _best.text = "BEST KILLS " + best.ToString("D3");
            _silver.text = "SILVER " + silver.ToString("D3");
            _character.text = "CHARACTER: " + (characterName ?? "KNIGHT");
        }

        public void SetSelection(int index)
        {
            Highlight(_options, index);
            for (int i = 0; i < _optionBgs.Count; i++)
            {
                bool selected = i == index;
                ApplyArt(_optionBgs[i], selected ? "button_gold" : "button_cyan",
                    selected ? Color.white : new Color(0.60f, 0.70f, 0.86f, 0.88f));
            }
        }

        public void Tick()
        {
            if (_hint == null || !IsVisible) return;
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            _hint.color = Palette.A(Palette.Cyan, blink);
        }
    }
}
