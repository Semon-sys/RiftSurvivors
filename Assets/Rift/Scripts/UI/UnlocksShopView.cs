using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>One purchasable row on the Unlocks screen (a shop upgrade or a character unlock).</summary>
    public sealed class UnlockEntry
    {
        public string Id;
        public string Name;
        public string Description;
        public int Cost;
        public int Level;
        public bool IsCharacter;
    }

    /// <summary>
    /// Meta shop panels: the silver tome shop (kept on <see cref="UiScreen.Tomes"/>) and the
    /// unlocks shop (shop upgrades plus locked characters).
    /// </summary>
    public sealed class UnlocksShopView
    {
        struct ShopDef
        {
            public string Id;
            public string Name;
            public string Description;
            public int BaseCost;
        }

        static readonly ShopDef[] Shop =
        {
            new ShopDef { Id = ShopUpgradeIds.WeaponSlots, Name = "WEAPON SLOT", Description = "+1 weapon slot", BaseCost = 120 },
            new ShopDef { Id = ShopUpgradeIds.TomeSlots, Name = "TOME SLOT", Description = "+1 tome slot", BaseCost = 120 },
            new ShopDef { Id = ShopUpgradeIds.ExtraRefresh, Name = "EXTRA REFRESH", Description = "+1 offer refresh", BaseCost = 80 },
            new ShopDef { Id = ShopUpgradeIds.ExtraBanish, Name = "EXTRA BANISH", Description = "+1 banish", BaseCost = 80 },
            new ShopDef { Id = ShopUpgradeIds.SilverGain, Name = "SILVER FIND", Description = "+10% silver gain", BaseCost = 100 }
        };

        readonly List<Text> _tomeRows = new List<Text>();
        readonly List<Text> _unlockRows = new List<Text>();
        readonly List<UnlockEntry> _catalog = new List<UnlockEntry>();

        GameObject _tomes;
        GameObject _unlocks;
        Transform _unlockRowsRoot;
        Font _font;
        Text _tomeSilver;
        Text _unlockSilver;

        /// <summary>Raised with the tome row index when clicked.</summary>
        public System.Action<int> TomeClicked;
        /// <summary>Raised with the unlock row index when clicked; map it with <see cref="Catalog"/>.</summary>
        public System.Action<int> UnlockClicked;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            BuildTomes(parent);
            BuildUnlocks(parent);
        }

        // ------------------------------------------------------------- tomes

        void BuildTomes(Transform parent)
        {
            _tomes = MakeRect("TomesRoot", parent).gameObject;
            Stretch((RectTransform)_tomes.transform);
            _tomes.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            Text title = MakeTextAt(_tomes.transform, "TomeTitle", Spaced("SILVER TOME"), 60, Color.white,
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Amber);

            _tomeSilver = MakeTextAt(_tomes.transform, "TomeSilver", "SILVER 000", 28, new Color(0.8f, 0.9f, 1f),
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(600, 36));

            for (int i = 0; i < 3; i++)
            {
                Text option = MakeTextAt(_tomes.transform, "Tome" + i, "", 32, Color.white, TextAnchor.MiddleCenter,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(0, 150 - i * 70), new Vector2(1100, 50));
                int index = i;
                MakeClickable(option, () => TomeClicked?.Invoke(index));
                _tomeRows.Add(option);
            }

            MakeTextAt(_tomes.transform, "TomeHint", "CLICK TO BUY    ENTER BUY    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -340), new Vector2(900, 30));
        }

        public void RefreshTomes(MetaProgression meta, int selected)
        {
            if (meta == null) return;
            _tomeSilver.text = "SILVER " + meta.Data.Silver;
            string[] names = { "MIGHT", "VITALITY", "HASTE" };
            string[] effects = { "+5% damage per level", "+1 max integrity per level", "+4% fire rate per level" };
            for (int i = 0; i < _tomeRows.Count; i++)
            {
                int level = meta.TomeLevel(i);
                int cost = meta.TomeCost(i);
                _tomeRows[i].text = names[i] + "  Lv" + level + "   -   " + effects[i] + "   -   COST " + cost + "s";
            }
            Highlight(_tomeRows, selected);
        }

        // ----------------------------------------------------------- unlocks

        void BuildUnlocks(Transform parent)
        {
            _unlocks = MakeRect("UnlocksRoot", parent).gameObject;
            Stretch((RectTransform)_unlocks.transform);
            _unlocks.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            Text title = MakeTextAt(_unlocks.transform, "UnlockTitle", Spaced("UNLOCKS"), 60, Color.white,
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Amber);

            _unlockSilver = MakeTextAt(_unlocks.transform, "UnlockSilver", "SILVER 000", 28,
                new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f),
                new Vector2(0, 262), new Vector2(600, 36));

            _unlockRowsRoot = MakeRect("UnlockRows", _unlocks.transform);
            Stretch((RectTransform)_unlockRowsRoot);

            MakeTextAt(_unlocks.transform, "UnlockHint", "CLICK TO BUY    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -350), new Vector2(900, 30));
        }

        void EnsureUnlockRows(int count)
        {
            while (_unlockRows.Count < count)
            {
                int i = _unlockRows.Count;
                Text row = MakeTextAt(_unlockRowsRoot, "Unlock" + i, "", 24, Color.white, TextAnchor.MiddleLeft,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(0, 200 - i * 50), new Vector2(1360, 40));
                int index = i;
                MakeClickable(row, () => UnlockClicked?.Invoke(index));
                _unlockRows.Add(row);
            }
        }

        /// <summary>The current unlock rows in display order; row index maps directly onto this list.</summary>
        public static List<UnlockEntry> Catalog(MetaProgression meta)
        {
            var list = new List<UnlockEntry>();
            if (meta == null) return list;

            for (int i = 0; i < Shop.Length; i++)
            {
                int level = meta.ShopUpgradeLevel(Shop[i].Id);
                list.Add(new UnlockEntry
                {
                    Id = Shop[i].Id,
                    Name = Shop[i].Name,
                    Description = Shop[i].Description,
                    Level = level,
                    Cost = Shop[i].BaseCost + level * Mathf.Max(20, Shop[i].BaseCost / 2),
                    IsCharacter = false
                });
            }

            List<string> unlocked = meta.Data.UnlockedCharacters;
            for (int i = 0; i < CharacterDatabase.All.Count; i++)
            {
                CharacterDefinition character = CharacterDatabase.All[i];
                if (unlocked != null && unlocked.Contains(character.Id)) continue;
                list.Add(new UnlockEntry
                {
                    Id = character.Id,
                    Name = "UNLOCK " + character.Name,
                    Description = character.Ability,
                    Level = 0,
                    Cost = 150 + i * 25,
                    IsCharacter = true
                });
            }
            return list;
        }

        public void RefreshUnlocks(MetaProgression meta, int selected)
        {
            if (meta == null) return;
            _unlockSilver.text = "SILVER " + meta.Data.Silver;

            _catalog.Clear();
            _catalog.AddRange(Catalog(meta));
            EnsureUnlockRows(_catalog.Count);

            for (int i = 0; i < _unlockRows.Count; i++)
            {
                if (i >= _catalog.Count)
                {
                    _unlockRows[i].gameObject.SetActive(false);
                    continue;
                }
                _unlockRows[i].gameObject.SetActive(true);
                UnlockEntry entry = _catalog[i];
                bool afford = meta.Data.Silver >= entry.Cost;
                _unlockRows[i].text = entry.Name
                    + (entry.IsCharacter ? "" : "   Lv" + entry.Level)
                    + "   -   " + entry.Description
                    + "   -   " + entry.Cost + "s";
                _unlockRows[i].fontStyle = i == selected ? FontStyle.Bold : FontStyle.Normal;
                _unlockRows[i].color = i == selected
                    ? Palette.Cyan
                    : afford ? Palette.A(Color.white, 0.75f) : Palette.A(Palette.Red, 0.55f);
            }
        }

        // ---------------------------------------------------------- visibility

        public void SetTomesVisible(bool visible) => _tomes.SetActive(visible);

        public void SetUnlocksVisible(bool visible) => _unlocks.SetActive(visible);
    }
}
