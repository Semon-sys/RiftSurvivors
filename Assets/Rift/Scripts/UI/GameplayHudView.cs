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
    /// In-run HUD, arcade-corner layout: 44px loadout slots top-left, the big stage clock and
    /// boss bar top-centre, kills + square minimap top-right, and the vitals cluster (HP, XP,
    /// currency, chest, speedometer) bottom-left. The centre 70% of the screen stays empty for
    /// the action; the only bottom-centre element is a contextual [E] prompt.
    /// </summary>
    public sealed class GameplayHudView
    {
        sealed class LoadoutSlot
        {
            public GameObject Root;
            public Text Level;
            public Image Icon;
        }

        const float SlotSize = 44f;
        const float SlotGap = 5f;

        readonly List<Text> _powerupRows = new List<Text>();
        readonly List<LoadoutSlot> _weaponSlots = new List<LoadoutSlot>();
        readonly List<LoadoutSlot> _tomeSlots = new List<LoadoutSlot>();
        readonly Image[] _speedPips = new Image[3];

        Transform _hudRoot;
        Font _font;
        Text _kills;
        Text _best;
        Text _wave;
        Text _elapsed;
        Text _stageTimer;
        Image _stageInfoPill;
        Text _stageInfo;
        GameObject _fpsChip;
        Text _fpsText;
        float _fpsTimer;
        int _fpsFrames;
        int _lastFps = -1;
        GameObject _bossRoot;
        Image _bossFill;
        Text _bossLabel;
        Text _level;
        Text _weapons;
        Text _tomes;
        Text _currencyGold;
        Text _currencySilver;
        Text _chest;
        Text _speed;
        Text _boost;
        Text _hpText;
        Text _buffs;
        Text _stealth;
        Text _defense;
        Image _hpFill;
        Image _xpFill;
        GameObject _promptRoot;
        Text _promptText;
        bool _overtime;
        float _remaining = StageSecondsDefault;

        const float StageSecondsDefault = 600f;

        // Dirty gates: repeated per-frame values skip text rebuilds and allocations.
        DirtyInt _killsDirty, _bestDirty, _waveDirty, _elapsedDirty, _timerDirty;
        DirtyInt _hpDirty, _maxHpDirty, _levelDirty, _goldDirty, _silverDirty, _chestDirty;
        DirtyFloat _xpDirty, _speedDirty;
        int _speedTier = -1;

        public void Build(Transform hudRoot, Font font)
        {
            _hudRoot = hudRoot;
            _font = font;

            BuildLoadoutSlots(hudRoot, font);
            BuildTopRight(hudRoot, font);
            BuildStageHeader(hudRoot, font);
            BuildVitals(hudRoot, font);
            BuildPrompt(hudRoot, font);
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
            _buffs = StatusRow(hudRoot, "Buffs", -116, Palette.Amber);
            _stealth = StatusRow(hudRoot, "Stealth", -138, Palette.Cyan);
            _defense = StatusRow(hudRoot, "Defense", -160, Palette.Lime);

            _wave = MakeTextAt(hudRoot, "Wave", "WAVE 1", 18, Palette.Magenta, TextAnchor.UpperLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(_wave.rectTransform, 20, -184, 240, 22);
            _wave.fontStyle = FontStyle.Bold;
            AddDepth(_wave, UiTheme.Ink, false);

            _elapsed = MakeTextAt(hudRoot, "Elapsed", "00:00", 16, Palette.A(Palette.Magenta, 0.85f),
                TextAnchor.UpperLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(_elapsed.rectTransform, 20, -206, 160, 20);
        }

        Text StatusRow(Transform parent, string name, float y, Color color)
        {
            Text row = MakeTextAt(parent, name, "", 14, Palette.A(color, 0.95f), TextAnchor.UpperLeft,
                _font, Vector2.zero, Vector2.zero, Vector2.zero);
            TopLeft(row.rectTransform, 20, y, 360, 18);
            row.gameObject.SetActive(false);
            return row;
        }

        void BuildTopRight(Transform hudRoot, Font font)
        {
            // Kill counter sits directly above the minimap.
            Image killChip = MakeSliced(hudRoot, "KillChip", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(killChip.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -16), new Vector2(220, 50));

            _kills = MakeTextAt(killChip.transform, "Kills", "KILLS 000", 26, Color.white, TextAnchor.MiddleLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_kills.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 4), new Vector2(200, 28));
            _kills.fontStyle = FontStyle.Bold;
            AddDepth(_kills, UiTheme.Ink, false);

            _best = MakeTextAt(killChip.transform, "Best", "BEST 000", 13, Palette.A(Palette.Cyan, 0.85f),
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_best.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 4), new Vector2(180, 16));

            // Optional live FPS counter pill controlled by Settings -> GAMEPLAY -> FPS COUNTER.
            Image fpsChip = MakeSliced(hudRoot, "FpsChip", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(fpsChip.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-252, -16), new Vector2(124, 38));
            _fpsChip = fpsChip.gameObject;
            _fpsText = MakeTextAt(fpsChip.transform, "FpsText", "FPS --", 18, Palette.Lime, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 26));
            _fpsText.fontStyle = FontStyle.Bold;
            AddDepth(_fpsText, UiTheme.Ink, false);
            _fpsChip.SetActive(GameSettings.FpsCounter);
        }

        void BuildStageHeader(Transform hudRoot, Font font)
        {
            // Big clock: no slab, just bold outlined type over the world.
            _stageTimer = MakeTextAt(hudRoot, "StageTimer", "10:00", 72, Color.white, TextAnchor.UpperCenter,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_stageTimer.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(680, 80));
            _stageTimer.fontStyle = FontStyle.Bold;
            AddDepth(_stageTimer, UiTheme.Ink);

            _stageInfoPill = MakeSliced(hudRoot, "StageInfoPill", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(_stageInfoPill.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(660, 30));

            _stageInfo = MakeTextAt(hudRoot, "StageInfo", "", 17, Palette.A(Palette.Cyan, 0.98f),
                TextAnchor.MiddleCenter, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_stageInfo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(640, 28));
            _stageInfo.fontStyle = FontStyle.Bold;
            AddDepth(_stageInfo, UiTheme.Ink, false);

            BuildBossBar(hudRoot, font);
        }

        void BuildBossBar(Transform hudRoot, Font font)
        {
            RectTransform root = MakeRect("BossBar", hudRoot);
            Place(root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(760, 38));
            _bossRoot = root.gameObject;

            var bg = root.gameObject.AddComponent<Image>();
            ApplyArt(bg, "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            bg.raycastTarget = false;

            MakeIcon(root, "BossIcon", "icon_boss", Palette.Red, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(26, 26));

            _bossFill = MakeArtBar(root, "Fill", "bar_boss", new Vector2(0.5f, 0.5f), new Vector2(12, 0),
                new Vector2(690, 22), new Color(0f, 0f, 0f, 0.65f));

            _bossLabel = MakeTextAt(root, "Label", "", 15, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(12, 0), new Vector2(660, 22));
            _bossLabel.fontStyle = FontStyle.Bold;
            AddDepth(_bossLabel, UiTheme.Ink, false);

            _bossRoot.SetActive(false);
        }

        void BuildVitals(Transform hudRoot, Font font)
        {
            // ------------------------------------------------------ HP bar
            Image hpFrame = MakeSliced(hudRoot, "HpFrame", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(hpFrame.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 16), new Vector2(470, 42));

            MakeIcon(hpFrame.transform, "Heart", "icon_heart", Palette.Red,
                new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(26, 26));

            Image hpWell = MakeSliced(hpFrame.transform, "Well", "panel_well", Color.white);
            Place(hpWell.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(310, 26));

            _hpFill = MakeArtBar(hpWell.transform, "HpFill", "bar_hp", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(306, 22), new Color(0.10f, 0.02f, 0.04f, 0.9f));

            _hpText = MakeTextAt(hpFrame.transform, "HpText", "", 17, Color.white, TextAnchor.MiddleRight,
                font, new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(120, 24));
            _hpText.fontStyle = FontStyle.Bold;
            AddDepth(_hpText, UiTheme.Ink, false);

            // ------------------------------------------- XP bar + LV shield
            Image shield = MakeSliced(hudRoot, "LevelShield", "panel_slot", Color.white);
            Place(shield.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 64), new Vector2(64, 36));
            MakeIcon(shield.transform, "ShieldIcon", "icon_shield", Palette.Cyan,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38, 38));
            _level = MakeTextAt(shield.transform, "Level", "LV 1", 15, UiTheme.Accent, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -1), new Vector2(60, 20));
            _level.fontStyle = FontStyle.Bold;
            AddDepth(_level, UiTheme.Ink, false);

            Image xpWell = MakeSliced(hudRoot, "XpWell", "panel_well", Color.white);
            Place(xpWell.rectTransform, Vector2.zero, Vector2.zero, new Vector2(84, 64), new Vector2(410, 34));
            _xpFill = MakeArtBar(xpWell.transform, "XpBar", "bar_xp", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(400, 26), new Color(0.01f, 0.05f, 0.08f, 0.9f));
            _xpFill.fillAmount = 0f;

            // ------------------------------- gold / silver / next chest strip
            Image currencyStrip = MakeSliced(hudRoot, "CurrencyStrip", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(currencyStrip.rectTransform, Vector2.zero, Vector2.zero, new Vector2(18, 104), new Vector2(470, 34));

            MakeIcon(currencyStrip.transform, "GoldIcon", "icon_gold", Color.white,
                new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(24, 24));
            _currencyGold = MakeText(currencyStrip.transform, "Currency", "", 20, UiTheme.Accent, TextAnchor.MiddleLeft, font);
            Place((RectTransform)_currencyGold.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(120, 28));
            _currencyGold.fontStyle = FontStyle.Bold;
            AddDepth(_currencyGold, UiTheme.Ink, false);

            MakeIcon(currencyStrip.transform, "SilverIcon", "icon_silver", Color.white,
                new Vector2(0, 0.5f), new Vector2(180, 0), new Vector2(24, 24));
            _currencySilver = MakeText(currencyStrip.transform, "Silver", "", 20, new Color(0.84f, 0.9f, 1f),
                TextAnchor.MiddleLeft, font);
            Place((RectTransform)_currencySilver.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(198, 0), new Vector2(110, 28));
            _currencySilver.fontStyle = FontStyle.Bold;
            AddDepth(_currencySilver, UiTheme.Ink, false);

            MakeIcon(currencyStrip.transform, "ChestIcon", "icon_chest", Palette.Amber,
                new Vector2(0, 0.5f), new Vector2(320, 0), new Vector2(24, 24));
            _chest = MakeText(currencyStrip.transform, "ChestCost", "", 16, Palette.A(Palette.Amber, 0.95f),
                TextAnchor.MiddleLeft, font);
            Place((RectTransform)_chest.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(338, 0), new Vector2(126, 24));

            // ------------------------------------- 3-tier speedometer
            MakeIcon(hudRoot.transform, "SpeedIcon", "icon_speed", UiTheme.SpeedBase,
                new Vector2(0, 0), new Vector2(82, 150), new Vector2(24, 24));

            _speed = MakeTextAt(hudRoot, "Speedometer", "SPD 0.0", 22, UiTheme.SpeedBase,
                TextAnchor.MiddleLeft, font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_speed.rectTransform, Vector2.zero, Vector2.zero, new Vector2(52, 146), new Vector2(180, 28));
            _speed.fontStyle = FontStyle.Bold;
            AddDepth(_speed, UiTheme.Ink, false);

            _boost = MakeTextAt(hudRoot, "Boost", "x1.00", 20, UiTheme.SpeedFast, TextAnchor.MiddleLeft,
                font, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(_boost.rectTransform, Vector2.zero, Vector2.zero, new Vector2(222, 148), new Vector2(140, 24));
            _boost.fontStyle = FontStyle.Bold;
            AddDepth(_boost, UiTheme.Ink, false);

            for (int i = 0; i < 3; i++)
            {
                Image pip = MakeRect("SpeedTier" + i, hudRoot).gameObject.AddComponent<Image>();
                Place(pip.rectTransform, Vector2.zero, Vector2.zero, new Vector2(344 + i * 28, 152), new Vector2(22, 14));
                pip.sprite = Square();
                pip.raycastTarget = false;
                _speedPips[i] = pip;
            }

            _speed.gameObject.SetActive(GameSettings.Speedometer);
            _boost.gameObject.SetActive(GameSettings.Speedometer);
        }

        void BuildPrompt(Transform hudRoot, Font font)
        {
            RectTransform root = MakeRect("InteractPrompt", hudRoot);
            Place(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 54), new Vector2(360, 44));
            _promptRoot = root.gameObject;

            Image bg = root.gameObject.AddComponent<Image>();
            ApplyArt(bg, "panel_dark", new Color(1f, 1f, 1f, 0.88f));
            bg.raycastTarget = false;

            UiPrimitives.Keycap(root, "E", font);
            RectTransform keycap = (RectTransform)root.Find("Keycap");
            Place(keycap, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(30, 30));

            _promptText = MakeText(root, "Label", "", 18, UiTheme.Text, TextAnchor.MiddleLeft, font);
            Place(_promptText.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(52, 0), new Vector2(291, 26));
            _promptText.fontStyle = FontStyle.Bold;
            AddDepth(_promptText, UiTheme.Ink, false);

            _promptRoot.SetActive(false);
        }

        LoadoutSlot MakeLoadoutSlot(string name, string icon, Color accent, float y, int index)
        {
            Image frame = MakeSliced(_hudRoot, name, "panel_slot", Color.white);
            Place(frame.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(18 + index * (SlotSize + SlotGap), y), new Vector2(SlotSize, SlotSize));

            LoadoutSlot slot = new LoadoutSlot { Root = frame.gameObject };
            slot.Icon = MakeIcon(frame.transform, "Icon", icon, accent, new Vector2(0.5f, 0.5f),
                new Vector2(0, 2), new Vector2(28, 28));

            slot.Level = MakeText(frame.transform, "Level", "", 12, UiTheme.Accent, TextAnchor.LowerRight, _font);
            RectTransform levelRt = (RectTransform)slot.Level.transform;
            Stretch(levelRt);
            levelRt.offsetMin = new Vector2(2, 1);
            levelRt.offsetMax = new Vector2(-3, -1);
            slot.Level.fontStyle = FontStyle.Bold;
            AddDepth(slot.Level, UiTheme.Ink, false);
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

        public void SetKills(int kills)
        {
            if (!_killsDirty.Changed(kills)) return;
            _kills.text = "KILLS " + kills.ToString("D3");
        }

        public void SetBest(int best)
        {
            if (!_bestDirty.Changed(best)) return;
            _best.text = "BEST " + best.ToString("D3");
        }

        public void SetWave(int wave, float elapsed)
        {
            int seconds = Mathf.FloorToInt(elapsed);
            bool waveChanged = _waveDirty.Changed(wave);
            bool timeChanged = _elapsedDirty.Changed(seconds);
            if (waveChanged) _wave.text = "WAVE " + wave;
            if (timeChanged)
                _elapsed.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }

        // --------------------------------------------------------- stage clock

        /// <summary>Big top-center countdown; red pulse under one minute, OVERTIME! at zero.</summary>
        public void SetStageTimer(float remainingSeconds, bool overtime)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
            bool changed = _timerDirty.Changed(total) || _overtime != overtime;
            _overtime = overtime;
            _remaining = remainingSeconds;
            if (!changed) return;

            _stageTimer.text = total <= 0 ? "OVERTIME!" : (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        public void SetStageInfo(string stageName, int tier)
        {
            string name = stageName ?? "-";
            string seed = "";
            int seedIndex = name.IndexOf("SEED #", System.StringComparison.OrdinalIgnoreCase);
            if (seedIndex >= 0)
            {
                seed = name.Substring(seedIndex + 6).Trim();
                name = name.Substring(0, seedIndex).Trim();
            }

            _stageInfo.text = "STAGE  " + name.ToUpperInvariant() + "   ·   TIER " + tier +
                (seed.Length > 0 ? "   ·   #" + seed : "");
        }

        public void SetBossHp(float current, float max)
        {
            _bossRoot.SetActive(true);
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _bossFill.fillAmount = ratio;
            _bossFill.color = Color.Lerp(new Color(1f, 0.55f, 0.6f), Color.white, ratio);
            _bossLabel.text = "BOSS  " + Mathf.CeilToInt(Mathf.Max(0f, current)) + " / " + Mathf.CeilToInt(Mathf.Max(0f, max));
        }

        public void HideBossHp() => _bossRoot.SetActive(false);

        // ----------------------------------------------------------- resources

        public void SetHp(int hp, int max)
        {
            int clampedHp = Mathf.Max(0, hp);
            int clampedMax = Mathf.Max(0, max);
            bool hpChanged = _hpDirty.Changed(clampedHp);
            bool maxChanged = _maxHpDirty.Changed(clampedMax);
            if (!hpChanged && !maxChanged) return;

            float ratio = clampedMax > 0 ? Mathf.Clamp01(clampedHp / (float)clampedMax) : 0f;
            _hpFill.fillAmount = ratio;
            // Keep the crimson art readable; only a low-health wash warms it up.
            _hpFill.color = ratio < 0.3f
                ? Color.Lerp(new Color(1f, 0.55f, 0.55f), Color.white, ratio / 0.3f)
                : Color.white;
            _hpText.text = clampedHp + " / " + clampedMax;
        }

        public void SetLevel(int level, float progress)
        {
            bool levelChanged = _levelDirty.Changed(level);
            bool xpChanged = _xpDirty.Changed(Mathf.Clamp01(progress));
            if (levelChanged) _level.text = "LV " + level;
            if (!xpChanged) return;

            float clamped = Mathf.Clamp01(progress);
            _xpFill.fillAmount = clamped;
            // Cyan through the bar, molten gold as the level nears: the "Cyan/Gold" XP read.
            _xpFill.sprite = UiArt.Load(clamped >= 0.75f ? "bar_xp_gold" : "bar_xp");
        }

        public void SetCurrency(int gold, int silver)
        {
            bool goldChanged = _goldDirty.Changed(gold);
            bool silverChanged = _silverDirty.Changed(silver);
            if (goldChanged) _currencyGold.text = gold.ToString();
            if (silverChanged && _currencySilver != null) _currencySilver.text = silver.ToString();
        }

        public void SetChestCost(int cost)
        {
            if (!_chestDirty.Changed(cost)) return;
            _chest.text = "CHEST  " + cost + "s";
        }

        // --------------------------------------------------------- speedometer

        /// <summary>Shows or hides the speedometer readout (backed by the persisted setting).</summary>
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

        /// <summary>
        /// Live movement speed with the three-tier colour read: parchment up to 1.2x,
        /// cyan from 1.2x to 1.75x, molten gold above 1.75x.
        /// </summary>
        public void SetSpeed(float speed, float baseSpeed)
        {
            if (_speed == null) return;
            float clamped = Mathf.Max(0f, speed);
            float ratio = baseSpeed > 0.01f ? clamped / baseSpeed : 1f;
            int tier = ratio <= 1.2f ? 0 : ratio <= 1.75f ? 1 : 2;
            Color tierColor = tier == 0 ? UiTheme.SpeedBase : tier == 1 ? UiTheme.SpeedFast : UiTheme.SpeedMax;

            bool speedChanged = _speedDirty.Changed(clamped);
            if (!speedChanged && _speedTier == tier) return;
            _speedTier = tier;

            _speed.text = "SPD " + clamped.ToString("0.0");
            _speed.color = tierColor;
            _boost.text = "x" + ratio.ToString("0.00");
            _boost.color = tierColor;

            for (int i = 0; i < _speedPips.Length; i++)
            {
                if (_speedPips[i] == null) continue;
                _speedPips[i].color = i <= tier ? tierColor : new Color(1f, 1f, 1f, 0.12f);
            }
        }

        // ------------------------------------------------------------ loadout

        public void SetWeapons(List<WeaponInstance> weapons)
        {
            int count = weapons?.Count ?? 0;
            EnsureLoadoutSlots(_weaponSlots, count, "WeaponSlot", "icon_weapon", UiTheme.Accent, -12);
            for (int i = 0; i < _weaponSlots.Count; i++)
            {
                if (i >= count) continue;
                _weaponSlots[i].Level.text = "LV" + weapons[i].Level;
            }
            if (_weapons != null) _weapons.text = FormatWeapons(weapons);
        }

        public void SetLoadout(List<WeaponInstance> weapons, List<TomeInstance> tomes)
        {
            SetWeapons(weapons);

            int count = tomes?.Count ?? 0;
            EnsureLoadoutSlots(_tomeSlots, count, "TomeSlot", "icon_tome", Palette.Violet, -60);
            if (count == 0)
            {
                if (_tomes != null) _tomes.text = "";
                return;
            }

            for (int i = 0; i < _tomeSlots.Count; i++)
            {
                if (i >= count) continue;
                _tomeSlots[i].Level.text = tomes[i] != null ? "LV" + tomes[i].Level : "";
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

        /// <summary>Contextual bottom-centre [E] prompt; empty hides it.</summary>
        public void SetPrompt(string text)
        {
            if (_promptRoot == null) return;
            bool show = !string.IsNullOrEmpty(text);
            _promptRoot.SetActive(show);
            if (show && _promptText != null) _promptText.text = Sanitize(text);
        }

        public void SetPowerups(IReadOnlyList<PowerupStatus> powerups)
        {
            int count = powerups?.Count ?? 0;
            while (_powerupRows.Count < count)
            {
                int i = _powerupRows.Count;
                Text row = MakeTextAt(_hudRoot, "Powerup" + i, "", 16, Palette.Lime,
                    TextAnchor.MiddleRight, _font, Vector2.zero, Vector2.zero, Vector2.zero);
                Place(row.rectTransform, new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-24, -330 - i * 22), new Vector2(240, 20));
                AddDepth(row, UiTheme.Ink, false);
                _powerupRows.Add(row);
            }

            for (int i = 0; i < _powerupRows.Count; i++)
            {
                bool active = i < count;
                _powerupRows[i].gameObject.SetActive(active);
                if (!active) continue;
                PowerupStatus status = powerups[i];
                _powerupRows[i].text = Sanitize((status.Name ?? "POWERUP") + "  " +
                    Mathf.CeilToInt(Mathf.Max(0f, status.Remaining)) + "s");
                _powerupRows[i].color = status.Remaining <= 3f ? Palette.Amber : Palette.Lime;
            }
        }

        /// <summary>Animates the clock warning pulse; called from the Hud facade every frame.</summary>
        public void Tick()
        {
            bool showSpeed = GameSettings.Speedometer;
            if (_speed != null && _speed.gameObject.activeSelf != showSpeed)
            {
                _speed.gameObject.SetActive(showSpeed);
                if (_boost != null) _boost.gameObject.SetActive(showSpeed);
            }

            bool showTimer = GameSettings.ShowStageTimer;
            if (_stageTimer != null && _stageTimer.gameObject.activeSelf != showTimer)
                _stageTimer.gameObject.SetActive(showTimer);
            if (_stageInfoPill != null && _stageInfoPill.gameObject.activeSelf != showTimer)
                _stageInfoPill.gameObject.SetActive(showTimer);
            if (_stageInfo != null && _stageInfo.gameObject.activeSelf != showTimer)
                _stageInfo.gameObject.SetActive(showTimer);

            if (_fpsChip != null)
            {
                bool showFps = GameSettings.FpsCounter;
                if (_fpsChip.activeSelf != showFps) _fpsChip.SetActive(showFps);
                if (showFps)
                {
                    _fpsFrames++;
                    _fpsTimer += Time.unscaledDeltaTime;
                    if (_fpsTimer >= 0.25f)
                    {
                        int fps = Mathf.RoundToInt(_fpsFrames / _fpsTimer);
                        _fpsFrames = 0;
                        _fpsTimer = 0f;
                        if (fps != _lastFps)
                        {
                            _lastFps = fps;
                            _fpsText.text = "FPS " + fps;
                        }
                    }
                }
            }

            if (_stageTimer == null || !showTimer) return;

            bool warning = _overtime || _remaining <= 60f;
            if (!warning)
            {
                _stageTimer.color = UiTheme.Text;
                _stageTimer.rectTransform.localScale = Vector3.one;
                return;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (7f + 3f * pulseTier()));
            _stageTimer.color = Color.Lerp(UiTheme.ClockWarning, new Color(1f, 0.85f, 0.8f), pulse);
            float scale = 1f + pulse * 0.035f;
            _stageTimer.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        float pulseTier() => _overtime ? 1f : 0f;
    }
}
