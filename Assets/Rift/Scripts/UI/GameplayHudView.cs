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
    /// In-run HUD: kill/best counters, wave clock, big stage timer, boss bar, hearts, XP bar,
    /// loadout, currency, chest cost and active powerups.
    /// </summary>
    public sealed class GameplayHudView
    {
        readonly List<Image> _hearts = new List<Image>();
        readonly List<Text> _powerupRows = new List<Text>();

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

            // Top-left: counters and wave clock.
            _kills = MakeTextAt(hudRoot, "Kills", "KILLS 000", 46, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(40, -30), new Vector2(700, 60));

            _best = MakeTextAt(hudRoot, "Best", "BEST 000", 22, Palette.A(Palette.Cyan, 0.65f),
                TextAnchor.UpperLeft, font, new Vector2(0, 1), new Vector2(42, -86), new Vector2(700, 30));

            _wave = MakeTextAt(hudRoot, "Wave", "WAVE 1", 32, Palette.Magenta, TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(42, -122), new Vector2(400, 40));

            _elapsed = MakeTextAt(hudRoot, "Elapsed", "00:00", 22, Palette.A(Palette.Magenta, 0.7f),
                TextAnchor.UpperLeft, font, new Vector2(0, 1), new Vector2(44, -160), new Vector2(300, 28));

            // Top-left status rows under the wave clock; each hides itself while empty.
            _buffs = MakeTextAt(hudRoot, "Buffs", "", 20, Palette.A(Palette.Amber, 0.9f), TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(44, -196), new Vector2(700, 24));
            _buffs.gameObject.SetActive(false);

            _stealth = MakeTextAt(hudRoot, "Stealth", "", 20, Palette.A(Palette.Cyan, 0.9f), TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(44, -222), new Vector2(700, 24));
            _stealth.gameObject.SetActive(false);

            _defense = MakeTextAt(hudRoot, "Defense", "", 20, Palette.A(Palette.Lime, 0.9f), TextAnchor.UpperLeft,
                font, new Vector2(0, 1), new Vector2(44, -248), new Vector2(700, 24));
            _defense.gameObject.SetActive(false);

            // Top-center: stage clock, stage info and boss bar.
            _stageTimer = MakeTextAt(hudRoot, "StageTimer", "10:00", 54, Color.white, TextAnchor.UpperCenter,
                font, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(800, 70));

            _stageInfo = MakeTextAt(hudRoot, "StageInfo", "", 22, Palette.A(Palette.Cyan, 0.8f),
                TextAnchor.UpperCenter, font, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(900, 28));

            BuildBossBar(hudRoot, font);

            // Top-right: hearts (minimap and powerups are built by their own views).
            _heartsRoot = MakeRect("Hearts", hudRoot);
            Anchor(_heartsRoot, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(360, 40));
            _heartsRoot.pivot = new Vector2(1, 1);

            // Bottom: XP bar and level.
            var xpBg = MakeRect("XpBg", hudRoot);
            Anchor(xpBg, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1240, 16));
            var xpBgImage = xpBg.gameObject.AddComponent<Image>();
            xpBgImage.sprite = Square();
            xpBgImage.color = new Color(1f, 1f, 1f, 0.08f);
            xpBgImage.raycastTarget = false;

            var xpFillRt = MakeRect("XpFill", xpBg);
            Stretch(xpFillRt);
            _xpFill = xpFillRt.gameObject.AddComponent<Image>();
            _xpFill.sprite = Square();
            _xpFill.color = Palette.Cyan;
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.fillAmount = 0f;
            _xpFill.raycastTarget = false;

            _level = MakeTextAt(hudRoot, "Level", "LV 1", 26, Palette.Cyan, TextAnchor.MiddleLeft,
                font, new Vector2(0.5f, 0), new Vector2(-700, 18), new Vector2(200, 34));

            // Bottom-left: loadout.
            _weapons = MakeTextAt(hudRoot, "Weapons", "", 22, Palette.A(Palette.Lime, 0.85f),
                TextAnchor.LowerLeft, font, new Vector2(0, 0), new Vector2(40, 84), new Vector2(900, 30));

            _tomes = MakeTextAt(hudRoot, "Tomes", "", 22, Palette.A(Palette.Violet, 0.9f),
                TextAnchor.LowerLeft, font, new Vector2(0, 0), new Vector2(40, 54), new Vector2(900, 30));

            // Bottom-right: currency and chest cost.
            _currency = MakeTextAt(hudRoot, "Currency", "", 24, Color.white, TextAnchor.LowerRight,
                font, new Vector2(1, 0), new Vector2(-40, 80), new Vector2(420, 30));

            _chest = MakeTextAt(hudRoot, "ChestCost", "", 20, Palette.A(Palette.Amber, 0.85f),
                TextAnchor.LowerRight, font, new Vector2(1, 0), new Vector2(-40, 46), new Vector2(420, 26));

            // Debug speedometer, above the currency readout.
            _speed = MakeTextAt(hudRoot, "Speedometer", "SPD: 0.0 u/s", 22, Palette.Lime,
                TextAnchor.LowerRight, font, new Vector2(1, 0), new Vector2(-40, 116), new Vector2(420, 26));
            _speed.gameObject.SetActive(GameSettings.Speedometer);
        }

        void BuildBossBar(Transform hudRoot, Font font)
        {
            RectTransform root = MakeRect("BossBar", hudRoot);
            Anchor(root, new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(620, 26));
            _bossRoot = root.gameObject;

            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = Square();
            bg.color = new Color(0.2f, 0.02f, 0.05f, 0.85f);
            bg.raycastTarget = false;

            _bossFill = MakeBar(root, "Fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(612, 18),
                new Color(0f, 0f, 0f, 0f), Palette.Red);

            _bossLabel = MakeTextAt(root, "Label", "", 16, Color.white, TextAnchor.MiddleCenter,
                font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 24));

            _bossRoot.SetActive(false);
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
                Anchor(rt, new Vector2(1, 1), new Vector2(-index * 34, 0), new Vector2(26, 26));
                rt.pivot = new Vector2(1, 1);
                rt.localRotation = Quaternion.Euler(0, 0, 45);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = Square();
                img.raycastTarget = false;
                _hearts.Add(img);
            }
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].gameObject.SetActive(i < max);
                _hearts[i].color = i < hp ? Palette.Cyan : Palette.A(Color.white, 0.12f);
            }
        }

        public void SetLevel(int level, float progress)
        {
            _level.text = "LV " + level;
            _xpFill.fillAmount = Mathf.Clamp01(progress);
        }

        public void SetCurrency(int gold, int silver)
        {
            _currency.text = "<color=#FFB300>GOLD " + gold + "</color>    <color=#CFE3FF>SILVER " + silver + "</color>";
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
            _weapons.text = FormatWeapons(weapons);
        }

        public void SetLoadout(List<WeaponInstance> weapons, List<TomeInstance> tomes)
        {
            SetWeapons(weapons);

            if (tomes == null || tomes.Count == 0)
            {
                _tomes.text = "";
                return;
            }

            var sb = new StringBuilder("TOME  ");
            for (int i = 0; i < tomes.Count; i++)
            {
                if (i > 0) sb.Append("   ·   ");
                TomeInstance tome = tomes[i];
                sb.Append(tome?.Def != null ? tome.Name : "?");
            }
            _tomes.text = sb.ToString();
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
                Text row = MakeTextAt(_hudRoot, "Powerup" + i, "", 22, Palette.Lime,
                    TextAnchor.MiddleRight, _font,
                    new Vector2(1, 1), new Vector2(-40, -376 - i * 28), new Vector2(220, 24));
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
    }
}
