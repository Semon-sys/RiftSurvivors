using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Main menu: a left-docked arcade stack (title ribbon, six chunky entries, character line)
    /// inside the left 28-30% of the frame. The right 70% carries no dimmer and no panel, so the
    /// lit 3D warrior turntable reads completely unobstructed. Top-right holds only the silver
    /// and best-kills pills.
    /// </summary>
    public sealed class MainMenuView
    {
        public static readonly string[] Labels = { "PLAY", "CHARACTERS", "UNLOCKS", "QUESTS", "SETTINGS", "QUIT" };

        /// <summary>Share of the screen owned by the dock; the other 70% stays clear.</summary>
        public const float DockFraction = 0.292f;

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

            // Left dock only: 29.2% wide. Nothing is drawn over the warrior's side.
            Image dock = MakeSliced(_root.transform, "MenuDock", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            RectTransform dockRt = dock.rectTransform;
            dockRt.anchorMin = new Vector2(0f, 0f);
            dockRt.anchorMax = new Vector2(DockFraction, 1f);
            dockRt.offsetMin = Vector2.zero;
            dockRt.offsetMax = Vector2.zero;

            // Gold seam on the dock's right edge, the only thing at the 30% line.
            Image seam = MakeSliced(_root.transform, "DockSeam", "panel_well", Color.white);
            Place(seam.rectTransform, new Vector2(DockFraction, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 0), new Vector2(10, 1080));

            // Title block, top-left of the stack.
            Image ribbon = MakeSliced(_root.transform, "TitleRibbon", "banner", Color.white);
            TopLeft(ribbon.rectTransform, 28, -24, 500, 108);

            Text title = MakeHeadingAt(_root.transform, "Title", "RIFT SURVIVORS", 42, Color.white,
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(title.rectTransform, 44, -42, 468, 58);
            AddGlow(title, Palette.Amber);

            Text sub = MakeHeadingAt(_root.transform, "Sub", "SUNLIT ARCADE DUNGEON", 19, Palette.Cyan,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(sub.rectTransform, 46, -112, 460, 28);

            // Meta pills: silver then best kills, top-right, nothing else.
            _silver = MakeChip(_root.transform, "MenuSilver", "icon_silver", new Color(0.82f, 0.90f, 1f),
                new Vector2(1, 1), new Vector2(-24, -24), new Vector2(300, 44), font);
            _best = MakeChip(_root.transform, "MenuBest", "icon_boss", Palette.Amber,
                new Vector2(1, 1), new Vector2(-24, -76), new Vector2(300, 44), font);
            foreach (Text chip in new[] { _silver, _best })
            {
                var chipRt = (RectTransform)chip.transform.parent;
                chipRt.pivot = new Vector2(1, 1);
            }

            float y = -172f;
            for (int i = 0; i < Labels.Length; i++)
            {
                int index = i;
                bool primary = i == 0;
                float height = primary ? 86f : 58f;
                Text option = MakeMenuRow(_root.transform, "Main" + i, Labels[i], primary ? 32 : 28, font,
                    new Vector2(0, 1), new Vector2(280, y), new Vector2(480, height),
                    primary ? "button_gold" : "button_cyan",
                    primary ? Color.white : new Color(1f, 1f, 1f, 0.92f),
                    primary ? UiTheme.Ink : UiTheme.Text,
                    () => OptionClicked?.Invoke(index));
                _options.Add(option);
                _optionBgs.Add(option.transform.parent.GetComponent<Image>());

                // MakeMenuRow centres the pivot; pin it top-left so y is the row's top edge.
                RectTransform row = (RectTransform)option.transform.parent;
                row.pivot = new Vector2(0f, 1f);
                row.anchoredPosition = new Vector2(40f, y);
                y -= height + 12f;
            }

            _character = MakeTextAt(_root.transform, "MenuCharacter", "KNIGHT", 24, Palette.Amber,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_character.rectTransform, Vector2.zero, Vector2.zero, new Vector2(44, 72), new Vector2(468, 30));
            AddDepth(_character, UiTheme.Ink);

            _hint = MakeTextAt(_root.transform, "MenuHint", "ENTER SELECT    ARROWS NAVIGATE    MOUSE CLICK", 15,
                Palette.A(Palette.Cyan, 0.8f), TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(44, 34), new Vector2(520, 24));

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
            for (int i = 0; i < _options.Count; i++)
            {
                bool selected = i == index;
                bool primary = i == 0;

                _options[i].fontStyle = selected || primary ? FontStyle.Bold : FontStyle.Normal;
                _options[i].color = primary ? UiTheme.Ink
                    : selected ? UiTheme.Accent
                    : UiTheme.Text;

                ApplyArt(_optionBgs[i],
                    primary ? (selected ? "button_gold_hover" : "button_gold")
                    : selected ? "button_cyan_hover"
                    : "button_cyan",
                    Color.white);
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
