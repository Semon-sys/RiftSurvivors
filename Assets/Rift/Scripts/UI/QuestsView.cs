using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Quest log: one dynamically built row per quest with its stored progress and reward.</summary>
    public sealed class QuestsView
    {
        readonly List<Text> _rows = new List<Text>();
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

            EnsureRows(QuestDatabase.All.Count);
        }

        void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                int i = _rows.Count;
                Text row = MakeTextAt(_rowsRoot, "Quest" + i, "", 26, Color.white, TextAnchor.MiddleLeft,
                    _font, new Vector2(0.5f, 0.5f), new Vector2(0, 210 - i * 56), new Vector2(1100, 40));
                _rows.Add(row);
            }
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(MetaProgression meta)
        {
            if (meta == null) return;
            IReadOnlyList<QuestDefinition> all = QuestDatabase.All;
            EnsureRows(all.Count);

            int completed = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= all.Count)
                {
                    _rows[i].gameObject.SetActive(false);
                    continue;
                }

                QuestDefinition quest = all[i];
                bool done = meta.IsQuestComplete(quest.Id);
                if (done) completed++;

                int progress = Mathf.Clamp(meta.GetProgress(quest.Id), 0, quest.Target);
                _rows[i].gameObject.SetActive(true);
                _rows[i].text = (done ? "[DONE]  " : "[    ]  ")
                    + quest.Name
                    + "   -   " + progress + " / " + quest.Target
                    + "   -   " + quest.SilverReward + " silver";
                _rows[i].color = done ? Palette.A(Palette.Lime, 0.6f) : Color.white;
            }

            _summary.text = completed + " / " + all.Count + " COMPLETE";
        }
    }
}
