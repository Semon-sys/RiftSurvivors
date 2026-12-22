using System.Text;
using RiftSurvivors.Fx;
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
            "icon_weapon", "icon_clock", "icon_powerup", "icon_dice", "icon_speed", "icon_heart", "icon_boss"
        };

        readonly Text[] _values = new Text[Labels.Length];
        GameObject _root;
        Text _banished;
        Text _footer;

        /// <summary>Overlay root, for the screen stack.</summary>
        public GameObject Root => _root;

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("TabStats", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            Image panel = MakeSliced(_root.transform, "Panel", "panel_dark", Color.white);
            Place(panel.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(540, 780));

            Text title = MakeHeadingAt(panel.transform, "Title", "RUN STATS", 34, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(460, 44));
            AddGlow(title, UiTheme.Accent);

            for (int i = 0; i < Labels.Length; i++)
            {
                float y = 250 - i * 62;

                RectTransform zebra = MakePanel("Row" + i, panel.transform,
                    new Color(1f, 1f, 1f, i % 2 == 0 ? 0.05f : 0.02f));
                Place(zebra, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, y), new Vector2(460, 52));

                MakeIcon(zebra.transform, "Icon" + i, RowIcons[i], Palette.A(Palette.Cyan, 0.9f),
                    new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(28, 28));

                Text label = MakeTextAt(zebra.transform, "Label" + i, Labels[i], 21, Palette.A(UiTheme.Text, 0.72f),
                    TextAnchor.MiddleLeft, font, new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(200, 30));
                label.rectTransform.pivot = new Vector2(0, 0.5f);

                _values[i] = MakeTextAt(zebra.transform, "Value" + i, "-", UiTheme.Num, Color.white,
                    TextAnchor.MiddleRight, font, new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(220, 30));
                _values[i].rectTransform.pivot = new Vector2(1, 0.5f);
                _values[i].fontStyle = FontStyle.Bold;
                AddDepth(_values[i], UiTheme.Ink, false);
            }

            Text banishedLabel = MakeTextAt(panel.transform, "BanishedLabel", "BANISHED", 22, Palette.A(Palette.Red, 0.85f),
                TextAnchor.MiddleLeft, font, new Vector2(0.5f, 0.5f), new Vector2(0, -218), new Vector2(300, 28));
            banishedLabel.rectTransform.pivot = new Vector2(0, 0.5f);

            _banished = MakeTextAt(panel.transform, "Banished", "-", 20, Color.white, TextAnchor.UpperLeft,
                font, new Vector2(0.5f, 0.5f), new Vector2(0, -262), new Vector2(440, 60));
            _banished.horizontalOverflow = HorizontalWrapMode.Wrap;

            _footer = MakeTextAt(panel.transform, "Footer", "", 18, Palette.A(Palette.Cyan, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -320), new Vector2(460, 26));

            MakeTextAt(panel.transform, "Hint", "HOLD TAB TO VIEW    RELEASE TO CLOSE", 16,
                Palette.A(Color.white, 0.55f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0),
                new Vector2(0, 14), new Vector2(460, 22));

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

            Set(6, "TIER " + stats.Difficulty);

            if (_banished != null) _banished.text = string.IsNullOrEmpty(stats.Banished) ? "-" : stats.Banished;
            if (_footer != null) _footer.text = BuildFooter(stats);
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
