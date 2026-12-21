using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>What an unlock row represents.</summary>
    public enum UnlockKind
    {
        ShopUpgrade,
        Character,
        Weapon,
        Tome,
        ItemToggle
    }

    /// <summary>One row on the Unlocks screen (a purchasable upgrade, a character unlock or a collection entry).</summary>
    public sealed class UnlockEntry
    {
        public string Id;
        public string Name;
        public string Description;
        public int Cost;
        public int Level;
        public bool IsCharacter;
        public UnlockKind Kind;
        public bool Owned;
        public bool IsToggle;
        public bool ToggleOn;
    }

    /// <summary>
    /// Meta shop panels: the silver tome shop (kept on <see cref="UiScreen.Tomes"/>) and the
    /// unlocks shop (shop upgrades, locked characters, plus the owned weapon / tome / item
    /// collection beside them).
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
            new ShopDef { Id = ShopUpgradeIds.ExtraRefresh, Name = "REFRESH +1", Description = "+1 offer refresh", BaseCost = 80 },
            new ShopDef { Id = ShopUpgradeIds.ExtraBanish, Name = "BANISH +1", Description = "+1 banish", BaseCost = 80 },
            new ShopDef { Id = ShopUpgradeIds.SilverGain, Name = "SILVER FIND", Description = "+10% silver gain", BaseCost = 100 }
        };

        readonly List<Text> _tomeRows = new List<Text>();
        readonly List<Text> _unlockRows = new List<Text>();
        readonly List<RectTransform> _unlockRowRoots = new List<RectTransform>();
        readonly List<UnlockEntry> _catalog = new List<UnlockEntry>();

        GameObject _tomes;
        GameObject _unlocks;
        Transform _unlockRowsRoot;
        Font _font;
        Text _tomeSilver;
        Text _unlockSilver;
        Text _collectionWeapons;
        Text _collectionTomes;
        Text _itemToggle;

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
            var backdrop = _tomes.AddComponent<Image>();
            backdrop.color = new Color(0.008f, 0.010f, 0.028f, 0.72f);
            backdrop.raycastTarget = false;

            Image ribbon = MakeSliced(_tomes.transform, "TomeRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(720, 100));

            Text title = MakeHeadingAt(_tomes.transform, "TomeTitle", Spaced("SILVER TOME"), 54, Color.white,
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(0, 346), new Vector2(1200, 80));
            AddGlow(title, Palette.Amber);

            Image silverChip = MakeSliced(_tomes.transform, "TomeSilverChip", "panel_dark", Color.white);
            Anchor(silverChip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 262), new Vector2(360, 44));
            MakeIcon(silverChip.transform, "Icon", "icon_silver", new Color(0.82f, 0.90f, 1f),
                new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(28, 28));
            _tomeSilver = MakeText(silverChip.transform, "TomeSilver", "SILVER 000", 26, new Color(0.8f, 0.9f, 1f),
                TextAnchor.MiddleLeft, _font);
            RectTransform silverRt = (RectTransform)_tomeSilver.transform;
            Stretch(silverRt);
            silverRt.offsetMin = new Vector2(52, 0);
            silverRt.offsetMax = new Vector2(-14, 0);

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                Text option = MakeMenuRow(_tomes.transform, "Tome" + i, "", 28, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(0, 150 - i * 86), new Vector2(1100, 66),
                    "button_cyan", new Color(0.42f, 0.5f, 0.66f, 0.72f), Color.white,
                    () => TomeClicked?.Invoke(index), TextAnchor.MiddleCenter, 80f);
                Image icon = MakeIcon(option.transform.parent, "Icon", "icon_tome", Color.white,
                    new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(34, 34));
                icon.transform.SetSiblingIndex(0);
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
            var backdrop = _unlocks.AddComponent<Image>();
            backdrop.color = new Color(0.008f, 0.010f, 0.028f, 0.72f);
            backdrop.raycastTarget = false;

            Image ribbon = MakeSliced(_unlocks.transform, "UnlockRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(720, 100));

            Text title = MakeHeadingAt(_unlocks.transform, "UnlockTitle", Spaced("UNLOCKS"), 54, Color.white,
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(0, 346), new Vector2(1200, 80));
            AddGlow(title, Palette.Amber);

            Image silverChip = MakeSliced(_unlocks.transform, "UnlockSilverChip", "panel_dark", Color.white);
            Anchor(silverChip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 262), new Vector2(360, 44));
            MakeIcon(silverChip.transform, "Icon", "icon_silver", new Color(0.82f, 0.90f, 1f),
                new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(28, 28));
            _unlockSilver = MakeText(silverChip.transform, "UnlockSilver", "SILVER 000", 26,
                new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleLeft, _font);
            RectTransform silverRt = (RectTransform)_unlockSilver.transform;
            Stretch(silverRt);
            silverRt.offsetMin = new Vector2(52, 0);
            silverRt.offsetMax = new Vector2(-14, 0);

            _unlockRowsRoot = MakeRect("UnlockRows", _unlocks.transform);
            Stretch((RectTransform)_unlockRowsRoot);

            // Owned collection sits in the right-hand column so the buyable list can grow freely.
            Image collectionPanel = MakeSliced(_unlocks.transform, "CollectionPanel", "panel_wood", Color.white);
            Anchor(collectionPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(470, -40), new Vector2(860, 420));

            _collectionWeapons = MakeTextAt(_unlocks.transform, "CollectionWeapons", "", 18,
                Palette.A(Color.white, 0.8f), TextAnchor.UpperLeft, _font, new Vector2(0.5f, 0.5f),
                new Vector2(470, 78), new Vector2(800, 180));
            _collectionWeapons.horizontalOverflow = HorizontalWrapMode.Wrap;

            _collectionTomes = MakeTextAt(_unlocks.transform, "CollectionTomes", "", 18,
                Palette.A(Palette.Violet, 0.9f), TextAnchor.UpperLeft, _font, new Vector2(0.5f, 0.5f),
                new Vector2(470, -100), new Vector2(800, 140));
            _collectionTomes.horizontalOverflow = HorizontalWrapMode.Wrap;

            _itemToggle = MakeTextAt(_unlocks.transform, "ItemToggle", "", 22, Palette.Lime,
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(470, -214),
                new Vector2(800, 34));
            MakeClickable(_itemToggle, ToggleItemDrops);

            MakeTextAt(_unlocks.transform, "UnlockHint", "CLICK TO BUY    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f),
                new Vector2(0, -350), new Vector2(900, 30));
        }

        void EnsureUnlockRows(int count)
        {
            while (_unlockRows.Count < count)
            {
                int i = _unlockRows.Count;
                Text row = MakeMenuRow(_unlockRowsRoot, "Unlock" + i, "", 20, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(-470, 200 - i * 44), new Vector2(880, 40),
                    "panel_dark", Color.white, Color.white,
                    () => UnlockClicked?.Invoke(i), TextAnchor.MiddleLeft, 18f);
                _unlockRows.Add(row);
                _unlockRowRoots.Add((RectTransform)row.transform.parent);
            }
        }

        /// <summary>The current purchasable rows in display order; row index maps directly onto this list.</summary>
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
                    Name = ShopName(Shop[i], level),
                    Description = Shop[i].Description,
                    Level = level,
                    Cost = Shop[i].BaseCost + level * Mathf.Max(20, Shop[i].BaseCost / 2),
                    IsCharacter = false,
                    Kind = UnlockKind.ShopUpgrade,
                    Owned = level > 0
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
                    IsCharacter = true,
                    Kind = UnlockKind.Character
                });
            }
            return list;
        }

        static string ShopName(ShopDef shop, int level)
        {
            if (shop.Id == ShopUpgradeIds.WeaponSlots) return "WEAPON SLOT " + Mathf.Min(4, 3 + level);
            if (shop.Id == ShopUpgradeIds.TomeSlots) return "TOME SLOT " + Mathf.Min(4, 3 + level);
            return shop.Name;
        }

        /// <summary>
        /// Owned collection rows shown beside the catalog: every weapon, every tome and the
        /// item-drop toggle. They are not part of <see cref="Catalog"/> and never spend silver.
        /// </summary>
        public static List<UnlockEntry> Collection()
        {
            var list = new List<UnlockEntry>();
            for (int i = 0; i < WeaponDatabase.All.Count; i++)
            {
                WeaponDefinition weapon = WeaponDatabase.All[i];
                list.Add(new UnlockEntry
                {
                    Id = "weapon:" + weapon.Id,
                    Name = weapon.Name,
                    Description = weapon.Description,
                    Kind = UnlockKind.Weapon,
                    Owned = true
                });
            }
            for (int i = 0; i < TomeDatabase.All.Count; i++)
            {
                InRunTomeDefinition tome = TomeDatabase.All[i];
                list.Add(new UnlockEntry
                {
                    Id = "tome:" + tome.Id,
                    Name = tome.Name,
                    Description = tome.Description,
                    Kind = UnlockKind.Tome,
                    Owned = true
                });
            }
            list.Add(new UnlockEntry
            {
                Id = "item_drops",
                Name = "ITEM DROPS",
                Description = "Toggle item offers",
                Kind = UnlockKind.ItemToggle,
                Owned = true,
                IsToggle = true,
                ToggleOn = GameSettings.ItemDrops
            });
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
                    _unlockRowRoots[i].gameObject.SetActive(false);
                    continue;
                }
                _unlockRowRoots[i].gameObject.SetActive(true);
                _unlockRowRoots[i].anchoredPosition = new Vector2(-470, 200 - i * 44);

                UnlockEntry entry = _catalog[i];
                bool afford = meta.Data.Silver >= entry.Cost;
                string state = entry.IsCharacter ? "UNLOCK" : entry.Level > 0 ? "OWNED Lv" + entry.Level : "BUY";
                _unlockRows[i].text = entry.Name
                    + "   [" + state + "]"
                    + "   -   " + entry.Description
                    + "   -   " + entry.Cost + "s";
                _unlockRows[i].fontStyle = i == selected ? FontStyle.Bold : FontStyle.Normal;
                _unlockRows[i].color = i == selected
                    ? Palette.Cyan
                    : afford ? Palette.A(Color.white, 0.75f) : Palette.A(Palette.Red, 0.55f);
            }

            RenderCollection();
        }

        void RenderCollection()
        {
            StringBuilder weapons = new StringBuilder("WEAPONS   ALL OWNED\n");
            StringBuilder tomes = new StringBuilder("TOMES   ALL OWNED\n");
            int weaponCount = 0;
            int tomeCount = 0;

            List<UnlockEntry> collection = Collection();
            for (int i = 0; i < collection.Count; i++)
            {
                UnlockEntry entry = collection[i];
                if (entry.Kind == UnlockKind.Weapon)
                {
                    if (weaponCount++ > 0) weapons.Append("  ·  ");
                    weapons.Append(entry.Name);
                }
                else if (entry.Kind == UnlockKind.Tome)
                {
                    if (tomeCount++ > 0) tomes.Append("  ·  ");
                    tomes.Append(entry.Name);
                }
            }

            _collectionWeapons.text = weapons.ToString();
            _collectionTomes.text = tomes.ToString();
            _itemToggle.text = "ITEM DROPS   [ " + (GameSettings.ItemDrops ? "ON" : "OFF") + " ]   CLICK TO TOGGLE";
            _itemToggle.color = GameSettings.ItemDrops ? Palette.Lime : Palette.A(Color.white, 0.45f);
        }

        void ToggleItemDrops()
        {
            GameSettings.ItemDrops = !GameSettings.ItemDrops;
            GameSettings.Save();
            RenderCollection();
        }

        // ---------------------------------------------------------- visibility

        public void SetTomesVisible(bool visible) => _tomes.SetActive(visible);

        public void SetUnlocksVisible(bool visible) => _unlocks.SetActive(visible);
    }
}
