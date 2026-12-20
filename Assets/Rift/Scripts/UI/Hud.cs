using System.Collections.Generic;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.UI
{
    /// <summary>Menu, HUD, level-up cards and game over screen, all built from code.</summary>
    public sealed class Hud : MonoBehaviour
    {
        Font _font;
        GameObject _menu;
        GameObject _hud;
        GameObject _upgrade;
        GameObject _gameOver;

        Text _kills;
        Text _best;
        Text _wave;
        Text _timer;
        Text _level;
        Text _menuBest;
        Text _menuHint;
        Text _goStats;
        Text _goHint;
        Image _xpFill;
        readonly List<Image> _hearts = new List<Image>();

        readonly Text[] _cardName = new Text[3];
        readonly Text[] _cardDesc = new Text[3];
        readonly Text[] _cardKey = new Text[3];
        readonly Text[] _cardRarity = new Text[3];
        readonly Image[] _cardBg = new Image[3];
        readonly Outline[] _cardOutline = new Outline[3];

        public static Hud Create()
        {
            var go = new GameObject("HUD");
            var hud = go.AddComponent<Hud>();
            hud.Build();
            return hud;
        }

        void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Consolas", 24);

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            Transform root = canvasGo.transform;
            BuildHud(root);
            BuildMenu(root);
            BuildUpgrade(root);
            BuildGameOver(root);
        }

        void BuildHud(Transform root)
        {
            _hud = MakeRect("HudRoot", root).gameObject;
            Stretch((RectTransform)_hud.transform);

            _kills = MakeText(_hud.transform, "Kills", "KILLS 000", 46, Color.white, TextAnchor.UpperLeft);
            Anchor((RectTransform)_kills.transform, new Vector2(0, 1), new Vector2(40, -30), new Vector2(700, 60));

            _best = MakeText(_hud.transform, "Best", "BEST 000", 22, Palette.A(Palette.Cyan, 0.65f), TextAnchor.UpperLeft);
            Anchor((RectTransform)_best.transform, new Vector2(0, 1), new Vector2(42, -86), new Vector2(700, 30));

            _wave = MakeText(_hud.transform, "Wave", "WAVE 1", 32, Palette.Magenta, TextAnchor.UpperCenter);
            Anchor((RectTransform)_wave.transform, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(400, 40));

            _timer = MakeText(_hud.transform, "Timer", "00:00", 22, Palette.A(Palette.Magenta, 0.7f), TextAnchor.UpperCenter);
            Anchor((RectTransform)_timer.transform, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(300, 28));

            var hpRoot = MakeRect("Hearts", _hud.transform);
            Anchor(hpRoot, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(360, 40));
            hpRoot.pivot = new Vector2(1, 1);

            var xpBg = MakeRect("XpBg", _hud.transform);
            Anchor(xpBg, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1240, 16));
            var xpBgImage = xpBg.gameObject.AddComponent<Image>();
            xpBgImage.sprite = SpriteSquare();
            xpBgImage.color = new Color(1f, 1f, 1f, 0.08f);

            var xpFillRt = MakeRect("XpFill", xpBg);
            Stretch(xpFillRt);
            _xpFill = xpFillRt.gameObject.AddComponent<Image>();
            _xpFill.sprite = SpriteSquare();
            _xpFill.color = Palette.Cyan;
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.fillAmount = 0f;

            _level = MakeText(_hud.transform, "Level", "LV 1", 26, Palette.Cyan, TextAnchor.MiddleLeft);
            Anchor((RectTransform)_level.transform, new Vector2(0.5f, 0), new Vector2(-700, 18), new Vector2(200, 34));
        }

        void BuildMenu(Transform root)
        {
            _menu = MakeRect("MenuRoot", root).gameObject;
            Stretch((RectTransform)_menu.transform);
            _menu.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            var title = MakeText(_menu.transform, "Title", Spaced("RIFT SURVIVORS"), 84, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1600, 140));
            AddGlow(title, Palette.Magenta);

            var sub = MakeText(_menu.transform, "Sub", Spaced("3D HORDE PROTOCOL"), 28, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)sub.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 105), new Vector2(1200, 46));

            _menuBest = MakeText(_menu.transform, "MenuBest", "BEST KILLS 000", 28, Palette.Amber, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuBest.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(800, 36));

            _menuHint = MakeText(_menu.transform, "MenuHint", "PRESS ENTER TO DEPLOY", 36, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1000, 46));

            var controls = MakeText(_menu.transform, "Controls",
                "WASD  MOVE      SPACE  JUMP      SHIFT  DASH      RMB  ORBIT      SCROLL  ZOOM      Q / E  ROTATE",
                22, Palette.A(Color.white, 0.75f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)controls.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(1600, 34));
        }

        void BuildUpgrade(Transform root)
        {
            _upgrade = MakeRect("UpgradeRoot", root).gameObject;
            Stretch((RectTransform)_upgrade.transform);
            _upgrade.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            var title = MakeText(_upgrade.transform, "UpgradeTitle", Spaced("LEVEL UP") + "  //  CHOOSE UPGRADE", 46, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 320), new Vector2(1400, 60));

            for (int i = 0; i < 3; i++)
            {
                var card = MakeRect("Card" + i, _upgrade.transform);
                Anchor(card, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 460, -10), new Vector2(400, 430));
                _cardBg[i] = card.gameObject.AddComponent<Image>();
                _cardBg[i].sprite = SpriteSquare();
                _cardBg[i].color = new Color(0.02f, 0.03f, 0.08f, 0.97f);
                _cardOutline[i] = card.gameObject.AddComponent<Outline>();
                _cardOutline[i].effectDistance = new Vector2(2, -2);

                _cardKey[i] = MakeText(card, "Key", "[" + (i + 1) + "]", 30, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)_cardKey[i].transform, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(120, 40));

                _cardRarity[i] = MakeText(card, "Rarity", "", 20, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)_cardRarity[i].transform, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(300, 30));

                _cardName[i] = MakeText(card, "Name", "", 28, Color.white, TextAnchor.MiddleCenter);
                _cardName[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                Anchor((RectTransform)_cardName[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(370, 50));

                _cardDesc[i] = MakeText(card, "Desc", "", 24, Palette.A(Color.white, 0.85f), TextAnchor.UpperCenter);
                _cardDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                Anchor((RectTransform)_cardDesc[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(340, 120));

                var bar = MakeRect("Bar", card);
                Anchor(bar, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(360, 4));
                var barImage = bar.gameObject.AddComponent<Image>();
                barImage.sprite = SpriteSquare();
                barImage.color = Color.white;
            }
        }

        void BuildGameOver(Transform root)
        {
            _gameOver = MakeRect("GameOverRoot", root).gameObject;
            Stretch((RectTransform)_gameOver.transform);
            _gameOver.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            var title = MakeText(_gameOver.transform, "GoTitle", Spaced("YOU DIED"), 100, Palette.Red, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 180), new Vector2(1400, 130));
            AddGlow(title, Palette.Magenta);

            _goStats = MakeText(_gameOver.transform, "GoStats", "", 32, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_goStats.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1200, 220));

            _goHint = MakeText(_gameOver.transform, "GoHint", "PRESS R TO REDEPLOY", 34, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_goHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(900, 46));
        }

        // ------------------------------------------------------------ public API

        public void ShowMenu(int best)
        {
            _menu.SetActive(true);
            _hud.SetActive(false);
            _upgrade.SetActive(false);
            _gameOver.SetActive(false);
            _menuBest.text = "BEST KILLS " + best.ToString("D3");
        }

        public void ShowHud()
        {
            _menu.SetActive(false);
            _hud.SetActive(true);
            _upgrade.SetActive(false);
            _gameOver.SetActive(false);
        }

        public void SetKills(int kills) => _kills.text = "KILLS " + kills.ToString("D3");

        public void SetBest(int best) => _best.text = "BEST " + best.ToString("D3");

        public void SetWave(int wave, float elapsed)
        {
            _wave.text = "WAVE " + wave;
            int m = Mathf.FloorToInt(elapsed / 60f);
            int s = Mathf.FloorToInt(elapsed % 60f);
            _timer.text = m.ToString("00") + ":" + s.ToString("00");
        }

        public void SetHp(int hp, int max)
        {
            Transform root = transform.Find("Canvas/HudRoot/Hearts");
            if (root == null) return;
            while (_hearts.Count < max)
            {
                var rt = MakeRect("Heart", root);
                int index = _hearts.Count;
                Anchor(rt, new Vector2(1, 1), new Vector2(-index * 34, 0), new Vector2(26, 26));
                rt.pivot = new Vector2(1, 1);
                rt.localRotation = Quaternion.Euler(0, 0, 45);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = SpriteSquare();
                _hearts.Add(img);
            }
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].gameObject.SetActive(i < max);
                _hearts[i].color = i < hp ? Palette.Cyan : Palette.A(Color.white, 0.12f);
            }
        }

        public void SetLevel(int level, float progress)
        {
            _level.text = "LV " + level;
            _xpFill.fillAmount = Mathf.Clamp01(progress);
        }

        public void ShowUpgrades(IReadOnlyList<Upgrade> upgrades)
        {
            _upgrade.SetActive(true);
            for (int i = 0; i < 3; i++)
            {
                bool has = i < upgrades.Count;
                _cardBg[i].transform.parent.gameObject.SetActive(has);
                if (!has) continue;
                Upgrade u = upgrades[i];
                Color rarity = u.Rarity == UpgradeRarity.Common ? Palette.Cyan
                    : u.Rarity == UpgradeRarity.Rare ? Palette.Violet
                    : Palette.Amber;
                _cardOutline[i].effectColor = rarity;
                _cardKey[i].text = "[" + (i + 1) + "]";
                _cardRarity[i].text = u.Rarity.ToString().ToUpperInvariant();
                _cardRarity[i].color = rarity;
                _cardName[i].text = u.Name;
                _cardName[i].color = rarity;
                _cardDesc[i].text = u.Description;
                Transform bar = _cardBg[i].transform.Find("Bar");
                if (bar != null) bar.GetComponent<Image>().color = rarity;
            }
        }

        public void HideUpgrades() => _upgrade.SetActive(false);

        public void ShowGameOver(int kills, int best, int wave, float elapsed)
        {
            _gameOver.SetActive(true);
            int m = Mathf.FloorToInt(elapsed / 60f);
            int s = Mathf.FloorToInt(elapsed % 60f);
            _goStats.text =
                "KILLS  " + kills.ToString("D3") + "\n" +
                "BEST   " + best.ToString("D3") + "\n" +
                "WAVE " + wave + "  //  SURVIVED " + m.ToString("00") + ":" + s.ToString("00");
        }

        public void HideGameOver() => _gameOver.SetActive(false);

        // --------------------------------------------------------------- helpers

        void Update()
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            if (_menuHint != null && _menu.activeSelf) _menuHint.color = Palette.A(Palette.Cyan, blink);
            if (_goHint != null && _gameOver.activeSelf) _goHint.color = Palette.A(Palette.Cyan, blink);
        }

        static Sprite SpriteSquare()
        {
            return Texture2D.whiteTexture != null
                ? Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f))
                : null;
        }

        RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor anchor)
        {
            var rt = MakeRect(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        void AddGlow(Text text, Color color)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.A(color, 0.8f);
            outline.effectDistance = new Vector2(3, -3);
            var outline2 = text.gameObject.AddComponent<Outline>();
            outline2.effectColor = Palette.A(color, 0.35f);
            outline2.effectDistance = new Vector2(6, -6);
        }

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }
    }
}
