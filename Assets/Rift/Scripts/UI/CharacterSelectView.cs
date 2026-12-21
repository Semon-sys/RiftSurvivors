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
    /// Character picker: a dynamically built row per entry in <see cref="CharacterDatabase"/>,
    /// a framed details panel, and the biome / tier selectors for the next run. The retired
    /// keystone / summoner loadout members are kept for API compatibility with the Hud facade.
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
        int _summonerV = (int)SummonerSpellId.Bulwark;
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
            var backdrop = _root.AddComponent<Image>();
            backdrop.color = new Color(0.008f, 0.010f, 0.028f, 0.72f);
            backdrop.raycastTarget = false;

            Image ribbon = MakeSliced(_root.transform, "CharRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 352), new Vector2(760, 104));

            Text title = MakeHeadingAt(_root.transform, "CharTitle", Spaced("CHARACTERS"), 54, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 358), new Vector2(1200, 80));
            AddGlow(title, Palette.Cyan);

            _count = MakeTextAt(_root.transform, "CharCount", "", 22, Palette.A(Palette.Cyan, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 276), new Vector2(600, 30));

            _rowsRoot = MakeRect("CharRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            // Left roster column sits in its own slab.
            Image rosterPanel = MakeSliced(_root.transform, "RosterPanel", "panel_dark", Color.white);
            Anchor(rosterPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-620, 45), new Vector2(470, 460));

            // Right details slab, pushed clear of the centre so the turntable character stays visible.
            Image detailsPanel = MakeSliced(_root.transform, "DetailsPanel", "panel_wood", Color.white);
            Anchor(detailsPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(470, 140), new Vector2(720, 320));

            _details = MakeTextAt(_root.transform, "CharDetails", "", 22, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0.5f, 0.5f), new Vector2(470, 145), new Vector2(640, 260));
            _details.horizontalOverflow = HorizontalWrapMode.Wrap;

            _weapon = MakeHeadingAt(_root.transform, "CharWeapon", "", 26, Palette.Lime, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(470, -198), new Vector2(700, 36));

            // Biome and tier selectors: click cycles, Tab focuses, left/right changes the focused one.
            _biomeRow = MakeMenuRow(_root.transform, "CharBiome", "", 22, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -352), new Vector2(620, 38),
                "button_cyan", new Color(0.55f, 0.66f, 0.82f, 0.9f), Color.white,
                () => { _focus = 1; CycleBiome(1); });

            _tierRow = MakeMenuRow(_root.transform, "CharTier", "", 22, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -396), new Vector2(620, 38),
                "button_cyan", new Color(0.55f, 0.66f, 0.82f, 0.9f), Color.white,
                () => { _focus = 2; CycleTier(1); });

            // One-line pre-game summary: character, starting weapon, biome and tier.
            _loadout = MakeTextAt(_root.transform, "CharLoadout", "", 18, Palette.Amber, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -440), new Vector2(1500, 26));

            MakeTextAt(_root.transform, "CharHint",
                "UP/DOWN CHARACTER   LEFT/RIGHT WEAPON   TAB FOCUS   ENTER CONFIRM   ESC BACK", 17,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -478), new Vector2(1600, 26));

            EnsureRows(CharacterDatabase.All.Count);
            RenderSelectors();
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeMenuRow(_rowsRoot, "Char" + i, "", 26, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(-620, 214 - i * 50), new Vector2(430, 42),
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
            _count.text = count + " OPERATIVES";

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
            _details.text =
                selected.Name + "\n" +
                "ABILITY: " + selected.Ability + "\n\n" +
                selected.Description + "\n\n" +
                "MAX HP  " + (selected.HpBonus >= 0 ? "+" : "") + selected.HpBonus + "\n" +
                "SPEED   x" + selected.SpeedMult.ToString("0.00") + "\n" +
                "DAMAGE  x" + selected.DamageMult.ToString("0.00") + "\n" +
                "FIRE    x" + selected.FireRateMult.ToString("0.00") + "\n" +
                "CRIT    +" + Mathf.RoundToInt(selected.CritBonus * 100) + "%";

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

        static readonly int SummonerCount = System.Enum.GetValues(typeof(SummonerSpellId)).Length;
        static int KeystoneCount => Mathf.Max(1, KeystoneDatabase.All.Count);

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
            _biomeRow.text = (_focus == 1 ? "> " : "") + "BIOME:  < " + BiomeNames[_biomeIndex] + " >";
            _biomeRow.color = _focus == 1 ? Palette.Amber : Palette.A(Palette.Cyan, 0.9f);
            _tierRow.text = (_focus == 2 ? "> " : "") + "TIER:  < " + TierNames[_tierIndex] + " >";
            _tierRow.color = _focus == 2 ? Palette.Amber : Palette.A(Palette.Violet, 0.9f);

            if (_loadout != null)
                _loadout.text = "LOADOUT:  " + _characterName + "  |  " + _weaponName + "  |  "
                                + BiomeNames[_biomeIndex] + "  |  " + TierNames[_tierIndex];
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
