using System;
using System.Collections.Generic;
using System.IO;
using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>Partial progress for one quest, stored in the meta save.</summary>
    [Serializable]
    public class QuestProgress
    {
        public string Id;
        public int Current;
    }

    /// <summary>Ids accepted by <see cref="MetaProgression.BuyShopUpgrade"/>.</summary>
    public static class ShopUpgradeIds
    {
        public const string WeaponSlots = "weapon_slots";
        public const string TomeSlots = "tome_slots";
        public const string ExtraRefresh = "extra_refresh";
        public const string ExtraBanish = "extra_banish";
        public const string SilverGain = "silver_gain";
    }

    /// <summary>Persistent meta state: silver, tome upgrades, unlocked characters, completed quests.</summary>
    [Serializable]
    public sealed class MetaData
    {
        public int Silver;
        public int TomeMight;
        public int TomeVitality;
        public int TomeHaste;
        public List<string> CompletedQuests = new List<string>();
        public List<string> UnlockedCharacters = new List<string> { "knight", "ranger", "mage", "berserker" };

        // Added later: absent from older saves, repaired on load.
        public List<QuestProgress> QuestProgressList = new List<QuestProgress>();
        public List<string> UnlockedIds = new List<string>();
        public int WeaponSlotsLevel;
        public int TomeSlotsLevel;
        public int ExtraRefreshes;
        public int ExtraBanishes;
        public int SilverGainLevel;
        public List<string> DrakesCollected = new List<string>();
    }

    public sealed class MetaProgression
    {
        public const string FileName = "rift_meta.json";

        public MetaProgression(MetaData data)
        {
            Data = data ?? new MetaData();
        }

        public MetaData Data { get; }

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public static MetaProgression Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    MetaData data = JsonUtility.FromJson<MetaData>(File.ReadAllText(SavePath));
                    return new MetaProgression(Repair(data));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Meta load failed: " + e.Message);
            }
            return new MetaProgression(new MetaData());
        }

        /// <summary>Fills in fields that old save files do not contain.</summary>
        static MetaData Repair(MetaData data)
        {
            if (data == null) return new MetaData();
            if (data.CompletedQuests == null) data.CompletedQuests = new List<string>();
            if (data.UnlockedCharacters == null || data.UnlockedCharacters.Count == 0)
                data.UnlockedCharacters = new List<string> { "knight", "ranger", "mage", "berserker" };
            if (data.QuestProgressList == null) data.QuestProgressList = new List<QuestProgress>();
            if (data.UnlockedIds == null) data.UnlockedIds = new List<string>();
            data.UnlockedIds.RemoveAll(string.IsNullOrEmpty);
            if (data.DrakesCollected == null) data.DrakesCollected = new List<string>();
            data.DrakesCollected.RemoveAll(string.IsNullOrEmpty);
            data.QuestProgressList.RemoveAll(p => p == null || string.IsNullOrEmpty(p.Id));
            for (int i = 0; i < data.QuestProgressList.Count; i++)
            {
                if (data.QuestProgressList[i].Current < 0) data.QuestProgressList[i].Current = 0;
            }
            return data;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Meta save failed: " + e.Message);
            }
        }

        public void AddSilver(int amount)
        {
            if (amount > 0) Data.Silver += amount;
        }

        public bool SpendSilver(int cost)
        {
            if (Data.Silver < cost) return false;
            Data.Silver -= cost;
            return true;
        }

        public bool CompleteQuest(string id)
        {
            if (Data.CompletedQuests.Contains(id)) return false;
            Data.CompletedQuests.Add(id);
            return true;
        }

        public bool IsQuestComplete(string id) => Data.CompletedQuests.Contains(id);

        /// <summary>True when <paramref name="id"/> was unlocked (quest rewards or the legacy character list).</summary>
        public bool IsUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            id = id.Trim();
            if (Data.UnlockedIds != null && Data.UnlockedIds.Contains(id)) return true;
            return Data.UnlockedCharacters != null && Data.UnlockedCharacters.Contains(id);
        }

        /// <summary>Records an unlock id: character, weapon, tome, item, slot, refresh or banish.</summary>
        public void Unlock(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            id = id.Trim();
            if (Data.UnlockedIds == null) Data.UnlockedIds = new List<string>();
            if (!Data.UnlockedIds.Contains(id)) Data.UnlockedIds.Add(id);

            // Characters stay mirrored in the legacy list so the old menus keep showing them unlocked.
            if (!IsCharacterId(id)) return;
            if (Data.UnlockedCharacters == null) Data.UnlockedCharacters = new List<string>();
            if (!Data.UnlockedCharacters.Contains(id)) Data.UnlockedCharacters.Add(id);
        }

        static bool IsCharacterId(string id)
        {
            for (int i = 0; i < CharacterDatabase.All.Count; i++)
                if (CharacterDatabase.All[i].Id == id) return true;
            return false;
        }

        /// <summary>Second step of a quest reward: grants its silver and records its unlock id.</summary>
        public void ApplyQuestReward(QuestEntry entry)
        {
            if (entry == null) return;
            AddSilver(entry.SilverReward);
            Unlock(entry.UnlockId);
        }

        /// <summary>
        /// Stored quest progress. A quest listed in CompletedQuests always reads as at least
        /// its target, so legacy saves (which only have CompletedQuests) migrate cleanly.
        /// </summary>
        public int GetProgress(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return 0;
            int current = 0;
            List<QuestProgress> list = Data.QuestProgressList;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    QuestProgress progress = list[i];
                    if (progress != null && progress.Id == questId)
                    {
                        current = progress.Current;
                        break;
                    }
                }
            }
            if (IsQuestComplete(questId))
            {
                int target = KnownTarget(questId);
                if (current < target) current = target;
            }
            return current;
        }

        /// <summary>Stores quest progress (never negative). Creates the entry on first use.</summary>
        public void SetProgress(string questId, int value)
        {
            if (string.IsNullOrEmpty(questId)) return;
            if (Data.QuestProgressList == null) Data.QuestProgressList = new List<QuestProgress>();
            value = Mathf.Max(0, value);
            for (int i = 0; i < Data.QuestProgressList.Count; i++)
            {
                QuestProgress progress = Data.QuestProgressList[i];
                if (progress == null || progress.Id != questId) continue;
                progress.Current = value;
                return;
            }
            Data.QuestProgressList.Add(new QuestProgress { Id = questId, Current = value });
        }

        static int KnownTarget(string questId)
        {
            int target = QuestCatalog.TargetOf(questId);
            if (target > 0) return target;
            for (int i = 0; i < QuestDatabase.All.Count; i++)
            {
                if (QuestDatabase.All[i].Id == questId) return QuestDatabase.All[i].Target;
            }
            return 0;
        }

        public int TomeLevel(int index) => index switch
        {
            0 => Data.TomeMight,
            1 => Data.TomeVitality,
            _ => Data.TomeHaste
        };

        public int TomeCost(int index) => 15 + TomeLevel(index) * 15 + TomeLevel(index) * TomeLevel(index) * 10;

        public bool BuyTome(int index)
        {
            if (!SpendSilver(TomeCost(index))) return false;
            switch (index)
            {
                case 0: Data.TomeMight++; break;
                case 1: Data.TomeVitality++; break;
                default: Data.TomeHaste++; break;
            }
            return true;
        }

        /// <summary>True when <paramref name="id"/> names a meta shop upgrade.</summary>
        public static bool IsShopUpgrade(string id)
        {
            switch (NormalizeShopId(id))
            {
                case ShopUpgradeIds.WeaponSlots:
                case ShopUpgradeIds.TomeSlots:
                case ShopUpgradeIds.ExtraRefresh:
                case ShopUpgradeIds.ExtraBanish:
                case ShopUpgradeIds.SilverGain:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Current level of a meta shop upgrade (0 for unknown ids).</summary>
        public int ShopUpgradeLevel(string id)
        {
            switch (NormalizeShopId(id))
            {
                case ShopUpgradeIds.WeaponSlots: return Data.WeaponSlotsLevel;
                case ShopUpgradeIds.TomeSlots: return Data.TomeSlotsLevel;
                case ShopUpgradeIds.ExtraRefresh: return Data.ExtraRefreshes;
                case ShopUpgradeIds.ExtraBanish: return Data.ExtraBanishes;
                case ShopUpgradeIds.SilverGain: return Data.SilverGainLevel;
                default: return 0;
            }
        }

        /// <summary>
        /// Buys one level of a meta shop upgrade. Returns false without spending for
        /// unknown ids, negative costs or insufficient silver.
        /// </summary>
        public bool BuyShopUpgrade(string id, int cost)
        {
            if (string.IsNullOrEmpty(id) || cost < 0) return false;
            id = NormalizeShopId(id);
            if (!IsShopUpgrade(id)) return false;
            if (!SpendSilver(cost)) return false;
            switch (id)
            {
                case ShopUpgradeIds.WeaponSlots: Data.WeaponSlotsLevel++; break;
                case ShopUpgradeIds.TomeSlots: Data.TomeSlotsLevel++; break;
                case ShopUpgradeIds.ExtraRefresh: Data.ExtraRefreshes++; break;
                case ShopUpgradeIds.ExtraBanish: Data.ExtraBanishes++; break;
                case ShopUpgradeIds.SilverGain: Data.SilverGainLevel++; break;
            }
            return true;
        }

        static string NormalizeShopId(string id)
        {
            switch ((id ?? "").Trim().ToLowerInvariant())
            {
                case "weapon":
                case "weapons": return ShopUpgradeIds.WeaponSlots;
                case "tome":
                case "tomes": return ShopUpgradeIds.TomeSlots;
                case "refresh":
                case "refreshes": return ShopUpgradeIds.ExtraRefresh;
                case "banish":
                case "banishes": return ShopUpgradeIds.ExtraBanish;
                case "silver": return ShopUpgradeIds.SilverGain;
                default: return (id ?? "").Trim().ToLowerInvariant();
            }
        }
    }
}
