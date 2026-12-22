using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Megabonk-style main menu: a huge centred title, the primary stack in the middle of the
    /// screen, small utility nodes down the left edge and a run-record panel on the right.
    /// Nothing is dimmed - the orbiting 3D warrior turntable stays visible behind the chrome.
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
            _font = font;
            _root = MakeRect("MenuRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            // ---------------------------------------------------------- title
            Text title = MakeHeadingAt(_root.transform, "Title", "RIFT SURVIVORS", 64, Color.white,
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -44), new Vector2(1400, 86));
            AddGlow(title, Palette.Amber);

            Text sub = MakeHeadingAt(_root.transform, "Sub", "SUNLIT ARCADE DUNGEON", 22, Palette.Amber,
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -132), new Vector2(900, 30));

            // ------------------------------------------------ primary stack
            MenuButton(0, "PLAY", new Vector2(0, 92), new Vector2(430, 88), 36);
            MenuButton(1, "CHARACTERS", new Vector2(0, -8), new Vector2(380, 62), 28);
            MenuButton(2, "UNLOCKS", new Vector2(0, -82), new Vector2(380, 62), 28);

            // --------------------------------------------- left utility nodes
            MenuButton(3, "QUESTS", new Vector2(148, 300), new Vector2(232, 50), 20, true);
            MenuButton(4, "SETTINGS", new Vector2(148, 240), new Vector2(232, 50), 20, true);
            MenuButton(5, "QUIT", new Vector2(148, 180), new Vector2(232, 50), 20, true);

            // ------------------------------------------------ run record panel
            BuildRecordPanel(font);

            // --------------------------------------------------------- footer
            _character = MakeTextAt(_root.transform, "MenuCharacter", "KNIGHT", 22, Palette.Amber,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_character.rectTransform, Vector2.zero, Vector2.zero, new Vector2(28, 54), new Vector2(460, 28));
            AddDepth(_character, UiTheme.Ink);

            _hint = MakeTextAt(_root.transform, "MenuHint", "CLICK AN OPTION TO BEGIN", 15,
                Palette.A(Palette.Cyan, 0.8f), TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(28, 28), new Vector2(560, 24));

            Text version = MakeTextAt(_root.transform, "Version", "v" + Application.version + "   ·   NATIVE 1080P",
                14, Palette.A(UiTheme.Text, 0.5f), TextAnchor.MiddleRight, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(version.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 20), new Vector2(500, 20));

            SetSelection(0);
        }

        void MenuButton(int index, string label, Vector2 position, Vector2 size, int fontSize,
            bool leftNode = false)
        {
            Text option = MakeMenuRow(_root.transform, "Main" + index, label, fontSize, _font,
                leftNode ? new Vector2(0, 0.5f) : new Vector2(0.5f, 0.5f),
                position, size, "button_cyan", new Color(1f, 1f, 1f, 0.92f), UiTheme.Text,
                () => OptionClicked?.Invoke(index));

            _options.Add(option);
            _optionBgs.Add(option.transform.parent.GetComponent<Image>());
        }

        Font _font;
        Text _operative;
        Text _mode;

        void BuildRecordPanel(Font font)
        {
            Image panel = MakeSliced(_root.transform, "RecordPanel", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(panel.rectTransform, new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-28, -110), new Vector2(360, 292));

            Text header = MakeHeadingAt(panel.transform, "RecordTitle", "RUN RECORD", 24, UiTheme.Accent,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(320, 30));
            AddDepth(header, UiTheme.Ink, false);

            RectTransform rule = MakeRect("Rule", panel.transform);
            Place(rule, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(320, 2));
            rule.gameObject.AddComponent<Image>().color = Palette.A(UiTheme.Accent, 0.45f);

            _best = RecordRow(panel.transform, font, "BEST KILLS", 0, UiTheme.Cyan);
            _silver = RecordRow(panel.transform, font, "SILVER", 1, new Color(0.84f, 0.90f, 1f));
            _operative = RecordRow(panel.transform, font, "OPERATIVE", 2, Palette.Amber);
            _mode = RecordRow(panel.transform, font, "MODE", 3, Palette.Lime);

            Text footer = MakeTextAt(panel.transform, "RecordFooter", "LOCAL RECORD  ·  NO RANK", 12,
                Palette.A(UiTheme.Text, 0.45f), TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(footer.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 12), new Vector2(320, 18));
        }

        Text RecordRow(Transform parent, Font font, string label, int row, Color color)
        {
            float y = -74 - row * 42;
            Text key = MakeTextAt(parent, label + "Key", label, 15, Palette.A(UiTheme.Text, 0.6f),
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(key.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, y), new Vector2(170, 30));

            Text value = MakeTextAt(parent, label + "Value", "-", UiTheme.Num, color,
                TextAnchor.MiddleRight, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(value.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, y), new Vector2(160, 30));
            value.fontStyle = FontStyle.Bold;
            AddDepth(value, UiTheme.Ink, false);
            return value;
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int best, int silver, string characterName)
        {
            _best.text = best.ToString("D3");
            _silver.text = silver.ToString("D3");
            _character.text = "OPERATIVE:  " + (characterName ?? "KNIGHT");
            if (_operative != null) _operative.text = characterName ?? "KNIGHT";
            if (_mode != null) _mode.text = "ENDLESS";
        }

        public void SetSelection(int index)
        {
            for (int i = 0; i < _options.Count; i++)
            {
                bool selected = i == index;
                _options[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
                _options[i].color = selected ? UiTheme.Ink : UiTheme.Text;
                ApplyArt(_optionBgs[i], selected ? "button_gold" : "button_cyan", Color.white);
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
