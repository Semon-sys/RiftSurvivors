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
    /// a details panel, and the biome / tier selectors for the next run.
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
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _details;
        Text _weapon;
        Text _count;
        Text _biomeRow;
        Text _tierRow;

        int _biomeIndex;
        int _tierIndex;
        int _focus; // 0 = none, 1 = biome, 2 = tier

        /// <summary>Raised with the character row index when clicked.</summary>
        public System.Action<int> RowClicked;
        /// <summary>Raised with the new biome index (see <see cref="BiomeNames"/>).</summary>
        public System.Action<int> BiomeChanged;
        /// <summary>Raised with the new tier index (see <see cref="TierNames"/>).</summary>
        public System.Action<int> TierChanged;

        public int BiomeIndex => _biomeIndex;
        public int TierIndex => _tierIndex;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("CharactersRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            Text title = MakeTextAt(_root.transform, "CharTitle", Spaced("CHARACTERS"), 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 350), new Vector2(1200, 80));
            AddGlow(title, Palette.Cyan);

            _count = MakeTextAt(_root.transform, "CharCount", "", 22, Palette.A(Palette.Cyan, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 298), new Vector2(600, 30));

            _rowsRoot = MakeRect("CharRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            _details = MakeTextAt(_root.transform, "CharDetails", "", 26, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0.5f, 0.5f), new Vector2(250, 130), new Vector2(620, 320));

            _weapon = MakeTextAt(_root.transform, "CharWeapon", "", 28, Palette.Lime, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(250, -100), new Vector2(700, 40));

            // Biome and tier selectors: click cycles, Tab focuses, left/right changes the focused one.
            _biomeRow = MakeTextAt(_root.transform, "CharBiome", "", 26, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -238), new Vector2(760, 36));
            MakeClickable(_biomeRow, () => { _focus = 1; CycleBiome(1); });

            _tierRow = MakeTextAt(_root.transform, "CharTier", "", 26, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -282), new Vector2(760, 36));
            MakeClickable(_tierRow, () => { _focus = 2; CycleTier(1); });

            MakeTextAt(_root.transform, "CharHint",
                "UP/DOWN CHARACTER    LEFT/RIGHT STARTING WEAPON    TAB FOCUS BIOME/TIER    ENTER CONFIRM    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -340), new Vector2(1600, 30));

            EnsureRows(CharacterDatabase.All.Count);
            RenderSelectors();
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeTextAt(_rowsRoot, "Char" + i, "", 30, Color.white, TextAnchor.MiddleLeft,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(-420, 250 - i * 52), new Vector2(360, 44));
                int index = i;
                MakeClickable(row, () => RowClicked?.Invoke(index));
                _rows.Add(row);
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
                _rows[i].gameObject.SetActive(c != null);
                _rows[i].text = c != null ? (i + 1) + ".  " + c.Name : "";
            }
            Highlight(_rows, characterIndex);
            _count.text = count + " OPERATIVES";

            RenderSelectors();
            if (count == 0) return;
            CharacterDefinition selected = CharacterDatabase.All[Mathf.Clamp(characterIndex, 0, count - 1)];
            _details.text =
                selected.Name + "\n" +
                "ABILITY: " + selected.Ability + "\n\n" +
                selected.Description + "\n\n" +
                "MAX HP  " + (selected.HpBonus >= 0 ? "+" : "") + selected.HpBonus + "\n" +
                "SPEED   x" + selected.SpeedMult.ToString("0.00") + "\n" +
                "DAMAGE  x" + selected.DamageMult.ToString("0.00") + "\n" +
                "FIRE    x" + selected.FireRateMult.ToString("0.00") + "\n" +
                "CRIT    +" + Mathf.RoundToInt(selected.CritBonus * 100) + "%";

            WeaponDefinition weapon = weapons != null && weapons.Count > 0
                ? weapons[Mathf.Clamp(weaponIndex, 0, weapons.Count - 1)]
                : null;
            _weapon.text = weapon != null
                ? "STARTING WEAPON:  < " + weapon.Name + " >"
                : "STARTING WEAPON:  RANDOM";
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

            if (_focus == 1) CycleBiome(direction);
            else CycleTier(direction);
        }
    }
}
