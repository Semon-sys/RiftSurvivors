using System.Collections.Generic;
using RiftSurvivors.Content;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Pure Forge math: can a recipe be crafted, apply the craft to gold + inventory, and which
    /// recipes are craftable right now. No UI, no scene state - safe to call from EditMode tests.
    /// </summary>
    public static class ForgeRunner
    {
        /// <summary>
        /// True when <paramref name="gold"/> covers the recipe and the owned collection holds every
        /// component (duplicates count: a recipe listing the same id twice needs two copies).
        /// </summary>
        public static bool CanCraft(ForgeRecipe recipe, int gold, IReadOnlyCollection<string> ownedItemIds)
        {
            if (recipe == null || recipe.ComponentItemIds == null) return false;
            if (gold < recipe.GoldCost) return false;
            if (recipe.ComponentItemIds.Length == 0) return true;

            Dictionary<string, int> needed = CountIds(recipe.ComponentItemIds);
            if (needed == null) return false;
            if (ownedItemIds == null) return false;

            Dictionary<string, int> owned = CountIds(ownedItemIds);
            if (owned == null) return false;
            foreach (KeyValuePair<string, int> pair in needed)
            {
                owned.TryGetValue(pair.Key, out int count);
                if (count < pair.Value) return false;
            }
            return true;
        }

        /// <summary>
        /// Removes one copy of every component, adds the result and subtracts the gold cost.
        /// Returns false (and leaves gold / inventory untouched) when <see cref="CanCraft"/> is false.
        /// </summary>
        public static bool TryCraft(ForgeRecipe recipe, ref int gold, List<string> ownedItemIds)
        {
            if (ownedItemIds == null) return false;
            if (!CanCraft(recipe, gold, ownedItemIds)) return false;

            // CanCraft guarantees every component is present, so no removal can fail here.
            for (int i = 0; i < recipe.ComponentItemIds.Length; i++)
            {
                int index = ownedItemIds.IndexOf(recipe.ComponentItemIds[i]);
                if (index < 0) return false;
                ownedItemIds.RemoveAt(index);
            }

            gold -= recipe.GoldCost;
            if (!string.IsNullOrEmpty(recipe.ResultItemId)) ownedItemIds.Add(recipe.ResultItemId);
            return true;
        }

        /// <summary>Every recipe from <see cref="ForgeDatabase.All"/> that the player can craft right now.</summary>
        public static List<ForgeRecipe> AvailableRecipes(int gold, IReadOnlyCollection<string> ownedItemIds)
        {
            var list = new List<ForgeRecipe>();
            for (int i = 0; i < ForgeDatabase.All.Count; i++)
            {
                ForgeRecipe recipe = ForgeDatabase.All[i];
                if (CanCraft(recipe, gold, ownedItemIds)) list.Add(recipe);
            }
            return list;
        }

        /// <summary>Counts id occurrences; null when any id is null or empty.</summary>
        static Dictionary<string, int> CountIds(IEnumerable<string> ids)
        {
            var counts = new Dictionary<string, int>();
            foreach (string id in ids)
            {
                if (string.IsNullOrEmpty(id)) return null;
                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }
            return counts;
        }
    }
}
