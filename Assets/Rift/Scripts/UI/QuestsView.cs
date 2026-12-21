using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Quest log: one framed row per quest from <see cref="QuestCatalog"/> (or the legacy
    /// <see cref="QuestDatabase"/> when the catalog is empty) with its persisted progress,
    /// a chunky fill bar, the silver reward and an unlock badge.
    /// </summary>
    public sealed class QuestsView
    {
        sealed class QuestRow
        {
            public GameObject Root;
            public Text Label;
            public Text Badge;
            public Image Fill;
        }

        struct QuestLine
        {
            public string Id;
            public string Name;
            public string UnlockId;
            public int Target;
            public int Reward;
        }

        const int RowsPerColumn = 15;

        readonly List<QuestRow> _rows = new List<QuestRow>();
        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        Text _summary;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("QuestsRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            var backdrop = _root.AddComponent<Image>();
            backdrop.color = new Color(0.008f, 0.010f, 0.028f, 0.72f);
            backdrop.raycastTarget = false;

            Image ribbon = MakeSliced(_root.transform, "QuestRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(660, 100));

            Text title = MakeHeadingAt(_root.transform, "QuestTitle", Spaced("QUESTS"), 54, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 346), new Vector2(1200, 80));
            AddGlow(title, Palette.Lime);

            _summary = MakeHeadingAt(_root.transform, "QuestSummary", "", 24, Palette.A(Palette.Lime, 0.9f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 272), new Vector2(800, 32));

            _rowsRoot = MakeRect("QuestRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            MakeTextAt(_root.transform, "QuestHint", "ESC BACK", 20, Palette.A(Color.white, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -470), new Vector2(600, 30));

            EnsureRows(QuestCatalog.All.Count);
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                var row = new QuestRow();

                int column = i / RowsPerColumn;
                int line = i % RowsPerColumn;
                float x = column == 0 ? -470f : 470f;

                Text label = MakeMenuRow(_rowsRoot, "Quest" + i, "", 19, _font,
                    new Vector2(0.5f, 0.5f), new Vector2(x, 200f - line * 44f), new Vector2(900f, 40f),
                    "button_cyan", new Color(0.32f, 0.38f, 0.5f, 0.42f), Color.white, null,
                    TextAnchor.MiddleLeft, 44f);

                RectTransform rowRoot = (RectTransform)label.transform.parent;
                row.Root = rowRoot.gameObject;
                row.Label = label;

                MakeIcon(rowRoot, "Icon", "icon_chest", Palette.A(Palette.Amber, 0.9f),
                    new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(24, 24));

                var barBgRt = MakeRect("BarBg", rowRoot);
                Anchor(barBgRt, new Vector2(0.5f, 0f), new Vector2(0, 4f), new Vector2(860f, 8f));
                var barBg = barBgRt.gameObject.AddComponent<Image>();
                barBg.sprite = Square();
                barBg.color = new Color(0f, 0f, 0f, 0.55f);
                barBg.raycastTarget = false;

                var fillRt = MakeRect("Fill", barBgRt);
                Stretch(fillRt);
                row.Fill = fillRt.gameObject.AddComponent<Image>();
                row.Fill.sprite = UiArt.Load("bar_xp");
                row.Fill.type = Image.Type.Filled;
                row.Fill.fillMethod = Image.FillMethod.Horizontal;
                row.Fill.fillAmount = 0f;
                row.Fill.raycastTarget = false;

                row.Badge = MakeTextAt(rowRoot, "Badge", "", 17, Palette.Amber, TextAnchor.MiddleRight,
                    _font, new Vector2(1f, 1f), new Vector2(-14, -10f), new Vector2(300f, 24f));

                _rows.Add(row);
            }
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        /// <summary>Fills every row from the meta save; missing progress entries read as 0 / target.</summary>
        public void Refresh(MetaProgression meta)
        {
            List<QuestLine> quests = CollectQuests();
            EnsureRows(quests.Count);

            int completed = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= quests.Count)
                {
                    _rows[i].Root.SetActive(false);
                    continue;
                }

                QuestLine quest = quests[i];
                int target = Mathf.Max(1, quest.Target);
                int progress = meta != null ? Mathf.Clamp(meta.GetProgress(quest.Id), 0, target) : 0;
                bool done = meta != null && meta.IsQuestComplete(quest.Id);
                if (done) completed++;

                _rows[i].Root.SetActive(true);
                _rows[i].Label.text = "[" + progress + " / " + target + "]   " + quest.Name;
                _rows[i].Label.color = done ? Palette.A(Palette.Lime, 0.95f) : Color.white;

                string badge = "+" + quest.Reward + "s";
                if (done) badge += string.IsNullOrEmpty(quest.UnlockId) ? "   [DONE]" : "   [UNLOCKED]";
                else if (!string.IsNullOrEmpty(quest.UnlockId)) badge += "   [UNLOCK " + quest.UnlockId.ToUpperInvariant() + "]";
                _rows[i].Badge.text = badge;
                _rows[i].Badge.color = done ? Palette.Lime : Palette.A(Palette.Amber, 0.85f);

                _rows[i].Fill.fillAmount = target > 0 ? Mathf.Clamp01(progress / (float)target) : 0f;
                _rows[i].Fill.color = done ? Palette.Lime : ProgressColor(progress / (float)target);
            }

            _summary.text = completed + " / " + quests.Count + " COMPLETE";
        }

        static Color ProgressColor(float ratio) =>
            Color.Lerp(Palette.A(Palette.Cyan, 0.55f), Palette.Cyan, Mathf.Clamp01(ratio));

        static List<QuestLine> CollectQuests()
        {
            var list = new List<QuestLine>();
            if (QuestCatalog.All.Count > 0)
            {
                for (int i = 0; i < QuestCatalog.All.Count; i++)
                {
                    QuestEntry quest = QuestCatalog.All[i];
                    list.Add(new QuestLine
                    {
                        Id = quest.Id,
                        Name = quest.Name,
                        Target = quest.Target,
                        Reward = quest.SilverReward,
                        UnlockId = quest.UnlockId
                    });
                }
                return list;
            }

            for (int i = 0; i < QuestDatabase.All.Count; i++)
            {
                QuestDefinition quest = QuestDatabase.All[i];
                list.Add(new QuestLine
                {
                    Id = quest.Id,
                    Name = quest.Name,
                    Target = quest.Target,
                    Reward = quest.SilverReward
                });
            }
            return list;
        }
    }
}
