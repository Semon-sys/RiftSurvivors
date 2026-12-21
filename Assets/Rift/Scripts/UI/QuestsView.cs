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
    /// a chunky fill bar, the silver reward and an unlock badge. Rows flow in three columns.
    /// </summary>
    public sealed class QuestsView
    {
        sealed class QuestRow
        {
            public GameObject Root;
            public Text Label;
            public Text Badge;
            public Text Icon;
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
        const int Columns = 3;
        const float RowWidth = 580f;
        const float RowPitch = 58f;
        const float ColumnGap = 620f;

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
            MakeBackdrop(_root.transform, new Color(0.008f, 0.010f, 0.028f, 0.78f));

            Image ribbon = MakeSliced(_root.transform, "QuestRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 424), new Vector2(660, 104));

            Text title = MakeHeadingAt(_root.transform, "QuestTitle", "QUESTS", 46, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 428), new Vector2(1200, 80));
            AddGlow(title, Palette.Lime);

            _summary = MakeHeadingAt(_root.transform, "QuestSummary", "", 22, Palette.A(Palette.Lime, 0.9f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 356), new Vector2(800, 32));

            _rowsRoot = MakeRect("QuestRows", _root.transform);
            Stretch((RectTransform)_rowsRoot);

            MakeTextAt(_root.transform, "QuestHint", "ESC BACK", 18, Palette.A(Color.white, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -500), new Vector2(600, 30));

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
                float x = (column - (Columns - 1) * 0.5f) * ColumnGap;
                float y = 210f - line * RowPitch;

                RectTransform rowRt = MakeRect("Quest" + i, _rowsRoot);
                Anchor(rowRt, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(RowWidth, 52f));

                var background = rowRt.gameObject.AddComponent<Image>();
                ApplyArt(background, "panel_dark", new Color(1f, 1f, 1f, 0.82f));
                background.raycastTarget = false;

                row.Root = rowRt.gameObject;

                row.Icon = MakeText(rowRt, "Icon", "?", 20, Palette.Amber, TextAnchor.MiddleCenter, _font);
                Place((RectTransform)row.Icon.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                    new Vector2(10, 2), new Vector2(30, 30));

                row.Label = MakeText(rowRt, "Label", "", 17, Color.white, TextAnchor.MiddleLeft, _font);
                Place((RectTransform)row.Label.transform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(46, -8), new Vector2(RowWidth - 250, 24));

                row.Badge = MakeText(rowRt, "Badge", "", 13, Palette.Amber, TextAnchor.MiddleRight, _font);
                Place((RectTransform)row.Badge.transform, new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-12, -8), new Vector2(200, 22));
                row.Badge.horizontalOverflow = HorizontalWrapMode.Wrap;

                RectTransform barBgRt = MakeRect("BarBg", rowRt);
                Place(barBgRt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(46, 6), new Vector2(RowWidth - 60, 8));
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
                bool hasUnlock = !string.IsNullOrEmpty(quest.UnlockId);
                if (done) completed++;

                _rows[i].Root.SetActive(true);
                _rows[i].Label.text = "[" + progress + " / " + target + "]   " + quest.Name;
                _rows[i].Label.color = done ? Palette.A(Palette.Lime, 0.95f) : Color.white;

                _rows[i].Icon.text = done ? "OK" : hasUnlock ? "★" : "·";
                _rows[i].Icon.color = done ? Palette.Lime : hasUnlock ? Palette.Amber : Palette.A(Color.white, 0.35f);

                string badge = "+" + quest.Reward + "s";
                if (hasUnlock) badge += done ? "  UNLOCKED" : "  UNLOCK";
                _rows[i].Badge.text = badge;
                _rows[i].Badge.color = done ? Palette.Lime : hasUnlock ? Palette.Amber : Palette.A(Color.white, 0.6f);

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
