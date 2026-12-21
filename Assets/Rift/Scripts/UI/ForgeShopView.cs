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
    /// Forge / recall shop: one row per <see cref="ForgeDatabase"/> recipe showing the result,
    /// its components, the gold cost and whether it can be crafted right now.
    /// Plain C# view - it only builds uGUI under an existing root (no Canvas / EventSystem).
    /// </summary>
    public sealed class ForgeShopView
    {
        readonly List<Text> _rows = new List<Text>();

        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _gold;
        Text _summary;

        /// <summary>Raised with the recipe row index when a row is clicked.</summary>
        public System.Action<int> RecipeClicked;
        /// <summary>Raised when the bottom close hint is clicked.</summary>
        public System.Action CloseRequested;

        public ForgeShopView()
        {
        }

        public ForgeShopView(Transform parent, Font font)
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
            background.color = Palette.A(Palette.Bg, 0.92f);

            RectTransform panel = MakePanel("ForgePanel", _root.transform, Palette.A(Palette.Panel, 0.75f));
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(1020, 580));

            Text title = MakeTextAt(_root.transform, "ForgeTitle", Spaced("FORGE"), 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Cyan);

            RectTransform rule = MakePanel("ForgeRule", _root.transform, Palette.A(Palette.Cyan, 0.55f));
            Anchor(rule, new Vector2(0.5f, 0.5f), new Vector2(0, 288), new Vector2(900, 2));

            _gold = MakeTextAt(_root.transform, "ForgeGold", "GOLD 0", 28, Palette.Amber,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(600, 36));

            _summary = MakeTextAt(_root.transform, "ForgeSummary", "", 22, Palette.A(Palette.Cyan, 0.8f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 228), new Vector2(800, 30));

            _rowsRoot = MakeRect("ForgeRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            Text hint = MakeTextAt(_root.transform, "ForgeHint", "B RECALL    CLICK A RECIPE TO CRAFT    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -350), new Vector2(900, 30));
            MakeClickable(hint, () => CloseRequested?.Invoke());
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeTextAt(_rowsRoot, "ForgeRecipe" + i, "", 22, Color.white, TextAnchor.MiddleLeft,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(-470, 185 - i * 44), new Vector2(900, 40));
                int index = i;
                MakeClickable(row, () => RecipeClicked?.Invoke(index));
                _rows.Add(row);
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
                    _rows[i].gameObject.SetActive(false);
                    continue;
                }

                ForgeRecipe recipe = recipes[i];
                _rows[i].gameObject.SetActive(true);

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
                if (isSelected) _rows[i].color = Palette.Cyan;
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
