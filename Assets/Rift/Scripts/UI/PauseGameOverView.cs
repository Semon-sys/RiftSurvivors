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

        public System.Action ResumeClicked;
        public System.Action QuitClicked;
        public System.Action RedeployClicked;

        /// <summary>Pause overlay root, for the screen stack.</summary>
        public GameObject PauseRoot => _pause;
        /// <summary>Game over overlay root, for the screen stack.</summary>
        public GameObject GameOverRoot => _gameOver;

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

            Text title = MakeHeadingAt(_gameOver.transform, "GoTitle", "YOU DIED", 84, UiTheme.Danger,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 304), new Vector2(1400, 120));
            AddGlow(title, UiTheme.Danger);

            Image panel = MakeSliced(_gameOver.transform, "GoPanel", "panel_dark", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1100, 380));

            _goStats = MakeTextAt(_gameOver.transform, "GoStats", "", 24, UiTheme.Text,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 320));
            AddDepth(_goStats, UiTheme.Ink, false);

            _goHint = MakeMenuRow(_gameOver.transform, "GoHint", "REDEPLOY", 30, font,
                new Vector2(0.5f, 0.5f), new Vector2(-180, -240), new Vector2(340, 64),
                "button_gold", Color.white, UiTheme.Ink, () => RedeployClicked?.Invoke());

            MakeMenuRow(_gameOver.transform, "GoMenu", "MAIN MENU", 26, font,
                new Vector2(0.5f, 0.5f), new Vector2(180, -240), new Vector2(340, 64),
                "button_cyan", Color.white, UiTheme.Text, () => QuitClicked?.Invoke());
        }

        void BuildPause(Transform parent, Font font)
        {
            _pause = MakeRect("PauseRoot", parent).gameObject;
            Stretch((RectTransform)_pause.transform);
            MakeBackdrop(_pause.transform, new Color(0.008f, 0.010f, 0.028f, 0.78f));

            Image panel = MakeSliced(_pause.transform, "PausePanel", "panel_dark", Color.white);
            Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(760, 420));

            Image ribbon = MakeSliced(_pause.transform, "PauseRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 108), new Vector2(600, 100));

            Text title = MakeHeadingAt(_pause.transform, "PauseTitle", "PAUSED", 60, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 112), new Vector2(1200, 100));
            AddGlow(title, UiTheme.Accent);

            _pauseHint = MakeMenuRow(_pause.transform, "PauseResume", "RESUME", 28, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(420, 58),
                "button_gold", Color.white, UiTheme.Ink, () => ResumeClicked?.Invoke());

            MakeMenuRow(_pause.transform, "PauseQuit", "QUIT TO MENU", 28, font,
                new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(420, 58),
                "button_danger", Color.white, Color.white, () => QuitClicked?.Invoke());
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
            // Hints sit on molten gold: pulse between ink and a dark bronze, never a light
            // colour that would lose contrast.
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            Color pulse = Color.Lerp(UiTheme.Ink, new Color(0.36f, 0.18f, 0f), blink);
            if (_goHint != null && _gameOver.activeSelf) _goHint.color = pulse;
            if (_pauseHint != null && _pause.activeSelf) _pauseHint.color = pulse;
        }
    }
}
