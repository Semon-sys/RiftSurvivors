using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using UnityEngine;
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
    /// pause and game over). GameDirector talks to this class only; the views stay plain
    /// C# builders that own their slice of the canvas.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        Font _font;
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

        /// <summary>Main menu option index (0-5) clicked with the mouse.</summary>
        public event System.Action<int> MainOptionClicked;
        /// <summary>Tome row index (0-2) clicked with the mouse.</summary>
        public event System.Action<int> TomeRowClicked;
        /// <summary>Settings row index clicked with the mouse.</summary>
        public event System.Action<int> SettingsRowClicked;
        /// <summary>Level-up offer card index (0-2) clicked with the mouse.</summary>
        public event System.Action<int> OfferClicked;
        /// <summary>Biome selector index changed on the character screen (see <see cref="CharacterSelectView.BiomeNames"/>).</summary>
        public event System.Action<int> BiomeSelected;
        /// <summary>Tier selector index changed on the character screen (see <see cref="CharacterSelectView.TierNames"/>).</summary>
        public event System.Action<int> TierSelected;
        /// <summary>Keystone selector index changed on the character screen (0-5, see <see cref="RiftSurvivors.Content.KeystoneDatabase"/>).</summary>
        public event System.Action<int> KeystoneSelected;
        /// <summary>Character loadout changed: keystone index, summoner F index and summoner V index.</summary>
        public event System.Action<int, int, int> LoadoutSelected;
        /// <summary>Forge recipe row index clicked with the mouse.</summary>
        public event System.Action<int> ForgeRecipeClicked;
        /// <summary>Forge close hint clicked with the mouse.</summary>
        public event System.Action ForgeClosedRequested;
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
        /// <summary>Extra settings row index (5+) clicked with the mouse.</summary>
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
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                // The module ships with no actions bound; without this real OS mouse clicks never reach uGUI.
                eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }
            else
            {
                // The scene may already own an EventSystem whose UI module has no action asset;
                // assigning the defaults there is what makes OS mouse clicks reach the buttons.
                var module = UnityEngine.EventSystems.EventSystem.current
                    .GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
            }

            Transform root = canvasGo.transform;

            // In-run layer (bottom of the stack).
            _hudRoot = MakeRect("HudRoot", root);
            Stretch(_hudRoot);
            _gameHud = new GameplayHudView();
            _gameHud.Build(_hudRoot, _font);
            _minimap = new MinimapView();
            _minimap.Build(_hudRoot, _font);
            _announcer = new AnnouncerView(root, _font);
            _forge = new CraftingShopView(root, _font);
            _forge.SetVisible(false);
            _forge.RecipeClicked = index => ForgeRecipeClicked?.Invoke(index);
            _forge.CloseRequested = () => ForgeClosedRequested?.Invoke();

            // Menu screens.
            _mainMenu = new MainMenuView();
            _mainMenu.Build(root, _font);
            _mainMenu.OptionClicked = index => MainOptionClicked?.Invoke(index);

            _characters = new CharacterSelectView();
            _characters.Build(root, _font);
            _characters.RowClicked = index => CharacterRowClicked?.Invoke(index);
            _characters.BiomeChanged = index => BiomeSelected?.Invoke(index);
            _characters.TierChanged = index => TierSelected?.Invoke(index);
            _characters.KeystoneChanged = index => KeystoneSelected?.Invoke(index);
            _characters.LoadoutChanged = (keystone, spellF, spellV) => LoadoutSelected?.Invoke(keystone, spellF, spellV);
            _characters.PlayClicked = () => PlayRequested?.Invoke();

            _unlocks = new UnlocksShopView();
            _unlocks.Build(root, _font);
            _unlocks.TomeClicked = index => TomeRowClicked?.Invoke(index);
            _unlocks.UnlockClicked = index => UnlockRowClicked?.Invoke(index);

            _quests = new QuestsView();
            _quests.Build(root, _font);

            _settings = new SettingsView();
            _settings.Build(root, _font);
            _settings.RowClicked = index => SettingsRowClicked?.Invoke(index);
            _settings.ExtraClicked = index => SettingsToggleClicked?.Invoke(index);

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

            // One authority for every modal: opening / closing goes through this stack so a
            // quit-to-menu or stage change can never leave a stale modal or unlocked cursor.
            _modals.Register("offers", _offers.Root);
            _modals.Register("pause", _pauseGameOver.PauseRoot);
            _modals.Register("gameover", _pauseGameOver.GameOverRoot);
            _modals.Register("forge", _forge.Root);
            _modals.Register("tab", _tabStats.Root, false);
        }

        // ------------------------------------------------------------ menus

        public void ShowMenu(int best, int silver, string characterName)
        {
            ShowScreen(UiScreen.Main);
            _mainMenu.Refresh(best, silver, characterName);
        }

        public void ShowScreen(UiScreen screen)
        {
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

        /// <summary>Updates the keystone / summoner selector display without raising the change events.</summary>
        public void RefreshCharacterLoadout(int keystoneIndex, int summonerF, int summonerV) =>
            _characters.RefreshLoadout(keystoneIndex, summonerF, summonerV);

        public void RefreshTomes(MetaProgression meta, int selected) => _unlocks.RefreshTomes(meta, selected);

        /// <summary>Fills the Unlocks shop rows from meta progression.</summary>
        public void RefreshUnlocks(MetaProgression meta, int selected) => _unlocks.RefreshUnlocks(meta, selected);

        public void RefreshQuests(MetaProgression meta) => _quests.Refresh(meta);

        public void RefreshSettings(int selected) => _settings.Refresh(selected);

        // -------------------------------------------------------------- HUD

        public void ShowHud()
        {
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

        /// <summary>Big top-center stage countdown; red and pulsing in overtime.</summary>
        public void SetStageTimer(float remainingSeconds, bool overtime) =>
            _gameHud.SetStageTimer(remainingSeconds, overtime);

        public void SetStageInfo(string stageName, int tier) => _gameHud.SetStageInfo(stageName, tier);

        public void SetBossHp(float current, float max) => _gameHud.SetBossHp(current, max);

        public void HideBossHp() => _gameHud.HideBossHp();

        public void SetCurrency(int gold, int silver) => _gameHud.SetCurrency(gold, silver);

        public void SetChestCost(int cost) => _gameHud.SetChestCost(cost);

        /// <summary>Feeds the debug speedometer; it turns yellow above the base walk speed.</summary>
        public void SetSpeed(float speed, float baseSpeed) => _gameHud.SetSpeed(speed, baseSpeed);

        /// <summary>Shows or hides the debug speedometer.</summary>
        public bool SpeedometerVisible
        {
            get => _gameHud.SpeedometerVisible;
            set => _gameHud.SpeedometerVisible = value;
        }

        public void SetPowerups(IReadOnlyList<PowerupStatus> powerups) => _gameHud.SetPowerups(powerups);

        /// <summary>Jungle buff / drake / iconic badge line; empty hides it.</summary>
        public void SetBuffs(string text) => _gameHud.SetBuffs(text);

        /// <summary>Stealth indicator while hidden in brush.</summary>
        public void SetStealth(bool inBrush) => _gameHud.SetStealth(inBrush);

        /// <summary>Shield / invulnerability indicator.</summary>
        public void SetDefense(bool shielded) => _gameHud.SetDefense(shielded);

        public void SetLoadout(List<WeaponInstance> weapons, List<TomeInstance> tomes) =>
            _gameHud.SetLoadout(weapons, tomes);

        /// <summary>Contextual bottom-centre [E] prompt; empty hides it.</summary>
        public void SetPrompt(string text) => _gameHud.SetPrompt(text);

        /// <summary>Feeds the top-right radar: player world position, camera yaw and world blips.</summary>
        public void UpdateMinimap(Vector3 player, float yaw, IReadOnlyList<MinimapBlip> blips) =>
            _minimap.Update(player, yaw, blips);

        /// <summary>Objective-count legend shown under the minimap; empty hides it.</summary>
        public void SetMinimapLegend(string text) => _minimap.SetLegend(text);

        /// <summary>Switches the radar to the full-world overview while held (Tab).</summary>
        public void SetMinimapOverview(bool on) => _minimap.SetOverview(on);

        /// <summary>Shows or hides the Tab stats overlay and refreshes its values.</summary>
        public void SetTabOverlay(bool visible, TabStatsData stats)
        {
            _tabStats.Refresh(stats);
            _tabStats.SetVisible(visible);
            if (visible) _modals.Open("tab"); else _modals.Close("tab");
        }

        // ----------------------------------------------------------- offers

        /// <summary>
        /// Shows the three offer cards. Mouse picks are ignored for
        /// <see cref="OfferModalView.InputGrace"/> seconds so a held key cannot
        /// immediately choose a card.
        /// </summary>
        public void ShowOffers(IReadOnlyList<Offer> offers, bool canReroll, bool canBanish)
        {
            _offers.Show(offers, canReroll, canBanish);
            _modals.Open("offers");
        }

        public void HideOffers()
        {
            _offers.Hide();
            _modals.Close("offers");
        }

        // ------------------------------------------------------- end states

        public void ShowGameOver(int kills, int best, int wave, float elapsed, int silverEarned,
            List<QuestDefinition> quests, MetaProgression meta)
        {
            _pauseGameOver.ShowGameOver(kills, best, wave, elapsed, silverEarned, quests, meta);
            _modals.Close("pause");
            _modals.Open("gameover");
        }

        public void ShowPause()
        {
            _pauseGameOver.ShowPause();
            _modals.Open("pause");
        }

        public void HidePause()
        {
            _pauseGameOver.HidePause();
            _modals.Close("pause");
        }

        // ------------------------------------------------------------- loop

        AnnouncerView _announcer;
        CraftingShopView _forge;

        public void ShowForge(bool visible)
        {
            _forge?.SetVisible(visible);
            if (visible) _modals.Open("forge"); else _modals.Close("forge");
        }

        public void RefreshForge(int gold, System.Collections.Generic.IReadOnlyCollection<string> ownedItemIds, int selected)
        {
            _forge?.Refresh(gold, ownedItemIds, selected);
        }

        public void Announce(string title, string subtitle, Color color)
        {
            // Scrub stale MOBA vocabulary at the facade so no LoL label can reach the screen,
            // while AnnouncerView itself stays a faithful display (its tests feed raw strings).
            _announcer?.Announce(UiFactory.Sanitize(title), UiFactory.Sanitize(subtitle), color);
        }

        /// <summary>
        /// Kept for API compatibility. The ability bar is no longer part of the HUD,
        /// so the snapshot is ignored; the class itself stays in the project.
        /// </summary>
        public void SetAbilityBar(AbilityBarData data)
        {
            _ = data;
        }

        void Update()
        {
            // Views are plain C# objects built lazily by Build(); guard so a Hud added to a
            // GameObject but not yet built (tests, scene bootstrap order) never throws.
            _announcer?.Tick();
            _mainMenu?.Tick();
            _characters?.Tick();
            _gameHud?.Tick();
            _offers?.Tick();
            _pauseGameOver?.Tick();
        }
    }
}
