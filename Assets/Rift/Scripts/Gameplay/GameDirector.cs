using System.Collections.Generic;
using RiftSurvivors.Audio;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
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
            Paused
        }

        public static GameDirector I { get; private set; }

        public State Current { get; private set; }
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

        WaveDirector _wave;
        XpSystem _xp;
        UpgradePool _upgradePool;
        RunState _runState;
        MetaProgression _meta;
        List<Offer> _currentOffers;
        readonly List<string> _banished = new List<string>();
        readonly Dictionary<string, int> _statPicks = new Dictionary<string, int>();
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
        PixelStage _pixelStage;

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
            _hud.TomeRowClicked += OnTomeRowClicked;
            _hud.SettingsRowClicked += OnSettingsRowClicked;
            _hud.OfferClicked += OnOfferClicked;
            _audio = audio;
            _cameraRig = cameraRig;
            _terrain = terrain;
            _pixelStage = pixelStage;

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
            if (_cameraRig != null) _cameraRig.Target = null;
            _menuScreen = UiScreen.Main;
            _hud.ShowMenu(_best, _meta.Data.Silver, CharacterDatabase.All[_characterIndex].Name);
            _hud.SetMainSelection(_mainIndex);
        }

        void StartRun()
        {
            ClearWorld();
            _wave.Reset();
            _xp.Reset();
            _kills = 0;
            _elapsed = 0f;
            _killsSinceChest = 0;
            _chestsOpened = 0;
            _banished.Clear();
            _statPicks.Clear();
            _rerolls = 1;
            _banishes = 1;
            _runState = new RunState(System.Environment.TickCount);
            if (_terrain != null) _terrain.SetBiome((BiomeId)(Mathf.Abs(_runState.Seed) % 3));
            foreach (Shrine shrine in _shrines) shrine.ResetShrine();

            Player = PlayerController.Create(this, new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f) + 1.2f, 0f));
            if (_cameraRig != null) _cameraRig.Target = Player.transform;
            Player.HpChanged += OnHpChanged;
            Player.Died += OnPlayerDied;
            Player.EquipCharacter(CharacterDatabase.All[_characterIndex],
                _meta.Data.TomeMight, _meta.Data.TomeVitality, _meta.Data.TomeHaste);
            WeaponDefinition startingWeapon = WeaponDatabase.Get(_startingWeaponId) ?? WeaponDatabase.All[_runState.NextInt(WeaponDatabase.All.Count)];
            Player.AddWeapon(startingWeapon);

            Current = State.Playing;
            Time.timeScale = 1f;
            _hud.ShowHud();
            _hud.SetKills(0);
            _hud.SetBest(_best);
            _hud.SetHp(Player.Hp, Player.MaxHp);
            _hud.SetLevel(1, 0f);
            _hud.SetWave(1, 0f);
            _hud.SetWeapons(Player.Weapons);
            _audio.PlayMusic();
            _audio.SetMusicPitch(1f);
            Juice.Reset();
        }

        // --------------------------------------------------------------- loop

        void Update()
        {
            switch (Current)
            {
                case State.Menu:
                    HandleMenuInput();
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
                    HandleGameOverInput();
                    break;
            }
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
                case 2: ShowMenuScreen(UiScreen.Tomes); break;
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
            if (esc) ShowMenuScreen(UiScreen.Main);
        }

        void HandleSettingsScreen(bool up, bool down, bool left, bool right, bool enter, bool esc)
        {
            int count = GameSettings.Labels.Length;
            if (up) _settingsIndex = (_settingsIndex + count - 1) % count;
            if (down) _settingsIndex = (_settingsIndex + 1) % count;

            bool changed = false;
            if (left) changed = GameSettings.Adjust(_settingsIndex, -1);
            if (right) changed = GameSettings.Adjust(_settingsIndex, 1);
            if (enter && _settingsIndex == 4) changed = GameSettings.Adjust(4, 1);

            if (up || down || changed) _hud.RefreshSettings(_settingsIndex);
            if (changed)
            {
                GameSettings.Save();
                GameSettings.Apply(_audio, _pixelStage);
                PlayAudio("pickup", 0.2f);
            }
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

        void OnOfferClicked(int index)
        {
            if (Current == State.LevelUp) ChooseOffer(index);
        }

        void TickPlaying(float dt)
        {
            if (Pressed(k => k.escapeKey.wasPressedThisFrame))
            {
                Pause();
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
            if (_runState != null) _runState.AddTime(dt);
            _wave.Tick(dt, _runState?.Rng, SpawnEnemy);
            if (_wave.ConsumeWarden()) SpawnEnemy(EnemyKind.Warden);
            if (_wave.ConsumeBoss()) SpawnEnemy(EnemyKind.Golem);

            _hud.SetWave(_wave.Wave, _elapsed);
            _hud.SetKills(_kills);

            TickWeapons(dt);
            TickContact();
            TickProjectiles(dt);
            TickOrbs(dt);

            if (_xp.PendingLevelUps > 0) BeginLevelUp();
        }

        // ------------------------------------------------------------ weapons

        void TickWeapons(float dt)
        {
            if (Player == null) return;
            for (int i = 0; i < Player.Weapons.Count; i++)
            {
                WeaponInstance weapon = Player.Weapons[i];
                weapon.Timer -= dt;
                if (weapon.Timer > 0f) continue;
                weapon.Timer = weapon.Cooldown;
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
            for (int e = _enemies.Count - 1; e >= 0; e--)
            {
                Enemy enemy = _enemies[e];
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
            for (int e = _enemies.Count - 1; e >= 0; e--)
            {
                Enemy enemy = _enemies[e];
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
                for (int e = _enemies.Count - 1; e >= 0; e--)
                {
                    Enemy enemy = _enemies[e];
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
            for (int e = _enemies.Count - 1; e >= 0; e--)
            {
                Enemy enemy = _enemies[e];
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
            if (enemy == null) return;
            Vector3 pos = enemy.transform.position;
            float radius = enemy.Radius;
            bool killed = enemy.TakeDamage(damage, direction, crit);
            _damageNumbers?.Show(pos + Vector3.up * (radius + 0.6f), Mathf.RoundToInt(damage), crit);
            CombatFx.SpawnImpact(pos + Vector3.up * radius, crit ? Palette.Amber : Color.white, crit ? 1.4f : 1f);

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
                    for (int e = _enemies.Count - 1; e >= 0; e--)
                    {
                        Enemy enemy = _enemies[e];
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
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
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

        void OnPlayerDied()
        {
            if (Current == State.GameOver) return;
            Current = State.GameOver;
            Time.timeScale = 1f;
            Juice.AddShake(0.55f);
            PlayAudio("gameover", 0.8f);
            _audio.SetMusicPitch(0.72f);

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
            _meta.Save();

            RefreshGameOver();
            if (Player != null)
            {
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
            Enemy best = null;
            float bestSqr = range * range;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (e == null) continue;
                float sqr = (e.transform.position - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = e;
                }
            }
            return best;
        }

        Vector3 EdgePoint()
        {
            float angle = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(12f, 18f);
            Vector3 center = Player != null ? Player.transform.position : Vector3.zero;
            return center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
        }

        void SpawnEnemy(EnemyKind kind)
        {
            if (Player == null) return;
            SpawnEnemyAt(kind, EdgePoint());
        }

        void SpawnEnemyAt(EnemyKind kind, Vector3 pos)
        {
            if (Player == null) return;
            pos = RiftSurvivors.Visuals.TerrainField.Snap(pos) + Vector3.up * 0.6f;
            Enemy enemy = Enemy.Create(_enemiesRoot, this, kind, pos, Player.transform, _wave.HpScale, _wave.SpeedScale);
            if (kind != EnemyKind.Golem && _wave.Elapsed > 15f && Random.value < 0.10f) enemy.MakeElite();
            enemy.Killed += OnEnemyKilled;
            _enemies.Add(enemy);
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
                var snapshot = new List<Enemy>(_enemies);
                foreach (Enemy other in snapshot)
                {
                    if (other == null) continue;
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
                    _hud.SetLevel(_xp.Level, _xp.Progress);
                    PlayAudio("pickup", 0.25f, 0.15f);
                    break;
            }
        }

        void GrantChest()
        {
            OfferContext ctx = BuildOfferContext();
            List<Offer> offers = OfferSystem.Roll(_runState?.Rng ?? new System.Random(), ctx, _upgradePool, 1, _banished);
            if (offers.Count > 0) ApplyOffer(offers[0]);
        }

        public void GrantShrineReward(Vector3 pos)
        {
            GrantChest();
            Player?.Heal(1);
            CombatFx.SpawnNova(pos, 4f, Palette.Magenta);
            PlayAudio("levelup", 0.8f);
            Juice.AddShake(0.2f);
        }

        // ---------------------------------------------------------- offers

        OfferContext BuildOfferContext()
        {
            var ctx = new OfferContext();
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
            switch (offer.Type)
            {
                case OfferType.NewWeapon:
                    Player.AddWeapon(WeaponDatabase.Get(offer.Id));
                    break;
                case OfferType.WeaponLevel:
                    Player.UpgradeWeapon(offer.Id);
                    break;
                case OfferType.Item:
                    Player.AddItem(ItemDatabase.Get(offer.Id));
                    break;
                case OfferType.Stat:
                    Player.AddStatUpgrade(offer.Id);
                    _statPicks.TryGetValue(offer.Id, out int picks);
                    _statPicks[offer.Id] = picks + 1;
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
            _hud.SetWeapons(Player.Weapons);
            _hud.SetHp(Player.Hp, Player.MaxHp);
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
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i] != null) Destroy(_enemies[i].gameObject);
            _enemies.Clear();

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
            Juice.Reset();
            Time.timeScale = 1f;
        }
    }
}
