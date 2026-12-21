using System.Collections.Generic;

namespace RiftSurvivors.Content
{
    /// <summary>
    /// One Forge recipe: spend gold plus component items (any 2-3 owned copies) to gain the result item.
    /// Plain data so <c>ForgeRunner</c> can resolve it without touching the UI or the scene.
    /// </summary>
    public sealed class ForgeRecipe
    {
        public string Id;
        public string ResultItemId;
        public string[] ComponentItemIds;
        public int GoldCost;

        public ForgeRecipe()
        {
            ComponentItemIds = new string[0];
        }

        public ForgeRecipe(string id, string resultItemId, int goldCost, params string[] componentItemIds)
        {
            Id = id;
            ResultItemId = resultItemId;
            GoldCost = goldCost;
            ComponentItemIds = componentItemIds ?? new string[0];
        }

        /// <summary>Field-order constructor (Id, ResultItemId, ComponentItemIds, GoldCost).</summary>
        public ForgeRecipe(string id, string resultItemId, string[] componentItemIds, int goldCost)
        {
            Id = id;
            ResultItemId = resultItemId;
            GoldCost = goldCost;
            ComponentItemIds = componentItemIds ?? new string[0];
        }

        /// <summary>The forged item, or null when <see cref="ResultItemId"/> is unknown.</summary>
        public ItemDefinition Result => ItemDatabase.Get(ResultItemId);
    }

    /// <summary>
    /// Every Forge recipe. Results and components always reference ids that already exist in
    /// <see cref="ItemDatabase"/>; ids are original to this game.
    /// </summary>
    public static class ForgeDatabase
    {
        public static readonly List<ForgeRecipe> All = new List<ForgeRecipe>
        {
            new ForgeRecipe("split_shot", "splitter_lens", 45, "heavy_core", "sharp_rounds"),
            new ForgeRecipe("hunter_lens", "hunter_scope", 35, "lens", "clover"),
            new ForgeRecipe("aegis_heart", "aegis_core", 50, "carapace", "iron_plate"),
            new ForgeRecipe("vampiric_engine", "vampiric_fang", 40, "leech_orb", "vampire_fang"),
            new ForgeRecipe("storm_coil", "chain_coil", 55, "static_coil", "overcharge"),
            new ForgeRecipe("swift_cells", "chrono_spring", 30, "phase_cell", "sky_feather", "turbo_boots"),
            new ForgeRecipe("magnet_array", "gravity_well", 15, "magnet_core", "magnet_charm"),
            new ForgeRecipe("gilded_core", "tome_greed", 60, "silver_tongue", "greed_coin", "shrine_wrench"),
            new ForgeRecipe("volatile_rounds", "volatile_core", 35, "blast_core", "rail_oil"),
            new ForgeRecipe("sanctuary_engine", "sanctuary_beacon", 25, "bio_canister", "nanites"),
            new ForgeRecipe("seeking_lens", "seeker", 50, "piercer", "freeze_shard"),
            new ForgeRecipe("might_tome", "tome_might", 20, "sharp_rounds", "neural_link")
        };

        public static ForgeRecipe Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
