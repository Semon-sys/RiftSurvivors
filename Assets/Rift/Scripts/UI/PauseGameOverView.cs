using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Game over summary and pause overlay, both framed with the chunky UI art.</summary>
    public sealed class PauseGameOverView
    {
        GameObject _gameOver;
        GameObject _pause;
        Text _goStats;
        Text _goHint;
        Text _pauseHint;

        public void Build(Transform parent, Font font)
        {
            BuildGameOver(parent, font);
            BuildPause(parent, font);
            HideAll();
        }

        void BuildGameOver(Transform parent, Font font)
        {
            _gameOver = MakeRect("GameOverRoot", parent).gameObject;
            Stretch((RectTransform)_gameOver.transform);
            MakeBackdrop(_gameOver.transform, new Color(0.02f, 0.005f, 0.01f, 0.82f));

            Image ribbon = MakeSliced(_gameOver.transform, "GoRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(900, 150));

            Text title = MakeHeadingAt(_gameOver.transform, "GoTitle", "YOU DIED", 84, Palette.Red,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 304), new Vector2(1400, 120));
            AddGlow(title, Palette.Magenta);

            Image panel = MakeSliced(_gameOver.transform, "GoPanel", "panel_wood", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1100, 380));

            _goStats = MakeTextAt(_gameOver.transform, "GoStats", "", 24, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 320));
            AddDepth(_goStats, new Color(0f, 0f, 0f, 0.8f), false);

            _goHint = MakeMenuRow(_gameOver.transform, "GoHint", "PRESS R TO REDEPLOY", 30, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -240), new Vector2(560, 64),
                "button_gold", Color.white, Color.white, null);
        }

        void BuildPause(Transform parent, Font font)
        {
            _pause = MakeRect("PauseRoot", parent).gameObject;
            Stretch((RectTransform)_pause.transform);
            MakeBackdrop(_pause.transform, new Color(0.008f, 0.010f, 0.028f, 0.78f));

            Image panel = MakeSliced(_pause.transform, "PausePanel", "panel_wood", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(760, 420));

            Image ribbon = MakeSliced(_pause.transform, "PauseRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 108), new Vector2(600, 100));

            Text title = MakeHeadingAt(_pause.transform, "PauseTitle", "PAUSED", 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 112), new Vector2(1200, 100));
            AddGlow(title, Palette.Cyan);

            _pauseHint = MakeMenuRow(_pause.transform, "PauseResume", "ESC   RESUME", 28, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(420, 58),
                "button_cyan", Color.white, Color.white, null);

            MakeMenuRow(_pause.transform, "PauseQuit", "Q   QUIT TO MENU", 28, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(420, 58),
                "button_cyan", new Color(0.7f, 0.5f, 0.55f, 0.9f), Color.white, null);
        }

        public void ShowGameOver(int kills, int best, int wave, float elapsed, int silverEarned,
            List<QuestDefinition> quests, MetaProgression meta)
        {
            _gameOver.SetActive(true);
            _pause.SetActive(false);

            int m = Mathf.FloorToInt(elapsed / 60f);
            int s = Mathf.FloorToInt(elapsed % 60f);
            var sb = new StringBuilder();
            sb.AppendLine("KILLS  " + kills.ToString("D3") + "        BEST  " + best.ToString("D3"));
            sb.AppendLine("WAVE " + wave + "   //   SURVIVED " + m.ToString("00") + ":" + s.ToString("00"));
            sb.AppendLine("SILVER +" + silverEarned + "   (TOTAL " + meta.Data.Silver + ")");

            if (quests != null && quests.Count > 0)
            {
                sb.AppendLine();
                sb.Append("QUESTS  ");
                for (int i = 0; i < quests.Count; i++)
                {
                    if (i > 0) sb.Append(" · ");
                    sb.Append(quests[i].Name).Append(" (+").Append(quests[i].SilverReward).Append(')');
                }
                sb.AppendLine();
            }

            sb.AppendLine();
            sb.Append("TOME SHOP   ");
            string[] names = { "MIGHT", "VITALITY", "FURY" };
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) sb.Append("        ");
                sb.Append('[').Append(i + 1).Append("] ").Append(names[i])
                    .Append(" Lv").Append(meta.TomeLevel(i))
                    .Append(" (").Append(meta.TomeCost(i)).Append("s)");
            }

            _goStats.text = sb.ToString();
        }

        public void ShowPause() => _pause.SetActive(true);

        public void HidePause() => _pause.SetActive(false);

        public void HideGameOver() => _gameOver.SetActive(false);

        public void HideAll()
        {
            _gameOver.SetActive(false);
            _pause.SetActive(false);
        }

        public void Tick()
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            if (_goHint != null && _gameOver.activeSelf) _goHint.color = Palette.A(Palette.Cyan, blink);
            if (_pauseHint != null && _pause.activeSelf) _pauseHint.color = Palette.A(Palette.Cyan, blink);
        }
    }
}
