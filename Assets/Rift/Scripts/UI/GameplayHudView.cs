using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// In-run HUD: framed counters, wave clock, ribboned stage timer, boss bar, heart icons,
    /// XP bar, icon loadout slots, currency chips and active powerups.
    /// </summary>
    public sealed class GameplayHudView
    {
        sealed class LoadoutSlot
        {
            public GameObject Root;
            public Text Level;
        }

        readonly List<Image> _hearts = new List<Image>();
        readonly List<Text> _powerupRows = new List<Text>();
        readonly List<LoadoutSlot> _weaponSlots = new List<LoadoutSlot>();
        readonly List<LoadoutSlot> _tomeSlots = new List<LoadoutSlot>();

        Transform _hudRoot;
        RectTransform _heartsRoot;
        Font _font;
        Text _kills;
        Text _best;
        Text _wave;
        Text _elapsed;
        Text _stageTimer;
        Text _stageInfo;
        GameObject _bossRoot;
        Image _bossFill;
        Text _bossLabel;
        Text _level;
        Text _weapons;
        Text _tomes;
        Text _currency;
        Text _silver;
        Text _chest;
        Text _speed;
        Text _buffs;
        Text _stealth;
        Text _defense;
        Image _xpFill;
        bool _overtime;

        public void Build(Transform hudRoot, Font font)
        {
            _hudRoot = hudRoot;
            _font = font;

            BuildTopLeft(hudRoot, font);
            BuildStageHeader(hudRoot, font);

            // Top-right: hearts (minimap and powerups are built by their own views).
            _heartsRoot = MakeRect("Hearts", hudRoot);
            Anchor(_heartsRoot, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(360, 40));
            _heartsRoot.pivot = new Vector2(1, 1);

            BuildXpBar(hudRoot, font);
            BuildLoadout(hudRoot, font);
            BuildCurrency(hudRoot, font);

            // Debug speedometer, above the currency readout.
            _speed = MakeTextAt(hudRoot, "Speedometer", "SPD: 0.0 u/s", 22, Palette.Lime,
                TextAnchor.LowerRight, font, new Vector2(1, 0), new Vector2(-40, 140), new Vector2(420, 26));
            _speed.rectTransform.pivot = new Vector2(1, 0);
            _speed.gameObject.SetActive(GameSettings.Speedometer);
        }

        // ------------------------------------------------------------- build

        void BuildTopLeft(Transform hudRoot, Font font)
        {
            Image panel = MakeSliced(hudRoot, "VitalsPanel", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(panel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -14), new Vector2(400, 238));

            // Counters and wave clock.
            _kills = MakeTextAt(panel.transform, "Kills", "KILLS 000", 46, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(18, -10), new Vector2(360, 58));
            Pivot(_kills.rectTransform, new Vector2(0, 1));
            _kills.fontStyle = FontStyle.Bold;
            AddDepth(_kills, new Color(0f, 0f, 0f, 0.85f));

            _best = MakeTextAt(panel.transform, "Best", "BEST 000", 20, Palette.A(Palette.Cyan, 0.75f),
                TextAnchor.UpperLeft, font, new Vector2(0, 1), new Vector2(20, -68), new Vector2(300, 26));
            Pivot(_best.rectTransform, new Vector2(0, 1));

            _wave = MakeTextAt(panel.transform, "Wave", "WAVE 1", 30, Palette.Magenta, TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(20, -98), new Vector2(240, 36));
            Pivot(_wave.rectTransform, new Vector2(0, 1));
            _wave.fontStyle = FontStyle.Bold;

            _elapsed = MakeTextAt(panel.transform, "Elapsed", "00:00", 20, Palette.A(Palette.Magenta, 0.8f),
                TextAnchor.UpperRight, font, new Vector2(1, 1), new Vector2(-20, -104), new Vector2(120, 26));
            Pivot(_elapsed.rectTransform, new Vector2(1, 1));

            // Status rows under the wave clock; each hides itself while empty.
            _buffs = StatusRow(panel.transform, "Buffs", -140, Palette.Amber);
            _stealth = StatusRow(panel.transform, "Stealth", -166, Palette.Cyan);
            _defense = StatusRow(panel.transform, "Defense", -192, Palette.Lime);
        }

        Text StatusRow(Transform parent, string name, float y, Color color)
        {
            Text row = MakeTextAt(parent, name, "", 18, Palette.A(color, 0.95f), TextAnchor.UpperLeft,
                _font, new Vector2(0, 1), new Vector2(20, y), new Vector2(360, 22));
            Pivot(row.rectTransform, new Vector2(0, 1));
            row.gameObject.SetActive(false);
            return row;
        }

        void BuildStageHeader(Transform hudRoot, Font font)
        {
            Image ribbon = MakeSliced(hudRoot, "StageRibbon", "banner", Color.white);
            Place(ribbon.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(420, 92));

            _stageTimer = MakeTextAt(hudRoot, "StageTimer", "10:00", 50, Color.white, TextAnchor.UpperCenter,
                font, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(800, 64));
            Pivot(_stageTimer.rectTransform, new Vector2(0.5f, 1));
            _stageTimer.fontStyle = FontStyle.Bold;
            AddDepth(_stageTimer, new Color(0.02f, 0.01f, 0.05f, 0.9f));

            _stageInfo = MakeTextAt(hudRoot, "StageInfo", "", 20, Palette.A(Palette.Cyan, 0.85f),
                TextAnchor.UpperCenter, font, new Vector2(0.5f, 1), new Vector2(0, -106), new Vector2(900, 26));
            Pivot(_stageInfo.rectTransform, new Vector2(0.5f, 1));

            BuildBossBar(hudRoot, font);
        }

        void BuildBossBar(Transform hudRoot, Font font)
        {
            RectTransform root = MakeRect("BossBar", hudRoot);
            Place(root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(640, 34));
            _bossRoot = root.gameObject;

            var bg = root.gameObject.AddComponent<Image>();
            ApplyArt(bg, "panel_dark", new Color(1f, 1f, 1f, 0.85f));
            bg.raycastTarget = false;

            _bossFill = MakeArtBar(root, "Fill", "bar_boss", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(612, 20), new Color(0f, 0f, 0f, 0.6f));

            _bossLabel = MakeTextAt(root, "Label", "", 16, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 24));
            _bossLabel.fontStyle = FontStyle.Bold;
            AddDepth(_bossLabel, new Color(0f, 0f, 0f, 0.9f), false);

            _bossRoot.SetActive(false);
        }

        void BuildXpBar(Transform hudRoot, Font font)
        {
            _xpFill = MakeArtBar(hudRoot, "XpBar", "bar_xp", new Vector2(0.5f, 0), new Vector2(0, 30),
                new Vector2(1240, 18), new Color(0.02f, 0.03f, 0.06f, 0.9f));
            _xpFill.fillAmount = 0f;

            Image levelChip = MakeSliced(hudRoot, "LevelChip", "panel_dark", new Color(1f, 1f, 1f, 0.9f));
            Place(levelChip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-716, 4), new Vector2(190, 36));
            MakeIcon(levelChip.transform, "Icon", "icon_keystone", Palette.Cyan,
                new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(28, 28));
            _level = MakeTextAt(levelChip.transform, "Level", "LV 1", 24, Palette.Cyan, TextAnchor.MiddleLeft,
                font, new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(140, 30));
            _level.fontStyle = FontStyle.Bold;
        }

        void BuildLoadout(Transform hudRoot, Font font)
        {
            // Icon slots replace the old text wall; the text fields stay as hidden fallbacks.
            _weapons = MakeTextAt(hudRoot, "Weapons", "", 20, Palette.A(Palette.Lime, 0.85f),
                TextAnchor.LowerLeft, font, new Vector2(0, 0), new Vector2(24, 76), new Vector2(700, 26));
            Pivot(_weapons.rectTransform, new Vector2(0, 0));
            _weapons.gameObject.SetActive(false);

            _tomes = MakeTextAt(hudRoot, "Tomes", "", 20, Palette.A(Palette.Violet, 0.9f),
                TextAnchor.LowerLeft, font, new Vector2(0, 0), new Vector2(24, 26), new Vector2(700, 26));
            Pivot(_tomes.rectTransform, new Vector2(0, 0));
            _tomes.gameObject.SetActive(false);
        }

        LoadoutSlot MakeLoadoutSlot(string name, string icon, Color accent, float y, int index)
        {
            Image frame = MakeSliced(_hudRoot, name, "panel_dark", new Color(1f, 1f, 1f, 0.85f));
            Place(frame.rectTransform, new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(22 + index * 50, y), new Vector2(44, 44));

            LoadoutSlot slot = new LoadoutSlot { Root = frame.gameObject };
            MakeIcon(frame.transform, "Icon", icon, accent, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(32, 32));

            slot.Level = MakeText(frame.transform, "Level", "", 13, Color.white, TextAnchor.LowerRight, _font);
            RectTransform levelRt = (RectTransform)slot.Level.transform;
            Stretch(levelRt);
            levelRt.offsetMin = new Vector2(2, 2);
            levelRt.offsetMax = new Vector2(-4, -2);
            slot.Level.fontStyle = FontStyle.Bold;
            AddDepth(slot.Level, new Color(0f, 0f, 0f, 0.9f), false);
            return slot;
        }

        void EnsureLoadoutSlots(List<LoadoutSlot> slots, int count, string prefix, string icon, Color accent, float y)
        {
            while (slots.Count < count)
            {
                slots.Add(MakeLoadoutSlot(prefix + slots.Count, icon, accent, y, slots.Count));
            }
            for (int i = 0; i < slots.Count; i++) slots[i].Root.SetActive(i < count);
        }

        void BuildCurrency(Transform hudRoot, Font font)
        {
            Image goldChip = MakeSliced(hudRoot, "CurrencyChip", "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            Place(goldChip.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 76), new Vector2(460, 42));
            MakeIcon(goldChip.transform, "GoldIcon", "icon_gold", Color.white,
                new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(32, 32));
            _currency = MakeText(goldChip.transform, "Currency", "", 22, Color.white, TextAnchor.MiddleLeft, font);
            RectTransform goldRt = (RectTransform)_currency.transform;
            Place(goldRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(160, 30));
            _currency.fontStyle = FontStyle.Bold;

            MakeIcon(goldChip.transform, "SilverIcon", "icon_silver", Color.white,
                new Vector2(0, 0.5f), new Vector2(224, 0), new Vector2(32, 32));
            _silver = MakeText(goldChip.transform, "Silver", "", 22, new Color(0.84f, 0.9f, 1f),
                TextAnchor.MiddleLeft, font);
            RectTransform silverRt = (RectTransform)_silver.transform;
            Place(silverRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(244, 0), new Vector2(170, 30));
            _silver.fontStyle = FontStyle.Bold;

            Image chestChip = MakeSliced(hudRoot, "ChestChip", "panel_dark", new Color(1f, 1f, 1f, 0.72f));
            Place(chestChip.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 34), new Vector2(460, 36));
            MakeIcon(chestChip.transform, "ChestIcon", "icon_chest", Palette.Amber,
                new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(30, 30));
            _chest = MakeText(chestChip.transform, "ChestCost", "", 18, Palette.A(Palette.Amber, 0.9f),
                TextAnchor.MiddleLeft, font);
            RectTransform chestRt = (RectTransform)_chest.transform;
            Stretch(chestRt);
            chestRt.offsetMin = new Vector2(44, 0);
            chestRt.offsetMax = new Vector2(-10, 0);
        }

        // ------------------------------------------------------------ counters

        public void SetKills(int kills) => _kills.text = "KILLS " + kills.ToString("D3");

        public void SetBest(int best) => _best.text = "BEST " + best.ToString("D3");

        public void SetWave(int wave, float elapsed)
        {
            _wave.text = "WAVE " + wave;
            int m = Mathf.FloorToInt(elapsed / 60f);
            int s = Mathf.FloorToInt(elapsed % 60f);
            _elapsed.text = m.ToString("00") + ":" + s.ToString("00");
        }

        // --------------------------------------------------------- stage clock

        /// <summary>Big top-center countdown; turns pulsing red in overtime.</summary>
        public void SetStageTimer(float remainingSeconds, bool overtime)
        {
            _overtime = overtime;
            int total = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
            _stageTimer.text = (overtime ? "OVERTIME  " : "")
                + (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
            if (overtime) return;
            // Tick() owns color and scale while overtime, so a per-frame call here cannot cancel the pulse.
            _stageTimer.color = Color.white;
            _stageTimer.rectTransform.localScale = Vector3.one;
        }

        public void SetStageInfo(string stageName, int tier)
        {
            _stageInfo.text = "STAGE  " + (stageName ?? "-") + "   //   TIER " + tier;
        }

        public void SetBossHp(float current, float max)
        {
            _bossRoot.SetActive(true);
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _bossFill.fillAmount = ratio;
            _bossFill.color = Color.Lerp(Palette.Red, Palette.Amber, ratio);
            _bossLabel.text = "BOSS  " + Mathf.CeilToInt(Mathf.Max(0f, current)) + " / " + Mathf.CeilToInt(Mathf.Max(0f, max));
        }

        public void HideBossHp() => _bossRoot.SetActive(false);

        // ----------------------------------------------------------- resources

        public void SetHp(int hp, int max)
        {
            while (_hearts.Count < max)
            {
                var rt = MakeRect("Heart", _heartsRoot);
                int index = _hearts.Count;
                Anchor(rt, new Vector2(1, 1), new Vector2(-index * 36, 0), new Vector2(32, 32));
                rt.pivot = new Vector2(1, 1);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = UiArt.Icon("icon_heart");
                img.preserveAspect = true;
                img.raycastTarget = false;
                _hearts.Add(img);
            }
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].gameObject.SetActive(i < max);
                _hearts[i].color = i < hp ? Color.white : new Color(0.24f, 0.24f, 0.30f, 0.55f);
            }
        }

        public void SetLevel(int level, float progress)
        {
            _level.text = "LV " + level;
            _xpFill.fillAmount = Mathf.Clamp01(progress);
        }

        public void SetCurrency(int gold, int silver)
        {
            _currency.text = gold.ToString();
            _currency.color = new Color(1f, 0.80f, 0.26f);
            if (_silver != null)
            {
                _silver.text = silver.ToString();
                _silver.color = new Color(0.84f, 0.9f, 1f);
            }
        }

        public void SetChestCost(int cost)
        {
            _chest.text = "NEXT CHEST  " + cost + "s";
        }

        // --------------------------------------------------------- speedometer

        /// <summary>Shows or hides the debug speedometer readout (backed by the persisted setting).</summary>
        public bool SpeedometerVisible
        {
            get => GameSettings.Speedometer;
            set
            {
                GameSettings.Speedometer = value;
                if (_speed != null) _speed.gameObject.SetActive(value);
            }
        }

        static readonly Color SpeedYellow = new Color(1f, 0.88f, 0.15f);

        /// <summary>Live movement speed; the readout turns yellow above the base walk speed.</summary>
        public void SetSpeed(float speed, float baseSpeed)
        {
            if (_speed == null) return;
            float clamped = Mathf.Max(0f, speed);
            _speed.text = "SPD: " + clamped.ToString("0.0") + " u/s";
            _speed.color = clamped > baseSpeed + 0.05f ? SpeedYellow : Palette.A(Palette.Cyan, 0.85f);
        }

        // ------------------------------------------------------------ loadout

        public void SetWeapons(List<WeaponInstance> weapons)
        {
            int count = weapons?.Count ?? 0;
            EnsureLoadoutSlots(_weaponSlots, count, "WeaponSlot", "icon_weapon", Palette.Amber, 76);
            for (int i = 0; i < _weaponSlots.Count; i++)
            {
                if (i >= count) continue;
                _weaponSlots[i].Level.text = weapons[i].Level.ToString();
            }
            if (_weapons != null) _weapons.text = FormatWeapons(weapons);
        }

        public void SetLoadout(List<WeaponInstance> weapons, List<TomeInstance> tomes)
        {
            SetWeapons(weapons);

            int count = tomes?.Count ?? 0;
            EnsureLoadoutSlots(_tomeSlots, count, "TomeSlot", "icon_tome", Palette.Violet, 26);
            if (count == 0)
            {
                if (_tomes != null) _tomes.text = "";
                return;
            }

            var sb = new StringBuilder("TOME  ");
            for (int i = 0; i < tomes.Count; i++)
            {
                if (i > 0) sb.Append("   ·   ");
                TomeInstance tome = tomes[i];
                sb.Append(tome?.Def != null ? tome.Name : "?");
            }
            if (_tomes != null) _tomes.text = sb.ToString();
        }

        static string FormatWeapons(List<WeaponInstance> weapons)
        {
            if (weapons == null || weapons.Count == 0) return "";
            var sb = new StringBuilder("WPN  ");
            for (int i = 0; i < weapons.Count; i++)
            {
                if (i > 0) sb.Append("   ·   ");
                sb.Append(weapons[i].Def.Name).Append(' ').Append(weapons[i].Level);
            }
            return sb.ToString();
        }

        // ----------------------------------------------------------- powerups

        /// <summary>Jungle buff / drake / iconic badge line; empty hides it.</summary>
        public void SetBuffs(string text)
        {
            if (_buffs == null) return;
            bool show = !string.IsNullOrEmpty(text);
            _buffs.gameObject.SetActive(show);
            if (show) _buffs.text = text;
        }

        /// <summary>Stealth indicator while hidden in brush.</summary>
        public void SetStealth(bool inBrush)
        {
            if (_stealth == null) return;
            _stealth.gameObject.SetActive(inBrush);
            if (inBrush) _stealth.text = "STEALTH  HIDDEN IN BRUSH";
        }

        /// <summary>Shield / invulnerability indicator.</summary>
        public void SetDefense(bool shielded)
        {
            if (_defense == null) return;
            _defense.gameObject.SetActive(shielded);
            if (shielded) _defense.text = "DEFENSE  SHIELDED";
        }

        public void SetPowerups(IReadOnlyList<PowerupStatus> powerups)
        {
            int count = powerups?.Count ?? 0;
            while (_powerupRows.Count < count)
            {
                int i = _powerupRows.Count;
                Text row = MakeTextAt(_hudRoot, "Powerup" + i, "", 20, Palette.Lime,
                    TextAnchor.MiddleRight, _font,
                    new Vector2(1, 1), new Vector2(-40, -376 - i * 28), new Vector2(260, 24));
                RectTransform rt = (RectTransform)row.transform;
                rt.pivot = new Vector2(1, 1);
                _powerupRows.Add(row);
            }

            for (int i = 0; i < _powerupRows.Count; i++)
            {
                bool active = i < count;
                _powerupRows[i].gameObject.SetActive(active);
                if (!active) continue;
                PowerupStatus status = powerups[i];
                _powerupRows[i].text = (status.Name ?? "POWERUP") + "  " + Mathf.CeilToInt(Mathf.Max(0f, status.Remaining)) + "s";
                _powerupRows[i].color = status.Remaining <= 3f ? Palette.Amber : Palette.Lime;
            }
        }

        /// <summary>Animates the overtime pulse; called from the Hud facade every frame.</summary>
        public void Tick()
        {
            if (_speed != null && _speed.gameObject.activeSelf != GameSettings.Speedometer)
                _speed.gameObject.SetActive(GameSettings.Speedometer);

            if (!_overtime || _stageTimer == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
            _stageTimer.color = Color.Lerp(Palette.Red, new Color(1f, 0.85f, 0.8f), pulse);
            float scale = 1f + pulse * 0.04f;
            _stageTimer.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        // ------------------------------------------------------------- layout

        /// <summary>Anchor + pivot aware placement (Anchor() always uses a centered pivot).</summary>
        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static void Pivot(RectTransform rt, Vector2 pivot) => rt.pivot = pivot;
    }
}
