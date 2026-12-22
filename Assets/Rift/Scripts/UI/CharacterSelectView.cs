using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Character picker: a left column of character / weapon / passive cards, biome colour chips,
    /// tier pills and the huge molten-gold PLAY button along the bottom. The centre-right of the
    /// frame is deliberately empty so the spinning 3D warrior is never covered.
    /// The retired keystone / summoner members are kept for API compatibility only.
    /// </summary>
    public sealed class CharacterSelectView
    {
        /// <summary>Biome choices in selector order; index 0 is the default forest.</summary>
        public static readonly string[] BiomeNames =
        {
            "VERDANT / FOREST", "DESERT", "CRYSTAL CANYON", "ASHEN WASTES"
        };

        /// <summary>Tier choices in selector order; index + 1 is the stage count.</summary>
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
        int _keystoneIndex;
        int _summonerF;
        int _summonerV;
        int _focus; // 0 = none, 1 = biome, 2 = tier

        /// <summary>Raised with the character row index when clicked.</summary>
        public System.Action<int> RowClicked;
        /// <summary>Raised with the new biome index (see <see cref="BiomeNames"/>).</summary>
        public System.Action<int> BiomeChanged;
        /// <summary>Raised with the new tier index (see <see cref="TierNames"/>).</summary>
        public System.Action<int> TierChanged;
        /// <summary>Raised with the new keystone index (kept for API compatibility).</summary>
        public System.Action<int> KeystoneChanged;
        /// <summary>Raised with (keystone, summoner F, summoner V) whenever the loadout changes.</summary>
        public System.Action<int, int, int> LoadoutChanged;
        /// <summary>Raised by the big PLAY button; the Hud facade forwards it to the director.</summary>
        public System.Action PlayClicked;

        public int BiomeIndex => _biomeIndex;
        public int TierIndex => _tierIndex;
        public int KeystoneIndex => _keystoneIndex;
        public int SummonerF => _summonerF;
        public int SummonerV => _summonerV;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("CharactersRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            // No backdrop: the 3D warrior owns the centre-right of the screen.
            Image ribbon = MakeSliced(_root.transform, "CharRibbon", "banner", Color.white);
            TopLeft(ribbon.rectTransform, 24, -18, 520, 96);

            Text title = MakeHeadingAt(_root.transform, "CharTitle", "CHARACTERS", 38, Color.white,
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(title.rectTransform, 36, -34, 496, 54);
            AddGlow(title, Palette.Cyan);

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

            _weapon = MakeHeadingAt(weaponPanel.transform, "CharWeapon", "", 24, UiTheme.Text,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(500, 34));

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
                MakeClickable(chip, () =>
                {
                    _focus = 1;
                    SetBiome(index);
                });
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
                MakeClickable(pill, () =>
                {
                    _focus = 2;
                    SetTier(index);
                });
                _tierPills.Add(pill);

                Text label = MakeText(pill.transform, "Label", "TIER " + (i + 1), 17, Color.white,
                    TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)label.transform);
                label.fontStyle = FontStyle.Bold;
                _tierLabels.Add(label);
            }

            // Huge molten-gold primary CTA.
            Image play = UiPrimitives.Button(_root.transform, "PlayButton", "PLAY", font,
                new Vector2(524, 96), () => PlayClicked?.Invoke(), primary: true);
            Place(play.rectTransform, Vector2.zero, Vector2.zero, new Vector2(36, 18), new Vector2(524, 96));

            Text hint = MakeTextAt(_root.transform, "CharHint",
                "UP/DOWN CHARACTER   TAB BIOME/TIER   LEFT/RIGHT CHANGE   ENTER PLAY", 14,
                Palette.A(UiTheme.Text, 0.65f), TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(40, 224), new Vector2(520, 16));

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

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
            if (!visible) _focus = 0;
        }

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

            _count.text = count + " OPERATIVES   //   " + _biomeIndex + "-" + (_tierIndex + 1);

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

            _weapon.text = weapon != null
                ? "<  " + weapon.Name + "  >"
                : "<  RANDOM  >";
            RenderSelectors();
        }

        // ----------------------------------------------------------- selectors

        /// <summary>Sets the displayed biome / tier without raising the change callbacks.</summary>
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

        // The keystone / summoner systems are retired. The members stay so the Hud facade's
        // public loadout signatures keep working without any LoL type.
        const int SummonerCount = 1;
        const int KeystoneCount = 1;

        /// <summary>Sets the displayed keystone / summoner slots without raising the change callbacks.</summary>
        public void RefreshLoadout(int keystoneIndex, int summonerF, int summonerV)
        {
            _keystoneIndex = Wrap(keystoneIndex, KeystoneCount);
            _summonerF = Wrap(summonerF, SummonerCount);
            _summonerV = Wrap(summonerV, SummonerCount);
        }

        public void SetKeystone(int index)
        {
            _keystoneIndex = Wrap(index, KeystoneCount);
            KeystoneChanged?.Invoke(_keystoneIndex);
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        public void SetSummonerF(int index)
        {
            _summonerF = Wrap(index, SummonerCount);
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        public void SetSummonerV(int index)
        {
            _summonerV = Wrap(index, SummonerCount);
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        void CycleBiome(int delta) => SetBiome(_biomeIndex + delta);

        void CycleTier(int delta) => SetTier(_tierIndex + delta);

        static int Wrap(int value, int count) => ((value % count) + count) % count;

        void RenderSelectors()
        {
            if (_biomeChips.Count == 0) return;

            for (int i = 0; i < _biomeChips.Count; i++)
            {
                bool active = i == _biomeIndex;
                bool focused = active && _focus == 1;
                Color accent = BiomeColors[i];
                ApplyArt(_biomeChips[i], active ? "button_gold" : "panel_dark", Color.white);
                _biomeChips[i].color = active ? Color.white : new Color(1f, 1f, 1f, 0.7f);
                _biomeLabels[i].color = active ? UiTheme.Ink : Palette.A(accent, 0.95f);
                _biomeLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                _biomeLabels[i].text = (focused ? "> " : "") + BiomeShort[i];
            }

            for (int i = 0; i < _tierPills.Count; i++)
            {
                bool active = i == _tierIndex;
                bool focused = active && _focus == 2;
                ApplyArt(_tierPills[i], active ? "button_gold" : "panel_dark", Color.white);
                _tierPills[i].color = active ? Color.white : new Color(1f, 1f, 1f, 0.7f);
                _tierLabels[i].color = active ? UiTheme.Ink : UiTheme.TextDim;
                _tierLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                _tierLabels[i].text = (focused ? "> " : "") + "TIER " + (i + 1);
            }

            if (_loadout != null)
                _loadout.text = _characterName + "  //  " + _weaponName + "  //  " +
                    BiomeShort[_biomeIndex] + "  //  TIER " + (_tierIndex + 1);
        }

        /// <summary>Keyboard focus and left/right handling for the selectors; called from the Hud facade.</summary>
        public void Tick()
        {
            if (_root == null || !_root.activeSelf) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.tabKey.wasPressedThisFrame)
            {
                _focus = (_focus + 1) % 3;
                RenderSelectors();
                return;
            }

            if (_focus == 0) return;

            int direction = 0;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) direction = 1;
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) direction = -1;
            if (direction == 0) return;

            switch (_focus)
            {
                case 1: CycleBiome(direction); break;
                case 2: CycleTier(direction); break;
            }
        }
    }
}
