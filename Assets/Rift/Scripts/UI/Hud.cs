using System.Collections.Generic;
using System.Text;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Systems;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.UI
{
    public enum UiScreen
    {
        Main,
        Characters,
        Tomes,
        Quests,
        Settings
    }

    /// <summary>All UI: menu screens, in-run HUD, offer cards, pause and game over.</summary>
    public sealed class Hud : MonoBehaviour
    {
        Font _font;
        GameObject _menu;
        GameObject _characters;
        GameObject _tomes;
        GameObject _quests;
        GameObject _settings;
        GameObject _hud;
        GameObject _offers;
        GameObject _gameOver;
        GameObject _pause;

        Text _kills;
        Text _best;
        Text _wave;
        Text _timer;
        Text _level;
        Text _weapons;
        Text _menuBest;
        Text _menuHint;
        Text _menuCharacter;
        Text _menuSilver;
        Text _goStats;
        Text _goHint;
        Text _characterDetails;
        Text _characterWeapon;
        Text _tomesSilver;
        Text _settingsHint;
        Image _xpFill;
        readonly List<Image> _hearts = new List<Image>();

        readonly List<Text> _mainOptions = new List<Text>();
        readonly List<Text> _characterOptions = new List<Text>();
        readonly List<Text> _tomeOptions = new List<Text>();
        readonly List<Text> _questLines = new List<Text>();
        readonly List<Text> _settingsOptions = new List<Text>();

        Text _offerTitle;
        Text _offerHint;
        readonly Text[] _cardName = new Text[3];
        readonly Text[] _cardDesc = new Text[3];
        readonly Text[] _cardKey = new Text[3];
        readonly Text[] _cardType = new Text[3];
        readonly Image[] _cardBg = new Image[3];
        readonly Outline[] _cardOutline = new Outline[3];

        static Sprite _square;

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
            BuildMainMenu(root);
            BuildCharacters(root);
            BuildTomes(root);
            BuildQuests(root);
            BuildSettings(root);
            BuildOffers(root);
            BuildGameOver(root);
            BuildPause(root);
        }

        // ---------------------------------------------------------------- HUD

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

            _weapons = MakeText(_hud.transform, "Weapons", "", 22, Palette.A(Palette.Lime, 0.85f), TextAnchor.LowerLeft);
            Anchor((RectTransform)_weapons.transform, new Vector2(0, 0), new Vector2(40, 80), new Vector2(900, 30));

            var hpRoot = MakeRect("Hearts", _hud.transform);
            Anchor(hpRoot, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(360, 40));
            hpRoot.pivot = new Vector2(1, 1);

            var xpBg = MakeRect("XpBg", _hud.transform);
            Anchor(xpBg, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1240, 16));
            var xpBgImage = xpBg.gameObject.AddComponent<Image>();
            xpBgImage.sprite = Square();
            xpBgImage.color = new Color(1f, 1f, 1f, 0.08f);

            var xpFillRt = MakeRect("XpFill", xpBg);
            Stretch(xpFillRt);
            _xpFill = xpFillRt.gameObject.AddComponent<Image>();
            _xpFill.sprite = Square();
            _xpFill.color = Palette.Cyan;
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.fillAmount = 0f;

            _level = MakeText(_hud.transform, "Level", "LV 1", 26, Palette.Cyan, TextAnchor.MiddleLeft);
            Anchor((RectTransform)_level.transform, new Vector2(0.5f, 0), new Vector2(-700, 18), new Vector2(200, 34));
        }

        // ----------------------------------------------------------- Main menu

        void BuildMainMenu(Transform root)
        {
            _menu = MakeRect("MenuRoot", root).gameObject;
            Stretch((RectTransform)_menu.transform);
            _menu.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            var title = MakeText(_menu.transform, "Title", Spaced("RIFT SURVIVORS"), 84, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(1600, 110));
            AddGlow(title, Palette.Magenta);

            var sub = MakeText(_menu.transform, "Sub", Spaced("3D HORDE PROTOCOL"), 28, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)sub.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1200, 46));

            _menuBest = MakeText(_menu.transform, "MenuBest", "BEST KILLS 000", 26, Palette.Amber, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuBest.transform, new Vector2(0.5f, 0.5f), new Vector2(-260, 190), new Vector2(500, 36));

            _menuSilver = MakeText(_menu.transform, "MenuSilver", "SILVER 000", 26, new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuSilver.transform, new Vector2(0.5f, 0.5f), new Vector2(260, 190), new Vector2(500, 36));

            string[] labels = { "PLAY", "CHARACTERS", "TOMES", "QUESTS", "SETTINGS", "QUIT" };
            for (int i = 0; i < labels.Length; i++)
            {
                var option = MakeText(_menu.transform, "Main" + i, labels[i], 38, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)option.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 100 - i * 62), new Vector2(700, 52));
                _mainOptions.Add(option);
            }

            _menuCharacter = MakeText(_menu.transform, "MenuCharacter", "KNIGHT", 24, Palette.Magenta, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuCharacter.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -310), new Vector2(800, 30));

            _menuHint = MakeText(_menu.transform, "MenuHint", "ENTER SELECT    ARROWS NAVIGATE", 22, Palette.A(Palette.Cyan, 0.75f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)_menuHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -360), new Vector2(900, 30));
        }

        // ----------------------------------------------------------- Characters

        void BuildCharacters(Transform root)
        {
            _characters = MakeRect("CharactersRoot", root).gameObject;
            Stretch((RectTransform)_characters.transform);
            _characters.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            var title = MakeText(_characters.transform, "CharTitle", Spaced("CHARACTERS"), 60, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 350), new Vector2(1200, 80));
            AddGlow(title, Palette.Cyan);

            for (int i = 0; i < 8; i++)
            {
                var option = MakeText(_characters.transform, "Char" + i, "", 30, Color.white, TextAnchor.MiddleLeft);
                Anchor((RectTransform)option.transform, new Vector2(0.5f, 0.5f), new Vector2(-420, 250 - i * 58), new Vector2(360, 46));
                _characterOptions.Add(option);
            }

            _characterDetails = MakeText(_characters.transform, "CharDetails", "", 26, Color.white, TextAnchor.UpperLeft);
            Anchor((RectTransform)_characterDetails.transform, new Vector2(0.5f, 0.5f), new Vector2(250, 130), new Vector2(620, 320));

            _characterWeapon = MakeText(_characters.transform, "CharWeapon", "", 28, Palette.Lime, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_characterWeapon.transform, new Vector2(0.5f, 0.5f), new Vector2(250, -100), new Vector2(700, 40));

            var hint = MakeText(_characters.transform, "CharHint", "UP/DOWN CHARACTER    LEFT/RIGHT STARTING WEAPON    ENTER CONFIRM    ESC BACK", 20,
                Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)hint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(1500, 30));
        }

        // ---------------------------------------------------------------- Tomes

        void BuildTomes(Transform root)
        {
            _tomes = MakeRect("TomesRoot", root).gameObject;
            Stretch((RectTransform)_tomes.transform);
            _tomes.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            var title = MakeText(_tomes.transform, "TomeTitle", Spaced("SILVER TOME"), 60, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Amber);

            _tomesSilver = MakeText(_tomes.transform, "TomeSilver", "SILVER 000", 28, new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)_tomesSilver.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(600, 36));

            for (int i = 0; i < 3; i++)
            {
                var option = MakeText(_tomes.transform, "Tome" + i, "", 32, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)option.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 150 - i * 70), new Vector2(1100, 50));
                _tomeOptions.Add(option);
            }

            var hint = MakeText(_tomes.transform, "TomeHint", "ENTER BUY    ESC BACK", 20, Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)hint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(900, 30));
        }

        // ---------------------------------------------------------------- Quests

        void BuildQuests(Transform root)
        {
            _quests = MakeRect("QuestsRoot", root).gameObject;
            Stretch((RectTransform)_quests.transform);
            _quests.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            var title = MakeText(_quests.transform, "QuestTitle", Spaced("QUESTS"), 60, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Lime);

            for (int i = 0; i < 6; i++)
            {
                var line = MakeText(_quests.transform, "Quest" + i, "", 26, Color.white, TextAnchor.MiddleLeft);
                Anchor((RectTransform)line.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 220 - i * 56), new Vector2(1100, 40));
                _questLines.Add(line);
            }

            var hint = MakeText(_quests.transform, "QuestHint", "ESC BACK", 20, Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)hint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(600, 30));
        }

        // -------------------------------------------------------------- Settings

        void BuildSettings(Transform root)
        {
            _settings = MakeRect("SettingsRoot", root).gameObject;
            Stretch((RectTransform)_settings.transform);
            _settings.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            var title = MakeText(_settings.transform, "SetTitle", Spaced("SETTINGS"), 60, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 80));
            AddGlow(title, Palette.Violet);

            for (int i = 0; i < GameSettings.Labels.Length; i++)
            {
                var option = MakeText(_settings.transform, "Set" + i, "", 30, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)option.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 170 - i * 62), new Vector2(1100, 46));
                _settingsOptions.Add(option);
            }

            _settingsHint = MakeText(_settings.transform, "SetHint", "LEFT/RIGHT ADJUST    ESC BACK", 20, Palette.A(Color.white, 0.7f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)_settingsHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(900, 30));
        }

        // ------------------------------------------------------------- Offers

        void BuildOffers(Transform root)
        {
            _offers = MakeRect("OfferRoot", root).gameObject;
            Stretch((RectTransform)_offers.transform);
            _offers.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            _offerTitle = MakeText(_offers.transform, "OfferTitle", Spaced("LEVEL UP") + "  //  CHOOSE AUGMENT", 46, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_offerTitle.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 320), new Vector2(1400, 60));

            _offerHint = MakeText(_offers.transform, "OfferHint", "[R] REROLL   [B] BANISH", 24, Palette.A(Color.white, 0.6f), TextAnchor.MiddleCenter);
            Anchor((RectTransform)_offerHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 270), new Vector2(900, 30));

            for (int i = 0; i < 3; i++)
            {
                var card = MakeRect("Card" + i, _offers.transform);
                Anchor(card, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 460, -10), new Vector2(400, 430));
                _cardBg[i] = card.gameObject.AddComponent<Image>();
                _cardBg[i].sprite = Square();
                _cardBg[i].color = new Color(0.02f, 0.03f, 0.08f, 0.97f);
                _cardOutline[i] = card.gameObject.AddComponent<Outline>();
                _cardOutline[i].effectDistance = new Vector2(2, -2);

                _cardKey[i] = MakeText(card, "Key", "[1]", 30, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)_cardKey[i].transform, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(120, 40));

                _cardType[i] = MakeText(card, "Type", "", 20, Color.white, TextAnchor.MiddleCenter);
                Anchor((RectTransform)_cardType[i].transform, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(340, 30));

                _cardName[i] = MakeText(card, "Name", "", 28, Color.white, TextAnchor.MiddleCenter);
                _cardName[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                Anchor((RectTransform)_cardName[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(370, 60));

                _cardDesc[i] = MakeText(card, "Desc", "", 24, Palette.A(Color.white, 0.85f), TextAnchor.UpperCenter);
                _cardDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                Anchor((RectTransform)_cardDesc[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(340, 140));

                var bar = MakeRect("Bar", card);
                Anchor(bar, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(360, 4));
                var barImage = bar.gameObject.AddComponent<Image>();
                barImage.sprite = Square();
                barImage.color = Color.white;
            }
        }

        // ----------------------------------------------------------- GameOver

        void BuildGameOver(Transform root)
        {
            _gameOver = MakeRect("GameOverRoot", root).gameObject;
            Stretch((RectTransform)_gameOver.transform);
            _gameOver.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            var title = MakeText(_gameOver.transform, "GoTitle", Spaced("YOU DIED"), 90, Palette.Red, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1400, 120));
            AddGlow(title, Palette.Magenta);

            _goStats = MakeText(_gameOver.transform, "GoStats", "", 28, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_goStats.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1500, 320));

            _goHint = MakeText(_gameOver.transform, "GoHint", "PRESS R TO REDEPLOY", 34, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)_goHint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(900, 46));
        }

        // --------------------------------------------------------------- Pause

        void BuildPause(Transform root)
        {
            _pause = MakeRect("PauseRoot", root).gameObject;
            Stretch((RectTransform)_pause.transform);
            _pause.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            var title = MakeText(_pause.transform, "PauseTitle", Spaced("PAUSED"), 90, Color.white, TextAnchor.MiddleCenter);
            Anchor((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1200, 120));
            AddGlow(title, Palette.Cyan);

            var hint = MakeText(_pause.transform, "PauseHint", "ESC  RESUME        Q  QUIT TO MENU", 30, Palette.Cyan, TextAnchor.MiddleCenter);
            Anchor((RectTransform)hint.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(900, 40));
        }

        // ------------------------------------------------------------ public API

        public void ShowMenu(int best, int silver, string characterName)
        {
            ShowScreen(UiScreen.Main);
            _menuBest.text = "BEST KILLS " + best.ToString("D3");
            _menuSilver.text = "SILVER " + silver.ToString("D3");
            _menuCharacter.text = "CHARACTER: " + characterName;
        }

        public void ShowScreen(UiScreen screen)
        {
            _menu.SetActive(screen == UiScreen.Main);
            _characters.SetActive(screen == UiScreen.Characters);
            _tomes.SetActive(screen == UiScreen.Tomes);
            _quests.SetActive(screen == UiScreen.Quests);
            _settings.SetActive(screen == UiScreen.Settings);
            _hud.SetActive(false);
            _offers.SetActive(false);
            _gameOver.SetActive(false);
            _pause.SetActive(false);
        }

        public void SetMainSelection(int index) => Highlight(_mainOptions, index);

        public void RefreshCharacters(int characterIndex, int weaponIndex, List<WeaponDefinition> weapons)
        {
            for (int i = 0; i < _characterOptions.Count; i++)
            {
                CharacterDefinition c = i < CharacterDatabase.All.Count ? CharacterDatabase.All[i] : null;
                _characterOptions[i].text = c != null ? (i + 1) + ".  " + c.Name : "";
            }
            Highlight(_characterOptions, characterIndex);

            CharacterDefinition selected = CharacterDatabase.All[Mathf.Clamp(characterIndex, 0, CharacterDatabase.All.Count - 1)];
            _characterDetails.text =
                selected.Name + "\n" +
                "ABILITY: " + selected.Ability + "\n\n" +
                selected.Description + "\n\n" +
                "MAX HP  " + (selected.HpBonus >= 0 ? "+" : "") + selected.HpBonus + "\n" +
                "SPEED   x" + selected.SpeedMult.ToString("0.00") + "\n" +
                "DAMAGE  x" + selected.DamageMult.ToString("0.00") + "\n" +
                "FIRE    x" + selected.FireRateMult.ToString("0.00") + "\n" +
                "CRIT    +" + Mathf.RoundToInt(selected.CritBonus * 100) + "%";

            WeaponDefinition weapon = weapons != null && weapons.Count > 0
                ? weapons[Mathf.Clamp(weaponIndex, 0, weapons.Count - 1)]
                : null;
            _characterWeapon.text = weapon != null
                ? "STARTING WEAPON:  < " + weapon.Name + " >"
                : "STARTING WEAPON:  RANDOM";
        }

        public void RefreshTomes(MetaProgression meta, int selected)
        {
            _tomesSilver.text = "SILVER " + meta.Data.Silver;
            string[] names = { "MIGHT", "VITALITY", "HASTE" };
            string[] effects = { "+5% damage per level", "+1 max integrity per level", "+4% fire rate per level" };
            for (int i = 0; i < _tomeOptions.Count; i++)
            {
                int level = meta.TomeLevel(i);
                int cost = meta.TomeCost(i);
                _tomeOptions[i].text = names[i] + "  Lv" + level + "   -   " + effects[i] + "   -   COST " + cost + "s";
            }
            Highlight(_tomeOptions, selected);
        }

        public void RefreshQuests(MetaProgression meta)
        {
            IReadOnlyList<QuestDefinition> all = QuestDatabase.All;
            for (int i = 0; i < _questLines.Count; i++)
            {
                if (i >= all.Count)
                {
                    _questLines[i].text = "";
                    continue;
                }
                QuestDefinition quest = all[i];
                bool done = meta.IsQuestComplete(quest.Id);
                _questLines[i].text = (done ? "[DONE]  " : "[    ]  ") + quest.Name + "   -   " + quest.SilverReward + " silver";
                _questLines[i].color = done ? Palette.A(Palette.Lime, 0.6f) : Color.white;
            }
        }

        public void RefreshSettings(int selected)
        {
            for (int i = 0; i < _settingsOptions.Count; i++)
                _settingsOptions[i].text = GameSettings.Labels[i] + "   <  " + GameSettings.ValueLabel(i) + "  >";
            Highlight(_settingsOptions, selected);
        }

        public void ShowHud()
        {
            _menu.SetActive(false);
            _characters.SetActive(false);
            _tomes.SetActive(false);
            _quests.SetActive(false);
            _settings.SetActive(false);
            _hud.SetActive(true);
            _offers.SetActive(false);
            _gameOver.SetActive(false);
            _pause.SetActive(false);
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

        public void SetWeapons(List<WeaponInstance> weapons)
        {
            if (weapons == null)
            {
                _weapons.text = "";
                return;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < weapons.Count; i++)
            {
                if (i > 0) sb.Append("   ·   ");
                sb.Append(weapons[i].Def.Name).Append(' ').Append(weapons[i].Level);
            }
            _weapons.text = sb.ToString();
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
                img.sprite = Square();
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

        public void ShowOffers(IReadOnlyList<Offer> offers, bool canReroll, bool canBanish)
        {
            _offers.SetActive(true);
            _offerHint.text = (canReroll ? "[R] REROLL" : "") + (canBanish ? "   [B] BANISH" : "");
            for (int i = 0; i < 3; i++)
            {
                bool has = i < offers.Count;
                _cardBg[i].transform.parent.gameObject.SetActive(has);
                if (!has) continue;
                Offer offer = offers[i];
                Color rarity = offer.Rarity == UpgradeRarity.Common ? Palette.Cyan
                    : offer.Rarity == UpgradeRarity.Rare ? Palette.Violet
                    : Palette.Amber;
                _cardOutline[i].effectColor = rarity;
                _cardKey[i].text = "[" + (i + 1) + "]";
                _cardType[i].text = offer.Type switch
                {
                    OfferType.NewWeapon => "NEW WEAPON",
                    OfferType.WeaponLevel => "WEAPON UPGRADE",
                    OfferType.Item => "ITEM",
                    _ => "UPGRADE"
                };
                _cardType[i].color = rarity;
                _cardName[i].text = offer.Name;
                _cardName[i].color = rarity;
                _cardDesc[i].text = offer.Description;
                Transform bar = _cardBg[i].transform.Find("Bar");
                if (bar != null) bar.GetComponent<Image>().color = rarity;
            }
        }

        public void HideOffers() => _offers.SetActive(false);

        public void ShowGameOver(int kills, int best, int wave, float elapsed, int silverEarned, List<QuestDefinition> quests, MetaProgression meta)
        {
            _gameOver.SetActive(true);
            _offers.SetActive(false);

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

        // --------------------------------------------------------------- helpers

        static void Highlight(List<Text> options, int index)
        {
            for (int i = 0; i < options.Count; i++)
            {
                bool selected = i == index;
                options[i].color = selected ? Palette.Cyan : Palette.A(Color.white, 0.55f);
                options[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        void Update()
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            if (_menuHint != null && _menu.activeSelf) _menuHint.color = Palette.A(Palette.Cyan, blink);
            if (_goHint != null && _gameOver.activeSelf) _goHint.color = Palette.A(Palette.Cyan, blink);
        }

        static Sprite Square()
        {
            if (_square != null) return _square;
            _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return _square;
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
