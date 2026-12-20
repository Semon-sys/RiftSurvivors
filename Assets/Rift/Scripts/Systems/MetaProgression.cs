using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RiftSurvivors.Systems
{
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
                    return new MetaProgression(JsonUtility.FromJson<MetaData>(File.ReadAllText(SavePath)));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Meta load failed: " + e.Message);
            }
            return new MetaProgression(new MetaData());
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
    }
}
