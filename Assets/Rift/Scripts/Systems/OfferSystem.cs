using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;

namespace RiftSurvivors.Systems
{
    public enum OfferType
    {
        NewWeapon,
        WeaponLevel,
        Item,
        Stat,
        Fallback,
        Tome,
        TomeLevel
    }

    public sealed class Offer
    {
        public OfferType Type;
        public string Id;
        public string Name;
        public string Description;
        public UpgradeRarity Rarity;
        public RarityTier Tier;
        public int Weight;
    }

    /// <summary>Snapshot of what the player owns, for offer generation.</summary>
    public sealed class OfferContext
    {
        public List<string> OwnedWeaponIds = new List<string>();
        public Dictionary<string, int> WeaponLevels = new Dictionary<string, int>();
        public List<string> OwnedItemIds = new List<string>();
        public List<string> OwnedTomeIds = new List<string>();
        public Dictionary<string, int> StatPicks = new Dictionary<string, int>();
        public Dictionary<string, int> TomeLevels = new Dictionary<string, int>();
        public int MaxWeapons = 5;
        public int MaxItemCopies = 3;
        public int MaxStatPicks = 4;
        public int MaxTomes = 2;

        /// <summary>Luck shifts rarity weights upward; 0 keeps the classic weights. See RarityTiers.LuckWeightBonus.</summary>
        public float Luck;
    }

    /// <summary>Builds mixed level-up offers: new weapon / weapon level / item / stat. Pure logic.</summary>
    public static class OfferSystem
    {
        public static List<Offer> Roll(System.Random rng, OfferContext ctx, UpgradePool statPool, int count,
            ICollection<string> banished = null)
        {
            var candidates = new List<Offer>();

            if (ctx.OwnedWeaponIds.Count < ctx.MaxWeapons)
            {
                foreach (WeaponDefinition w in WeaponDatabase.All)
                {
                    if (ctx.OwnedWeaponIds.Contains(w.Id) || IsBanished(banished, w.Id)) continue;
                    candidates.Add(new Offer
                    {
                        Type = OfferType.NewWeapon, Id = w.Id, Name = w.Name, Description = w.Description,
                        Rarity = UpgradeRarity.Rare, Tier = w.Rarity, Weight = WeightWithLuck(10, w.Rarity, ctx.Luck)
                    });
                }
            }

            foreach (string id in ctx.OwnedWeaponIds)
            {
                WeaponDefinition w = WeaponDatabase.Get(id);
                int level = ctx.WeaponLevels.TryGetValue(id, out int l) ? l : 1;
                if (w == null || level >= w.MaxLevel || IsBanished(banished, id)) continue;
                candidates.Add(new Offer
                {
                    Type = OfferType.WeaponLevel, Id = id, Name = w.NameAt(level + 1),
                    Description = w.Name + " level " + (level + 1), Rarity = UpgradeRarity.Common, Weight = 10
                });
            }

            // Tomes ride along with the weapon pool. New tomes only while a tome slot is free;
            // equipped tomes always offer their next level (capped by InRunTomeDefinition.MaxLevel).
            // A context with no weapon capacity and no owned tomes counts as a fully capped pool.
            bool tomePoolActive = ctx.MaxWeapons > 0 || ctx.OwnedTomeIds.Count > 0;
            bool tomeSlotsFree = ctx.OwnedTomeIds.Count < ctx.MaxTomes;
            if (tomePoolActive)
            {
                foreach (InRunTomeDefinition tome in TomeDatabase.All)
                {
                    if (IsBanished(banished, tome.Id)) continue;
                    bool owned = ctx.OwnedTomeIds.Contains(tome.Id);
                    if (!owned)
                    {
                        if (!tomeSlotsFree) continue;
                        candidates.Add(new Offer
                        {
                            Type = OfferType.Tome, Id = tome.Id, Name = tome.Name, Description = tome.Description,
                            Rarity = UpgradeRarity.Rare, Weight = 8
                        });
                        continue;
                    }

                    int level = ctx.TomeLevels.TryGetValue(tome.Id, out int l) ? l : 1;
                    if (level >= tome.MaxLevel) continue;
                    candidates.Add(new Offer
                    {
                        Type = OfferType.TomeLevel, Id = tome.Id, Name = tome.NameAt(level + 1),
                        Description = tome.Name + " level " + (level + 1), Rarity = UpgradeRarity.Common, Weight = 10
                    });
                }
            }

            foreach (ItemDefinition item in ItemDatabase.All)
            {
                if (IsBanished(banished, item.Id)) continue;
                int copies = 0;
                foreach (string owned in ctx.OwnedItemIds)
                    if (owned == item.Id) copies++;
                if (copies >= ctx.MaxItemCopies) continue;
                // Integer effects (extra projectiles / pierce) cap at 2 copies regardless of MaxItemCopies.
                if (copies >= 2 && (item.Effect == ItemEffect.Projectiles || item.Effect == ItemEffect.Pierce)) continue;
                int baseWeight = item.Rarity == UpgradeRarity.Common ? 10 : item.Rarity == UpgradeRarity.Rare ? 5 : 2;
                candidates.Add(new Offer
                {
                    Type = OfferType.Item, Id = item.Id, Name = item.Name, Description = item.Description,
                    Rarity = item.Rarity, Tier = item.Tier, Weight = WeightWithLuck(baseWeight, item.Tier, ctx.Luck)
                });
            }

            foreach (Upgrade stat in statPool.Roll(rng, 3))
            {
                if (ctx.StatPicks.TryGetValue(stat.Id, out int picks) && picks >= ctx.MaxStatPicks) continue;
                candidates.Add(new Offer
                {
                    Type = OfferType.Stat, Id = stat.Id, Name = stat.Name, Description = stat.Description,
                    Rarity = stat.Rarity, Weight = 8
                });
            }

            var result = new List<Offer>();
            var usedIds = new HashSet<string>();
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                Offer pick = PickWeighted(rng, candidates);
                candidates.Remove(pick);
                if (!usedIds.Add(pick.Id)) continue;
                result.Add(pick);
            }

            // Pool exhaustion: fill the remaining slots with fallback rewards so the row is never empty.
            int target = count < 1 ? 1 : count;
            for (int i = 0; result.Count < target; i++)
                result.Add(FallbackOffer(i));
            return result;
        }

        /// <summary>Luck-scaled offer weight: base * (1 + Luck * tier bonus), never below 1.</summary>
        public static int WeightWithLuck(int baseWeight, RarityTier tier, float luck)
        {
            if (luck <= 0f) return baseWeight;
            float scaled = baseWeight * (1f + luck * RarityTiers.LuckWeightBonus(tier));
            int weight = (int)(scaled + 0.5f);
            return weight < 1 ? 1 : weight;
        }

        /// <summary>Reroll helper: rebuilds an offer row (same behavior as Roll).</summary>
        public static List<Offer> Refresh(System.Random rng, OfferContext ctx, UpgradePool statPool, int count,
            ICollection<string> banished = null)
        {
            return Roll(rng, ctx, statPool, count, banished);
        }

        /// <summary>Banish helper: adds the id to the banished set, then rerolls the row.</summary>
        public static List<Offer> Banish(string id, System.Random rng, OfferContext ctx, UpgradePool statPool, int count,
            ICollection<string> banished)
        {
            if (banished != null && !string.IsNullOrEmpty(id) && !banished.Contains(id)) banished.Add(id);
            return Roll(rng, ctx, statPool, count, banished);
        }

        /// <summary>Skip helper: the fallback rewards a player gets for passing on the row.</summary>
        public static List<Offer> Skip(int count)
        {
            var offers = new List<Offer>();
            int target = count < 1 ? 1 : count;
            for (int i = 0; i < target; i++) offers.Add(FallbackOffer(i));
            return offers;
        }

        static Offer FallbackOffer(int index)
        {
            if (index % 2 == 0)
                return new Offer
                {
                    Type = OfferType.Fallback, Id = "fallback_heal", Name = "FIELD REPAIR",
                    Description = "Restore 30% integrity", Rarity = UpgradeRarity.Common
                };
            return new Offer
            {
                Type = OfferType.Fallback, Id = "fallback_silver", Name = "SILVER CACHE",
                Description = "+15 silver", Rarity = UpgradeRarity.Rare
            };
        }

        static Offer PickWeighted(System.Random rng, List<Offer> candidates)
        {
            int total = 0;
            for (int i = 0; i < candidates.Count; i++) total += candidates[i].Weight;
            int roll = rng.Next(total);
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= candidates[i].Weight;
                if (roll < 0) return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }

        static bool IsBanished(ICollection<string> banished, string id)
        {
            return banished != null && banished.Contains(id);
        }
    }
}
