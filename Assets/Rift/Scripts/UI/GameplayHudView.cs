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
    /// In-run HUD, arcade-corner layout: loadout slots top-left, stage clock and boss bar
    /// top-centre, kills and minimap top-right, and the vitals cluster (HP, XP, currency,
    /// chest, speed) bottom-left. The centre of the screen stays empty for the action.
    /// </summary>
    public sealed class GameplayHudView
    {
        sealed class LoadoutSlot
        {
            public GameObject Root;
            public Text Level;
        }

        const int HpSegments = 12;
        const float SlotSize = 46f;
        const float SlotGap = 6f;

        readonly List<Image> _hpSegments = new List<Image>();
        readonly List<Text> _powerupRows = new List<Text>();
        readonly List<LoadoutSlot> _weaponSlots = new List<LoadoutSlot>();
        readonly List<LoadoutSlot> _tomeSlots = new List<LoadoutSlot>();

        Transform _hudRoot;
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
        Text _boost;
        Text _hpText;
        Text _buffs;
        Text _stealth;
        Text _defense;
        Image _xpFill;
        bool _overtime;

        public void Build(Transform hudRoot, Font font)
        {
            _hudRoot = hudRoot;
            _font = font;

            BuildLoadoutSlots(hudRoot, font);
            BuildTopRight(hudRoot, font);
            BuildStageHeader(hudRoot, font);
            BuildVitals(hudRoot, font);

            // Debug speedometer, bottom-left above the vitals cluster.
            _speed = MakeTextAt(hudRoot, "Speedometer", "SPD: 0.0 u/s", 20, Palette.Lime,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_speed.rectTransform, Vector2.zero, Vector2.zero, new Vector2(52, 202), new Vector2(300, 24));
            _speed.gameObject.SetActive(GameSettings.Speedometer);

            _boost = MakeTextAt(hudRoot, "Boost", "", 18, Palette.Amber, TextAnchor.MiddleLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_boost.rectTransform, Vector2.zero, Vector2.zero, new Vector2(330, 202), new Vector2(160, 24));
            _boost.gameObject.SetActive(GameSettings.Speedometer);

            MakeIcon(hudRoot.transform, "SpeedIcon", "icon_speed", Palette.Lime,
                new Vector2(0, 0), new Vector2(32, 214), new Vector2(26, 26));
        }

        // ------------------------------------------------------------- build

        void BuildLoadoutSlots(Transform hudRoot, Font font)
        {
            // Hidden text fallbacks kept for the old text-wall API.
            _weapons = MakeTextAt(hudRoot, "Weapons", "", 20, Palette.A(Palette.Lime, 0.85f),
                TextAnchor.LowerLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            _weapons.gameObject.SetActive(false);

            _tomes = MakeTextAt(hudRoot, "Tomes", "", 20, Palette.A(Palette.Violet, 0.9f),
                TextAnchor.LowerLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            _tomes.gameObject.SetActive(false);

            // Status rows under the loadout; each hides itself while empty.
            _buffs = StatusRow(hudRoot, "Buffs", -122, Palette.Amber);
            _stealth = StatusRow(hudRoot, "Stealth", -146, Palette.Cyan);
            _defense = StatusRow(hudRoot, "Defense", -170, Palette.Lime);

            _wave = MakeTextAt(hudRoot, "Wave", "WAVE 1", 20, Palette.Magenta, TextAnchor.UpperLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(_wave.rectTransform, 20, -196, 240, 24);
            _wave.fontStyle = FontStyle.Bold;

            _elapsed = MakeTextAt(hudRoot, "Elapsed", "00:00", 18, Palette.A(Palette.Magenta, 0.8f),
                TextAnchor.UpperLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(_elapsed.rectTransform, 20, -220, 160, 22);
        }

        Text StatusRow(Transform parent, string name, float y, Color color)
        {
            Text row = MakeTextAt(parent, name, "", 15, Palette.A(color, 0.95f), TextAnchor.UpperLeft,
                _font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(row.rectTransform, 20, y, 360, 20);
            row.gameObject.SetActive(false);
            return row;
        }

        void BuildTopRight(Transform hudRoot, Font font)
        {
            Image killChip = MakeSliced(hudRoot, "KillChip", "panel_dark", new Color(1f, 1f, 1f, 0.85f));
            Place(killChip.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -20), new Vector2(190, 52));

            _kills = MakeTextAt(killChip.transform, "Kills", "KILLS 000", 26, Color.white, TextAnchor.MiddleLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_kills.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(170, 30));
            _kills.fontStyle = FontStyle.Bold;
            AddDepth(_kills, new Color(0f, 0f, 0f, 0.85f), false);

            _best = MakeTextAt(killChip.transform, "Best", "BEST 000", 14, Palette.A(Palette.Cyan, 0.75f),
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_best.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 6), new Vector2(160, 18));
        }

        void BuildStageHeader(Transform hudRoot, Font font)
        {
            Image ribbon = MakeSliced(hudRoot, "StageRibbon", "banner", Color.white);
            Place(ribbon.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(460, 92));

            _stageTimer = MakeTextAt(hudRoot, "StageTimer", "10:00", 50, Color.white, TextAnchor.UpperCenter,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_stageTimer.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(800, 60));
            _stageTimer.fontStyle = FontStyle.Bold;
            AddDepth(_stageTimer, new Color(0.02f, 0.01f, 0.05f, 0.9f));

            Image infoPill = MakeSliced(hudRoot, "StageInfoPill", "panel_dark", new Color(1f, 1f, 1f, 0.72f));
            Place(infoPill.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(700, 28));

            _stageInfo = MakeTextAt(hudRoot, "StageInfo", "", 16, Palette.A(Palette.Cyan, 0.95f),
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_stageInfo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(680, 26));

            BuildBossBar(hudRoot, font);
        }

        void BuildBossBar(Transform hudRoot, Font font)
        {
            RectTransform root = MakeRect("BossBar", hudRoot);
            Place(root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(760, 40));
            _bossRoot = root.gameObject;

            var bg = root.gameObject.AddComponent<Image>();
            ApplyArt(bg, "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            bg.raycastTarget = false;

            MakeIcon(root, "BossIcon", "icon_boss", Palette.Red, new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(28, 28));

            _bossFill = MakeArtBar(root, "Fill", "bar_boss", new Vector2(0.5f, 0.5f), new Vector2(14, 0),
                new Vector2(690, 24), new Color(0f, 0f, 0f, 0.6f));

            _bossLabel = MakeTextAt(root, "Label", "", 16, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(14, 0), new Vector2(660, 24));
            _bossLabel.fontStyle = FontStyle.Bold;
            AddDepth(_bossLabel, new Color(0f, 0f, 0f, 0.9f), false);

            _bossRoot.SetActive(false);
        }

        void BuildVitals(Transform hudRoot, Font font)
        {
            // HP frame with segmented cells.
            Image hpFrame = MakeSliced(hudRoot, "HpFrame", "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            Place(hpFrame.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 18), new Vector2(470, 46));

            MakeIcon(hpFrame.transform, "Heart", "icon_heart", Palette.Red,
                new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(28, 28));

            for (int i = 0; i < HpSegments; i++)
            {
                RectTransform cell = MakeRect("Hp" + i, hpFrame.transform);
                Place(cell, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50 + i * 33, 0), new Vector2(30, 20));
                var image = cell.gameObject.AddComponent<Image>();
                image.sprite = UiArt.Load("bar_hp");
                image.color = new Color(0.22f, 0.09f, 0.11f, 0.9f);
                image.raycastTarget = false;
                _hpSegments.Add(image);
            }

            _hpText = MakeTextAt(hpFrame.transform, "HpText", "", 15, Color.white, TextAnchor.MiddleRight,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_hpText.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(110, 20));
            _hpText.fontStyle = FontStyle.Bold;
            AddDepth(_hpText, new Color(0f, 0f, 0f, 0.9f), false);

            // XP bar + level badge.
            Image levelChip = MakeSliced(hudRoot, "LevelChip", "panel_dark", new Color(1f, 1f, 1f, 0.9f));
            Place(levelChip.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 74), new Vector2(96, 28));
            _level = MakeTextAt(levelChip.transform, "Level", "LV 1", 18, Palette.Cyan, TextAnchor.MiddleCenter,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(_level.rectTransform);
            _level.fontStyle = FontStyle.Bold;

            _xpFill = MakeArtBar(hudRoot, "XpBar", "bar_xp", Vector2.zero, new Vector2(122, 74),
                new Vector2(366, 28), new Color(0.02f, 0.03f, 0.06f, 0.9f));
            _xpFill.fillAmount = 0f;

            // Gold / silver counters.
            Image currencyChip = MakeSliced(hudRoot, "CurrencyChip", "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            Place(currencyChip.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 112), new Vector2(470, 38));
            MakeIcon(currencyChip.transform, "GoldIcon", "icon_gold", Color.white,
                new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(28, 28));
            _currency = MakeText(currencyChip.transform, "Currency", "", 20, Color.white, TextAnchor.MiddleLeft, font);
            Place((RectTransform)_currency.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(140, 28));
            _currency.fontStyle = FontStyle.Bold;

            MakeIcon(currencyChip.transform, "SilverIcon", "icon_silver", Color.white,
                new Vector2(0, 0.5f), new Vector2(220, 0), new Vector2(28, 28));
            _silver = MakeText(currencyChip.transform, "Silver", "", 20, new Color(0.84f, 0.9f, 1f),
                TextAnchor.MiddleLeft, font);
            Place((RectTransform)_silver.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(240, 0), new Vector2(180, 28));
            _silver.fontStyle = FontStyle.Bold;

            // Next chest cost.
            Image chestChip = MakeSliced(hudRoot, "ChestChip", "panel_dark", new Color(1f, 1f, 1f, 0.72f));
            Place(chestChip.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 158), new Vector2(470, 32));
            MakeIcon(chestChip.transform, "ChestIcon", "icon_chest", Palette.Amber,
                new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(26, 26));
            _chest = MakeText(chestChip.transform, "ChestCost", "", 16, Palette.A(Palette.Amber, 0.9f),
                TextAnchor.MiddleLeft, font);
            RectTransform chestRt = (RectTransform)_chest.transform;
            Stretch(chestRt);
            chestRt.offsetMin = new Vector2(42, 0);
            chestRt.offsetMax = new Vector2(-10, 0);
        }

        LoadoutSlot MakeLoadoutSlot(string name, string icon, Color accent, float y, int index)
        {
            Image frame = MakeSliced(_hudRoot, name, "panel_slot", Color.white);
            Place(frame.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(18 + index * (SlotSize + SlotGap), y), new Vector2(SlotSize, SlotSize));

            LoadoutSlot slot = new LoadoutSlot { Root = frame.gameObject };
            MakeIcon(frame.transform, "Icon", icon, accent, new Vector2(0.5f, 0.5f), new Vector2(0, 3), new Vector2(30, 30));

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
            float ratio = max > 0 ? Mathf.Clamp01(hp / (float)max) : 0f;
            int filled = Mathf.CeilToInt(ratio * HpSegments);
            for (int i = 0; i < _hpSegments.Count; i++)
            {
                bool on = i < filled;
                _hpSegments[i].color = on
                    ? Color.Lerp(new Color(0.55f, 0.08f, 0.12f, 1f), new Color(1f, 0.35f, 0.35f, 1f), 0.55f)
                    : new Color(0.20f, 0.08f, 0.10f, 0.85f);
            }
            _hpText.text = Mathf.Max(0, hp) + " / " + Mathf.Max(0, max);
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
                if (_boost != null) _boost.gameObject.SetActive(value);
            }
        }

        static readonly Color SpeedYellow = new Color(1f, 0.88f, 0.15f);

        /// <summary>Live movement speed; the readout turns gold while bunny-hopping above walk speed.</summary>
        public void SetSpeed(float speed, float baseSpeed)
        {
            if (_speed == null) return;
            float clamped = Mathf.Max(0f, speed);
            bool boosting = clamped > baseSpeed + 0.05f;
            _speed.text = "SPD: " + clamped.ToString("0.0") + " u/s";
            _speed.color = boosting ? SpeedYellow : Palette.A(Palette.Cyan, 0.85f);
            if (_boost == null) return;
            _boost.text = boosting ? "B-HOP" : "";
            _boost.color = Palette.Amber;
        }

        // ------------------------------------------------------------ loadout

        public void SetWeapons(List<WeaponInstance> weapons)
        {
            int count = weapons?.Count ?? 0;
            EnsureLoadoutSlots(_weaponSlots, count, "WeaponSlot", "icon_weapon", Palette.Amber, -14);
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
            EnsureLoadoutSlots(_tomeSlots, count, "TomeSlot", "icon_tome", Palette.Violet, -66);
            if (count == 0)
            {
                if (_tomes != null) _tomes.text = "";
                return;
            }

            for (int i = 0; i < _tomeSlots.Count; i++)
            {
                if (i >= count) continue;
                _tomeSlots[i].Level.text = tomes[i] != null ? tomes[i].Level.ToString() : "";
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

        /// <summary>Active buff badge line (world events); empty hides it.</summary>
        public void SetBuffs(string text)
        {
            if (_buffs == null) return;
            string clean = Sanitize(text);
            bool show = !string.IsNullOrEmpty(clean);
            _buffs.gameObject.SetActive(show);
            if (show) _buffs.text = clean;
        }

        /// <summary>Evasion indicator.</summary>
        public void SetStealth(bool inBrush)
        {
            if (_stealth == null) return;
            _stealth.gameObject.SetActive(inBrush);
            if (inBrush) _stealth.text = "EVASION  HIDDEN";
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
                Text row = MakeTextAt(_hudRoot, "Powerup" + i, "", 17, Palette.Lime,
                    TextAnchor.MiddleRight, _font, Vector2.zero, Vector2.zero, Vector2.zero);
                Place(row.rectTransform, new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-28, -344 - i * 24), new Vector2(240, 22));
                _powerupRows.Add(row);
            }

            for (int i = 0; i < _powerupRows.Count; i++)
            {
                bool active = i < count;
                _powerupRows[i].gameObject.SetActive(active);
                if (!active) continue;
                PowerupStatus status = powerups[i];
                _powerupRows[i].text = Sanitize((status.Name ?? "POWERUP") + "  " + Mathf.CeilToInt(Mathf.Max(0f, status.Remaining)) + "s");
                _powerupRows[i].color = status.Remaining <= 3f ? Palette.Amber : Palette.Lime;
            }
        }

        /// <summary>Animates the overtime pulse; called from the Hud facade every frame.</summary>
        public void Tick()
        {
            if (_speed != null && _speed.gameObject.activeSelf != GameSettings.Speedometer)
            {
                _speed.gameObject.SetActive(GameSettings.Speedometer);
                if (_boost != null) _boost.gameObject.SetActive(GameSettings.Speedometer);
            }

            if (!_overtime || _stageTimer == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
            _stageTimer.color = Color.Lerp(Palette.Red, new Color(1f, 0.85f, 0.8f), pulse);
            float scale = 1f + pulse * 0.04f;
            _stageTimer.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
