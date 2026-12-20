using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Character picker: a dynamically built row per entry in <see cref="CharacterDatabase"/> plus a details panel.</summary>
    public sealed class CharacterSelectView
    {
        readonly List<Text> _rows = new List<Text>();
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _details;
        Text _weapon;
        Text _count;

        /// <summary>Raised with the character row index when clicked.</summary>
        public System.Action<int> RowClicked;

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

            MakeTextAt(_root.transform, "CharHint",
                "UP/DOWN CHARACTER    LEFT/RIGHT STARTING WEAPON    ENTER CONFIRM    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -340), new Vector2(1500, 30));

            EnsureRows(CharacterDatabase.All.Count);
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

        public void SetVisible(bool visible) => _root.SetActive(visible);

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
    }
}
