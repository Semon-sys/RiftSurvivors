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
    /// Character picker: a roster column on the left, a stats slab on the right and the
    /// biome / tier selectors at the bottom left, leaving the centre clear for the turntable.
    /// The retired keystone / summoner loadout members are kept for API compatibility.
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

        readonly List<Text> _rows = new List<Text>();
        readonly List<RectTransform> _rowRoots = new List<RectTransform>();
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _details;
        Text _weapon;
        Text _count;
        Text _biomeRow;
        Text _tierRow;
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
        /// <summary>Raised with the new keystone index (0-5, see KeystoneDatabase).</summary>
        public System.Action<int> KeystoneChanged;
        /// <summary>Raised with (keystone, summoner F, summoner V) whenever the loadout changes.</summary>
        public System.Action<int, int, int> LoadoutChanged;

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
            MakeBackdrop(_root.transform, new Color(0.008f, 0.010f, 0.028f, 0.72f));

            // Title banner, top centre.
            Image ribbon = MakeSliced(_root.transform, "CharRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 424), new Vector2(660, 104));

            Text title = MakeHeadingAt(_root.transform, "CharTitle", "CHARACTERS", 46, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 428), new Vector2(1200, 80));
            AddGlow(title, Palette.Cyan);

            _count = MakeTextAt(_root.transform, "CharCount", "", 20, Palette.A(Palette.Cyan, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 352), new Vector2(600, 30));

            _rowsRoot = MakeRect("CharRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            // Left roster slab.
            Image rosterPanel = MakeSliced(_root.transform, "RosterPanel", "panel_dark", Color.white);
            Anchor(rosterPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-690, -40), new Vector2(470, 540));

            MakeHeadingAt(rosterPanel.transform, "RosterTitle", "OPERATIVES", 24, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(420, 30));

            // Right stats slab, clear of the centre turntable.
            Image detailsPanel = MakeSliced(_root.transform, "DetailsPanel", "panel_wood", Color.white);
            Anchor(detailsPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(690, 90), new Vector2(470, 460));

            _details = MakeTextAt(_root.transform, "CharDetails", "", 20, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0.5f, 0.5f), new Vector2(690, 95), new Vector2(420, 400));
            _details.horizontalOverflow = HorizontalWrapMode.Wrap;
            _details.verticalOverflow = VerticalWrapMode.Overflow;
            _details.supportRichText = true;

            _weapon = MakeHeadingAt(_root.transform, "CharWeapon", "", 24, Palette.Lime, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(690, -170), new Vector2(460, 36));

            // Biome and tier selectors: click cycles, Tab focuses, left/right changes the focused one.
            _biomeRow = MakeMenuRow(_root.transform, "CharBiome", "", 22, font,
                new Vector2(0.5f, 0.5f), new Vector2(-690, -380), new Vector2(470, 58),
                "button_cyan", new Color(0.55f, 0.66f, 0.82f, 0.9f), Color.white,
                () => { _focus = 1; CycleBiome(1); });

            _tierRow = MakeMenuRow(_root.transform, "CharTier", "", 22, font,
                new Vector2(0.5f, 0.5f), new Vector2(-690, -450), new Vector2(470, 58),
                "button_cyan", new Color(0.55f, 0.66f, 0.82f, 0.9f), Color.white,
                () => { _focus = 2; CycleTier(1); });

            // One-line pre-game summary: character, starting weapon, biome and tier.
            _loadout = MakeTextAt(_root.transform, "CharLoadout", "", 16, Palette.Amber, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(690, -436), new Vector2(460, 70));
            _loadout.horizontalOverflow = HorizontalWrapMode.Wrap;

            MakeTextAt(_root.transform, "CharHint",
                "UP/DOWN CHARACTER    LEFT/RIGHT WEAPON    TAB FOCUS    ENTER CONFIRM    ESC BACK", 17,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -512), new Vector2(1600, 26));

            EnsureRows(CharacterDatabase.All.Count);
            RenderSelectors();
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeMenuRow(_rowsRoot, "Char" + i, "", 24, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(-690, 178 - i * 50), new Vector2(420, 44),
                    "button_cyan", new Color(0.5f, 0.6f, 0.76f, 0.55f), Color.white,
                    () => RowClicked?.Invoke(i), TextAnchor.MiddleLeft, 20f);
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

            Highlight(_rows, characterIndex);
            for (int i = 0; i < _rowRoots.Count; i++)
            {
                var bg = _rowRoots[i].GetComponent<Image>();
                if (bg == null) continue;
                bool isSelected = i == characterIndex;
                ApplyArt(bg, isSelected ? "button_gold" : "button_cyan",
                    isSelected ? Color.white : new Color(0.5f, 0.6f, 0.76f, 0.55f));
            }

            _count.text = count + " OPERATIVES   //   " + _biomeIndex.ToString() + "-" + (_tierIndex + 1);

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
            string tag = "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Cyan) + ">";
            string warm = "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Amber) + ">";
            string end = "</color>";
            _details.text =
                "<size=28><b>" + selected.Name.ToUpperInvariant() + "</b></size>\n" +
                tag + "ABILITY" + end + "  " + selected.Ability + "\n\n" +
                selected.Description + "\n\n" +
                warm + "MAX HP" + end + "  " + (selected.HpBonus >= 0 ? "+" : "") + selected.HpBonus +
                "     " + warm + "SPEED" + end + "  x" + selected.SpeedMult.ToString("0.00") + "\n" +
                warm + "DAMAGE" + end + "  x" + selected.DamageMult.ToString("0.00") +
                "     " + warm + "FIRE" + end + "  x" + selected.FireRateMult.ToString("0.00") + "\n" +
                warm + "CRIT" + end + "  +" + Mathf.RoundToInt(selected.CritBonus * 100) + "%";

            _weapon.text = weapon != null
                ? "STARTING WEAPON:  < " + weapon.Name + " >"
                : "STARTING WEAPON:  RANDOM";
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

        // The keystone / summoner systems are retired. The slots stay as int members so the
        // Hud facade's public loadout signatures keep working without any LoL type.
        const int SummonerCount = 1;
        const int KeystoneCount = 1;

        /// <summary>Sets the displayed keystone / summoner slots without raising the change callbacks.</summary>
        public void RefreshLoadout(int keystoneIndex, int summonerF, int summonerV)
        {
            _keystoneIndex = Wrap(keystoneIndex, KeystoneCount);
            _summonerF = Wrap(summonerF, SummonerCount);
            _summonerV = Wrap(summonerV, SummonerCount);
            RenderSelectors();
        }

        public void SetKeystone(int index)
        {
            _keystoneIndex = Wrap(index, KeystoneCount);
            RenderSelectors();
            KeystoneChanged?.Invoke(_keystoneIndex);
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        public void SetSummonerF(int index)
        {
            _summonerF = Wrap(index, SummonerCount);
            RenderSelectors();
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        public void SetSummonerV(int index)
        {
            _summonerV = Wrap(index, SummonerCount);
            RenderSelectors();
            LoadoutChanged?.Invoke(_keystoneIndex, _summonerF, _summonerV);
        }

        void CycleBiome(int delta) => SetBiome(_biomeIndex + delta);

        void CycleTier(int delta) => SetTier(_tierIndex + delta);

        static int Wrap(int value, int count) => ((value % count) + count) % count;

        void RenderSelectors()
        {
            if (_biomeRow == null) return;
            _biomeRow.text = (_focus == 1 ? "> " : "") + "BIOME    <  " + BiomeNames[_biomeIndex] + "  >";
            _biomeRow.color = _focus == 1 ? Palette.Amber : Palette.A(Palette.Cyan, 0.9f);
            _tierRow.text = (_focus == 2 ? "> " : "") + "TIER      <  " + TierNames[_tierIndex] + "  >";
            _tierRow.color = _focus == 2 ? Palette.Amber : Palette.A(Palette.Violet, 0.9f);

            if (_loadout != null)
                _loadout.text = _characterName + "\n" + _weaponName + "\n" + BiomeNames[_biomeIndex] + "  //  " + TierNames[_tierIndex];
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
