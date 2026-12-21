using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Main menu: a left-anchored arcade stack (title, six chunky entries, character line)
    /// so the lit 3D warrior turntable keeps the centre and right of the screen unobstructed.
    /// </summary>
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

            // Left scrim only: the centre and right stay clear so the spinning warrior reads.
            RectTransform scrim = MakePanel("MenuScrim", _root.transform, new Color(0.008f, 0.010f, 0.028f, 0.55f));
            RectTransform scrimRt = scrim;
            scrimRt.anchorMin = new Vector2(0f, 0f);
            scrimRt.anchorMax = new Vector2(0.34f, 1f);
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;

            // Title block, top-left of the stack.
            Image ribbon = MakeSliced(_root.transform, "TitleRibbon", "banner", Color.white);
            TopLeft(ribbon.rectTransform, 32, -26, 520, 110);

            Text title = MakeHeadingAt(_root.transform, "Title", "RIFT SURVIVORS", 50, Color.white,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(title.rectTransform, 56, -44, 480, 64);
            AddGlow(title, Palette.Magenta);

            Text sub = MakeHeadingAt(_root.transform, "Sub", "3D HORDE PROTOCOL", 22, Palette.Cyan,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(sub.rectTransform, 58, -112, 470, 30);

            // Compact meta chips, top-right corner.
            _best = MakeChip(_root.transform, "MenuBest", "icon_boss", Palette.Amber,
                new Vector2(1, 1), new Vector2(-24, -24), new Vector2(330, 42), font);
            _best.alignment = TextAnchor.MiddleLeft;
            _silver = MakeChip(_root.transform, "MenuSilver", "icon_silver", new Color(0.82f, 0.90f, 1f),
                new Vector2(1, 1), new Vector2(-24, -74), new Vector2(330, 42), font);
            foreach (Text chip in new[] { _best, _silver })
            {
                var chipRt = (RectTransform)chip.transform.parent;
                chipRt.pivot = new Vector2(1, 1);
            }

            for (int i = 0; i < Labels.Length; i++)
            {
                int index = i;
                Text option = MakeMenuRow(_root.transform, "Main" + i, Labels[i], 30, font,
                    new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(440, 58),
                    "button_cyan", new Color(0.60f, 0.70f, 0.86f, 0.88f), Color.white,
                    () => OptionClicked?.Invoke(index));
                RectTransform row = (RectTransform)option.transform.parent;
                Place(row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 140 - i * 70), new Vector2(440, 58));
                _options.Add(option);
                _optionBgs.Add(option.transform.parent.GetComponent<Image>());
            }

            _character = MakeTextAt(_root.transform, "MenuCharacter", "KNIGHT", 24, Palette.Magenta,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_character.rectTransform, Vector2.zero, Vector2.zero, new Vector2(44, 46), new Vector2(460, 30));
            AddDepth(_character, new Color(0.05f, 0.01f, 0.04f, 0.9f));

            _hint = MakeTextAt(_root.transform, "MenuHint", "ENTER SELECT    ARROWS NAVIGATE    MOUSE CLICK", 16,
                Palette.A(Palette.Cyan, 0.75f), TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(44, 16), new Vector2(520, 24));

            SetSelection(0);
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int best, int silver, string characterName)
        {
            _best.text = "BEST KILLS  " + best.ToString("D3");
            _silver.text = "SILVER  " + silver.ToString("D3");
            _character.text = "CHARACTER:  " + (characterName ?? "KNIGHT");
        }

        public void SetSelection(int index)
        {
            Highlight(_options, index);
            for (int i = 0; i < _optionBgs.Count; i++)
            {
                bool selected = i == index;
                ApplyArt(_optionBgs[i], selected ? "button_gold" : "button_cyan",
                    selected ? Color.white : new Color(0.60f, 0.70f, 0.86f, 0.88f));
                _options[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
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
