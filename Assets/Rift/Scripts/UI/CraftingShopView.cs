using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Forge / recall shop: one framed row per <see cref="ForgeDatabase"/> recipe showing the result,
    /// its components, the gold cost and whether it can be crafted right now.
    /// Plain C# view - it only builds uGUI under an existing root (no Canvas / EventSystem).
    /// </summary>
    public sealed class CraftingShopView
    {
        readonly List<Text> _rows = new List<Text>();
        readonly List<RectTransform> _rowRoots = new List<RectTransform>();

        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _gold;
        Text _summary;

        /// <summary>Raised with the recipe row index when a row is clicked.</summary>
        public System.Action<int> RecipeClicked;
        /// <summary>Raised when the bottom close hint is clicked.</summary>
        public System.Action CloseRequested;

        /// <summary>The shop root, for the screen stack.</summary>
        public GameObject Root => _root;

        public CraftingShopView()
        {
        }

        public CraftingShopView(Transform parent, Font font)
        {
            Build(parent, font);
        }

        public void Build(Transform parent, Font font)
        {
            _font = font;

            _root = MakeRect("ForgeRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            var background = _root.AddComponent<Image>();
            background.sprite = Square();
            background.color = new Color(0.043f, 0.035f, 0.055f, 0.92f);

            Image panel = MakeSliced(_root.transform, "ForgePanel", "panel_dark", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(1020, 580));

            Image ribbon = MakeSliced(_root.transform, "ForgeRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(600, 96));

            Text title = MakeHeadingAt(_root.transform, "ForgeTitle", "CRAFTING", 54, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 336), new Vector2(1200, 80));
            AddGlow(title, UiTheme.Accent);

            Image goldChip = MakeSliced(_root.transform, "ForgeGoldChip", "panel_dark", Color.white);
            Anchor(goldChip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 258), new Vector2(300, 42));
            MakeIcon(goldChip.transform, "Icon", "icon_gold", Palette.Amber,
                new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(26, 26));
            _gold = MakeText(goldChip.transform, "ForgeGold", "GOLD 0", 26, Palette.Amber,
                TextAnchor.MiddleLeft, font);
            RectTransform goldRt = (RectTransform)_gold.transform;
            Stretch(goldRt);
            goldRt.offsetMin = new Vector2(48, 0);
            goldRt.offsetMax = new Vector2(-12, 0);

            _summary = MakeHeadingAt(_root.transform, "ForgeSummary", "", 22, Palette.A(Palette.Cyan, 0.9f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(800, 30));

            _rowsRoot = MakeRect("ForgeRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            Text hint = MakeMenuRow(_root.transform, "ForgeHint", "CLICK A RECIPE TO CRAFT    ESC BACK",
                20, _font, new Vector2(0.5f, 0.5f), new Vector2(0, -350), new Vector2(760, 44),
                "button_cyan", new Color(0.42f, 0.5f, 0.66f, 0.7f), Color.white,
                () => CloseRequested?.Invoke());
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeMenuRow(_rowsRoot, "ForgeRecipe" + i, "", 20, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(0, 178 - i * 44), new Vector2(940, 40),
                    "panel_dark", Color.white, Color.white,
                    () => RecipeClicked?.Invoke(i), TextAnchor.MiddleLeft, 52f);
                MakeIcon(row.transform.parent, "Icon", "icon_weapon", Palette.A(Palette.Amber, 0.9f),
                    new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(24, 24));
                _rows.Add(row);
                _rowRoots.Add((RectTransform)row.transform.parent);
            }
        }

        /// <summary>
        /// Fills every recipe row from the current run state. <paramref name="selected"/> is the
        /// highlighted row index (-1 for none); craftable rows turn lime, unaffordable ones dim red.
        /// </summary>
        public void Refresh(int gold, IReadOnlyCollection<string> ownedItemIds, int selected)
        {
            if (_root == null) return;

            List<ForgeRecipe> recipes = ForgeDatabase.All;
            EnsureRows(recipes.Count);
            _gold.text = "GOLD " + gold;

            int ready = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= recipes.Count)
                {
                    _rowRoots[i].gameObject.SetActive(false);
                    continue;
                }

                ForgeRecipe recipe = recipes[i];
                _rowRoots[i].gameObject.SetActive(true);

                bool craftable = ForgeRunner.CanCraft(recipe, gold, ownedItemIds);
                if (craftable) ready++;

                string resultName = ItemDatabase.Get(recipe.ResultItemId)?.Name ?? recipe.ResultItemId;
                string state = craftable ? "[CRAFT]" : gold < recipe.GoldCost ? "[NEED GOLD]" : "[MISSING PARTS]";

                _rows[i].text = resultName
                    + "   " + state
                    + "   -   " + ComponentNames(recipe)
                    + "   -   " + recipe.GoldCost + "g";

                bool isSelected = i == selected;
                _rows[i].fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal;
                if (isSelected) _rows[i].color = UiTheme.Accent;
                else if (craftable) _rows[i].color = Palette.A(Palette.Lime, 0.95f);
                else if (gold < recipe.GoldCost) _rows[i].color = Palette.A(Palette.Red, 0.5f);
                else _rows[i].color = Palette.A(Color.white, 0.45f);
            }

            _summary.text = ready + " / " + recipes.Count + " RECIPES READY";
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
        }

        static string ComponentNames(ForgeRecipe recipe)
        {
            if (recipe.ComponentItemIds == null || recipe.ComponentItemIds.Length == 0) return "NO PARTS";

            var text = new StringBuilder();
            for (int i = 0; i < recipe.ComponentItemIds.Length; i++)
            {
                if (i > 0) text.Append(" + ");
                string id = recipe.ComponentItemIds[i];
                ItemDefinition item = ItemDatabase.Get(id);
                text.Append(item != null ? item.Name : id);
            }
            return text.ToString();
        }
    }
}
