using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Quest log: one row per quest from <see cref="QuestCatalog"/> (or the legacy
    /// <see cref="QuestDatabase"/> when the catalog is empty) with its persisted progress,
    /// a fill bar, the silver reward and an unlock badge.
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

        const int RowsPerColumn = 10;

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
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            Text title = MakeTextAt(_root.transform, "QuestTitle", Spaced("QUESTS"), 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Lime);

            _summary = MakeTextAt(_root.transform, "QuestSummary", "", 24, Palette.A(Palette.Lime, 0.8f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 264), new Vector2(800, 32));

            _rowsRoot = MakeRect("QuestRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            MakeTextAt(_root.transform, "QuestHint", "ESC BACK", 20, Palette.A(Color.white, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(600, 30));

            EnsureRows(QuestCatalog.All.Count);
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                var row = new QuestRow();

                RectTransform rowRoot = MakeRect("Quest" + i, _rowsRoot);
                int column = i / RowsPerColumn;
                int line = i % RowsPerColumn;
                float x = column == 0 ? -470f : 470f;
                Anchor(rowRoot, new Vector2(0.5f, 0.5f), new Vector2(x, 200f - line * 44f), new Vector2(900f, 40f));
                row.Root = rowRoot.gameObject;

                var barBgRt = MakeRect("BarBg", rowRoot);
                Anchor(barBgRt, new Vector2(0.5f, 0f), new Vector2(0, 4f), new Vector2(860f, 8f));
                var barBg = barBgRt.gameObject.AddComponent<Image>();
                barBg.sprite = Square();
                barBg.color = new Color(1f, 1f, 1f, 0.08f);
                barBg.raycastTarget = false;

                var fillRt = MakeRect("Fill", barBgRt);
                Stretch(fillRt);
                row.Fill = fillRt.gameObject.AddComponent<Image>();
                row.Fill.sprite = Square();
                row.Fill.color = Palette.Lime;
                row.Fill.type = Image.Type.Filled;
                row.Fill.fillMethod = Image.FillMethod.Horizontal;
                row.Fill.fillAmount = 0f;
                row.Fill.raycastTarget = false;

                row.Label = MakeTextAt(rowRoot, "Label", "", 20, Color.white, TextAnchor.MiddleLeft,
                    _font, new Vector2(0.5f, 1f), new Vector2(0, -10f), new Vector2(860f, 24f));
                row.Badge = MakeTextAt(rowRoot, "Badge", "", 18, Palette.Amber, TextAnchor.MiddleRight,
                    _font, new Vector2(0.5f, 1f), new Vector2(0, -10f), new Vector2(860f, 24f));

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
