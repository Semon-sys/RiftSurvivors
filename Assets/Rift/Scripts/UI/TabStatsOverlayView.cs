using System.Text;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Tab-held run summary: offense, defense, luck, difficulty and the banished list.</summary>
    public sealed class TabStatsOverlayView
    {
        static readonly string[] Labels =
        {
            "DAMAGE", "ATTACK SPEED", "CRIT", "LUCK", "SPEED", "ARMOR", "DIFFICULTY"
        };

        static readonly string[] RowIcons =
        {
            "icon_weapon", "icon_ability_q", "icon_keystone", "icon_gold", "icon_summoner_f", "icon_summoner_v", "icon_boss"
        };

        readonly Text[] _values = new Text[Labels.Length];
        static readonly string[] ExtraLabels = { "ULTIMATE", "KEYSTONE", "SUMMONERS", "DRAKES", "FORGE" };
        readonly Text[] _extras = new Text[ExtraLabels.Length];
        static readonly string ExtraLabelTag = "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Cyan) + ">";
        GameObject _root;
        Text _banished;
        Text _footer;

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("TabStats", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            Image panel = MakeSliced(_root.transform, "Panel", "panel_dark", Color.white);
            Anchor(panel.rectTransform, new Vector2(0, 0.5f), new Vector2(300, 0), new Vector2(490, 660));

            Text title = MakeHeadingAt(panel.transform, "Title", Spaced("RUN STATS"), 30, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(420, 40));
            AddGlow(title, Palette.Cyan);

            for (int i = 0; i < Labels.Length; i++)
            {
                float y = 206 - i * 42;
                MakeIcon(panel.transform, "Icon" + i, RowIcons[i], Palette.A(Palette.Cyan, 0.9f),
                    new Vector2(0, 0.5f), new Vector2(36, y), new Vector2(24, 24));

                Text label = MakeTextAt(panel.transform, "Label" + i, Labels[i], 22, Palette.A(Color.white, 0.65f),
                    TextAnchor.MiddleLeft, font, new Vector2(0, 0.5f), new Vector2(58, y), new Vector2(260, 30));
                label.rectTransform.pivot = new Vector2(0, 0.5f);

                _values[i] = MakeTextAt(panel.transform, "Value" + i, "-", 22, Color.white,
                    TextAnchor.MiddleRight, font, new Vector2(1, 0.5f), new Vector2(-30, y), new Vector2(220, 30));
                _values[i].rectTransform.pivot = new Vector2(1, 0.5f);
            }

            // Loadout / objective lines: one per optional TabStatsData string, hidden while empty.
            for (int i = 0; i < ExtraLabels.Length; i++)
            {
                _extras[i] = MakeTextAt(panel.transform, "Extra" + i, "", 17, Palette.A(Color.white, 0.9f),
                    TextAnchor.MiddleLeft, font, new Vector2(0.5f, 0.5f), new Vector2(0, -72 - i * 24), new Vector2(430, 20));
                _extras[i].gameObject.SetActive(false);
            }

            Text banishedLabel = MakeTextAt(panel.transform, "BanishedLabel", "BANISHED", 22, Palette.A(Palette.Red, 0.8f),
                TextAnchor.MiddleLeft, font, new Vector2(0, 0.5f), new Vector2(40, -200), new Vector2(260, 28));
            banishedLabel.rectTransform.pivot = new Vector2(0, 0.5f);

            _banished = MakeTextAt(panel.transform, "Banished", "-", 20, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -244), new Vector2(410, 56));
            _banished.horizontalOverflow = HorizontalWrapMode.Wrap;

            _footer = MakeTextAt(panel.transform, "Footer", "", 18, Palette.A(Palette.Cyan, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -286), new Vector2(430, 26));

            MakeTextAt(panel.transform, "Hint", "HOLD TAB TO VIEW    RELEASE TO CLOSE", 17,
                Palette.A(Color.white, 0.55f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0),
                new Vector2(0, 12), new Vector2(430, 22));

            _root.SetActive(false);
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(TabStatsData stats)
        {
            Set(0, stats.Damage.ToString("0.0"));
            Set(1, stats.AttackSpeed.ToString("0.00") + "/s");

            string crit = FormatPercent(stats.CritChance);
            if (stats.CritDamage > 0f) crit += "  x" + stats.CritDamage.ToString("0.0");
            Set(2, crit);

            Set(3, stats.Luck.ToString("0.00"));

            float speed = stats.Speed > 0f ? stats.Speed : stats.MoveSpeed;
            Set(4, speed.ToString("0.0") + " u/s");

            Set(5, stats.Armor.ToString());

            float abilityHaste = LiveAbilityHaste();
            Set(6, "TIER " + stats.Difficulty + (abilityHaste > 0f ? "    HASTE " + Mathf.RoundToInt(abilityHaste) : ""));

            if (_banished != null) _banished.text = string.IsNullOrEmpty(stats.Banished) ? "-" : stats.Banished;
            if (_footer != null) _footer.text = BuildFooter(stats);

            SetExtra(0, stats.UltimateRank);
            SetExtra(1, stats.Keystone);
            SetExtra(2, stats.Summoners);
            SetExtra(3, stats.Drakes);
            SetExtra(4, stats.Forge);
        }

        void SetExtra(int index, string value)
        {
            Text line = _extras[index];
            if (line == null) return;
            bool show = !string.IsNullOrEmpty(value);
            line.gameObject.SetActive(show);
            if (show) line.text = ExtraLabelTag + ExtraLabels[index] + "</color>  " + value;
        }

        /// <summary>
        /// Ability haste has no field on TabStatsData and HudTypes is outside this view's
        /// scope, so it is read from the live player and appended to the DIFFICULTY caption.
        /// </summary>
        static float LiveAbilityHaste()
        {
            GameDirector director = GameDirector.I;
            PlayerController player = director != null ? director.Player : null;
            return player != null && player.Stats != null ? Mathf.Max(0f, player.Stats.AbilityHaste) : 0f;
        }

        static string BuildFooter(TabStatsData stats)
        {
            var sb = new StringBuilder();
            if (stats.Kills > 0) sb.Append("KILLS ").Append(stats.Kills);
            if (stats.Wave > 0)
            {
                if (sb.Length > 0) sb.Append("    ");
                sb.Append("WAVE ").Append(stats.Wave);
            }
            if (!string.IsNullOrEmpty(stats.Biome))
            {
                if (sb.Length > 0) sb.Append("    ");
                sb.Append(stats.Biome);
            }
            return sb.ToString();
        }

        static string FormatPercent(float value)
        {
            float percent = value <= 1f ? value * 100f : value;
            return Mathf.RoundToInt(percent) + "%";
        }

        void Set(int index, string value)
        {
            if (_values[index] != null) _values[index].text = value;
        }
    }
}
