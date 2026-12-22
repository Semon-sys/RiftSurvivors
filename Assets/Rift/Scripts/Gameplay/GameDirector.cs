using System.Collections.Generic;
using RiftSurvivors.Audio;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay.Weapons;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Owns the run: state machine, spawning, weapons, items, offers, loot,
    /// elites, bosses, silver, quests and meta progression.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        public enum State
        {
            Menu,
            Playing,
            LevelUp,
            GameOver,
            Victory,
            Paused
        }

        public static GameDirector I { get; private set; }

        public State Current { get; private set; }
        public bool IsVictory => Current == State.Victory;
        public bool IsSimulating => Current == State.Playing;
        public float ArenaRadius { get; private set; } = 28f;
        public Camera Camera { get; private set; }
        public PlayerController Player { get; private set; }

        Hud _hud;
        AudioDirector _audio;
        CameraRig _cameraRig;
        TerrainBuilder _terrain;
        DamageNumbers _damageNumbers;
        readonly System.Collections.Generic.List<Shrine> _shrines = new System.Collections.Generic.List<Shrine>();
        Transform _enemiesRoot;
        Transform _projectilesRoot;

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly List<Projectile> _projectiles = new List<Projectile>();
        readonly List<Orb> _orbs = new List<Orb>();
        readonly Stack<GameObject> _pool = new Stack<GameObject>();

        // Enemy pooling + broad phase: the grid is rebuilt at most once per frame and every
        // nearest/radius scan below is O(1) cells instead of O(enemies).
        readonly Dictionary<EnemyKind, ObjectPool<Enemy>> _enemyPools = new Dictionary<EnemyKind, ObjectPool<Enemy>>();
        SpatialHashGrid _enemyGrid;
        readonly List<Enemy> _gridEnemies = new List<Enemy>(512);
        readonly List<int> _enemyQuery = new List<int>(256);
        readonly List<int> _enemyRadiusQuery = new List<int>(256);
        readonly List<Enemy> _weaponSnapshot = new List<Enemy>(512);
        readonly List<Vector3> _weaponPositions = new List<Vector3>(512);
        bool _enemyGridDirty = true;

        WaveDirector _wave;
        XpSystem _xp;
        UpgradePool _upgradePool;
        RunState _runState;
        MetaProgression _meta;
        List<Offer> _currentOffers;
        readonly List<string> _banished = new List<string>();
        readonly Dictionary<string, int> _statPicks = new Dictionary<string, int>();
        // Charge-shrine stat picks are replayed as a layer by RebuildRunStats instead of being
        // baked into the player's source stats, so a later pipeline recompute can never lose them.
        readonly List<string> _shrineStatPicks = new List<string>();
        bool _grantingShrineReward;
        int _rerolls;
        int _banishes;
        int _characterIndex;

        Material _playerBulletMat;
        Material _enemyBulletMat;
        Material _critBulletMat;
        Material _orbMat;
        Material _silverMat;
        Material _heartMat;
        Material _chestMat;

        int _kills;
        int _killStreak;
        float _streakTimer;
        float _leashTimer;
        bool _forgeOpen;
        int _forgeIndex;
        int _forgeCrafts;
        int _best;
        int _killsSinceChest;
        int _chestsOpened;
        float _elapsed;
        int _lastSilverEarned;
        List<QuestDefinition> _lastQuests = new List<QuestDefinition>();

        UiScreen _menuScreen = UiScreen.Main;
        int _mainIndex;
        int _weaponIndex;
        int _tomeIndex;
        int _settingsIndex;
        string _startingWeaponId = "bolter";

        /// <summary>Unmutated default sheet: stat layers are measured against it (1.0x = neutral).</summary>
        static readonly PlayerStats BaseSheet = new PlayerStats();

        // ---- run integration state (slots, stage clock, world interactables, powerups)
        int _tier = 1;
        int _biomeIndex;
        int _runSeed;
        int _stageSeed;
        int _gold;
        int _unlockIndex;
        float _difficulty;
        StageTimeline _timeline;
        WeaponRunner _weaponRunner;
        Transform _worldRoot;
        ThirdPersonCamera _thirdPerson;
        bool _worldEventsSubscribed;
        bool _tabOpen;
        bool _cursorLocked;
        bool _cursorInitialized;
        float _hudFeedTimer;
        float _baseMagnet = -1f;
        float _baseMoveSpeed = -1f;

        // Announcer one-shots: each cue fires once until the matching flag is re-armed.
        bool _golemWarningShown;
        bool _bossSlainAnnounced;
        bool _overtimeAnnounced;
        bool _stageClearedAnnounced;
        bool _sovereignAnnounced;
        bool _drakeObjectiveAnnounced;
        bool _drakeSlainAnnounced;

        System.Action<int> _forgeRecipeHandler;

        QuestTracker _questTracker;
        readonly HashSet<Enemy> _stageBosses = new HashSet<Enemy>();
        int _lastBossCopies;
        bool _bossMusicPlaying;

        // Menu character turntable (shown in Menu states, hidden during a run).
        Transform _menuStageRoot;
        Transform _menuTurntable;
        GameObject _menuCharacter;
        int _menuCharacterIndex = -1;

        readonly Dictionary<PowerupType, float> _powerupTimers = new Dictionary<PowerupType, float>();
        readonly List<PowerupType> _powerupKeys = new List<PowerupType>();
        readonly List<PowerupStatus> _powerupStatuses = new List<PowerupStatus>();
        readonly List<MinimapBlip> _blips = new List<MinimapBlip>();
        readonly List<string> _buffParts = new List<string>();

        GreedShrine[] _mapGreedShrines = System.Array.Empty<GreedShrine>();
        ChargeShrine[] _mapChargeShrines = System.Array.Empty<ChargeShrine>();
        Chest[] _mapChests = System.Array.Empty<Chest>();
        BossPortal _mapPortal;

        static readonly Dictionary<PowerupType, float> PowerupDurations = new Dictionary<PowerupType, float>
        {
            { PowerupType.Magnet, 12f },
            { PowerupType.SpeedBoost, 10f },
            { PowerupType.Rage, 8f },
            { PowerupType.GoldRush, 12f },
            { PowerupType.Shield, 8f },
            { PowerupType.Stopwatch, 6f },
            { PowerupType.Nuke, 0.5f }
        };

        /// <summary>Biome selector order; index matches <see cref="UI.CharacterSelectView.BiomeNames"/>.</summary>
        static readonly BiomeId[] BiomeOrder =
        {
            BiomeId.Forest, BiomeId.Desert, BiomeId.CrystalCanyon, BiomeId.AshenWastes
        };

        enum PickupType
        {
            Xp,
            Silver,
            Heart,
            Chest
        }

        struct Projectile
        {
            public GameObject Go;
            public Vector3 Vel;
            public float Damage;
            public float Radius;
            public float Life;
            public int Pierce;
            public int Hits;
            public bool Enemy;
            public bool Homing;
            public bool Crit;
        }

        struct Orb
        {
            public GameObject Go;
            public float Bob;
            public PickupType Type;
        }

        // -------------------------------------------------------------- setup

        public void Initialize(Camera cam, Hud hud, AudioDirector audio, CameraRig cameraRig, TerrainBuilder terrain, PixelStage pixelStage)
        {
            I = this;
            Camera = cam;
            _hud = hud;
            _hud.MainOptionClicked += OnMainOptionClicked;
            // Additive UI wiring: the big PLAY button on the character screen starts the run.
            _hud.PlayRequested += StartRun;
            _hud.TomeRowClicked += OnTomeRowClicked;
            _hud.SettingsRowClicked += OnSettingsRowClicked;
            _hud.OfferClicked += OnOfferClicked;
            _hud.UnlockRowClicked += OnUnlockRowClicked;
            _hud.CharacterRowClicked += OnCharacterRowClicked;
            _hud.SettingsToggleClicked += OnSettingsToggleClicked;
            _hud.BiomeSelected += OnBiomeSelected;
            _hud.TierSelected += OnTierSelected;
            _hud.RefreshRequested += OnRefreshRequested;
            _hud.BanishRequested += OnBanishRequested;
            _hud.SkipRequested += OnSkipRequested;
            _audio = audio;
            _cameraRig = cameraRig;
            _terrain = terrain;
            _pixelStage = pixelStage;
            _thirdPerson = cam.GetComponent<ThirdPersonCamera>();

            _enemiesRoot = new GameObject("Enemies").transform;
            _projectilesRoot = new GameObject("Projectiles").transform;
            _upgradePool = UpgradePool.CreateDefault();
            _wave = new WaveDirector();
            _xp = new XpSystem();
            _meta = MetaProgression.Load();

            _playerBulletMat = PrimitiveFactory.Material(Palette.Cyan, 2.2f);
            _enemyBulletMat = PrimitiveFactory.Material(Palette.Magenta, 2.2f);
            _critBulletMat = PrimitiveFactory.Material(Palette.Amber, 2.6f);
            _orbMat = PrimitiveFactory.Material(Palette.Lime, 2.2f);
            _silverMat = PrimitiveFactory.Material(new Color(0.8f, 0.9f, 1f), 2.4f);
            _heartMat = PrimitiveFactory.Material(Palette.Red, 2.2f);
            _chestMat = PrimitiveFactory.Material(Palette.Amber, 2.4f);

            _best = PlayerPrefs.GetInt("RiftSurvivors.BestKills", 0);
            _damageNumbers = DamageNumbers.Create(transform);
            SpawnProps();
            GameSettings.Load();
            GameSettings.Apply(_audio, _pixelStage);
            SyncSettingsToUi();
            EnterMenu();
        }

        void SpawnProps()
        {
            var propsRoot = new GameObject("Props").transform;
            for (int i = 0; i < 5; i++)
            {
                float angle = (i * 72f + 20f) * Mathf.Deg2Rad;
                float radius = 13f + (i % 3) * 4f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                JumpPad.Create(RiftSurvivors.Visuals.TerrainField.Snap(pos), propsRoot);
            }
            for (int i = 0; i < 3; i++)
            {
                float angle = (i * 120f + 60f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 19f, 0f, Mathf.Sin(angle) * 19f);
                _shrines.Add(Shrine.Create(RiftSurvivors.Visuals.TerrainField.Snap(pos), propsRoot));
            }
        }

        void EnterMenu()
        {
            ClearWorld();
            Current = State.Menu;
            Time.timeScale = 1f;
            // Menu camera: CameraRig frames the turntable stage; the gameplay camera is parked.
            if (_thirdPerson != null)
            {
                _thirdPerson.Target = null;
                _thirdPerson.enabled = false;
            }
            ShowMenuStage();
            if (_cameraRig != null)
            {
                _cameraRig.Target = _menuStageRoot;
                _cameraRig.Distance = Mathf.Clamp(7.5f, _cameraRig.MinDistance, _cameraRig.MaxDistance);
                _cameraRig.Pitch = 28f;
                _cameraRig.enabled = true;
            }
            _audio.PlayMusic("bgm_menu");
            _menuScreen = UiScreen.Main;
            _hud.ShowMenu(_best, _meta.Data.Silver, CharacterDatabase.All[_characterIndex].Name);
            _hud.SetMainSelection(_mainIndex);
        }

        void StartRun()
        {
            ClearWorld();
            SubscribeForgeRecipes();
            _wave.Reset();
            _xp.Reset();
            _kills = 0;
            _elapsed = 0f;
            _killsSinceChest = 0;
            _chestsOpened = 0;
            _banished.Clear();
            _statPicks.Clear();
            _rerolls = 1 + _meta.Data.ExtraRefreshes;
            _banishes = 1 + _meta.Data.ExtraBanishes;
            _gold = 0;
            _difficulty = 0f;
            _tabOpen = false;
            _hudFeedTimer = 0f;
            _powerupTimers.Clear();
            _forgeCrafts = 0;
            ResetAnnouncerFlags();
            _baseMagnet = -1f;
            _baseMoveSpeed = -1f;
            _runSeed = Random.Range(100000, 999999);
            _stageSeed = _runSeed;
            _runState = new RunState(_runSeed);
            _tier = Mathf.Clamp(_tier, 1, 3);
            _timeline = new StageTimeline(_tier);
            _questTracker = QuestTracker.Load(_meta);
            BossCurseAltar.ResetPendingCopies();
            _lastBossCopies = 0;
            _bossMusicPlaying = false;
            _stageBosses.Clear();
            GreedShrine.StageScale = 0;
            if (_terrain != null)
                _terrain.SetBiome(BiomeOrder[Mathf.Clamp(_biomeIndex, 0, BiomeOrder.Length - 1)]);
            ApplyTerrainSeed(_stageSeed);
            foreach (Shrine shrine in _shrines) shrine.ResetShrine();

            Player = PlayerController.Create(this, new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f) + 1.2f, 0f));
            if (_cameraRig != null)
            {
                _cameraRig.Target = null;
                _cameraRig.enabled = false;
            }
            if (_thirdPerson != null)
            {
                _thirdPerson.enabled = true;
                _thirdPerson.Target = Player;
            }
            HideMenuStage();
            Player.HpChanged += OnHpChanged;
            Player.Died += OnPlayerDied;
            Player.EquipCharacter(CharacterDatabase.All[_characterIndex],
                _meta.Data.TomeMight, _meta.Data.TomeVitality, _meta.Data.TomeHaste);

            _weaponRunner = Player.gameObject.AddComponent<WeaponRunner>();
            _weaponRunner.MaxWeaponSlots = 2 + _meta.Data.WeaponSlotsLevel;
            _weaponRunner.MaxTomeSlots = 2 + _meta.Data.TomeSlotsLevel;

            // The character's signature weapon leads (the warrior starts with the
            // sword); the menu pick is the fallback for everyone else.
            CharacterDefinition startingCharacter = Player.Character;
            string startingId = startingCharacter != null && !string.IsNullOrEmpty(startingCharacter.StartingWeaponId)
                ? startingCharacter.StartingWeaponId
                : _startingWeaponId;
            WeaponDefinition startingWeapon = WeaponDatabase.Get(startingId) ?? WeaponDatabase.All[_runState.NextInt(WeaponDatabase.All.Count)];
            Player.AddWeapon(startingWeapon);
            _weaponRunner.AddWeapon(startingWeapon);

            SpawnRunWorld();
            ApplyCameraSettings();

            Current = State.Playing;
            Time.timeScale = 1f;
            _hud.ShowHud();
            _hud.SetKills(0);
            _hud.SetBest(_best);
            _hud.SetHp(Player.Hp, Player.MaxHp);
            _hud.SetLevel(1, 0f);
            _hud.SetWave(1, 0f);
            _hud.SetWeapons(Player.Weapons);
            _hud.SetStageTimer(StageTimeline.StageSeconds, false);
            _hud.SetStageInfo(StageInfoText(), _tier);
            _hud.SetCurrency(_gold, SilverTotal);
            _hud.SetChestCost(ChestCost(_chestsOpened));
            _hud.SetPowerups(_powerupStatuses);
            RefreshLoadout();
            PlayBiomeMusic();
            _audio.SetMusicPitch(1f);
            Juice.Reset();
        }

        // --------------------------------------------------------------- loop

        void Update()
        {
            UpdateTabOverlay();
            switch (Current)
            {
                case State.Menu:
                    HandleMenuInput();
                    TickMenuStage();
                    break;
                case State.Playing:
                    TickPlaying(Time.deltaTime);
                    break;
                case State.LevelUp:
                    HandleOfferInput();
                    break;
                case State.Paused:
                    if (Pressed(k => k.escapeKey.wasPressedThisFrame)) Resume();
                    else if (Pressed(k => k.qKey.wasPressedThisFrame))
                    {
                        _hud.HidePause();
                        EnterMenu();
                    }
                    break;
                case State.GameOver:
                case State.Victory:
                    HandleGameOverInput();
                    break;
            }
            UpdateCursorLock();
        }

        static bool Pressed(System.Func<Keyboard, bool> check)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && check(kb);
        }

        void HandleMenuInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
            bool down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            bool left = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
            bool right = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            bool esc = kb.escapeKey.wasPressedThisFrame;

            switch (_menuScreen)
            {
                case UiScreen.Characters: HandleCharacterScreen(up, down, left, right, enter, esc); break;
                case UiScreen.Tomes: HandleTomeScreen(up, down, enter, esc); break;
                case UiScreen.Unlocks: HandleUnlocksScreen(up, down, enter, esc); break;
                case UiScreen.Quests: if (esc) ShowMenuScreen(UiScreen.Main); break;
                case UiScreen.Settings: HandleSettingsScreen(up, down, left, right, enter, esc); break;
                default: HandleMainScreen(up, down, enter); break;
            }
        }

        void HandleMainScreen(bool up, bool down, bool enter)
        {
            const int count = 6;
            if (up || down)
            {
                _mainIndex = (_mainIndex + (down ? 1 : count - 1)) % count;
                _hud.SetMainSelection(_mainIndex);
                PlayAudio("pickup", 0.15f);
            }
            if (!enter) return;
            PlayAudio("levelup", 0.2f);
            switch (_mainIndex)
            {
                case 0: StartRun(); break;
                case 1: ShowMenuScreen(UiScreen.Characters); break;
                case 2: ShowMenuScreen(UiScreen.Unlocks); break;
                case 3: ShowMenuScreen(UiScreen.Quests); break;
                case 4: ShowMenuScreen(UiScreen.Settings); break;
                default: Application.Quit(); break;
            }
        }

        void HandleCharacterScreen(bool up, bool down, bool left, bool right, bool enter, bool esc)
        {
            int charCount = CharacterDatabase.All.Count;
            int weaponCount = WeaponDatabase.All.Count;
            if (up) _characterIndex = (_characterIndex + charCount - 1) % charCount;
            if (down) _characterIndex = (_characterIndex + 1) % charCount;
            if (left) _weaponIndex = (_weaponIndex + weaponCount - 1) % weaponCount;
            if (right) _weaponIndex = (_weaponIndex + 1) % weaponCount;
            if (up || down || left || right)
            {
                _startingWeaponId = WeaponDatabase.All[_weaponIndex].Id;
                _hud.RefreshCharacters(_characterIndex, _weaponIndex, WeaponDatabase.All);
                PlayAudio("pickup", 0.15f);
            }
            if (enter || esc) ShowMenuScreen(UiScreen.Main);
        }

        void HandleTomeScreen(bool up, bool down, bool enter, bool esc)
        {
            if (up) _tomeIndex = (_tomeIndex + 2) % 3;
            if (down) _tomeIndex = (_tomeIndex + 1) % 3;
            if (up || down) _hud.RefreshTomes(_meta, _tomeIndex);
            if (enter && _meta.BuyTome(_tomeIndex))
            {
                _meta.Save();
                PlayAudio("levelup", 0.5f);
                _hud.RefreshTomes(_meta, _tomeIndex);
            }
            if (Pressed(k => k.tKey.wasPressedThisFrame))
            {
                ShowMenuScreen(UiScreen.Unlocks);
                return;
            }
            if (esc) ShowMenuScreen(UiScreen.Main);
        }

        void HandleSettingsScreen(bool up, bool down, bool left, bool right, bool enter, bool esc)
        {
            int baseCount = GameSettings.Labels.Length;
            int count = baseCount + SettingsView.ExtraLabels.Length;
            if (up) _settingsIndex = (_settingsIndex + count - 1) % count;
            if (down) _settingsIndex = (_settingsIndex + 1) % count;

            bool changed = false;
            if (_settingsIndex < baseCount)
            {
                if (left) changed = GameSettings.Adjust(_settingsIndex, -1);
                if (right) changed = GameSettings.Adjust(_settingsIndex, 1);
                if (enter && _settingsIndex == 4) changed = GameSettings.Adjust(4, 1);
                if (changed)
                {
                    GameSettings.Save();
                    GameSettings.Apply(_audio, _pixelStage);
                }
            }
            else
            {
                int extra = _settingsIndex - baseCount;
                if (left) changed = UiSettings.Adjust(extra, -1);
                if (right || enter) changed = UiSettings.Adjust(extra, 1);
                if (changed)
                {
                    PersistExtraSetting(extra);
                    GameSettings.Save();
                    ApplyCameraSettings();
                }
            }

            if (up || down || changed) _hud.RefreshSettings(_settingsIndex);
            if (changed) PlayAudio("pickup", 0.2f);
            if (esc) ShowMenuScreen(UiScreen.Main);
        }

        void ShowMenuScreen(UiScreen screen)
        {
            _menuScreen = screen;
            _hud.ShowScreen(screen);
            switch (screen)
            {
                case UiScreen.Main:
                    _hud.ShowMenu(_best, _meta.Data.Silver, CharacterDatabase.All[_characterIndex].Name);
                    _hud.SetMainSelection(_mainIndex);
                    break;
                case UiScreen.Characters:
                    _hud.RefreshCharacters(_characterIndex, _weaponIndex, WeaponDatabase.All);
                    break;
                case UiScreen.Tomes:
                    _hud.RefreshTomes(_meta, _tomeIndex);
                    break;
                case UiScreen.Unlocks:
                    _hud.RefreshUnlocks(_meta, _unlockIndex);
                    break;
                case UiScreen.Quests:
                    _hud.RefreshQuests(_meta);
                    break;
                case UiScreen.Settings:
                    _hud.RefreshSettings(_settingsIndex);
                    break;
            }
        }

        void OnMainOptionClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Main) return;
            _mainIndex = index;
            _hud.SetMainSelection(index);
            HandleMainScreen(false, false, true);
        }

        void OnTomeRowClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Tomes) return;
            _tomeIndex = index;
            if (_meta.BuyTome(index)) { _meta.Save(); PlayAudio("levelup", 0.5f); }
            _hud.RefreshTomes(_meta, index);
        }

        void OnSettingsRowClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Settings) return;
            _settingsIndex = index;
            GameSettings.Adjust(index, 1);
            GameSettings.Save();
            GameSettings.Apply(_audio, _pixelStage);
            _hud.RefreshSettings(index);
            PlayAudio("pickup", 0.2f);
        }

        void OnSettingsToggleClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Settings) return;
            int extra = index - GameSettings.Labels.Length;
            if (extra < 0) return;
            _settingsIndex = index;
            PersistExtraSetting(extra);
            GameSettings.Save();
            ApplyCameraSettings();
            _hud.RefreshSettings(index);
            PlayAudio("pickup", 0.2f);
        }

        void OnUnlockRowClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Unlocks) return;
            _unlockIndex = index;
            BuyUnlock(index);
        }

        void OnCharacterRowClicked(int index)
        {
            if (Current != State.Menu || _menuScreen != UiScreen.Characters) return;
            _characterIndex = Mathf.Clamp(index, 0, CharacterDatabase.All.Count - 1);
            _hud.RefreshCharacters(_characterIndex, _weaponIndex, WeaponDatabase.All);
            PlayAudio("pickup", 0.2f);
        }

        void HandleUnlocksScreen(bool up, bool down, bool enter, bool esc)
        {
            List<UnlockEntry> catalog = UnlocksShopView.Catalog(_meta);
            int count = Mathf.Max(1, catalog.Count);
            if (up) _unlockIndex = (_unlockIndex + count - 1) % count;
            if (down) _unlockIndex = (_unlockIndex + 1) % count;
            if (up || down) _hud.RefreshUnlocks(_meta, _unlockIndex);
            if (enter) BuyUnlock(_unlockIndex);
            if (Pressed(k => k.tKey.wasPressedThisFrame))
            {
                ShowMenuScreen(UiScreen.Tomes);
                return;
            }
            if (esc) ShowMenuScreen(UiScreen.Main);
        }

        void BuyUnlock(int index)
        {
            List<UnlockEntry> catalog = UnlocksShopView.Catalog(_meta);
            if (index < 0 || index >= catalog.Count) return;
            UnlockEntry entry = catalog[index];

            if (entry.IsCharacter)
            {
                if (!_meta.SpendSilver(entry.Cost)) { PlayAudio("hurt", 0.3f); return; }
                if (_meta.Data.UnlockedCharacters == null) _meta.Data.UnlockedCharacters = new List<string>();
                if (!_meta.Data.UnlockedCharacters.Contains(entry.Id)) _meta.Data.UnlockedCharacters.Add(entry.Id);
            }
            else if (!_meta.BuyShopUpgrade(entry.Id, entry.Cost))
            {
                PlayAudio("hurt", 0.3f);
                return;
            }

            _meta.Save();
            PlayAudio("levelup", 0.6f);
            _hud.RefreshUnlocks(_meta, index);
        }

        void OnOfferClicked(int index)
        {
            if (Current == State.LevelUp) ChooseOffer(index);
        }

        // ------------------------------------------------- menu selectors / offer row

        void OnBiomeSelected(int index) => _biomeIndex = Mathf.Clamp(index, 0, BiomeOrder.Length - 1);

        void OnTierSelected(int index) => _tier = Mathf.Clamp(index + 1, 1, 3);

        void OnRefreshRequested()
        {
            if (Current == State.LevelUp && _rerolls > 0) RerollOffers();
        }

        void OnBanishRequested()
        {
            if (Current == State.LevelUp && _banishes > 0) BanishFirstOffer();
        }

        void OnSkipRequested()
        {
            if (Current != State.LevelUp) return;
            List<Offer> skipped = OfferSystem.Skip(1);
            for (int i = 0; i < skipped.Count; i++) ApplyOffer(skipped[i]);
            CompleteOfferSelection();
        }

        void TickPlaying(float dt)
        {
            // The forge owns Escape while it is open (TickForge closes it); pausing first
            // would leave the overlay up behind the pause screen.
            if (_forgeOpen)
            {
                TickForge();
                return;
            }
            if (Pressed(k => k.escapeKey.wasPressedThisFrame))
            {
                Pause();
                return;
            }
            if (Pressed(k => k.bKey.wasPressedThisFrame))
            {
                OpenForge();
                return;
            }

            if (Juice.HitStop > 0f)
            {
                Juice.HitStop -= Time.unscaledDeltaTime;
                Time.timeScale = 0.08f;
                if (Juice.HitStop <= 0f) Time.timeScale = 1f;
            }
            else
            {
                Time.timeScale = 1f;
            }

            _elapsed += dt;
            if (_streakTimer > 0f)
            {
                _streakTimer -= dt;
                if (_streakTimer <= 0f) _killStreak = 0;
            }
            if (_runState != null) _runState.AddTime(dt);
            TickStage();
            TickPowerups(dt);
            if (_timeline != null && _timeline.IsOvertime) _questTracker?.OnOvertimeSeconds(dt);

            if (!IsPowerupActive(PowerupType.Stopwatch))
            {
                _wave.Tick(dt, _runState?.Rng, SpawnEnemy);
                if (_wave.ConsumeWarden()) SpawnEnemy(EnemyKind.Warden);
                if (_wave.ConsumeBoss()) SpawnEnemy(EnemyKind.Golem);
            }
            TickEnemyLeash(dt);

            _hud.SetWave(_wave.Wave, _elapsed);
            _hud.SetKills(_kills);

            TickWeapons(dt);
            TickContact();
            TickProjectiles(dt);
            TickOrbs(dt);
            FeedHud(dt);

            if (_xp.PendingLevelUps > 0 && Current == State.Playing) BeginLevelUp();
        }

        // ------------------------------------------------------------ weapons

        void TickWeapons(float dt)
        {
            if (Player == null) return;
            float rate = IsPowerupActive(PowerupType.Rage) ? 1.65f : 1f;
            // Haste from the stat layer (Tome of Haste, items) speeds every weapon up,
            // measured against the base sheet so 1.0x is neutral.
            if (Player.Stats != null) rate *= Mathf.Max(0.2f, Player.Stats.FireRate / BaseSheet.FireRate);
            for (int i = 0; i < Player.Weapons.Count; i++)
            {
                WeaponInstance weapon = Player.Weapons[i];
                weapon.Timer -= dt;
                if (weapon.Timer > 0f) continue;
                weapon.Timer = weapon.Cooldown / rate;

                if (_weaponRunner != null && _weaponRunner.TryFire(weapon, BuildWeaponContext(weapon)))
                {
                    // The handler registry is the live fire path, so the warrior's swing
                    // animation is driven from here for melee weapons.
                    if (weapon.Def.Behavior == WeaponBehavior.Cleave) Player.PlayAttack();
                    continue;
                }

                switch (weapon.Def.Archetype)
                {
                    case WeaponArchetype.Bolt: FireBolt(weapon); break;
                    case WeaponArchetype.Cleave: FireCleave(weapon); break;
                    case WeaponArchetype.Nova: FireNova(weapon); break;
                    case WeaponArchetype.Orbit: FireOrbit(weapon); break;
                    case WeaponArchetype.Burst: FireBurst(weapon); break;
                    case WeaponArchetype.Aura: FireAura(weapon); break;
                }
            }
        }

        WeaponFireContext BuildWeaponContext(WeaponInstance weapon)
        {
            Vector3 origin = Player.transform.position + Vector3.up * 0.9f;
            Enemy nearest = FindNearestEnemy(Player.transform.position, 40f);

            // Reused buffers: a snapshot keeps index-based DamageEnemy callbacks stable while
            // enemies die mid-volley, without allocating two lists per weapon shot.
            _weaponSnapshot.Clear();
            _weaponSnapshot.AddRange(_enemies);
            _weaponPositions.Clear();
            for (int i = 0; i < _weaponSnapshot.Count; i++)
                _weaponPositions.Add(_weaponSnapshot[i] != null ? _weaponSnapshot[i].transform.position + Vector3.up * _weaponSnapshot[i].Radius : origin);

            return new WeaponFireContext
            {
                Origin = origin,
                AimDirection = Player.Model.forward,
                NearestEnemyPosition = nearest != null ? nearest.transform.position : origin + Player.Model.forward * 5f,
                HasTarget = nearest != null,
                EnemyPositions = _weaponPositions,
                // The stat layer (Tome of Might, items, character) layers on the
                // weapon's own level damage; the base sheet is the 1.0x reference.
                Damage = weapon.Damage * (Player.Stats != null ? Player.Stats.Damage / BaseSheet.Damage : 1f),
                Cooldown = weapon.Cooldown,
                ProjectileCount = Player.Stats.Projectiles,
                Area = 2.8f + weapon.Level * 0.12f,
                Size = Player.Stats.ProjectileSize,
                CritChance = Player.Stats.CritChance,
                Pierce = Player.Stats.Pierce + weapon.Def.PierceCount,
                Bounce = weapon.Def.BounceCount,
                ChainCount = weapon.Def.ChainCount,
                PullStrength = weapon.Def.PullStrength,
                Color = weapon.Def.Color,
                Level = weapon.Level,
                WeaponId = weapon.Def.Id,
                Behavior = weapon.Def.Behavior,
                Time = Time.time,
                SpawnProjectile = (pos, dir, options) => SpawnHandlerProjectile(pos, dir, options),
                DamageArea = (pos, radius, damage) => DamageEnemiesInRadius(pos, radius, damage),
                DamageEnemy = (index, damage, dir) =>
                {
                    if (index < 0 || index >= _weaponSnapshot.Count) return;
                    Enemy target = _weaponSnapshot[index];
                    if (target == null || target.IsDead) return;
                    DamageEnemy(target, damage, dir, false);
                },
                SpawnVisual = (kind, pos, dir, scale) => SpawnWeaponVisual(kind, pos, dir, scale, weapon.Def.Color),
                PullEnemies = (pos, radius, strength) => PullEnemiesToward(pos, radius, strength)
            };
        }

        void SpawnHandlerProjectile(Vector3 pos, Vector3 dir, ProjectileOptions options)
        {
            bool crit = Random.value < options.CritChance;
            float speed = Mathf.Max(1f, options.Speed);
            float damage = options.Damage * (crit ? 3f : 1f);
            SpawnProjectile(pos, dir.normalized * speed, damage, options.Pierce, options.Homing, crit,
                Mathf.Max(0.25f, options.Size), options.Color);
        }

        void DamageEnemiesInRadius(Vector3 pos, float radius, float damage)
        {
            int count = QueryEnemyRadius(pos, radius + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy enemy = RadiusEnemy(i);
                if (enemy == null) continue;
                Vector3 to = enemy.transform.position - pos;
                to.y = 0f;
                float reach = radius + enemy.Radius;
                if (to.sqrMagnitude > reach * reach) continue;
                DamageEnemy(enemy, damage, to.normalized, false);
            }
        }

        void PullEnemiesToward(Vector3 pos, float radius, float strength)
        {
            int count = QueryEnemyRadius(pos, radius + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy enemy = RadiusEnemy(i);
                if (enemy == null) continue;
                Vector3 to = pos - enemy.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > radius * radius) continue;
                Rigidbody body = enemy.Body;
                if (body != null && !body.isKinematic) body.AddForce(to.normalized * strength, ForceMode.VelocityChange);
            }
        }

        void SpawnWeaponVisual(WeaponVisualKind kind, Vector3 pos, Vector3 dir, float scale, Color color)
        {
            float size = Mathf.Max(0.5f, scale);
            switch (kind)
            {
                case WeaponVisualKind.Slash:
                    CombatFx.SpawnArc(pos, dir.sqrMagnitude > 0.01f ? dir : Vector3.forward, 2.5f * size, color);
                    break;
                case WeaponVisualKind.Nova:
                case WeaponVisualKind.FrostRing:
                case WeaponVisualKind.ShieldBurst:
                    CombatFx.SpawnNova(pos, 2.5f * size, color);
                    break;
                default:
                    CombatFx.SpawnImpact(pos, color, size);
                    break;
            }
        }

        void FireBolt(WeaponInstance weapon)
        {
            Enemy target = FindNearestEnemy(Player.transform.position, 40f);
            if (target == null) return;
            Vector3 origin = Player.transform.position + Vector3.up * 0.9f;
            Vector3 aim = (target.transform.position + Vector3.up * target.Radius - origin).normalized;
            int count = Player.Stats.Projectiles;
            const float spread = 9f;
            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * 0.5f) * spread;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * aim;
                bool crit = Random.value < Player.Stats.CritChance;
                SpawnProjectile(origin, dir * Player.Stats.ProjectileSpeed,
                    weapon.Damage * (crit ? 3f : 1f), Player.Stats.Pierce, Player.Stats.Homing,
                    crit, Player.Stats.ProjectileSize, weapon.Def.Color);
            }
            Player.PlayAttack();
            PlayAudio("shoot", 0.25f);
        }

        void FireCleave(WeaponInstance weapon)
        {
            Vector3 origin = Player.transform.position;
            Vector3 forward = Player.Model.forward;
            float radius = 2.8f + weapon.Level * 0.12f;
            int count = QueryEnemyRadius(origin, radius + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy enemy = RadiusEnemy(i);
                if (enemy == null) continue;
                Vector3 to = enemy.transform.position - origin;
                to.y = 0f;
                if (to.magnitude > radius + enemy.Radius) continue;
                if (Vector3.Dot(forward, to.normalized) < 0.2f) continue;
                DamageEnemy(enemy, weapon.Damage, to.normalized, false);
            }
            CombatFx.SpawnArc(origin + Vector3.up * 0.6f, forward, radius, weapon.Def.Color);
            Player.PlayAttack();
            PlayAudio("hit", 0.3f);
            Juice.AddShake(0.03f);
        }

        void FireNova(WeaponInstance weapon)
        {
            Vector3 origin = Player.transform.position;
            float radius = 3.6f + weapon.Level * 0.15f;
            int count = QueryEnemyRadius(origin, radius + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy enemy = RadiusEnemy(i);
                if (enemy == null) continue;
                Vector3 to = enemy.transform.position - origin;
                to.y = 0f;
                if (to.sqrMagnitude > (radius + enemy.Radius) * (radius + enemy.Radius)) continue;
                DamageEnemy(enemy, weapon.Damage, to.normalized, false);
            }
            CombatFx.SpawnNova(origin, radius, weapon.Def.Color);
            PlayAudio("explode", 0.35f);
            Juice.AddShake(0.08f);
        }

        void FireOrbit(WeaponInstance weapon)        {
            int blades = 2 + weapon.Level / 3;
            if (weapon.OrbitRoot == null)
                weapon.OrbitRoot = CombatFx.CreateOrbitBlades(Player.transform, blades, weapon.Def.Color);

            const float orbitRadius = 2.1f;
            float baseAngle = Time.time * 160f;
            for (int b = 0; b < blades; b++)
            {
                float a = (baseAngle + b * 360f / blades) * Mathf.Deg2Rad;
                Vector3 bladePos = Player.transform.position + new Vector3(Mathf.Cos(a) * orbitRadius, 1f, Mathf.Sin(a) * orbitRadius);
                int count = QueryEnemyRadius(bladePos, 1.5f + MaxEnemyRadius);
                for (int i = 0; i < count; i++)
                {
                    Enemy enemy = RadiusEnemy(i);
                    if (enemy == null) continue;
                    Vector3 center = enemy.transform.position + Vector3.up * enemy.Radius;
                    float radius = enemy.Radius + 0.5f;
                    if ((center - bladePos).sqrMagnitude > radius * radius) continue;
                    DamageEnemy(enemy, weapon.Damage, (center - bladePos).normalized, false);
                }
            }
        }

        void FireBurst(WeaponInstance weapon)
        {
            Enemy target = FindNearestEnemy(Player.transform.position, 40f);
            if (target == null) return;
            Vector3 origin = Player.transform.position + Vector3.up * 0.9f;
            Vector3 aim = (target.transform.position + Vector3.up * target.Radius - origin).normalized;
            int count = 3 + weapon.Level / 3;
            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * 0.5f) * 12f;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * aim;
                bool crit = Random.value < Player.Stats.CritChance;
                SpawnProjectile(origin, dir * Player.Stats.ProjectileSpeed * 0.9f, weapon.Damage * 0.7f,
                    Player.Stats.Pierce, Player.Stats.Homing, crit, Player.Stats.ProjectileSize * 0.85f, weapon.Def.Color);
            }
            CombatFx.SpawnImpact(origin + aim, weapon.Def.Color, 1.2f);
            Player.PlayAttack();
            PlayAudio("shoot", 0.32f);
            Juice.AddShake(0.03f);
        }

        void FireAura(WeaponInstance weapon)
        {
            Vector3 origin = Player.transform.position;
            float radius = 2.2f + weapon.Level * 0.12f;
            int count = QueryEnemyRadius(origin, radius + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy enemy = RadiusEnemy(i);
                if (enemy == null) continue;
                Vector3 to = enemy.transform.position - origin;
                to.y = 0f;
                if (to.sqrMagnitude > (radius + enemy.Radius) * (radius + enemy.Radius)) continue;
                DamageEnemy(enemy, weapon.Damage * 0.6f, to.normalized, false);
            }
            CombatFx.SpawnNova(origin, radius, weapon.Def.Color);
        }

        /// <summary>Central damage entry: handles crits, lifesteal, chain-on-hit and hit feedback.</summary>
        void DamageEnemy(Enemy enemy, float damage, Vector3 direction, bool crit)
        {
            // Pooled bodies stay non-null after death, so guard the dead flag too.
            if (enemy == null || enemy.IsDead) return;
            Vector3 pos = enemy.transform.position;
            float radius = enemy.Radius;
            bool killed = enemy.TakeDamage(damage, direction, crit);
            if (GameSettings.DamageNumbers)
                CombatFeedback.ShowDamageNumber(_damageNumbers, pos + Vector3.up * (radius + 0.6f), Mathf.RoundToInt(damage), crit);
            if (crit) CombatFeedback.CritImpact(pos + Vector3.up * radius, direction, Palette.Amber);
            else CombatFx.SpawnImpact(pos + Vector3.up * radius, Color.white, 1f);

            if (Player != null)
            {
                if (Player.Stats.Lifesteal > 0f && Random.value < Player.Stats.Lifesteal) Player.Heal(1);
                if (Player.Stats.ChainOnHit > 0)
                {
                    Enemy chain = FindNearestEnemy(pos, 6f);
                    if (chain != null)
                    {
                        Vector3 chainPos = chain.transform.position;
                        chain.TakeDamage(damage * 0.6f, (chainPos - pos).normalized, false);
                        SpawnChainBolt(pos + Vector3.up, chainPos + Vector3.up, Palette.Violet);
                    }
                }
            }
            if (killed) Juice.AddHitStop(0.03f);
        }

        void SpawnChainBolt(Vector3 from, Vector3 to, Color color)
        {
            GameObject go = Rent();
            go.transform.position = (from + to) * 0.5f;
            go.transform.localScale = new Vector3(0.08f, 0.08f, (to - from).magnitude);
            go.transform.rotation = Quaternion.LookRotation(to - from);
            go.GetComponent<MeshRenderer>().sharedMaterial = _playerBulletMat;
            _projectiles.Add(new Projectile
            {
                Go = go,
                Vel = Vector3.zero,
                Radius = 0.1f,
                Life = 0.12f,
                Crit = false
            });
        }

        void SpawnProjectile(Vector3 pos, Vector3 vel, float damage, int pierce, bool homing, bool crit, float size, Color color)
        {
            GameObject go = Rent();
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.22f * size;
            go.GetComponent<MeshRenderer>().sharedMaterial = crit ? _critBulletMat : _playerBulletMat;
            _projectiles.Add(new Projectile
            {
                Go = go,
                Vel = vel,
                Damage = damage,
                Radius = 0.12f * size,
                Life = 2.5f,
                Pierce = pierce,
                Homing = homing,
                Crit = crit
            });
        }

        public void SpawnEnemyRing(Vector3 pos, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GameObject go = Rent();
                go.transform.position = pos + dir * 0.6f;
                go.transform.localScale = Vector3.one * 0.32f;
                go.GetComponent<MeshRenderer>().sharedMaterial = _enemyBulletMat;
                _projectiles.Add(new Projectile
                {
                    Go = go,
                    Vel = dir * 5f,
                    Damage = 1f,
                    Radius = 0.16f,
                    Life = 7f,
                    Enemy = true
                });
            }
        }

        void TickProjectiles(float dt)
        {
            Vector3 playerCenter = Player != null ? Player.transform.position + Vector3.up * 0.9f : Vector3.zero;

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                Projectile p = _projectiles[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    Despawn(i, p);
                    continue;
                }

                if (p.Homing && !p.Enemy)
                {
                    Enemy nearest = FindNearestEnemy(p.Go.transform.position, 10f);
                    if (nearest != null)
                    {
                        Vector3 desired = (nearest.transform.position + Vector3.up * nearest.Radius - p.Go.transform.position).normalized * p.Vel.magnitude;
                        p.Vel = Vector3.Lerp(p.Vel, desired, 6f * dt);
                    }
                }

                Vector3 pos = p.Go.transform.position + p.Vel * dt;
                p.Go.transform.position = pos;

                if (p.Enemy)
                {
                    if (Player != null && (playerCenter - pos).sqrMagnitude <= Mathf.Pow(0.6f + p.Radius, 2f))
                    {
                        Player.Damage(1, pos);
                        Despawn(i, p);
                        continue;
                    }
                }
                else
                {
                    bool consumed = false;
                    int count = QueryEnemyRadius(pos, p.Radius + MaxEnemyRadius);
                    for (int n = 0; n < count; n++)
                    {
                        Enemy enemy = RadiusEnemy(n);
                        if (enemy == null) continue;
                        Vector3 center = enemy.transform.position + Vector3.up * enemy.Radius;
                        float radius = enemy.Radius + p.Radius;
                        if ((center - pos).sqrMagnitude > radius * radius) continue;

                        DamageEnemy(enemy, p.Damage, p.Vel, p.Crit);
                        p.Hits++;
                        if (p.Hits > p.Pierce)
                        {
                            consumed = true;
                            break;
                        }
                    }
                    if (consumed)
                    {
                        Despawn(i, p);
                        continue;
                    }
                }

                float limit = ArenaRadius + 15f;
                if (pos.sqrMagnitude > limit * limit)
                {
                    Despawn(i, p);
                    continue;
                }

                _projectiles[i] = p;
            }
        }

        void Despawn(int index, Projectile p)
        {
            Return(p.Go);
            _projectiles.RemoveAt(index);
        }

        // --------------------------------------------------------- collision

        void TickContact()
        {
            PlayerController player = Player;
            if (player == null) return;
            Vector3 p = player.transform.position;
            int count = QueryEnemyRadius(p, 2f + MaxEnemyRadius);
            for (int i = 0; i < count; i++)
            {
                Enemy e = RadiusEnemy(i);
                if (e == null) continue;
                Vector3 to = e.transform.position - p;
                float vertical = Mathf.Abs(to.y);
                to.y = 0f;
                float radius = e.Radius + 0.5f;
                if (vertical < 2f && to.sqrMagnitude <= radius * radius) player.Damage(1, e.transform.position);
                if (player == null) return; // died from that hit
            }
        }

        public void OnPlayerDamaged(Vector3 pos)
        {
            Juice.AddShake(0.4f);
            Juice.AddHitStop(0.07f);
            PlayAudio("hurt", 0.8f);
        }

        public void ReflectDamage(Vector3 pos, float damage)
        {
            Enemy nearest = FindNearestEnemy(pos, 3.5f);
            if (nearest == null) return;
            Vector3 enemyPos = nearest.transform.position;
            nearest.TakeDamage(damage, (enemyPos - pos).normalized, false);
            CombatFx.SpawnImpact(enemyPos + Vector3.up, Palette.Lime);
        }

        void OnHpChanged(int hp, int max)
        {
            _hud.SetHp(hp, max);
        }

        void OnPlayerDied() => EndRun(false);

        /// <summary>Final stage boss cleared: reuse the end-of-run overlay for the victory summary.</summary>
        void TriggerVictory()
        {
            if (Current == State.GameOver || Current == State.Victory) return;
            Debug.Log("VICTORY: every stage cleared (tier " + (_timeline != null ? _timeline.Tier : _tier) + ").");
            EndRun(true);
        }

        /// <summary>Terminal state for an outcome: Victory when the run was cleared, GameOver on death.</summary>
        public static State OutcomeState(bool victory) => victory ? State.Victory : State.GameOver;

        void EndRun(bool victory)
        {
            if (Current == State.GameOver || Current == State.Victory) return;
            HideForgeView();
            Current = OutcomeState(victory);
            Time.timeScale = 1f;
            _hud.HideBossHp();
            _hud.HideOffers();
            _hud.SetTabOverlay(false, default);
            _tabOpen = false;
            _currentOffers = null;
            Juice.AddShake(victory ? 0.3f : 0.55f);
            PlayAudio(victory ? "levelup" : "gameover", victory ? 1f : 0.8f);
            if (victory)
            {
                _audio.SetMusicPitch(1f);
                _audio.PlayMusic("bgm_menu");
            }
            else
            {
                _audio.SetMusicPitch(0.72f);
            }

            if (_kills > _best)
            {
                _best = _kills;
                PlayerPrefs.SetInt("RiftSurvivors.BestKills", _best);
                PlayerPrefs.Save();
            }

            _lastSilverEarned = _runState?.SilverEarned ?? 0;
            _meta.AddSilver(_lastSilverEarned);
            _lastQuests = QuestSystem.Evaluate(_meta, _kills, _xp.Level, _elapsed, _wave.Wave);
            foreach (QuestDefinition quest in _lastQuests) _meta.AddSilver(quest.SilverReward);

            // QuestTracker: count the last stage, pay out the quests it completed, save progress.
            if (_questTracker != null)
            {
                if (victory && _timeline != null) _questTracker.OnStageCleared(_timeline.Tier);
                List<QuestDefinition> tracked = _questTracker.DrainCompleted();
                for (int i = 0; i < tracked.Count; i++)
                {
                    _meta.AddSilver(tracked[i].SilverReward);
                    _lastQuests.Add(tracked[i]);
                }
                _questTracker.Save(_meta);
                _questTracker = null;
            }
            _meta.Save();

            RefreshGameOver();
            if (Player != null)
            {
                if (_thirdPerson != null) _thirdPerson.Target = null;
                Destroy(Player.gameObject, 2f);
                Player = null;
            }
        }

        void RefreshGameOver()
        {
            _hud.ShowGameOver(_kills, _best, _wave.Wave, _elapsed, _lastSilverEarned, _lastQuests, _meta);
        }

        void Pause()
        {
            if (Current != State.Playing) return;
            Current = State.Paused;
            Time.timeScale = 0f;
            _hud.ShowPause();
        }

        void Resume()
        {
            if (Current != State.Paused) return;
            Current = State.Playing;
            Time.timeScale = 1f;
            _hud.HidePause();
        }

        void HandleGameOverInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                StartRun();
                return;
            }
            int tome = kb.digit1Key.wasPressedThisFrame ? 0 : kb.digit2Key.wasPressedThisFrame ? 1 : kb.digit3Key.wasPressedThisFrame ? 2 : -1;
            if (tome >= 0 && _meta.BuyTome(tome))
            {
                _meta.Save();
                PlayAudio("levelup", 0.5f);
                RefreshGameOver();
            }
        }

        // ------------------------------------------------------------ enemies

        public Enemy FindNearestEnemy(Vector3 pos, float range)
        {
            if (range <= 0f) return null;
            EnsureEnemyGrid();

            Enemy best = null;
            float bestSqr = range * range;
            float search = 4f;
            while (true)
            {
                float queryRadius = Mathf.Min(search, range);
                _enemyGrid.Query(pos, queryRadius, _enemyQuery);
                for (int i = 0; i < _enemyQuery.Count; i++)
                {
                    Enemy enemy = GridEnemy(_enemyQuery[i]);
                    if (enemy == null) continue;
                    float sqr = (enemy.transform.position - pos).sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        best = enemy;
                    }
                }

                // Nothing outside the searched disc can beat a hit already inside it.
                if ((best != null && bestSqr <= queryRadius * queryRadius) || queryRadius >= range) return best;
                search *= 2f;
            }
        }

        /// <summary>Rebuilds the enemy hash grid when positions changed since the last build.</summary>
        void EnsureEnemyGrid()
        {
            if (_enemyGrid == null) _enemyGrid = new SpatialHashGrid(4f);
            if (!_enemyGridDirty) return;

            _enemyGrid.Clear();
            _gridEnemies.Clear();
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                _gridEnemies.Add(enemy);
                _enemyGrid.Insert(_gridEnemies.Count - 1, enemy.transform.position);
            }
            _enemyGridDirty = false;
        }

        Enemy GridEnemy(int id)
        {
            if (id < 0 || id >= _gridEnemies.Count) return null;
            Enemy enemy = _gridEnemies[id];
            return enemy != null && !enemy.IsDead ? enemy : null;
        }

        /// <summary>Fills the shared radius buffer with live enemies near a point; returns the count.</summary>
        int QueryEnemyRadius(Vector3 center, float radius)
        {
            EnsureEnemyGrid();
            _enemyGrid.Query(center, radius, _enemyRadiusQuery);
            return _enemyRadiusQuery.Count;
        }

        // Longest enemy radius (Golem) so a center-based query never clips a body it should hit.
        const float MaxEnemyRadius = 1f;

        Enemy RadiusEnemy(int index) => GridEnemy(_enemyRadiusQuery[index]);

        void LateUpdate() => _enemyGridDirty = true;

        /// <summary>
        /// Cheap crowd separation over the hash grid: each enemy only looks at its own cell
        /// neighbourhood, so a 300+ horde costs O(enemies), not O(enemies squared).
        /// </summary>
        void FixedUpdate()
        {
            if (Current != State.Playing || _enemies.Count == 0) return;
            EnsureEnemyGrid();

            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.IsDead || enemy.Body == null) continue;

                Vector3 pos = enemy.transform.position;
                int count = QueryEnemyRadius(pos, enemy.Radius + MaxEnemyRadius);
                Vector3 push = Vector3.zero;
                for (int n = 0; n < count; n++)
                {
                    Enemy other = RadiusEnemy(n);
                    if (other == null || other == enemy) continue;

                    Vector3 away = pos - other.transform.position;
                    away.y = 0f;
                    float min = enemy.Radius + other.Radius;
                    float sqr = away.sqrMagnitude;
                    if (sqr >= min * min) continue;
                    if (sqr < 0.0001f)
                    {
                        away = new Vector3(1f, 0f, 0f);
                        sqr = 1f;
                    }
                    push += away * ((min - Mathf.Sqrt(sqr)) / sqr);
                }

                if (push.sqrMagnitude > 0.0001f)
                    enemy.Body.AddForce(Vector3.ClampMagnitude(push, 4f) * 1.5f, ForceMode.VelocityChange);
            }
        }

        // ------------------------------------------------------- enemy pooling

        internal Enemy RentEnemy(EnemyKind kind)
        {
            if (!_enemyPools.TryGetValue(kind, out ObjectPool<Enemy> pool))
            {
                pool = new ObjectPool<Enemy>(() => Enemy.NewInstance(_enemiesRoot));
                _enemyPools.Add(kind, pool);
            }
            return pool.Get();
        }

        internal void ReleaseEnemy(Enemy enemy)
        {
            if (enemy == null) return;
            if (_enemyPools.TryGetValue(enemy.Kind, out ObjectPool<Enemy> pool)) pool.Release(enemy);
            else Destroy(enemy.gameObject);
        }

        /// <summary>Parks every live enemy in its pool (keeps models for the next run) instead of destroying them.</summary>
        void ReleaseAllEnemies()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null) continue;
                enemy.PrepareForPool();
                ReleaseEnemy(enemy);
            }
            _enemies.Clear();
            _enemyGridDirty = true;
        }

        Vector3 EdgePoint()
        {
            Vector3 center = Player != null ? Player.transform.position : Vector3.zero;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float dist = Random.Range(24f, 42f);
                Vector3 point = RiftSurvivors.Visuals.TerrainField.Snap(
                    center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist));
                if (RiftSurvivors.Visuals.TerrainField.SampleNormal(point.x, point.z).y < 0.6f) continue;
                if (Mathf.Abs(point.y - center.y) > 3f) continue;
                return point;
            }
            return RiftSurvivors.Visuals.TerrainField.Snap(center + new Vector3(24f, 0f, 0f));
        }

        /// <summary>
        /// Repositions enemies left far behind by a fast bunnyhopping player back into
        /// the spawn ring, so a 480-unit map never lets combat dry out.
        /// </summary>
        void TickEnemyLeash(float dt)
        {
            if (Player == null) return;
            _leashTimer -= dt;
            if (_leashTimer > 0f) return;
            _leashTimer = 1.5f;

            Vector3 center = Player.transform.position;
            const float maxDistance = 75f;
            float maxSq = maxDistance * maxDistance;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.IsDead || enemy.Kind == EnemyKind.Golem) continue;
                Vector3 delta = enemy.transform.position - center;
                delta.y = 0f;
                if (delta.sqrMagnitude <= maxSq) continue;

                Vector3 spot = EdgePoint();
                if (enemy.Body != null)
                {
                    enemy.Body.position = spot + Vector3.up * 0.6f;
                    enemy.Body.linearVelocity = Vector3.zero;
                }
                else
                {
                    enemy.transform.position = spot;
                }
            }
        }

        void SpawnEnemy(EnemyKind kind)
        {
            if (Player == null) return;
            SpawnEnemyAt(kind, EdgePoint());
        }

        Enemy SpawnEnemyAt(EnemyKind kind, Vector3 pos)
        {
            if (Player == null) return null;
            pos = RiftSurvivors.Visuals.TerrainField.Snap(pos) + Vector3.up * 0.6f;
            float hpScale = _wave.HpScale * (1f + _difficulty);
            float speedScale = _wave.SpeedScale * (1f + _difficulty * 0.5f);
            Enemy enemy = Enemy.Create(_enemiesRoot, this, kind, pos, Player.transform, hpScale, speedScale);
            if (kind != EnemyKind.Golem && _wave.Elapsed > 15f && Random.value < 0.10f) enemy.MakeElite();
            enemy.Killed += OnEnemyKilled;
            _enemies.Add(enemy);
            if (kind == EnemyKind.Golem) AnnounceGolemSpawn();
            return enemy;
        }

        void AnnounceGolemSpawn()
        {
            _bossSlainAnnounced = false;
            if (_golemWarningShown) return;
            _golemWarningShown = true;
            _hud.Announce("BOSS SPAWNED", "RIFT GOLEM", Palette.Red);
        }

        /// <summary>Re-arms the one-shot announcer cues for a fresh run or stage.</summary>
        void ResetAnnouncerFlags()
        {
            _golemWarningShown = false;
            _bossSlainAnnounced = false;
            _overtimeAnnounced = false;
            _stageClearedAnnounced = false;
            _sovereignAnnounced = false;
            _drakeObjectiveAnnounced = false;
            _drakeSlainAnnounced = false;
        }

        public static int ChestThreshold(int chestsOpened) => 50 + 25 * chestsOpened;

        void OnEnemyKilled(Enemy enemy)
        {
            if (enemy == null) return;
            Vector3 pos = enemy.transform.position;
            EnemyKind kind = enemy.Kind;
            int xpValue = enemy.XpValue;
            _enemies.Remove(enemy);
            _kills++;
            _runState?.AddKill();
            _hud.SetKills(_kills);
            _killStreak++;
            _streakTimer = 3f;
            if (_killStreak == 5 || _killStreak == 10 || _killStreak == 20)
                _hud.Announce("KILLSTREAK", _killStreak + " enemies destroyed", Palette.Amber);
            _questTracker?.OnEnemyKilled();

            if (kind == EnemyKind.Golem && _stageBosses.Remove(enemy) && _stageBosses.Count == 0)
            {
                if (_timeline != null && _timeline.IsFinalStage) TriggerVictory();
                else _mapPortal?.NotifyStageBossDefeated();
            }

            if (kind == EnemyKind.Golem && !_bossSlainAnnounced)
            {
                _bossSlainAnnounced = true;
                _golemWarningShown = false; // the next golem encounter warns again
                _hud.Announce("BOSS SLAIN", "Rift Golem destroyed", Palette.Amber);
            }

            PlayAudio("explode", kind == EnemyKind.Golem ? 0.9f : kind == EnemyKind.Warden ? 0.7f : 0.4f);
            Juice.AddShake(kind == EnemyKind.Golem ? 0.4f : kind == EnemyKind.Warden ? 0.25f : 0.05f);
            if (kind == EnemyKind.Golem || kind == EnemyKind.Warden) Juice.AddHitStop(0.09f);
            CombatFx.SpawnNova(pos, kind == EnemyKind.Golem ? 4f : 1.6f, KindColor(kind));

            int orbs = kind == EnemyKind.Golem ? 14 : kind == EnemyKind.Warden ? 8 : Mathf.Clamp(xpValue, 1, 3);
            for (int i = 0; i < orbs; i++) SpawnPickup(pos, PickupType.Xp);

            if (kind == EnemyKind.Golem)
            {
                SpawnPickup(pos + Vector3.right, PickupType.Chest);
                SpawnPickup(pos + Vector3.left, PickupType.Chest);
                for (int i = 0; i < 3; i++) SpawnPickup(pos, PickupType.Silver);
            }

            float loot = Random.value;
            if (loot < 0.05f) SpawnPickup(pos, PickupType.Silver);
            else if (loot < 0.07f) SpawnPickup(pos, PickupType.Heart);

            if (++_killsSinceChest >= ChestThreshold(_chestsOpened))
            {
                _killsSinceChest = 0;
                _chestsOpened++;
                SpawnPickup(pos + Vector3.up, PickupType.Chest);
            }

            if (Player != null && Player.Stats.ExplodeOnKill > 0)
            {
                // Backwards over the live list: no snapshot allocation, and nested kills are
                // guarded by the bounds/dead checks instead of removing entries under a foreach.
                for (int i = _enemies.Count - 1; i >= 0; i--)
                {
                    if (i >= _enemies.Count) continue;
                    Enemy other = _enemies[i];
                    if (other == null || other.IsDead) continue;
                    Vector3 otherPos = other.transform.position;
                    if ((otherPos - pos).sqrMagnitude > 6.25f) continue;
                    other.TakeDamage(Player.Stats.Damage * 2f * Player.Stats.ExplodeOnKill, (otherPos - pos).normalized);
                }
                CombatFx.SpawnNova(pos, 2.5f, Palette.Magenta);
            }
        }

        static Color KindColor(EnemyKind kind) => kind switch
        {
            EnemyKind.Swarm => Palette.Cyan,
            EnemyKind.Brute => Palette.Violet,
            EnemyKind.Warden => Palette.Amber,
            EnemyKind.Golem => Palette.Red,
            _ => Palette.Magenta
        };

        // ---------------------------------------------------------- pickups

        void SpawnPickup(Vector3 pos, PickupType type)
        {
            pos = RiftSurvivors.Visuals.TerrainField.Snap(pos);
            GameObject go = Rent();
            go.transform.position = pos + Vector3.up * 0.3f;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            switch (type)
            {
                case PickupType.Silver:
                    go.transform.localScale = Vector3.one * 0.2f;
                    renderer.sharedMaterial = _silverMat;
                    break;
                case PickupType.Heart:
                    go.transform.localScale = Vector3.one * 0.26f;
                    renderer.sharedMaterial = _heartMat;
                    break;
                case PickupType.Chest:
                    go.transform.localScale = new Vector3(0.5f, 0.35f, 0.4f);
                    renderer.sharedMaterial = _chestMat;
                    break;
                default:
                    go.transform.localScale = Vector3.one * 0.25f;
                    renderer.sharedMaterial = _orbMat;
                    break;
            }
            _orbs.Add(new Orb { Go = go, Bob = Random.value * 6f, Type = type });
        }

        void TickOrbs(float dt)
        {
            if (Player == null) return;
            Vector3 playerPos = Player.transform.position + Vector3.up * 0.5f;

            for (int i = _orbs.Count - 1; i >= 0; i--)
            {
                Orb o = _orbs[i];
                Vector3 to = playerPos - o.Go.transform.position;
                float dist = to.magnitude;

                if (dist < Player.Stats.Magnet)
                {
                    Vector3 step = to.normalized * (8f + (1f - dist / Player.Stats.Magnet) * 16f) * dt;
                    o.Go.transform.position += step;
                }

                o.Bob += dt;
                Vector3 p = o.Go.transform.position;
                float groundY = RiftSurvivors.Visuals.TerrainField.HeightAt(p.x, p.z);
                o.Go.transform.position = new Vector3(p.x, groundY + 0.3f + Mathf.Sin(o.Bob * 4f) * 0.1f, p.z);
                o.Go.transform.Rotate(Vector3.up, 120f * dt);

                if (dist < 0.7f)
                {
                    Collect(o);
                    Return(o.Go);
                    _orbs.RemoveAt(i);
                    continue;
                }

                _orbs[i] = o;
            }
        }

        void Collect(Orb o)
        {
            switch (o.Type)
            {
                case PickupType.Silver:
                    int silver = Mathf.Max(1, Mathf.RoundToInt(5f * (Player != null ? Player.Stats.SilverGain : 1f)));
                    _runState?.AddSilver(silver);
                    PlayAudio("pickup", 0.35f, 0.2f);
                    break;
                case PickupType.Heart:
                    Player?.Heal(1);
                    PlayAudio("pickup", 0.4f);
                    break;
                case PickupType.Chest:
                    GrantChest();
                    PlayAudio("levelup", 0.5f);
                    break;
                default:
                    int gain = Mathf.Max(1, Mathf.RoundToInt(Player != null ? Player.Stats.XpGain : 1f));
                    _xp.Add(gain);
                    _questTracker?.OnLevelReached(_xp.Level);
                    _hud.SetLevel(_xp.Level, _xp.Progress);
                    PlayAudio("pickup", 0.25f, 0.15f);
                    break;
            }
        }

        // -------------------------------------------------------------- forge

        void OpenForge()
        {
            _forgeOpen = true;
            _forgeIndex = 0;
            Time.timeScale = 0f;
            _hud.ShowForge(true);
            RefreshForge();
            PlayAudio("levelup", 0.2f);
        }

        void CloseForge()
        {
            HideForgeView();
            Time.timeScale = 1f;
            PlayAudio("dash", 0.2f);
        }

        /// <summary>Hides the Forge overlay and clears its input state without touching the clock.</summary>
        void HideForgeView()
        {
            _forgeOpen = false;
            _forgeIndex = 0;
            _hud?.ShowForge(false);
        }

        void RefreshForge()
        {
            var owned = new List<string>();
            if (Player != null)
                foreach (ItemDefinition item in Player.Items) owned.Add(item.Id);
            _hud.RefreshForge(Gold, owned, _forgeIndex);
        }

        void TickForge()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            int count = ForgeDatabase.All.Count;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
            {
                _forgeIndex = (_forgeIndex + count - 1) % count;
                RefreshForge();
            }
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
            {
                _forgeIndex = (_forgeIndex + 1) % count;
                RefreshForge();
            }
            if (kb.escapeKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame)
            {
                CloseForge();
                return;
            }
            if (kb.enterKey.wasPressedThisFrame) TryForgeSelected();
        }

        void TryForgeSelected()
        {
            if (Player == null || _forgeIndex < 0 || _forgeIndex >= ForgeDatabase.All.Count) return;
            ForgeRecipe recipe = ForgeDatabase.All[_forgeIndex];
            var owned = new List<string>();
            foreach (ItemDefinition item in Player.Items) owned.Add(item.Id);

            int gold = Gold;
            if (!ForgeRunner.TryCraft(recipe, ref gold, owned))
            {
                PlayAudio("hurt", 0.2f);
                return;
            }
            SpendGold(recipe.GoldCost);

            // ForgeRunner owns the recipe math: its crafted id list (components consumed,
            // result appended) is handed straight to the player instead of editing the
            // item list by hand here.
            Player.ReplaceItems(owned);
            _forgeCrafts++;
            RebuildRunStats();
            PlayAudio("levelup", 0.6f);
            ItemDefinition result = ItemDatabase.Get(recipe.ResultItemId);
            if (result != null) _hud.Announce("FORGED", result.Name, Palette.Amber);
            RefreshForge();
        }

        void SubscribeForgeRecipes()
        {
            if (_forgeRecipeHandler != null) return;
            _forgeRecipeHandler = OnForgeRecipeClicked;
            _hud.ForgeRecipeClicked += _forgeRecipeHandler;
        }

        void UnsubscribeForgeRecipes()
        {
            if (_forgeRecipeHandler == null) return;
            _hud.ForgeRecipeClicked -= _forgeRecipeHandler;
            _forgeRecipeHandler = null;
        }

        void OnForgeRecipeClicked(int index)
        {
            if (!_forgeOpen) return;
            _forgeIndex = index;
            TryForgeSelected();
        }

        void OnDrakeSlain(DrakeType type, Vector3 position)
        {
            CombatFx.SpawnNova(position, 4f, ElementalDrake.TintFor(type));
            PlayAudio("levelup", 0.6f);
            Juice.AddShake(0.2f);
            if (!_drakeSlainAnnounced)
            {
                _drakeSlainAnnounced = true;
                _hud.Announce("DRAKE SLAIN", type + " essence absorbed", ElementalDrake.TintFor(type));
            }
        }

        /// <summary>Mirrors a slain drake into the meta save so the collection survives the run.</summary>
        public void RecordDrakeCollected(DrakeType type)
        {
            if (_meta == null) return;
            if (_meta.Data.DrakesCollected == null) _meta.Data.DrakesCollected = new List<string>();
            _meta.Data.DrakesCollected.Add(type.ToString());
            _meta.Save();
        }

        void GrantChest()
        {
            OfferContext ctx = BuildOfferContext();
            List<Offer> offers = OfferSystem.Roll(_runState?.Rng ?? new System.Random(), ctx, _upgradePool, 1, _banished);
            if (offers.Count > 0) ApplyOffer(offers[0]);
        }

        public void GrantShrineReward(Vector3 pos)
        {
            // Charge-shrine stat rolls are tracked as a replayed layer, not baked into the
            // player's source stats, so every later rebuild re-applies them.
            _grantingShrineReward = true;
            try
            {
                GrantChest();
            }
            finally
            {
                _grantingShrineReward = false;
            }
            Player?.Heal(1);
            CombatFx.SpawnNova(pos, 4f, Palette.Magenta);
            PlayAudio("levelup", 0.8f);
            Juice.AddShake(0.2f);
        }

        // ---------------------------------------------------------- offers

        OfferContext BuildOfferContext()
        {
            var ctx = new OfferContext();
            if (_weaponRunner != null)
            {
                ctx.MaxWeapons = _weaponRunner.MaxWeaponSlots;
                ctx.MaxTomes = _weaponRunner.MaxTomeSlots;
                foreach (TomeInstance tome in _weaponRunner.Tomes)
                {
                    if (tome?.Def == null) continue;
                    ctx.OwnedTomeIds.Add(tome.Def.Id);
                    ctx.TomeLevels[tome.Def.Id] = tome.Level;
                }
            }
            if (Player == null) return ctx;
            foreach (WeaponInstance weapon in Player.Weapons)
            {
                ctx.OwnedWeaponIds.Add(weapon.Def.Id);
                ctx.WeaponLevels[weapon.Def.Id] = weapon.Level;
            }
            foreach (ItemDefinition item in Player.Items) ctx.OwnedItemIds.Add(item.Id);
            foreach (KeyValuePair<string, int> pair in _statPicks) ctx.StatPicks[pair.Key] = pair.Value;
            return ctx;
        }

        void BeginLevelUp()
        {
            if (Current != State.Playing && Current != State.LevelUp) return;
            Current = State.LevelUp;
            Time.timeScale = 0f;
            _currentOffers = OfferSystem.Roll(_runState?.Rng ?? new System.Random(), BuildOfferContext(), _upgradePool, 3, _banished);
            if (_currentOffers.Count == 0)
                _currentOffers.Add(new Offer
                {
                    Type = OfferType.Stat, Id = "maxhp", Name = "REINFORCED PLATING",
                    Description = "+1 max integrity", Rarity = UpgradeRarity.Rare
                });
            _hud.ShowOffers(_currentOffers, _rerolls > 0, _banishes > 0);
            PlayAudio("levelup", 0.7f);
        }

        void HandleOfferInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ChooseOffer(0);
            else if (kb.digit2Key.wasPressedThisFrame) ChooseOffer(1);
            else if (kb.digit3Key.wasPressedThisFrame) ChooseOffer(2);
            else if (kb.rKey.wasPressedThisFrame && _rerolls > 0) RerollOffers();
            else if (kb.bKey.wasPressedThisFrame && _banishes > 0) BanishFirstOffer();
        }

        void RerollOffers()
        {
            _rerolls--;
            _currentOffers = OfferSystem.Roll(_runState?.Rng ?? new System.Random(), BuildOfferContext(), _upgradePool, 3, _banished);
            _hud.ShowOffers(_currentOffers, _rerolls > 0, _banishes > 0);
            PlayAudio("dash", 0.4f);
        }

        void BanishFirstOffer()
        {
            if (_currentOffers == null || _currentOffers.Count == 0) return;
            _banishes--;
            _banished.Add(_currentOffers[0].Id);
            _currentOffers = OfferSystem.Roll(_runState?.Rng ?? new System.Random(), BuildOfferContext(), _upgradePool, 3, _banished);
            _hud.ShowOffers(_currentOffers, _rerolls > 0, _banishes > 0);
            PlayAudio("dash", 0.4f, 0.3f);
        }

        void ChooseOffer(int index)
        {
            if (_currentOffers == null || index < 0 || index >= _currentOffers.Count) return;
            ApplyOffer(_currentOffers[index]);
            CompleteOfferSelection();
        }

        /// <summary>Closes the offer row, then either opens the next level-up or resumes play.</summary>
        void CompleteOfferSelection()
        {
            _xp.ConsumeLevelUp();
            _hud.HideOffers();
            _hud.SetLevel(_xp.Level, _xp.Progress);

            if (_xp.PendingLevelUps > 0)
            {
                BeginLevelUp();
            }
            else
            {
                Current = State.Playing;
                Time.timeScale = 1f;
            }
        }

        void ApplyOffer(Offer offer)
        {
            if (Player == null) return;
            bool statsChanged = false;
            switch (offer.Type)
            {
                case OfferType.NewWeapon:
                    WeaponDefinition newWeapon = WeaponDatabase.Get(offer.Id);
                    if (newWeapon != null)
                    {
                        Player.AddWeapon(newWeapon);
                        _weaponRunner?.AddWeapon(newWeapon);
                    }
                    break;
                case OfferType.WeaponLevel:
                    Player.UpgradeWeapon(offer.Id);
                    _weaponRunner?.UpgradeWeapon(offer.Id);
                    break;
                case OfferType.Item:
                    Player.AddItem(ItemDatabase.Get(offer.Id));
                    statsChanged = true;
                    break;
                case OfferType.Stat:
                    ApplyStatPick(offer.Id, _grantingShrineReward);
                    statsChanged = true;
                    break;
                case OfferType.Tome:
                    statsChanged = _weaponRunner != null && _weaponRunner.AddTome(TomeDatabase.Get(offer.Id));
                    if (!statsChanged) statsChanged = ApplyTomeFallback();
                    break;
                case OfferType.TomeLevel:
                    statsChanged = _weaponRunner != null && _weaponRunner.UpgradeTome(offer.Id);
                    if (!statsChanged) statsChanged = ApplyTomeFallback();
                    break;
                case OfferType.Fallback:
                    if (offer.Id == "fallback_silver")
                    {
                        _runState?.AddSilver(15);
                    }
                    else if (Player != null)
                    {
                        Player.Heal(Mathf.Max(1, Mathf.RoundToInt(Player.MaxHp * 0.3f)));
                    }
                    break;
            }
            if (statsChanged) RebuildRunStats();
            _hud.SetWeapons(Player.Weapons);
            _hud.SetHp(Player.Hp, Player.MaxHp);
            RefreshLoadout();
        }

        /// <summary>
        /// A tome card with no WeaponRunner (or no free tome slot) pays out as a
        /// plain stat pick so the offer is never wasted. Returns true when it did.
        /// </summary>
        bool ApplyTomeFallback()
        {
            if (Player == null) return false;
            ApplyStatPick("damage", false);
            return true;
        }

        /// <summary>
        /// Records one stat pick. Charge-shrine picks are replayed by
        /// <see cref="RebuildRunStats"/> as a layer; every other pick lands in the
        /// pipeline's source stats, where it survives later recomputes.
        /// </summary>
        void ApplyStatPick(string id, bool fromShrine)
        {
            if (string.IsNullOrEmpty(id)) return;
            _statPicks.TryGetValue(id, out int picks);
            _statPicks[id] = picks + 1;
            if (fromShrine) _shrineStatPicks.Add(id);
            else Player?.AddStatUpgrade(id);
        }

        /// <summary>
        /// The single stat rebuild after a pickup: pipeline (base + character + meta tome
        /// upgrades + equipped items), then active in-run tome levels, then the accumulated
        /// charge-shrine stat picks. Transient powerup overrides are re-applied last.
        /// </summary>
        public void RebuildRunStats()
        {
            if (Player == null) return;
            Player.RecomputeStats();
            ApplyRunStatLayers(Player.Stats, _weaponRunner != null ? _weaponRunner.Tomes : null, _shrineStatPicks);

            if (Player != null) IconicPassives.Apply(Player.Stats, Player.Items);

            if (IsPowerupActive(PowerupType.Magnet) && _baseMagnet > 0f)
                Player.Stats.Magnet = _baseMagnet * 3f;
            if (IsPowerupActive(PowerupType.SpeedBoost) && _baseMoveSpeed > 0f)
                Player.Stats.MoveSpeed = _baseMoveSpeed * 1.35f;
        }

        /// <summary>
        /// Layers run-only bonuses onto an already-pipelined stat block: in-run tomes first,
        /// then charge-shrine picks. Pure, so EditMode tests can pin the aggregation.
        /// </summary>
        public static PlayerStats ApplyRunStatLayers(PlayerStats stats, IReadOnlyList<TomeInstance> tomes,
            IReadOnlyList<string> shrineStatPicks)
        {
            if (stats == null) return null;
            if (tomes != null)
            {
                for (int i = 0; i < tomes.Count; i++)
                {
                    TomeInstance tome = tomes[i];
                    if (tome?.Def != null) tome.Def.Apply(stats, tome.Level);
                }
            }
            if (shrineStatPicks != null)
            {
                for (int i = 0; i < shrineStatPicks.Count; i++) stats.Apply(shrineStatPicks[i]);
            }
            return stats;
        }

        void RefreshLoadout()
        {
            if (Player == null) return;
            _hud.SetLoadout(Player.Weapons, _weaponRunner != null ? _weaponRunner.Tomes : null);
        }

        // ----------------------------------------------------------- pooling

        GameObject Rent()
        {
            if (_pool.Count > 0)
            {
                GameObject pooled = _pool.Pop();
                pooled.SetActive(true);
                return pooled;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Projectile";
            Destroy(go.GetComponent<Collider>());
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.transform.SetParent(_projectilesRoot, false);
            return go;
        }

        void Return(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            _pool.Push(go);
        }

        // -------------------------------------------------------------- misc

        public void PlayAudio(string name, float volume = 1f, float pitchJitter = 0.08f)
        {
            _audio.Play(name, volume, pitchJitter);
        }

        void ClearWorld()
        {
            UnsubscribeWorldEvents();

            if (_questTracker != null)
            {
                _questTracker.Save(_meta);
                _questTracker = null;
            }
            _stageBosses.Clear();
            _bossMusicPlaying = false;

            if (_worldRoot != null)
            {
                Destroy(_worldRoot.gameObject);
                _worldRoot = null;
            }
            _mapGreedShrines = System.Array.Empty<GreedShrine>();
            _mapChargeShrines = System.Array.Empty<ChargeShrine>();
            _mapChests = System.Array.Empty<Chest>();
            _mapPortal = null;

            ReleaseAllEnemies();

            for (int i = 0; i < _projectiles.Count; i++) Return(_projectiles[i].Go);
            _projectiles.Clear();

            for (int i = 0; i < _orbs.Count; i++) Return(_orbs[i].Go);
            _orbs.Clear();

            if (Player != null)
            {
                Destroy(Player.gameObject);
                Player = null;
            }
            _currentOffers = null;
            _weaponRunner = null;
            ElementalDrake.DrakeSlain -= OnDrakeSlain;
            _timeline = null;
            _difficulty = 0f;
            _gold = 0;
            _shrineStatPicks.Clear();
            _grantingShrineReward = false;
            _powerupTimers.Clear();
            _powerupStatuses.Clear();
            _baseMagnet = -1f;
            _baseMoveSpeed = -1f;
            _tabOpen = false;
            _hud.SetTabOverlay(false, default);
            _hud.HideBossHp();
            HideForgeView();
            UnsubscribeForgeRecipes();
            ResetAnnouncerFlags();
            Juice.Reset();
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            UnsubscribeWorldEvents();
            if (I == this) I = null;
        }

        // ------------------------------------------------- run integration

        /// <summary>Spawns the stage's world interactables under a per-run root and wires their events.</summary>
        void SpawnRunWorld()
        {
            _worldRoot = new GameObject("RunWorld").transform;
            _worldRoot.SetParent(transform, false);

            float half = Mathf.Max(8f, ArenaRadius - 2f);
            var arena = new Rect(-half, -half, half * 2f, half * 2f);
            int seed = _stageSeed != 0
                ? _stageSeed
                : (_runState != null ? _runState.Seed : System.Environment.TickCount) +
                  (_timeline != null ? _timeline.StageIndex * 7919 : 0);
            WorldSpawner.SpawnAll(_worldRoot, arena, seed);

            _mapGreedShrines = _worldRoot.GetComponentsInChildren<GreedShrine>(true);
            _mapChargeShrines = _worldRoot.GetComponentsInChildren<ChargeShrine>(true);
            _mapChests = _worldRoot.GetComponentsInChildren<Chest>(true);
            _mapPortal = _worldRoot.GetComponentInChildren<BossPortal>(true);
            SubscribeWorldEvents();
        }

        void SubscribeWorldEvents()
        {
            if (_worldEventsSubscribed) return;
            _worldEventsSubscribed = true;
            GreedShrine.DifficultyRequested += OnGreedDifficulty;
            GreedShrine.SilverRequested += OnGreedSilver;
            GreedShrine.GoldRequested += OnGreedGold;
            Chest.Opened += OnChestOpened;
            Chest.SpendGoldRequested += OnChestSpendGold;
            BreakablePot.Broken += OnPotBroken;
            BossPortal.Activated += OnBossPortal;
            BossPortal.NextStageRequested += OnNextStageRequested;
            ChargeShrine.Charged += OnChargeShrineCharged;
            BossCurseAltar.BossCopiesChanged += OnBossCopiesChanged;
            PowerupPickup.PowerupCollected += OnPowerupCollected;
            ShopNpc.ShopOpened += OnShopOpened;
        }

        void UnsubscribeWorldEvents()
        {
            if (!_worldEventsSubscribed) return;
            _worldEventsSubscribed = false;
            GreedShrine.DifficultyRequested -= OnGreedDifficulty;
            GreedShrine.SilverRequested -= OnGreedSilver;
            GreedShrine.GoldRequested -= OnGreedGold;
            Chest.Opened -= OnChestOpened;
            Chest.SpendGoldRequested -= OnChestSpendGold;
            BreakablePot.Broken -= OnPotBroken;
            BossPortal.Activated -= OnBossPortal;
            BossPortal.NextStageRequested -= OnNextStageRequested;
            ChargeShrine.Charged -= OnChargeShrineCharged;
            BossCurseAltar.BossCopiesChanged -= OnBossCopiesChanged;
            PowerupPickup.PowerupCollected -= OnPowerupCollected;
            ShopNpc.ShopOpened -= OnShopOpened;
        }

        void OnGreedDifficulty(float amount)
        {
            if (amount > 0f) _difficulty += amount;
        }

        void OnGreedSilver(Vector3 position, int amount)
        {
            if (amount <= 0) return;
            _runState?.AddSilver(amount);
            PlayAudio("pickup", 0.5f);
        }

        void OnChestOpened(Chest chest)
        {
            _questTracker?.OnChestOpened();
            GrantChest();
            if (chest != null && chest.IsGold) _runState?.AddSilver(10);
            Juice.AddShake(0.2f);
            PlayAudio("levelup", 0.7f);
        }

        bool OnChestSpendGold(int cost) => SpendGold(cost);

        /// <summary>Greed shrine pays gold: the director owns the wallet.</summary>
        void OnGreedGold(int amount)
        {
            if (amount <= 0) return;
            AddGold(amount);
            PlayAudio("pickup", 0.7f);
        }

        void OnChargeShrineCharged(ChargeShrine shrine) => _questTracker?.OnShrineCharged();

        void OnBossCopiesChanged(int count)
        {
            if (count > _lastBossCopies) _questTracker?.OnBossCurseActivated();
            _lastBossCopies = count;
        }

        void OnPotBroken(BreakablePot pot)
        {
            if (pot == null) return;
            Vector3 pos = pot.transform.position;

            if (pot.IsSilver)
            {
                AddGold(12);
                _runState?.AddSilver(5);
                CombatFx.SpawnNova(pos, 1.5f, new Color(0.8f, 0.9f, 1f));
                return;
            }

            int roll = RollInt(100);
            if (roll < 45)
            {
                AddGold(4 + RollInt(5));
            }
            else if (roll < 80)
            {
                for (int i = 0; i < 3; i++) SpawnPickup(pos, PickupType.Xp);
            }
            else if (_worldRoot != null)
            {
                PowerupPickup.Create(pos, _worldRoot, (PowerupType)RollInt(8));
            }
        }

        void OnBossPortal(BossPortal portal)
        {
            int copies = BossCurseAltar.ConsumePendingCopies();
            for (int i = 0; i < 1 + copies; i++)
            {
                Enemy boss = SpawnEnemyAt(EnemyKind.Golem, EdgePoint());
                if (boss != null) _stageBosses.Add(boss);
            }
            PlayAudio("sfx_boss_roar", 1f);
            Juice.AddShake(0.6f);
            if (_timeline != null && _timeline.IsFinalStage && !_sovereignAnnounced)
            {
                _sovereignAnnounced = true;
                _hud.Announce("RIFT SOVEREIGN", "The final guardian awakens", Palette.Magenta);
            }
        }

        int RollInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return _runState != null ? _runState.NextInt(maxExclusive) : Random.Range(0, maxExclusive);
        }

        // --------------------------------------------------------- currency

        public int Gold => _gold;

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            if (IsPowerupActive(PowerupType.GoldRush)) amount = Mathf.RoundToInt(amount * 2f);
            _gold += amount;
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0 || _gold < amount) return false;
            _gold -= amount;
            return true;
        }

        // ------------------------------------------------------- gold shops

        /// <summary>
        /// In-run gold shop: pressing E at a shop keeper buys a random item for gold.
        /// The gold vendor is cheap and sells commons, the item vendor is pricier and
        /// skews to rare/epic stock. No Forge or Unlocks screen is involved.
        /// </summary>
        void OnShopOpened(string shopId)
        {
            if (Current != State.Playing || Player == null || _forgeOpen) return;

            bool premium = shopId == ShopNpc.ItemShopId;
            int cost = premium ? 45 : 20;
            if (!SpendGold(cost))
            {
                _hud.Announce("SHOP", "NEED " + cost + " GOLD", Palette.Red);
                PlayAudio("hurt", 0.25f);
                return;
            }

            ItemDefinition item = RollShopItem(premium);
            if (item == null)
            {
                AddGold(cost); // empty catalog: never eat the player's gold
                return;
            }

            Player.AddItem(item);
            RebuildRunStats();
            _hud.SetCurrency(_gold, SilverTotal);
            _hud.SetWeapons(Player.Weapons);
            _hud.SetHp(Player.Hp, Player.MaxHp);
            _hud.Announce("BOUGHT " + item.Name, "-" + cost + " GOLD", premium ? Palette.Violet : Palette.Amber);
            PlayAudio("levelup", 0.5f);
        }

        /// <summary>Random non-tome item; the premium stall only stocks non-common rarities when it can.</summary>
        ItemDefinition RollShopItem(bool premium)
        {
            var pool = new List<ItemDefinition>();
            for (int i = 0; i < ItemDatabase.All.Count; i++)
            {
                ItemDefinition item = ItemDatabase.All[i];
                if (item == null || item.Tag == "tome") continue;
                if (premium && item.Rarity == UpgradeRarity.Common) continue;
                pool.Add(item);
            }
            if (pool.Count == 0)
            {
                for (int i = 0; i < ItemDatabase.All.Count; i++)
                {
                    ItemDefinition item = ItemDatabase.All[i];
                    if (item != null && item.Tag != "tome") pool.Add(item);
                }
            }
            return pool.Count > 0 ? pool[RollInt(pool.Count)] : null;
        }

        int SilverTotal => (_meta != null ? _meta.Data.Silver : 0) + (_runState != null ? _runState.SilverEarned : 0);

        /// <summary>Escalating cost shown for the next chest: 30, 50, 80, 130, 210...</summary>
        public static int ChestCost(int index)
        {
            if (index <= 0) return 30;
            if (index == 1) return 50;
            int previous = 30;
            int current = 50;
            for (int i = 2; i <= index; i++)
            {
                int next = previous + current;
                previous = current;
                current = next;
            }
            return current;
        }

        // ------------------------------------------------------------ stage

        void TickStage()
        {
            if (_timeline == null) return;
            StageEvent? next = _timeline.Consume(_elapsed);
            if (next.HasValue) HandleStageEvent(next.Value);

            ObjectiveEvent? objective = _timeline.ConsumeObjective(_elapsed);
            if (objective.HasValue) HandleObjectiveEvent(objective.Value);

            _hud.SetStageTimer(StageTimeline.StageSeconds - _timeline.StageElapsed, _timeline.IsOvertime);
            _hud.SetStageInfo(StageInfoText(), _tier);
        }

        void HandleStageEvent(StageEvent stageEvent)
        {
            switch (stageEvent)
            {
                case StageEvent.Miniboss1:
                case StageEvent.Miniboss2:
                    SpawnEnemy(EnemyKind.Golem);
                    PlayAudio("sfx_boss_roar", 0.8f);
                    Juice.AddShake(0.3f);
                    break;
                case StageEvent.Swarm1:
                case StageEvent.Swarm2:
                    for (int i = 0; i < 12; i++) SpawnEnemy(EnemyKind.Swarm);
                    PlayAudio("sfx_portal_activate", 0.5f);
                    break;
                case StageEvent.Overtime:
                    _wave.ApplyStagePressure(_timeline.StageIndex, true);
                    PlayAudio("sfx_portal_activate", 0.9f);
                    Juice.AddShake(0.4f);
                    if (!_overtimeAnnounced)
                    {
                        _overtimeAnnounced = true;
                        _hud.Announce("OVERTIME", "The rift is collapsing", Palette.Red);
                    }
                    break;
            }
        }

        /// <summary>
        /// A scheduled map objective came due. The objective is logged and reinforced
        /// through the normal spawn path: a Warden joins the drake surge.
        /// </summary>
        void HandleObjectiveEvent(ObjectiveEvent objective)
        {
            Debug.Log("Stage objective due: " + objective);
            switch (objective)
            {
                case ObjectiveEvent.Drake:
                    SpawnEnemy(EnemyKind.Warden);
                    if (!_drakeObjectiveAnnounced)
                    {
                        _drakeObjectiveAnnounced = true;
                        _hud.Announce("RIFT SURGE", "A warden enters the rift", Palette.Cyan);
                    }
                    PlayAudio("sfx_boss_roar", 0.6f);
                    Juice.AddShake(0.2f);
                    break;
            }
        }

        string StageName()
        {
            if (_terrain == null) return "RIFT";
            return _terrain.Biome switch
            {
                BiomeId.VerdantRuins => "VERDANT RUINS",
                BiomeId.CrystalCanyon => "CRYSTAL CANYON",
                BiomeId.AshenWastes => "ASHEN WASTES",
                BiomeId.Desert => "DESERT DUNES",
                _ => "RIFT"
            };
        }

        /// <summary>
        /// Stage info line with the current world seed. SetStageInfo only has the stage-name
        /// string to carry it (no spare parameter and Hud.cs is out of scope), so the seed is
        /// appended there; it is also Debug.Logged by <see cref="ApplyTerrainSeed"/>.
        /// </summary>
        string StageInfoText()
        {
            string name = StageName();
            return _runSeed != 0 ? name + "   SEED #" + _stageSeed : name;
        }

        /// <summary>Deterministic per-stage seed derived from the run seed.</summary>
        static int DeriveStageSeed(int runSeed, int stageIndex)
        {
            int seed = (runSeed + stageIndex * 7919) % 1000000;
            if (seed < 0) seed += 1000000;
            return seed == 0 ? runSeed : seed;
        }

        /// <summary>
        /// Hands a seed to the generative map and records it on the HUD. The map rebuild is
        /// followed by a visible-terrain refresh so the mesh matches the new height field.
        /// </summary>
        void ApplyTerrainSeed(int seed)
        {
            _stageSeed = seed;
            Debug.Log("SEED #" + seed);
            TerrainField.Rebuild(seed);
            if (_terrain != null) _terrain.RebuildFromField();
        }

        // ------------------------------------------------------ multi-stage run

        /// <summary>
        /// The Next-Stage Portal was used: the player, loadout, gold, stats and
        /// level all carry over; only the stage world is rebuilt.
        /// </summary>
        void OnNextStageRequested()
        {
            if (_timeline == null) return;
            if (Current != State.Playing && Current != State.LevelUp) return;
            HideForgeView();
            if (Current == State.LevelUp)
            {
                // The ring was used while the offer row was open: close it without spending
                // the pending level-up, which reopens right after the stage swap.
                _hud.HideOffers();
                _currentOffers = null;
                Current = State.Playing;
                Time.timeScale = 1f;
            }
            if (_timeline.IsFinalStage)
            {
                TriggerVictory();
                return;
            }

            // Capture the full loadout before the stage world is torn down, then put it back
            // afterwards so a stage swap can never shed progression.
            StageSnapshot snapshot = CaptureStageSnapshot();

            _questTracker?.OnStageCleared(_timeline.StageIndex + 1);
            if (!_stageClearedAnnounced)
            {
                _stageClearedAnnounced = true;
                _hud.Announce("STAGE CLEARED", StageName(), Palette.Cyan);
            }

            ClearStageWorld();
            _timeline.NextStage();
            _stageSeed = DeriveStageSeed(_runSeed, _timeline.StageIndex);
            ApplyTerrainSeed(_stageSeed);
            ResetAnnouncerFlags();
            GreedShrine.StageScale = _timeline.StageIndex;

            SpawnRunWorld();
            RepositionPlayerIfNeeded();
            RestoreStageSnapshot(snapshot);

            _hud.SetStageTimer(StageTimeline.StageSeconds, false);
            _hud.SetStageInfo(StageInfoText(), _tier);
            PlayBiomeMusic();
            PlayAudio("sfx_portal_activate", 0.9f);
            Juice.AddShake(0.3f);
        }

        /// <summary>Snapshots everything a stage swap must carry over (see <see cref="StageSnapshot"/>).</summary>
        StageSnapshot CaptureStageSnapshot()
        {
            // Sanctuary Beacon is an item today: there is no extra-shrine counter to carry yet.
            return StageSnapshot.Capture(
                _xp != null ? _xp.Level : 1,
                _gold,
                _thirdPerson != null && _thirdPerson.Target != null,
                0,
                Player != null ? Player.Weapons : null,
                _weaponRunner != null ? _weaponRunner.Tomes : null,
                Player != null ? Player.Items : null,
                _shrineStatPicks);
        }

        /// <summary>
        /// Re-applies the snapshot after the new stage spawned. The player object survives the
        /// swap, so this normally writes identical data back; it makes the preservation contract
        /// explicit and repairs anything a teardown did clear.
        /// </summary>
        void RestoreStageSnapshot(StageSnapshot snapshot)
        {
            if (snapshot == null) return;

            _gold = snapshot.Gold;
            if (_thirdPerson != null)
                _thirdPerson.Target = snapshot.CameraTargetPresent ? Player : null;
            if (_xp != null && _xp.Level != snapshot.Level)
                Debug.LogWarning("Stage advance changed level " + snapshot.Level + " -> " + _xp.Level);

            if (Player != null)
            {
                if (!snapshot.WeaponsMatch(Player.Weapons)) snapshot.RestoreWeapons(Player.Weapons);
                if (!snapshot.ItemsMatch(Player.Items)) snapshot.RestoreItems(Player.Items);
            }
            if (_weaponRunner != null)
            {
                if (!snapshot.WeaponsMatch(_weaponRunner.Weapons)) snapshot.RestoreWeapons(_weaponRunner.Weapons);
                if (!snapshot.TomesMatch(_weaponRunner.Tomes)) snapshot.RestoreTomes(_weaponRunner.Tomes);
            }
            snapshot.RestoreShrineStatPicks(_shrineStatPicks);
            RebuildRunStats();
        }

        /// <summary>Tears down one stage's world (interactables, enemies, shots, pickups) but keeps the player.</summary>
        void ClearStageWorld()
        {
            UnsubscribeWorldEvents();

            if (_worldRoot != null)
            {
                Destroy(_worldRoot.gameObject);
                _worldRoot = null;
            }
            _mapGreedShrines = System.Array.Empty<GreedShrine>();
            _mapChargeShrines = System.Array.Empty<ChargeShrine>();
            _mapChests = System.Array.Empty<Chest>();
            _mapPortal = null;

            ReleaseAllEnemies();

            for (int i = 0; i < _projectiles.Count; i++) Return(_projectiles[i].Go);
            _projectiles.Clear();

            for (int i = 0; i < _orbs.Count; i++) Return(_orbs[i].Go);
            _orbs.Clear();

            _stageBosses.Clear();
            _bossMusicPlaying = false;
            _currentOffers = null;
            _hud.HideBossHp();
        }

        /// <summary>Moves the player back to the arena centre only when the stage change stranded them; Hp is never touched.</summary>
        void RepositionPlayerIfNeeded()
        {
            if (Player == null) return;
            Vector3 p = Player.transform.position;
            bool outside = new Vector2(p.x, p.z).magnitude > ArenaRadius - 2f;
            bool fell = p.y < RiftSurvivors.Visuals.TerrainField.HeightAt(p.x, p.z) - 10f;
            if (!outside && !fell) return;

            Player.transform.position =
                new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f) + 1.2f, 0f);
            Player.Launch(Vector3.zero);
        }

        void PlayBiomeMusic()
        {
            if (_audio == null) return;
            _audio.PlayMusic(_terrain != null && _terrain.Biome == BiomeId.Desert ? "bgm_desert" : "bgm_forest");
        }

        /// <summary>Boss track while a Golem is alive, biome track otherwise (one bool guards the swaps).</summary>
        void UpdateBossMusic()
        {
            if (Current != State.Playing || _audio == null) return;
            bool golemAlive = false;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.Kind != EnemyKind.Golem) continue;
                golemAlive = true;
                break;
            }
            if (golemAlive == _bossMusicPlaying) return;
            _bossMusicPlaying = golemAlive;
            if (golemAlive) _audio.PlayMusic("bgm_boss");
            else PlayBiomeMusic();
        }

        // ---------------------------------------------------------- powerups

        bool IsPowerupActive(PowerupType type) =>
            _powerupTimers.TryGetValue(type, out float remaining) && remaining > 0f;

        void OnPowerupCollected(PowerupType type)
        {
            // Heart heals inside the pickup itself; the director only owns the timed effects.
            if (type == PowerupType.Heart) return;
            if (type == PowerupType.Nuke)
            {
                Nuke();
                _powerupTimers[type] = 0.5f;
                return;
            }

            if (!IsPowerupActive(type))
            {
                switch (type)
                {
                    case PowerupType.Magnet:
                        _baseMagnet = Player != null ? Player.Stats.Magnet : 3.5f;
                        break;
                    case PowerupType.SpeedBoost:
                        _baseMoveSpeed = Player != null ? Player.Stats.MoveSpeed : 6.5f;
                        break;
                    case PowerupType.Shield:
                        ShieldPlayer();
                        break;
                }
            }

            _powerupTimers[type] = PowerupDurations.TryGetValue(type, out float duration) ? duration : 8f;
            PlayAudio("sfx_powerup", 0.8f);
        }

        void TickPowerups(float dt)
        {
            if (_powerupTimers.Count == 0) return;

            _powerupKeys.Clear();
            _powerupKeys.AddRange(_powerupTimers.Keys);
            for (int i = 0; i < _powerupKeys.Count; i++)
            {
                PowerupType type = _powerupKeys[i];
                float remaining = _powerupTimers[type] - dt;
                if (remaining <= 0f)
                {
                    _powerupTimers.Remove(type);
                    OnPowerupExpired(type);
                }
                else
                {
                    _powerupTimers[type] = remaining;
                }
            }

            if (Player == null) return;
            if (IsPowerupActive(PowerupType.Magnet) && _baseMagnet > 0f)
                Player.Stats.Magnet = _baseMagnet * 3f;
            if (IsPowerupActive(PowerupType.SpeedBoost) && _baseMoveSpeed > 0f)
                Player.Stats.MoveSpeed = _baseMoveSpeed * 1.35f;
        }

        void OnPowerupExpired(PowerupType type)
        {
            switch (type)
            {
                case PowerupType.Magnet:
                    _baseMagnet = -1f;
                    break;
                case PowerupType.SpeedBoost:
                    _baseMoveSpeed = -1f;
                    break;
                default:
                    return;
            }
            // The rebuild restores the pipeline block and layers tomes/shrine picks back on.
            RebuildRunStats();
        }

        /// <summary>Closest safe stand-in for invulnerability: heal, hop away and clear nearby enemy shots.</summary>
        void ShieldPlayer()
        {
            if (Player == null) return;
            Player.Heal(2);
            Player.Launch(Vector3.up * 5f + Player.transform.forward * 1.5f);

            Vector3 center = Player.transform.position;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                Projectile projectile = _projectiles[i];
                if (!projectile.Enemy) continue;
                if ((projectile.Go.transform.position - center).sqrMagnitude > 36f) continue;
                Despawn(i, projectile);
            }
            CombatFx.SpawnNova(center, 4f, Palette.Violet);
        }

        void Nuke()
        {
            Vector3 origin = Player != null ? Player.transform.position : Vector3.zero;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                if (i >= _enemies.Count) continue;
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                Vector3 direction = enemy.transform.position - origin;
                direction.y = 0f;
                DamageEnemy(enemy, 9999f, direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward, false);
            }
            CombatFx.SpawnNova(origin, 14f, new Color(1f, 0.45f, 0.1f));
            Juice.AddShake(0.9f);
            PlayAudio("sfx_nuke", 1f);
        }

        void FeedPowerups()
        {
            _powerupStatuses.Clear();
            foreach (KeyValuePair<PowerupType, float> pair in _powerupTimers)
            {
                if (pair.Value <= 0f) continue;
                _powerupStatuses.Add(new PowerupStatus { Name = PowerupName(pair.Key), Remaining = pair.Value });
            }
            _hud.SetPowerups(_powerupStatuses);
        }

        static string PowerupName(PowerupType type) => type switch
        {
            PowerupType.Heart => "HEART",
            PowerupType.Magnet => "MAGNET",
            PowerupType.SpeedBoost => "SPEED",
            PowerupType.Rage => "RAGE",
            PowerupType.GoldRush => "GOLD RUSH",
            PowerupType.Shield => "SHIELD",
            PowerupType.Stopwatch => "STOPWATCH",
            PowerupType.Nuke => "NUKE",
            _ => "POWER"
        };

        // --------------------------------------------------------- HUD feed

        void FeedHud(float dt)
        {
            if (Player == null) return;
            _hudFeedTimer -= dt;
            if (_hudFeedTimer > 0f) return;
            _hudFeedTimer = 0.1f;

            _hud.SetCurrency(_gold, SilverTotal);
            _hud.SetChestCost(ChestCost(_chestsOpened));
            if (Player.Stats != null) _hud.SetSpeed(Player.CurrentSpeed, Player.Stats.MoveSpeed);
            FeedPowerups();
            FeedBuffs();
            _hud.SetStealth(false);
            _hud.SetDefense(Player.IsInvulnerable);
            RefreshLoadout();
            FeedMinimap();
            FeedBossHp();
            UpdateBossMusic();
        }

        /// <summary>One compact buff line: active powerups and iconic passives.</summary>
        void FeedBuffs()
        {
            _buffParts.Clear();
            foreach (KeyValuePair<PowerupType, float> pair in _powerupTimers)
            {
                if (pair.Value <= 0f) continue;
                _buffParts.Add(PowerupName(pair.Key) + " " + Mathf.CeilToInt(pair.Value) + "s");
            }
            if (Player != null)
            {
                for (int i = 0; i < Player.Items.Count; i++)
                {
                    IconicPassive? passive = IconicPassives.PassiveFor(Player.Items[i] != null ? Player.Items[i].Id : null);
                    if (!passive.HasValue) continue;
                    string label = passive.Value.ToString().ToUpperInvariant();
                    if (!_buffParts.Contains(label)) _buffParts.Add(label);
                }
            }
            _hud.SetBuffs(string.Join("  ", _buffParts));
        }

        void FeedMinimap()
        {
            if (Player == null) return;
            Vector3 p = Player.transform.position;
            _blips.Clear();
            AddBlip(p.x, p.z, Color.white, 1.6f);

            for (int i = 0; i < _shrines.Count; i++)
            {
                if (_shrines[i] == null) continue;
                Vector3 s = _shrines[i].transform.position;
                AddBlip(s.x, s.z, Palette.Violet, 1.4f);
            }
            for (int i = 0; i < _mapGreedShrines.Length; i++)
            {
                GreedShrine shrine = _mapGreedShrines[i];
                if (shrine == null || shrine.Consumed) continue;
                Vector3 s = shrine.transform.position;
                AddBlip(s.x, s.z, Palette.Lime, 1.6f);
            }
            for (int i = 0; i < _mapChargeShrines.Length; i++)
            {
                ChargeShrine shrine = _mapChargeShrines[i];
                if (shrine == null || shrine.Consumed) continue;
                Vector3 s = shrine.transform.position;
                AddBlip(s.x, s.z, Palette.Cyan, 1.2f);
            }
            for (int i = 0; i < _mapChests.Length; i++)
            {
                Chest chest = _mapChests[i];
                if (chest == null || !chest.gameObject.activeSelf) continue;
                Vector3 c = chest.transform.position;
                AddBlip(c.x, c.z, chest.IsGold ? Palette.Amber : Palette.Violet, 1f);
            }
            if (_mapPortal != null)
            {
                Vector3 portal = _mapPortal.transform.position;
                AddBlip(portal.x, portal.z, Palette.Magenta, 2.2f);
            }
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null) continue;
                if (enemy.Kind != EnemyKind.Golem && enemy.Kind != EnemyKind.Warden) continue;
                Vector3 e = enemy.transform.position;
                AddBlip(e.x, e.z, Palette.Red, enemy.Kind == EnemyKind.Golem ? 2.6f : 1.8f);
            }

            float yaw = _thirdPerson != null ? _thirdPerson.Yaw : (_cameraRig != null ? _cameraRig.Yaw : 0f);
            _hud.SetMinimapLegend(BuildMinimapLegend());
            _hud.UpdateMinimap(p, yaw, _blips);
        }

        /// <summary>Short legend under the radar: how much of each marked thing is left.</summary>
        string BuildMinimapLegend()
        {
            int shrines = 0;
            for (int i = 0; i < _mapGreedShrines.Length; i++)
                if (_mapGreedShrines[i] != null && !_mapGreedShrines[i].Consumed) shrines++;
            for (int i = 0; i < _mapChargeShrines.Length; i++)
                if (_mapChargeShrines[i] != null && !_mapChargeShrines[i].Consumed) shrines++;

            int chests = 0;
            for (int i = 0; i < _mapChests.Length; i++)
                if (_mapChests[i] != null && _mapChests[i].gameObject.activeSelf) chests++;

            return "SHRINE " + shrines + "  CHEST " + chests;
        }

        void AddBlip(float x, float z, Color color, float size)
        {
            _blips.Add(new MinimapBlip { Position = new Vector2(x, z), Color = color, Size = size });
        }

        void FeedBossHp()
        {
            Enemy boss = null;
            float bestHp = -1f;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.Kind != EnemyKind.Golem) continue;
                if (enemy.Hp > bestHp)
                {
                    bestHp = enemy.Hp;
                    boss = enemy;
                }
            }

            if (boss != null) _hud.SetBossHp(boss.Hp, boss.MaxHp);
            else _hud.HideBossHp();
        }

        // ----------------------------------------------------- tab overlay

        void UpdateTabOverlay()
        {
            bool held = Current == State.Playing && Pressed(k => k.tabKey.isPressed);
            if (held == _tabOpen) return;
            _tabOpen = held;
            _hud.SetMinimapOverview(held);
            if (held) _hud.SetTabOverlay(true, BuildTabStats());
            else _hud.SetTabOverlay(false, default);
        }

        TabStatsData BuildTabStats()
        {
            var stats = new TabStatsData();
            if (Player != null && Player.Stats != null)
            {
                stats.Damage = Player.Stats.Damage;
                stats.AttackSpeed = Player.Stats.FireRate;
                stats.CritChance = Player.Stats.CritChance;
                stats.MoveSpeed = Player.Stats.MoveSpeed;
                stats.Armor = Player.Stats.Armor;
            }
            stats.Luck = 1f + _meta.Data.SilverGainLevel * 0.1f;
            stats.Difficulty = _tier;
            stats.Banished = _banished.Count > 0 ? string.Join(", ", _banished) : "";

            return stats;
        }

        // ----------------------------------------------------------- cursor

        void UpdateCursorLock()
        {
            bool wantLock = Current == State.Playing && !_tabOpen;
            if (_cursorInitialized && wantLock == _cursorLocked) return;

            if (_thirdPerson != null)
            {
                _thirdPerson.SetCursorLock(wantLock);
            }
            else
            {
                Cursor.lockState = wantLock ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !wantLock;
            }
            _cursorLocked = wantLock;
            _cursorInitialized = true;
        }

        // ------------------------------------------------------- menu stage

        /// <summary>Shows the lit character turntable the menu camera frames.</summary>
        void ShowMenuStage()
        {
            if (_menuStageRoot == null) BuildMenuStage();
            if (_menuStageRoot == null) return;

            // The spawn pad is the orbit centre. Terrain is regenerated per run, so the
            // stage is re-placed every time the menu appears instead of once at build.
            _menuStageRoot.position = new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f), 0f);
            _menuStageRoot.gameObject.SetActive(true);
            RefreshMenuCharacter();
        }

        void HideMenuStage()
        {
            if (_menuStageRoot != null) _menuStageRoot.gameObject.SetActive(false);
        }

        void BuildMenuStage()
        {
            var rootGo = new GameObject("MenuStage");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.position = new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f), 0f);
            _menuStageRoot = rootGo.transform;

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "Pedestal";
            pedestal.transform.SetParent(_menuStageRoot, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            pedestal.transform.localScale = new Vector3(2.4f, 0.2f, 2.4f);
            Destroy(pedestal.GetComponent<Collider>());
            pedestal.GetComponent<MeshRenderer>().sharedMaterial = PrimitiveFactory.Material(Palette.Cyan, 0.9f);

            // Key light from the camera side plus two coloured rims so the model reads
            // from every angle while it spins.
            AddStageLight(new Vector3(0f, 4.2f, -3.2f), new Color(0.75f, 0.92f, 1f), 4.5f);
            AddStageLight(new Vector3(3.2f, 2.6f, 2.6f), new Color(1f, 0.72f, 0.45f), 2.6f);
            AddStageLight(new Vector3(-3.2f, 2.2f, 2.4f), new Color(0.85f, 0.7f, 1f), 2.2f);

            var turntableGo = new GameObject("Turntable");
            turntableGo.transform.SetParent(_menuStageRoot, false);
            turntableGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            _menuTurntable = turntableGo.transform;
        }

        void AddStageLight(Vector3 localPosition, Color color, float intensity)
        {
            var lightGo = new GameObject("StageLight");
            lightGo.transform.SetParent(_menuStageRoot, false);
            lightGo.transform.localPosition = localPosition;
            var stageLight = lightGo.AddComponent<Light>();
            stageLight.type = LightType.Point;
            stageLight.color = color;
            stageLight.intensity = intensity;
            stageLight.range = 16f;
            stageLight.shadows = LightShadows.None;
        }

        void TickMenuStage()
        {
            if (_menuTurntable != null)
                _menuTurntable.Rotate(Vector3.up, 26f * Time.unscaledDeltaTime, Space.World);
            RefreshMenuCharacter();
        }

        /// <summary>Rebuilds the turntable model when the selected character row changes.</summary>
        void RefreshMenuCharacter()
        {
            if (_menuTurntable == null || _menuCharacterIndex == _characterIndex) return;
            _menuCharacterIndex = _characterIndex;
            if (_menuCharacter != null) Destroy(_menuCharacter);

            // The knight shows the imported custom warrior; the turntable keeps spinning it.
            bool knight = CharacterDatabase.All.Count > 0 &&
                          CharacterDatabase.All[Mathf.Clamp(_characterIndex, 0, CharacterDatabase.All.Count - 1)].Id == "knight";
            if (knight)
                _menuCharacter = PlayerController.SpawnWarriorModel(_menuTurntable, Vector3.zero, PlayerController.WarriorHeight);

            if (_menuCharacter == null)
            {
                _menuCharacter = ModelLibrary.Spawn(CharacterModelName(_characterIndex), _menuTurntable,
                    Vector3.zero, 1f, null);
                if (_menuCharacter != null) FitMenuModel(_menuCharacter, 1.8f);
            }
            if (_menuCharacter != null) return;

            _menuCharacter = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _menuCharacter.name = "CharacterFallback";
            _menuCharacter.transform.SetParent(_menuTurntable, false);
            _menuCharacter.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            _menuCharacter.transform.localScale = Vector3.one * 0.9f;
            Destroy(_menuCharacter.GetComponent<Collider>());
            _menuCharacter.GetComponent<MeshRenderer>().sharedMaterial = PrimitiveFactory.Material(Palette.Cyan, 1.2f);
        }

        /// <summary>Normalizes a menu model to the showcase height and drops its feet onto the turntable.</summary>
        static void FitMenuModel(GameObject model, float targetHeight)
        {
            if (model == null) return;
            if (!MeasureMenuBounds(model, out Bounds bounds) || bounds.size.y <= 0.001f) return;

            model.transform.localScale *= targetHeight / bounds.size.y;
            if (!MeasureMenuBounds(model, out bounds)) return;

            float baseY = model.transform.parent != null ? model.transform.parent.position.y : 0f;
            model.transform.localPosition -= Vector3.up * (bounds.min.y - baseY);
        }

        static bool MeasureMenuBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                if (!has)
                {
                    bounds = renderers[i].bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }
            return has;
        }

        /// <summary>Maps a character row to the generated model set; the roster is larger, so some share a model.</summary>
        static string CharacterModelName(int index)
        {
            string id = CharacterDatabase.All.Count > 0
                ? CharacterDatabase.All[Mathf.Clamp(index, 0, CharacterDatabase.All.Count - 1)].Id
                : "knight";
            switch (id)
            {
                case "ranger": return "char_fox";
                case "mage": return "char_mage";
                case "berserker": return "char_brawler";
                case "ninja": return "char_fox";
                case "cleric": return "char_climber";
                case "warlock": return "char_skelly";
                default: return index % 2 == 0 ? "char_knight" : "char_skelly";
            }
        }

        // --------------------------------------------------------- settings

        /// <summary>Copies persisted settings into the UI-side values the settings screen edits.</summary>
        void SyncSettingsToUi()
        {
            UiSettings.Sensitivity = Mathf.Clamp(GameSettings.Sensitivity * 0.14f, 0.02f, 0.6f);
            UiSettings.CameraDistance = Mathf.Clamp(GameSettings.CameraDistance, 4f, 20f);
            UiSettings.DamageNumbers = GameSettings.DamageNumbers;
            UiSettings.Speedometer = GameSettings.Speedometer;
            UiSettings.TelegraphColorIndex = Mathf.Clamp(GameSettings.TelegraphColorIndex, 0, 4);
        }

        /// <summary>Writes one edited extra setting back into the persisted settings.</summary>
        void PersistExtraSetting(int extra)
        {
            switch (extra)
            {
                case 0: GameSettings.Sensitivity = Mathf.Clamp(UiSettings.Sensitivity / 0.14f, 0.5f, 3f); break;
                case 1: GameSettings.CameraDistance = Mathf.Clamp(UiSettings.CameraDistance, 6f, 18f); break;
                case 2: GameSettings.DamageNumbers = UiSettings.DamageNumbers; break;
                case 3: GameSettings.Speedometer = UiSettings.Speedometer; break;
                case 4: GameSettings.TelegraphColorIndex = Mathf.Clamp(UiSettings.TelegraphColorIndex, 0, 2); break;
            }
        }

        void ApplyCameraSettings()
        {
            if (_cameraRig != null)
                _cameraRig.Distance = Mathf.Clamp(GameSettings.CameraDistance, _cameraRig.MinDistance, _cameraRig.MaxDistance);
            if (_thirdPerson != null)
            {
                _thirdPerson.Distance = Mathf.Clamp(GameSettings.CameraDistance, _thirdPerson.MinDistance, _thirdPerson.MaxDistance);
                _thirdPerson.Sensitivity = 0.14f * Mathf.Clamp(GameSettings.Sensitivity, 0.5f, 3f);
            }
            ApplyTelegraphColor();
        }

        void ApplyTelegraphColor()
        {
            if (_enemyBulletMat == null) return;
            Color color = GameSettings.TelegraphColorIndex switch
            {
                0 => Palette.Red,
                1 => Palette.Amber,
                _ => Palette.Magenta
            };
            _enemyBulletMat.color = color;
            _enemyBulletMat.SetColor("_EmissionColor", color * 2.2f);
        }
    }

    /// <summary>
    /// Everything one stage swap must carry over: level, gold, camera target, extra shrines,
    /// weapons, tomes, items and charge-shrine stat picks. Pure bookkeeping, so the
    /// preservation contract is EditMode-testable without a running scene.
    /// </summary>
    public sealed class StageSnapshot
    {
        public int Level;
        public int Gold;
        public bool CameraTargetPresent;
        public int ExtraShrines;

        public readonly Dictionary<string, int> Weapons = new Dictionary<string, int>();
        public readonly Dictionary<string, int> Tomes = new Dictionary<string, int>();
        public readonly List<string> Items = new List<string>();
        public readonly List<string> ShrineStatPicks = new List<string>();

        public static StageSnapshot Capture(int level, int gold, bool cameraTargetPresent, int extraShrines,
            IEnumerable<WeaponInstance> weapons, IEnumerable<TomeInstance> tomes, IEnumerable<ItemDefinition> items,
            IEnumerable<string> shrineStatPicks)
        {
            var snapshot = new StageSnapshot
            {
                Level = level,
                Gold = gold,
                CameraTargetPresent = cameraTargetPresent,
                ExtraShrines = extraShrines
            };

            if (weapons != null)
                foreach (WeaponInstance weapon in weapons)
                    if (weapon?.Def != null) snapshot.Weapons[weapon.Def.Id] = weapon.Level;

            if (tomes != null)
                foreach (TomeInstance tome in tomes)
                    if (tome?.Def != null) snapshot.Tomes[tome.Def.Id] = tome.Level;

            if (items != null)
                foreach (ItemDefinition item in items)
                    if (item != null) snapshot.Items.Add(item.Id);

            if (shrineStatPicks != null) snapshot.ShrineStatPicks.AddRange(shrineStatPicks);
            return snapshot;
        }

        public void RestoreWeapons(List<WeaponInstance> target)
        {
            if (target == null) return;
            target.Clear();
            foreach (KeyValuePair<string, int> pair in Weapons)
            {
                WeaponDefinition definition = WeaponDatabase.Get(pair.Key);
                if (definition == null) continue;
                var weapon = new WeaponInstance(definition);
                for (int level = 1; level < pair.Value; level++) weapon.LevelUp();
                target.Add(weapon);
            }
        }

        public void RestoreTomes(List<TomeInstance> target)
        {
            if (target == null) return;
            target.Clear();
            foreach (KeyValuePair<string, int> pair in Tomes)
            {
                InRunTomeDefinition definition = TomeDatabase.Get(pair.Key);
                if (definition != null) target.Add(new TomeInstance { Def = definition, Level = pair.Value });
            }
        }

        public void RestoreItems(List<ItemDefinition> target)
        {
            if (target == null) return;
            target.Clear();
            foreach (string id in Items)
            {
                ItemDefinition definition = ItemDatabase.Get(id);
                if (definition != null) target.Add(definition);
            }
        }

        public void RestoreShrineStatPicks(List<string> target)
        {
            if (target == null) return;
            target.Clear();
            target.AddRange(ShrineStatPicks);
        }

        /// <summary>True when the live weapon list already matches the snapshot.</summary>
        public bool WeaponsMatch(List<WeaponInstance> current)
        {
            if (current == null || current.Count != Weapons.Count) return false;
            for (int i = 0; i < current.Count; i++)
            {
                WeaponInstance weapon = current[i];
                if (weapon?.Def == null) return false;
                if (!Weapons.TryGetValue(weapon.Def.Id, out int level) || level != weapon.Level) return false;
            }
            return true;
        }

        /// <summary>True when the live tome list already matches the snapshot.</summary>
        public bool TomesMatch(List<TomeInstance> current)
        {
            if (current == null || current.Count != Tomes.Count) return false;
            for (int i = 0; i < current.Count; i++)
            {
                TomeInstance tome = current[i];
                if (tome?.Def == null) return false;
                if (!Tomes.TryGetValue(tome.Def.Id, out int level) || level != tome.Level) return false;
            }
            return true;
        }

        /// <summary>True when the live item list already matches the snapshot.</summary>
        public bool ItemsMatch(List<ItemDefinition> current)
        {
            if (current == null || current.Count != Items.Count) return false;
            for (int i = 0; i < current.Count; i++)
                if (current[i] == null || current[i].Id != Items[i]) return false;
            return true;
        }

        /// <summary>True when both snapshots carry the same loadout.</summary>
        public bool Matches(StageSnapshot other)
        {
            if (other == null) return false;
            return Level == other.Level
                   && Gold == other.Gold
                   && CameraTargetPresent == other.CameraTargetPresent
                   && ExtraShrines == other.ExtraShrines
                   && SameCounts(Weapons, other.Weapons)
                   && SameCounts(Tomes, other.Tomes)
                   && SameList(Items, other.Items)
                   && SameList(ShrineStatPicks, other.ShrineStatPicks);
        }

        static bool SameCounts(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, int> pair in a)
                if (!b.TryGetValue(pair.Key, out int value) || value != pair.Value) return false;
            return true;
        }

        static bool SameList(List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
