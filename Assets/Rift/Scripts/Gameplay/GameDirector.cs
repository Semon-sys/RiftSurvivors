using System.Collections.Generic;
using RiftSurvivors.Audio;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>Owns the run: state machine, spawning, combat, XP, upgrades, projectiles and pickups.</summary>
    public sealed class GameDirector : MonoBehaviour
    {
        public enum State
        {
            Menu,
            Playing,
            LevelUp,
            GameOver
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
        Transform _enemiesRoot;
        Transform _projectilesRoot;

        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly List<Projectile> _projectiles = new List<Projectile>();
        readonly List<Orb> _orbs = new List<Orb>();
        readonly Stack<GameObject> _pool = new Stack<GameObject>();

        WaveDirector _wave;
        XpSystem _xp;
        UpgradePool _upgradePool;
        PlayerStats _stats;
        readonly HashSet<string> _owned = new HashSet<string>();
        System.Random _rng;
        List<Upgrade> _choices;
        Material _playerBulletMat;
        Material _enemyBulletMat;
        Material _critBulletMat;
        Material _orbMat;

        int _kills;
        int _best;
        float _elapsed;
        float _fireTimer;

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
        }

        // -------------------------------------------------------------- setup

        public void Initialize(Camera cam, Hud hud, AudioDirector audio, CameraRig cameraRig)
        {
            I = this;
            Camera = cam;
            _hud = hud;
            _audio = audio;
            _cameraRig = cameraRig;

            _enemiesRoot = new GameObject("Enemies").transform;
            _projectilesRoot = new GameObject("Projectiles").transform;
            _upgradePool = UpgradePool.CreateDefault();
            _rng = new System.Random();
            _best = PlayerPrefs.GetInt("RiftSurvivors.BestKills", 0);
            _wave = new WaveDirector();
            _xp = new XpSystem();

            _playerBulletMat = PrimitiveFactory.Material(Palette.Cyan, 2.2f);
            _enemyBulletMat = PrimitiveFactory.Material(Palette.Magenta, 2.2f);
            _critBulletMat = PrimitiveFactory.Material(Palette.Amber, 2.6f);
            _orbMat = PrimitiveFactory.Material(Palette.Lime, 2.2f);

            EnterMenu();
        }

        void EnterMenu()
        {
            ClearWorld();
            Current = State.Menu;
            Time.timeScale = 1f;
            if (_cameraRig != null) _cameraRig.Target = null;
            _hud.ShowMenu(_best);
        }

        void StartRun()
        {
            ClearWorld();
            _wave.Reset();
            _xp.Reset();
            _owned.Clear();
            _kills = 0;
            _elapsed = 0f;
            _fireTimer = 0f;

            Player = PlayerController.Create(this, new Vector3(0f, RiftSurvivors.Visuals.TerrainField.HeightAt(0f, 0f) + 0.1f, 0f));
            Player.HpChanged += OnHpChanged;
            Player.Died += OnPlayerDied;
            _stats = Player.Stats;
            if (_cameraRig != null) _cameraRig.Target = Player.transform;

            Current = State.Playing;
            Time.timeScale = 1f;
            _hud.ShowHud();
            _hud.SetKills(0);
            _hud.SetBest(_best);
            _hud.SetHp(Player.Hp, Player.MaxHp);
            _hud.SetLevel(1, 0f);
            _hud.SetWave(1, 0f);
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
                    if (Pressed(k => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame))
                        StartRun();
                    break;
                case State.Playing:
                    TickPlaying(Time.deltaTime);
                    break;
                case State.LevelUp:
                    HandleUpgradeInput();
                    break;
                case State.GameOver:
                    if (Pressed(k => k.rKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame))
                        StartRun();
                    break;
            }
        }

        static bool Pressed(System.Func<Keyboard, bool> check)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && check(kb);
        }

        void TickPlaying(float dt)
        {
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
            _wave.Tick(dt, _rng, SpawnEnemy);
            if (_wave.ConsumeWarden()) SpawnEnemy(EnemyKind.Warden);

            _hud.SetWave(_wave.Wave, _elapsed);
            _hud.SetKills(_kills);

            TickPlayerFire(dt);
            TickContact();
            TickProjectiles(dt);
            TickOrbs(dt);

            if (_xp.PendingLevelUps > 0) BeginLevelUp();
        }

        // ------------------------------------------------------------- player

        void TickPlayerFire(float dt)
        {
            if (Player == null) return;
            _fireTimer -= dt;
            if (_fireTimer > 0f) return;

            Enemy target = FindNearestEnemy(Player.transform.position, 40f);
            if (target == null) return;

            _fireTimer = _stats.ShotInterval;
            Vector3 origin = Player.transform.position + Vector3.up * 0.9f;
            Vector3 aim = (target.transform.position + Vector3.up * target.Radius - origin).normalized;
            int count = _stats.Projectiles;
            const float spread = 9f;

            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * 0.5f) * spread;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * aim;
                bool crit = Random.value < _stats.CritChance;
                SpawnProjectile(origin, dir * _stats.ProjectileSpeed, _stats.Damage * (crit ? 3f : 1f), _stats.Pierce, _stats.Homing, crit, _stats.ProjectileSize);
            }

            _audio.Play("shoot", 0.28f);
            Juice.AddShake(0.015f);
        }

        void SpawnProjectile(Vector3 pos, Vector3 vel, float damage, int pierce, bool homing, bool crit, float size)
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
                go.transform.position = pos + dir * 0.6f + Vector3.up * 0.5f;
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

        void TickContact()
        {
            if (Player == null) return;
            Vector3 p = Player.transform.position;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (e == null) continue;
                Vector3 to = e.transform.position - p;
                to.y = 0f;
                float radius = e.Radius + 0.5f;
                if (to.sqrMagnitude <= radius * radius) Player.Damage(1, e.transform.position);
            }
        }

        public void OnPlayerDamaged(Vector3 pos)
        {
            Juice.AddShake(0.4f);
            Juice.AddHitStop(0.07f);
            _audio.Play("hurt", 0.8f);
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
            _audio.Play("gameover", 0.8f);
            _audio.SetMusicPitch(0.72f);

            if (_kills > _best)
            {
                _best = _kills;
                PlayerPrefs.SetInt("RiftSurvivors.BestKills", _best);
                PlayerPrefs.Save();
            }

            _hud.ShowGameOver(_kills, _best, _wave.Wave, _elapsed);
            if (Player != null)
            {
                Destroy(Player.gameObject);
                Player = null;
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

        void SpawnEnemy(EnemyKind kind)
        {
            if (Player == null) return;
            float angle = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(12f, 18f);
            Vector3 pos = Player.transform.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            SpawnEnemyAt(kind, pos);
        }

        void SpawnEnemyAt(EnemyKind kind, Vector3 pos)
        {
            if (Player == null) return;
            pos = RiftSurvivors.Visuals.TerrainField.Snap(pos);
            Enemy enemy = Enemy.Create(_enemiesRoot, this, kind, pos, Player.transform, _wave.HpScale, _wave.SpeedScale);
            enemy.Killed += OnEnemyKilled;
            _enemies.Add(enemy);
        }

        void OnEnemyKilled(Enemy enemy)
        {
            if (enemy == null) return;
            _enemies.Remove(enemy);
            _kills++;
            _audio.Play("explode", enemy.Kind == EnemyKind.Warden ? 0.8f : 0.4f);
            Juice.AddShake(enemy.Kind == EnemyKind.Warden ? 0.3f : 0.05f);
            if (enemy.Kind == EnemyKind.Warden) Juice.AddHitStop(0.09f);

            int orbs = enemy.Kind == EnemyKind.Warden ? 8 : Mathf.Clamp(enemy.XpValue, 1, 3);
            Vector3 pos = enemy.transform.position;
            for (int i = 0; i < orbs; i++) SpawnOrb(pos, 1);
        }

        // -------------------------------------------------------- projectiles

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

                        bool killed = enemy.TakeDamage(p.Damage, p.Vel, p.Crit);
                        _audio.Play("hit", 0.2f, 0.2f);
                        p.Hits++;
                        if (killed) Juice.AddHitStop(0.03f);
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

        // --------------------------------------------------------------- orbs

        void SpawnOrb(Vector3 pos, int value)
        {
            GameObject go = Rent();
            pos = RiftSurvivors.Visuals.TerrainField.Snap(pos);
            go.transform.position = pos + Vector3.up * 0.3f;
            go.transform.localScale = Vector3.one * 0.25f;
            go.GetComponent<MeshRenderer>().sharedMaterial = _orbMat;
            _orbs.Add(new Orb { Go = go, Bob = Random.value * 6f });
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

                if (dist < _stats.Magnet)
                {
                    Vector3 step = to.normalized * (8f + (1f - dist / _stats.Magnet) * 16f) * dt;
                    o.Go.transform.position += step;
                }

                o.Bob += dt;
                Vector3 p = o.Go.transform.position;
                float groundY = RiftSurvivors.Visuals.TerrainField.HeightAt(p.x, p.z);
                o.Go.transform.position = new Vector3(p.x, groundY + 0.3f + Mathf.Sin(o.Bob * 4f) * 0.1f, p.z);
                o.Go.transform.Rotate(Vector3.up, 120f * dt);

                if (dist < 0.7f)
                {
                    int gain = Mathf.Max(1, Mathf.RoundToInt(_stats.XpGain));
                    _xp.Add(gain);
                    _hud.SetLevel(_xp.Level, _xp.Progress);
                    _audio.Play("pickup", 0.25f, 0.15f);
                    Return(o.Go);
                    _orbs.RemoveAt(i);
                    continue;
                }

                _orbs[i] = o;
            }
        }

        // ------------------------------------------------------------ pooling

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

        // -------------------------------------------------------------- level

        void BeginLevelUp()
        {
            Current = State.LevelUp;
            Time.timeScale = 0f;
            _choices = _upgradePool.Roll(_rng, 3, _owned);
            if (_choices.Count == 0)
                _choices.Add(new Upgrade("maxhp", "REINFORCED PLATING", "+1 max integrity and heal 1", UpgradeRarity.Rare));
            _hud.ShowUpgrades(_choices);
            _audio.Play("levelup", 0.7f);
        }

        void HandleUpgradeInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ChooseUpgrade(0);
            else if (kb.digit2Key.wasPressedThisFrame) ChooseUpgrade(1);
            else if (kb.digit3Key.wasPressedThisFrame) ChooseUpgrade(2);
        }

        void ChooseUpgrade(int index)
        {
            if (_choices == null || index < 0 || index >= _choices.Count) return;
            Upgrade choice = _choices[index];
            _owned.Add(choice.Id);
            if (_stats != null && _stats.Apply(choice.Id) && choice.Id == "maxhp" && Player != null) Player.Heal(1);
            _xp.ConsumeLevelUp();
            _hud.HideUpgrades();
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

        // --------------------------------------------------------------- misc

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
            Juice.Reset();
            Time.timeScale = 1f;
        }
    }
}
