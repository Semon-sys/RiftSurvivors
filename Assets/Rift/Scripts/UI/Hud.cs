using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    public enum UiScreen
    {
        Main,
        Characters,
        Tomes,
        Quests,
        Settings,
        Unlocks
    }

    /// <summary>
    /// Facade over the modular UI views (menus, in-run HUD, minimap, tab stats, offers,
    /// pause and game over). Enforces 100% mouse-only frontend menus (sendNavigationEvents = false
    /// and Navigation.Mode.None on all Selectables).
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        Font _font;
        CanvasScaler _scaler;
        RectTransform _hudRoot;
        readonly UiScreenStack _modals = new UiScreenStack();

        MainMenuView _mainMenu;
        CharacterSelectView _characters;
        UnlocksShopView _unlocks;
        QuestsView _quests;
        SettingsView _settings;
        GameplayHudView _gameHud;
        MinimapView _minimap;
        TabStatsOverlayView _tabStats;
        OfferModalView _offers;
        PauseGameOverView _pauseGameOver;
        AnnouncerView _announcer;

        /// <summary>Main menu option index (0-5) clicked with the mouse.</summary>
        public event System.Action<int> MainOptionClicked;
        /// <summary>Back button clicked on any frontend sub-screen.</summary>
        public event System.Action BackRequested;
        /// <summary>Resume clicked on pause screen.</summary>
        public event System.Action PauseResumeRequested;
        /// <summary>Quit to menu clicked on pause/game-over screen.</summary>
        public event System.Action PauseQuitRequested;
        /// <summary>Redeploy clicked on game-over screen.</summary>
        public event System.Action RedeployRequested;
        /// <summary>Tome row index (0-2) clicked with the mouse.</summary>
        public event System.Action<int> TomeRowClicked;
        /// <summary>Settings row index clicked with the mouse.</summary>
        public event System.Action<int> SettingsRowClicked;
        /// <summary>Raised whenever any 4-tab settings control changes.</summary>
        public event System.Action SettingsChanged;
        /// <summary>Raised when RESET DEFAULTS is clicked in Settings.</summary>
        public event System.Action SettingsResetRequested;
        /// <summary>Level-up offer card index (0-2) clicked with the mouse.</summary>
        public event System.Action<int> OfferClicked;
        /// <summary>Biome selector index changed on the character screen.</summary>
        public event System.Action<int> BiomeSelected;
        /// <summary>Tier selector index changed on the character screen.</summary>
        public event System.Action<int> TierSelected;
        /// <summary>Starting weapon cycle button clicked (-1 or +1).</summary>
        public event System.Action<int> WeaponCycleRequested;
        /// <summary>Refresh requested from the level-up offer row (button or R).</summary>
        public event System.Action RefreshRequested;
        /// <summary>Banish requested from the level-up offer row (button or B).</summary>
        public event System.Action BanishRequested;
        /// <summary>Skip requested from the level-up offer row (button or X).</summary>
        public event System.Action SkipRequested;
        /// <summary>Raised when the big PLAY button on the character screen is clicked.</summary>
        public event System.Action PlayRequested;

        /// <summary>Unlocks row index clicked with the mouse; map it with <see cref="UnlocksShopView.Catalog"/>.</summary>
        public event System.Action<int> UnlockRowClicked;
        /// <summary>Character row index clicked with the mouse.</summary>
        public event System.Action<int> CharacterRowClicked;
        /// <summary>Extra settings row index clicked with the mouse.</summary>
        public event System.Action<int> SettingsToggleClicked;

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
            _scaler = canvasGo.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920, 1080);
            _scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            EnforceMouseOnlyEventSystem();

            Transform root = canvasGo.transform;

            // In-run layer (bottom of the stack).
            _hudRoot = MakeRect("HudRoot", root);
            Stretch(_hudRoot);
            _gameHud = new GameplayHudView();
            _gameHud.Build(_hudRoot, _font);
            _minimap = new MinimapView();
            _minimap.Build(_hudRoot, _font);
            _announcer = new AnnouncerView(root, _font);

            // Menu screens.
            _mainMenu = new MainMenuView();
            _mainMenu.Build(root, _font);
            _mainMenu.OptionClicked = index => MainOptionClicked?.Invoke(index);

            _characters = new CharacterSelectView();
            _characters.Build(root, _font);
            _characters.RowClicked = index => CharacterRowClicked?.Invoke(index);
            _characters.BiomeChanged = index => BiomeSelected?.Invoke(index);
            _characters.TierChanged = index => TierSelected?.Invoke(index);
            _characters.WeaponCycleClicked = delta => WeaponCycleRequested?.Invoke(delta);
            _characters.PlayClicked = () => PlayRequested?.Invoke();
            _characters.BackClicked = () => BackRequested?.Invoke();

            _unlocks = new UnlocksShopView();
            _unlocks.Build(root, _font);
            _unlocks.TomeClicked = index => TomeRowClicked?.Invoke(index);
            _unlocks.UnlockClicked = index => UnlockRowClicked?.Invoke(index);
            _unlocks.BackClicked = () => BackRequested?.Invoke();

            _quests = new QuestsView();
            _quests.Build(root, _font);
            _quests.BackClicked = () => BackRequested?.Invoke();

            _settings = new SettingsView();
            _settings.Build(root, _font);
            _settings.RowClicked = index => SettingsRowClicked?.Invoke(index);
            _settings.ExtraClicked = index => SettingsToggleClicked?.Invoke(index);
            _settings.Changed = () => SettingsChanged?.Invoke();
            _settings.ResetClicked = () => SettingsResetRequested?.Invoke();
            _settings.BackClicked = () => BackRequested?.Invoke();

            // Overlays, in draw order.
            _tabStats = new TabStatsOverlayView();
            _tabStats.Build(root, _font);

            _offers = new OfferModalView();
            _offers.Build(root, _font);
            _offers.Clicked = index => OfferClicked?.Invoke(index);
            _offers.RefreshRequested = () => RefreshRequested?.Invoke();
            _offers.BanishRequested = () => BanishRequested?.Invoke();
            _offers.SkipRequested = () => SkipRequested?.Invoke();

            _pauseGameOver = new PauseGameOverView();
            _pauseGameOver.Build(root, _font);
            _pauseGameOver.ResumeClicked = () => PauseResumeRequested?.Invoke();
            _pauseGameOver.QuitClicked = () => PauseQuitRequested?.Invoke();
            _pauseGameOver.RedeployClicked = () => RedeployRequested?.Invoke();

            _modals.Register("offers", _offers.Root);
            _modals.Register("pause", _pauseGameOver.PauseRoot);
            _modals.Register("gameover", _pauseGameOver.GameOverRoot);
            _modals.Register("tab", _tabStats.Root, false);

            DisableSelectableNavigation(root);
        }

        /// <summary>Ensures an EventSystem with InputSystem defaults and keyboard navigation turned off.</summary>
        static void EnforceMouseOnlyEventSystem()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                eventSystem = go.GetComponent<EventSystem>();
                go.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }
            else
            {
                var module = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
            }
            eventSystem.sendNavigationEvents = false;
        }

        /// <summary>Disables keyboard focus navigation on every Selectable under the given root.</summary>
        public static void DisableSelectableNavigation(Transform root)
        {
            if (root == null) return;
            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                Navigation nav = selectable.navigation;
                nav.mode = Navigation.Mode.None;
                selectable.navigation = nav;
            }
        }

        /// <summary>Applies the user-chosen UI scale (85% / 100% / 115%) to the CanvasScaler.</summary>
        public void ApplyUiScale()
        {
            if (_scaler == null) return;
            float scale = Mathf.Max(0.5f, GameSettings.UiScaleFactor);
            _scaler.referenceResolution = new Vector2(1920f / scale, 1080f / scale);
        }

        // ------------------------------------------------------------ menus

        public void ShowMenu(int best, int silver, string characterName)
        {
            ShowScreen(UiScreen.Main);
            _mainMenu.Refresh(best, silver, characterName);
        }

        public void ShowScreen(UiScreen screen)
        {
            EnforceMouseOnlyEventSystem();
            _mainMenu.SetVisible(screen == UiScreen.Main);
            _characters.SetVisible(screen == UiScreen.Characters);
            _unlocks.SetTomesVisible(screen == UiScreen.Tomes);
            _unlocks.SetUnlocksVisible(screen == UiScreen.Unlocks);
            _quests.SetVisible(screen == UiScreen.Quests);
            _settings.SetVisible(screen == UiScreen.Settings);
            _hudRoot.gameObject.SetActive(false);
            _announcer?.SetVisible(false);
            _tabStats.SetVisible(false);
            _offers.Hide();
            _pauseGameOver.HideAll();
            _modals.ResetAll();
        }

        public void SetMainSelection(int index) => _mainMenu.SetSelection(index);

        public void RefreshCharacters(int characterIndex, int weaponIndex, List<WeaponDefinition> weapons) =>
            _characters.Refresh(characterIndex, weaponIndex, weapons);

        /// <summary>Updates the biome / tier selector display without raising the change events.</summary>
        public void RefreshSelectors(int biomeIndex, int tierIndex) =>
            _characters.RefreshSelectors(biomeIndex, tierIndex);

        public void RefreshTomes(MetaProgression meta, int selected) => _unlocks.RefreshTomes(meta, selected);

        /// <summary>Fills the Unlocks shop rows from meta progression.</summary>
        public void RefreshUnlocks(MetaProgression meta, int selected) => _unlocks.RefreshUnlocks(meta, selected);

        public void RefreshQuests(MetaProgression meta) => _quests.Refresh(meta);

        public void RefreshSettings(int selected) => _settings.Refresh(selected);

        // -------------------------------------------------------------- HUD

        public void ShowHud()
        {
            EnforceMouseOnlyEventSystem();
            _mainMenu.SetVisible(false);
            _characters.SetVisible(false);
            _unlocks.SetTomesVisible(false);
            _unlocks.SetUnlocksVisible(false);
            _quests.SetVisible(false);
            _settings.SetVisible(false);
            _hudRoot.gameObject.SetActive(true);
            _announcer?.SetVisible(true);
            _tabStats.SetVisible(false);
            _offers.Hide();
            _pauseGameOver.HideAll();
            _modals.ResetAll();
        }

        public void SetKills(int kills) => _gameHud.SetKills(kills);
        public void SetBest(int best) => _gameHud.SetBest(best);
        public void SetWave(int wave, float elapsed) => _gameHud.SetWave(wave, elapsed);
        public void SetWeapons(List<WeaponInstance> weapons) => _gameHud.SetWeapons(weapons);
        public void SetHp(int hp, int max) => _gameHud.SetHp(hp, max);
        public void SetLevel(int level, float progress) => _gameHud.SetLevel(level, progress);
        public void SetStageTimer(float remainingSeconds, bool overtime) =>
            _gameHud.SetStageTimer(remainingSeconds, overtime);
        public void SetStageInfo(string stageName, int tier) => _gameHud.SetStageInfo(stageName, tier);
        public void SetBossHp(float current, float max) => _gameHud.SetBossHp(current, max);
        public void HideBossHp() => _gameHud.HideBossHp();
        public void SetCurrency(int gold, int silver) => _gameHud.SetCurrency(gold, silver);
        public void SetChestCost(int cost) => _gameHud.SetChestCost(cost);
        public void SetSpeed(float speed, float baseSpeed) => _gameHud.SetSpeed(speed, baseSpeed);

        public bool SpeedometerVisible
        {
            get => _gameHud.SpeedometerVisible;
            set => _gameHud.SpeedometerVisible = value;
        }

        public void SetPowerups(IReadOnlyList<PowerupStatus> powerups) => _gameHud.SetPowerups(powerups);
        public void SetBuffs(string text) => _gameHud.SetBuffs(text);
        public void SetStealth(bool inBrush) => _gameHud.SetStealth(inBrush);
        public void SetDefense(bool shielded) => _gameHud.SetDefense(shielded);
        public void SetLoadout(List<WeaponInstance> weapons, List<TomeInstance> tomes) =>
            _gameHud.SetLoadout(weapons, tomes);
        public void SetPrompt(string text) => _gameHud.SetPrompt(text);

        public void UpdateMinimap(Vector3 player, float yaw, IReadOnlyList<MinimapBlip> blips) =>
            _minimap.Update(player, yaw, blips);
        public void SetMinimapLegend(string text) => _minimap.SetLegend(text);
        public void SetMinimapOverview(bool on) => _minimap.SetOverview(on);

        public void SetTabOverlay(bool visible, TabStatsData stats)
        {
            _tabStats.Refresh(stats);
            _tabStats.SetVisible(visible);
            if (visible) _modals.Open("tab"); else _modals.Close("tab");
        }

        // ----------------------------------------------------------- offers

        public void ShowOffers(IReadOnlyList<Offer> offers, bool canReroll, bool canBanish)
        {
            EnforceMouseOnlyEventSystem();
            // Prevent toast banners from overlapping the level-up pick hint.
            _announcer?.SetVisible(false);
            _offers.Show(offers, canReroll, canBanish);
            _modals.Open("offers");
        }

        public void HideOffers()
        {
            _offers.Hide();
            _modals.Close("offers");
            _announcer?.SetVisible(true);
        }

        // ------------------------------------------------------- end states

        public void ShowGameOver(int kills, int best, int wave, float elapsed, int silverEarned,
            List<QuestDefinition> quests, MetaProgression meta)
        {
            EnforceMouseOnlyEventSystem();
            _announcer?.SetVisible(false);
            _pauseGameOver.ShowGameOver(kills, best, wave, elapsed, silverEarned, quests, meta);
            _modals.Close("pause");
            _modals.Open("gameover");
        }

        public void ShowPause()
        {
            EnforceMouseOnlyEventSystem();
            _pauseGameOver.ShowPause();
            _modals.Open("pause");
        }

        public void HidePause()
        {
            _pauseGameOver.HidePause();
            _modals.Close("pause");
        }

        // ------------------------------------------------------------- loop

        public void Announce(string title, string subtitle, Color color)
        {
            _announcer?.Announce(UiFactory.Sanitize(title), UiFactory.Sanitize(subtitle), color);
        }

        void Update()
        {
            _announcer?.Tick();
            _mainMenu?.Tick();
            _characters?.Tick();
            _gameHud?.Tick();
            _minimap?.SetVisible(GameSettings.ShowMinimap && _hudRoot != null && _hudRoot.gameObject.activeSelf);
            _offers?.Tick();
            _pauseGameOver?.Tick();
        }
    }
}
