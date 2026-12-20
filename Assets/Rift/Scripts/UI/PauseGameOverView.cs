using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>Game over summary and pause overlay.</summary>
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
            _gameOver.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            Text title = MakeTextAt(_gameOver.transform, "GoTitle", Spaced("YOU DIED"), 90, Palette.Red,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1400, 120));
            AddGlow(title, Palette.Magenta);

            _goStats = MakeTextAt(_gameOver.transform, "GoStats", "", 28, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1500, 320));

            _goHint = MakeTextAt(_gameOver.transform, "GoHint", "PRESS R TO REDEPLOY", 34, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(900, 46));
        }

        void BuildPause(Transform parent, Font font)
        {
            _pause = MakeRect("PauseRoot", parent).gameObject;
            Stretch((RectTransform)_pause.transform);
            _pause.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            Text title = MakeTextAt(_pause.transform, "PauseTitle", Spaced("PAUSED"), 90, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1200, 120));
            AddGlow(title, Palette.Cyan);

            _pauseHint = MakeTextAt(_pause.transform, "PauseHint", "ESC  RESUME        Q  QUIT TO MENU", 30,
                Palette.Cyan, TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -50),
                new Vector2(900, 40));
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
            string[] names = { "MIGHT", "VITALITY", "HASTE" };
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
