using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Tab-held run summary: offense, defense, luck and banished entries.</summary>
    public sealed class TabStatsOverlayView
    {
        static readonly string[] Labels =
        {
            "DAMAGE", "ATTACK SPEED", "CRIT CHANCE", "LUCK", "MOVE SPEED", "ARMOR", "DIFFICULTY", "BANISHED"
        };

        readonly Text[] _values = new Text[Labels.Length];
        GameObject _root;

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("TabStats", parent).gameObject;
            Stretch((RectTransform)_root.transform);

            RectTransform panel = MakePanel("Panel", _root.transform, new Color(0.01f, 0.02f, 0.06f, 0.90f));
            Anchor(panel, new Vector2(0, 0.5f), new Vector2(300, 0), new Vector2(470, 500));

            Text title = MakeTextAt(panel, "Title", Spaced("RUN STATS"), 30, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(420, 40));
            AddGlow(title, Palette.Cyan);

            for (int i = 0; i < Labels.Length; i++)
            {
                float y = 140 - i * 44;
                MakeTextAt(panel, "Label" + i, Labels[i], 24, Palette.A(Color.white, 0.65f),
                    TextAnchor.MiddleLeft, font, new Vector2(0, 0.5f), new Vector2(40, y), new Vector2(260, 30));
                _values[i] = MakeTextAt(panel, "Value" + i, "-", 24, Color.white,
                    TextAnchor.MiddleRight, font, new Vector2(1, 0.5f), new Vector2(-40, y), new Vector2(200, 30));
            }

            MakeTextAt(panel, "Hint", "HOLD TAB TO VIEW    RELEASE TO CLOSE", 18,
                Palette.A(Color.white, 0.55f), TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0),
                new Vector2(0, 28), new Vector2(420, 26));

            _root.SetActive(false);
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(TabStatsData stats)
        {
            Set(0, stats.Damage.ToString("0.0"));
            Set(1, stats.AttackSpeed.ToString("0.00") + "/s");
            Set(2, FormatPercent(stats.CritChance));
            Set(3, stats.Luck.ToString("0.00"));
            Set(4, stats.MoveSpeed.ToString("0.0"));
            Set(5, stats.Armor.ToString());
            Set(6, "TIER " + stats.Difficulty);
            Set(7, string.IsNullOrEmpty(stats.Banished) ? "-" : stats.Banished);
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
