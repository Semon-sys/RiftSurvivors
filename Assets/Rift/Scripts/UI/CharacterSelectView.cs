using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Character picker: a left column of character / weapon / passive cards, biome colour chips,
    /// tier pills, BACK button and the huge molten-gold PLAY button along the bottom. The
    /// centre-right of the frame stays clear so the spinning 3D model is never covered.
    /// 100% mouse-driven.
    /// </summary>
    public sealed class CharacterSelectView
    {
        public static readonly string[] BiomeNames =
        {
            "VERDANT / FOREST", "DESERT", "CRYSTAL CANYON", "ASHEN WASTES"
        };

        public static readonly string[] TierNames =
        {
            "TIER 1 - 1 STAGE", "TIER 2 - 2 STAGES", "TIER 3 - 3 STAGES"
        };

        static readonly string[] BiomeShort = { "FOREST", "DESERT", "CANYON", "ASHEN" };
        static readonly Color[] BiomeColors =
        {
            new Color(0.30f, 0.82f, 0.36f), new Color(0.94f, 0.68f, 0.22f),
            new Color(0.55f, 0.48f, 1.00f), new Color(0.82f, 0.34f, 0.36f)
        };

        readonly List<Text> _rows = new List<Text>();
        readonly List<RectTransform> _rowRoots = new List<RectTransform>();
        readonly List<Image> _biomeChips = new List<Image>();
        readonly List<Text> _biomeLabels = new List<Text>();
        readonly List<Image> _tierPills = new List<Image>();
        readonly List<Text> _tierLabels = new List<Text>();

        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _details;
        Text _weapon;
        Text _count;
        Text _loadout;

        string _characterName = "-";
        string _weaponName = "RANDOM";

        int _biomeIndex;
        int _tierIndex;

        public System.Action<int> RowClicked;
        public System.Action<int> BiomeChanged;
        public System.Action<int> TierChanged;
        public System.Action<int> WeaponCycleClicked;
        public System.Action PlayClicked;
        public System.Action BackClicked;

        public int BiomeIndex => _biomeIndex;
        public int TierIndex => _tierIndex;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("CharactersRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            Image ribbon = MakeSliced(_root.transform, "CharRibbon", "banner", Color.white);
            TopLeft(ribbon.rectTransform, 24, -18, 520, 96);

            Text title = MakeHeadingAt(_root.transform, "CharTitle", "CHARACTERS", 38, Color.white,
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(title.rectTransform, 36, -34, 496, 54);
            AddGlow(title, Palette.Cyan);

            // Top-right BACK button (mouse-only navigation).
            Image backBtn = UiPrimitives.Button(_root.transform, "CharBack", "BACK", font,
                new Vector2(180, 56), () => BackClicked?.Invoke(), primary: false);
            Place(backBtn.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(180, 56));

            _count = MakeTextAt(_root.transform, "CharCount", "", 18, Palette.A(Palette.Cyan, 0.8f),
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(_count.rectTransform, 44, -118, 500, 26);

            // ---------------------------------------------------- character card
            Image charPanel = MakeSliced(_root.transform, "CharacterPanel", "panel_dark", Color.white);
            TopLeft(charPanel.rectTransform, 36, -150, 524, 390);

            Text charHeader = MakeHeadingAt(charPanel.transform, "CharacterHeader", "CHARACTER", 22,
                UiTheme.Accent, TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(charHeader.rectTransform, 20, -16, 480, 28);
            _rowsRoot = charPanel.transform;

            // ------------------------------------------------------- weapon card
            Image weaponPanel = MakeSliced(_root.transform, "WeaponPanel", "panel_dark", Color.white);
            TopLeft(weaponPanel.rectTransform, 36, -552, 524, 92);
            Text weaponHeader = MakeHeadingAt(weaponPanel.transform, "WeaponHeader", "STARTING WEAPON", 18,
                UiTheme.Accent, TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(weaponHeader.rectTransform, 20, -14, 480, 24);

            MakeMenuRow(weaponPanel.transform, "WeaponPrev", "<", 24, font,
                new Vector2(0, 0), new Vector2(46, 28), new Vector2(56, 36),
                "button_cyan", Color.white, UiTheme.Text, () => WeaponCycleClicked?.Invoke(-1),
                TextAnchor.MiddleCenter, 0f);

            _weapon = MakeHeadingAt(weaponPanel.transform, "CharWeapon", "", 22, UiTheme.Text,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(360, 34));

            MakeMenuRow(weaponPanel.transform, "WeaponNext", ">", 24, font,
                new Vector2(1, 0), new Vector2(-46, 28), new Vector2(56, 36),
                "button_cyan", Color.white, UiTheme.Text, () => WeaponCycleClicked?.Invoke(1),
                TextAnchor.MiddleCenter, 0f);

            // ------------------------------------------------------ passive card
            Image passivePanel = MakeSliced(_root.transform, "PassivePanel", "panel_dark", Color.white);
            TopLeft(passivePanel.rectTransform, 36, -656, 524, 188);
            Text passiveHeader = MakeHeadingAt(passivePanel.transform, "PassiveHeader", "PASSIVE", 18,
                UiTheme.Accent, TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(passiveHeader.rectTransform, 20, -14, 480, 24);

            _details = MakeTextAt(passivePanel.transform, "CharDetails", "", 16, UiTheme.Text,
                TextAnchor.UpperLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_details.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(20, -48), new Vector2(484, 116));
            _details.horizontalOverflow = HorizontalWrapMode.Wrap;
            _details.verticalOverflow = VerticalWrapMode.Truncate;
            _details.supportRichText = true;

            _loadout = MakeTextAt(passivePanel.transform, "CharLoadout", "", 14, Palette.A(Palette.Amber, 0.9f),
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_loadout.rectTransform, new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(20, 12), new Vector2(484, 20));
            _loadout.horizontalOverflow = HorizontalWrapMode.Overflow;

            // --------------------------------------------- bottom selector strip
            for (int i = 0; i < BiomeNames.Length; i++)
            {
                int index = i;
                Image chip = MakeRect("Biome" + i, _root.transform).gameObject.AddComponent<Image>();
                Place(chip.rectTransform, Vector2.zero, Vector2.zero,
                    new Vector2(40 + i * 132, 176), new Vector2(124, 38));
                ApplyArt(chip, "panel_dark", Color.white);
                chip.raycastTarget = true;
                MakeClickable(chip, () => SetBiome(index));
                _biomeChips.Add(chip);

                Text label = MakeText(chip.transform, "Label", BiomeShort[i], 16, Color.white,
                    TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)label.transform);
                label.fontStyle = FontStyle.Bold;
                _biomeLabels.Add(label);
            }

            for (int i = 0; i < TierNames.Length; i++)
            {
                int index = i;
                Image pill = MakeRect("Tier" + i, _root.transform).gameObject.AddComponent<Image>();
                Place(pill.rectTransform, Vector2.zero, Vector2.zero,
                    new Vector2(40 + i * 168, 130), new Vector2(158, 36));
                ApplyArt(pill, "panel_dark", Color.white);
                pill.raycastTarget = true;
                MakeClickable(pill, () => SetTier(index));
                _tierPills.Add(pill);

                Text label = MakeText(pill.transform, "Label", "TIER " + (i + 1), 17, Color.white,
                    TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)label.transform);
                label.fontStyle = FontStyle.Bold;
                _tierLabels.Add(label);
            }

            Image play = UiPrimitives.Button(_root.transform, "PlayButton", "PLAY", font,
                new Vector2(524, 96), () => PlayClicked?.Invoke(), primary: true);
            Place(play.rectTransform, Vector2.zero, Vector2.zero, new Vector2(36, 18), new Vector2(524, 96));

            Text hint = MakeTextAt(_root.transform, "CharHint",
                "CLICK CHARACTER, WEAPON, BIOME & TIER", 12,
                Palette.A(UiTheme.Text, 0.65f), TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(40, 216), new Vector2(520, 14));

            EnsureRows(CharacterDatabase.All.Count);
            RenderSelectors();
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeMenuRow(_rowsRoot, "Char" + i, "", 19, _font,
                    new Vector2(0, 1), new Vector2(262, -52 - i * 33), new Vector2(492, 30),
                    "button_cyan", new Color(1f, 1f, 1f, 0.55f), UiTheme.Text,
                    () => RowClicked?.Invoke(i), TextAnchor.MiddleLeft, 12f);
                _rows.Add(row);
                _rowRoots.Add((RectTransform)row.transform.parent);
            }
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int characterIndex, int weaponIndex, List<WeaponDefinition> weapons)
        {
            int count = CharacterDatabase.All.Count;
            EnsureRows(count);

            for (int i = 0; i < _rows.Count; i++)
            {
                CharacterDefinition c = i < count ? CharacterDatabase.All[i] : null;
                _rowRoots[i].gameObject.SetActive(c != null);
                _rows[i].text = c != null ? (i + 1) + ".  " + c.Name : "";
            }

            for (int i = 0; i < _rowRoots.Count; i++)
            {
                var bg = _rowRoots[i].GetComponent<Image>();
                if (bg == null) continue;
                bool isSelected = i == characterIndex;
                ApplyArt(bg, isSelected ? "button_gold" : "button_cyan",
                    isSelected ? Color.white : new Color(1f, 1f, 1f, 0.55f));
                _rows[i].color = isSelected ? UiTheme.Ink : UiTheme.Text;
                _rows[i].fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal;
            }

            _count.text = count + " OPERATIVES   //   " + BiomeShort[_biomeIndex] + "  T" + (_tierIndex + 1);

            WeaponDefinition weapon = weapons != null && weapons.Count > 0
                ? weapons[Mathf.Clamp(weaponIndex, 0, weapons.Count - 1)]
                : null;
            _weaponName = weapon != null ? weapon.Name : "RANDOM";

            if (count == 0)
            {
                _characterName = "-";
                RenderSelectors();
                return;
            }

            CharacterDefinition selected = CharacterDatabase.All[Mathf.Clamp(characterIndex, 0, count - 1)];
            _characterName = selected.Name;
            string tag = "<color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Cyan) + ">";
            string warm = "<color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Accent) + ">";
            string end = "</color>";
            _details.text =
                "<size=22><b>" + selected.Name.ToUpperInvariant() + "</b></size>   " + selected.Ability + "\n" +
                warm + "HP" + end + " " + (selected.HpBonus >= 0 ? "+" : "") + selected.HpBonus +
                "   " + warm + "SPD" + end + " x" + selected.SpeedMult.ToString("0.00") +
                "   " + warm + "DMG" + end + " x" + selected.DamageMult.ToString("0.00") + "\n" +
                warm + "FIRE" + end + " x" + selected.FireRateMult.ToString("0.00") +
                "   " + warm + "CRIT" + end + " +" + Mathf.RoundToInt(selected.CritBonus * 100) + "%\n" +
                tag + selected.Description + end;

            _weapon.text = _weaponName;
            RenderSelectors();
        }

        public void RefreshSelectors(int biomeIndex, int tierIndex)
        {
            _biomeIndex = Mathf.Clamp(biomeIndex, 0, BiomeNames.Length - 1);
            _tierIndex = Mathf.Clamp(tierIndex, 0, TierNames.Length - 1);
            RenderSelectors();
        }

        public void SetBiome(int index)
        {
            _biomeIndex = Wrap(index, BiomeNames.Length);
            RenderSelectors();
            BiomeChanged?.Invoke(_biomeIndex);
        }

        public void SetTier(int index)
        {
            _tierIndex = Wrap(index, TierNames.Length);
            RenderSelectors();
            TierChanged?.Invoke(_tierIndex);
        }

        static int Wrap(int value, int count) => ((value % count) + count) % count;

        void RenderSelectors()
        {
            if (_biomeChips.Count == 0) return;

            for (int i = 0; i < _biomeChips.Count; i++)
            {
                bool active = i == _biomeIndex;
                Color accent = BiomeColors[i];
                ApplyArt(_biomeChips[i], active ? "button_gold" : "panel_dark", Color.white);
                _biomeChips[i].color = active ? Color.white : new Color(1f, 1f, 1f, 0.7f);
                _biomeLabels[i].color = active ? UiTheme.Ink : Palette.A(accent, 0.95f);
                _biomeLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                _biomeLabels[i].text = BiomeShort[i];
            }

            for (int i = 0; i < _tierPills.Count; i++)
            {
                bool active = i == _tierIndex;
                ApplyArt(_tierPills[i], active ? "button_gold" : "panel_dark", Color.white);
                _tierPills[i].color = active ? Color.white : new Color(1f, 1f, 1f, 0.7f);
                _tierLabels[i].color = active ? UiTheme.Ink : UiTheme.TextDim;
                _tierLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                _tierLabels[i].text = "TIER " + (i + 1);
            }

            if (_loadout != null)
                _loadout.text = _characterName + "  //  " + _weaponName + "  //  " +
                    BiomeShort[_biomeIndex] + "  //  TIER " + (_tierIndex + 1);
        }

        /// <summary>Mouse-only frontend: keyboard menu navigation is intentionally disabled.</summary>
        public void Tick()
        {
        }
    }
}
