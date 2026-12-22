using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Quest log: a scrollable, pooled three-column grid of quest rows with persisted progress,
    /// chunky fill bars, silver rewards and unlock badges. Adding quests needs no layout change:
    /// the grid grows and scrolls.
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

        const int Columns = 3;
        static readonly Vector2 CellSize = new Vector2(532f, 54f);

        readonly List<QuestRow> _rows = new List<QuestRow>();
        GameObject _root;
        Font _font;
        Text _summary;
        UiScrollGrid _grid;

        public System.Action BackClicked;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            _root = MakeRect("QuestsRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            MakeBackdrop(_root.transform, new Color(0.008f, 0.010f, 0.028f, 0.78f));

            Image ribbon = MakeSliced(_root.transform, "QuestRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 424), new Vector2(660, 104));

            Text title = MakeHeadingAt(_root.transform, "QuestTitle", "QUESTS", UiTheme.H1, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 428), new Vector2(1200, 80));
            AddGlow(title, UiTheme.Accent);

            _summary = MakeHeadingAt(_root.transform, "QuestSummary", "", 22, Palette.A(UiTheme.Accent, 0.95f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 356), new Vector2(800, 32));

            // Pooled scroll grid: 3 columns with generous horizontal margin so rewards never clip screen edges.
            _grid = new UiScrollGrid(_root.transform, Vector2.zero, Vector2.one,
                new Vector2(96, 130), new Vector2(-96, -200),
                CellSize, new Vector2(18, 12), Columns, new RectOffset(16, 16, 12, 12));

            Image backBtn = UiPrimitives.Button(_root.transform, "QuestsBack", "BACK", font,
                new Vector2(260, 56), () => BackClicked?.Invoke(), primary: false);
            Anchor(backBtn.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(260, 56));

            MakeTextAt(_root.transform, "QuestHint", "SCROLL TO BROWSE", 16, Palette.A(Color.white, 0.7f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(600, 24));

            EnsureRows(QuestCatalog.All.Count);
        }

        void EnsureRows(int count) => _grid.EnsureCount(count, BuildRow);

        RectTransform BuildRow(int i)
        {
            var row = new QuestRow();

            RectTransform rowRt = MakeRect("Quest" + i, _grid.Content);
            Anchor(rowRt, new Vector2(0.5f, 0.5f), Vector2.zero, CellSize);

            var background = rowRt.gameObject.AddComponent<Image>();
            ApplyArt(background, "panel_dark", new Color(1f, 1f, 1f, 0.9f));
            background.raycastTarget = false;

            row.Root = rowRt.gameObject;

            row.Icon = MakeText(rowRt, "Icon", "?", 20, Palette.Amber, TextAnchor.MiddleCenter, _font);
            Place((RectTransform)row.Icon.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(10, 2), new Vector2(30, 30));

            row.Label = MakeText(rowRt, "Label", "", 17, Color.white, TextAnchor.MiddleLeft, _font);
            Place((RectTransform)row.Label.transform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(46, -8), new Vector2(CellSize.x - 240, 24));

            row.Badge = MakeText(rowRt, "Badge", "", 13, Palette.Amber, TextAnchor.MiddleRight, _font);
            Place((RectTransform)row.Badge.transform, new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-18, -8), new Vector2(170, 22));
            row.Badge.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddDepth(row.Badge, UiTheme.Ink, false);

            RectTransform barBgRt = MakeRect("BarBg", rowRt);
            Place(barBgRt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(46, 6), new Vector2(CellSize.x - 60, 8));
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
            return rowRt;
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
