# RiftSurvivors - Cross-Chat Contracts

Repo: `C:\Users\PC\Projects\RiftSurvivors` - Unity 6000.7.0f1, URP 17.7, Windows x64.
Branch `main` - GitHub `https://github.com/Semon-sys/RiftSurvivors`.

## 8-chat ownership

| Chat | Owns |
|---|---|
| 1 - Core Architecture | `Gameplay/GameDirector.cs`, `GameBootstrap.cs`, `EditorTools/ProjectSetup.cs`, `Docs/CONTRACTS.md`, `.opencode/skills/*` |
| 2 - Characters & Models | `Resources/Art/Models/**`, `Content/CharacterDefinition.cs`, `Fx/ModelLibrary.cs`, `Fx/CharacterAnimDriver.cs` |
| 3 - UI | `Scripts/UI/**`, `Systems/GameSettings.cs` |
| 4 - Movement | `Gameplay/PlayerController.cs`, `Gameplay/ThirdPersonCamera.cs` |
| 5 - World & Map | `Core/GenerativeMapBuilder.cs`, `Visuals/**`, `World/**` |
| 6 - Pacing & Balance | `Core/WaveDirector.cs`, `Core/XpSystem.cs`, `Core/StageTimeline.cs` |
| 7 - Audio | `Audio/**`, `Resources/Audio/**` |
| 8 - Tests & Builds | `Tests/**` |

## Unity lock rule

Only ONE Unity instance or Unity CLI run may touch the project at a time. Before running
`unity run`, `unity test`, or opening the Editor, check:

```powershell
Get-Process Unity -ErrorAction SilentlyContinue
```

If an instance is running, ask its owner to close it (or use `unity command` against the
open Editor when it has the Pipeline package). Never delete `Temp/UnityLockfile` by force.

## Public interfaces (do not break without updating this file)

```csharp
// GameDirector - the single stat source
public void RebuildRunStats();
public void ApplyRunStatLayers(PlayerStats stats, IReadOnlyList<TomeInstance> tomes, IReadOnlyList<string> shrinePicks);
public static int ChestThreshold(int chestsOpened);
public static int ChestCost(int paidChestsOpened);
public int Gold { get; }
public void AddGold(int amount);
public bool SpendGold(int cost);
public PlayerController Player { get; }
public static GameDirector I { get; }
public enum State { Menu, Playing, LevelUp, GameOver, Paused, Victory }
// StageSnapshot keeps Level/Weapons/Tomes/Items/Gold/shrine picks/camera target across stages.

// Hud (UI chat owns the body; keep signatures)
public static Hud Create();
public void ShowMenu(int best, int silver, string characterName);
public void ShowScreen(UiScreen screen);
public void ShowHud();
public void ShowOffers(IReadOnlyList<Offer> offers, bool canReroll, bool canBanish);
public void ShowGameOver(int kills, int best, int wave, float elapsed, int silverEarned,
                          List<QuestDefinition> quests, MetaProgression meta);
public void ShowPause();
public void HidePause();

// PlayerController (movement chat) - Megabonk movement model
public PlayerStats Stats { get; }
public float CurrentSpeed { get; }               // horizontal speed, updated every frame
public float CurrentHorizontalSpeed { get; }     // live speed of the movement step
public float BaseMoveSpeed { get; }              // MoveSpeed after every stat layer
public float WalkSpeed { get; }                  // legacy alias of BaseMoveSpeed
public int BhopChainCount { get; }               // consecutive jumps without settling
public bool IsSliding { get; }                   // crouch + grounded + moving
public bool IsCrouching { get; }
public bool IsGrounded { get; }
public float VerticalSpeed { get; }
public float HopSpeedMultiplier { get; }         // momentum / BaseMoveSpeed
public event System.Action<int, float> HopChained;
public const float MaxUpSpeed = 20f;             // hard vertical body ceiling
public const float SafetySpeedMultiplier = 4f;   // hard horizontal ceiling (x MoveSpeed)
public const float MaxHopSpeedMultiplier = 4f;   // QA compatibility alias
public const float JumpSpeed = 10.4f;
public const float Gravity = -26f;
public const float MoveAcceleration = 55f;
public const float CoyoteTime = 0.08f;
public const float JumpBufferTime = 0.10f;
public static Vector3 StepMegabonkHorizontal(Vector3 horizVel, Vector2 rawInput,
    Vector3 camForward, Vector3 camRight, float maxSpeed, bool grounded, bool crouching,
    bool jumpedThisFrame, Vector3 groundNormal, float dt);
public static Vector3 CounterMovementStep(Vector3 horizVel, Vector2 rawInput,
    Vector3 camForward, Vector3 camRight, float maxSpeed, bool grounded, bool crouching,
    bool jumpedThisFrame, Vector3 groundNormal, float dt);
public void Damage(int amount, Vector3 source);
public void Heal(int amount);
public void Launch(Vector3 velocity);
public void SetInvulnerable(float seconds);

// WaveDirector (pacing chat)
public float SpawnInterval { get; }
public int BurstSize { get; }
public float EliteChance { get; }
public float SpeedScale { get; }
public float HpScale { get; }

// GenerativeMapBuilder (world chat)
public float SampleHeight(float x, float z);
public Vector3 SampleNormal(float x, float z);
public IReadOnlyList<PoiPlacement> Pois;

// ModelLibrary (characters chat)
public static GameObject LoadModel(string name);
public static bool HasModel(string name);
public static string ModelPath(string name);

// AudioDirector (audio chat) - original API kept; sliders are dB-curved internally
public void Play(string name, float volume = 1f, float pitchJitter = 0.06f);
public void PlayPitched(string name, float volume, float pitch, float pitchJitter = 0f);
public void PlayBhopTick(int chainCount);
public void PlayMusic();
public void PlayMusic(string trackName);
public void FadeToTrack(string trackName, float fadeSeconds = 0.8f);
public void SetMusicPitch(float pitch);
public void SetMusicVolume(float slider);
public void SetSfxVolume(float slider);
public void DuckMusic(float level = 0.6f, float seconds = 0.25f);
public void StartLoop(string name, float level = 1f, float fadeSeconds = 0.12f);
public void StopLoop(string name, float fadeSeconds = 0.15f);
public void StopAllLoops(float fadeSeconds = 0.2f);
public void SetSlideLoop(bool active, float intensity = 1f);
public void SetShrineHum(bool active, float progress = 1f);
public void SetCueCooldown(string name, float seconds);
public static float SliderToVolume(float slider);
```

## Audio cue set (Chat 7)

Original cues unchanged. Added: `sfx_bhop_tick`, `sfx_slide_loop`, `sfx_pot_crack`,
`sfx_pot_shatter`, `sfx_shrine_hum`, `sfx_shop_buy`, `sfx_overtime_horn`, `bgm_overtime`
(`sfx_crit_bonk` upgraded). The director runs 8 pooled voices with per-cue cooldowns
(0.045 s hits, 0.03 s XP), +/-6% pitch jitter and streak pitch ramps for XP and bunnyhops.
Suggested wiring outside Chat 7: `PlayerController.HopChained` -> `PlayBhopTick(chain)`,
slide state -> `SetSlideLoop(...)`, pot crack/break -> `sfx_pot_crack`/`sfx_pot_shatter`,
shop purchase -> `sfx_shop_buy`, 10:00 overtime -> `FadeToTrack("bgm_overtime", 0.8f)`
plus `sfx_overtime_horn`, shrine charging -> `SetShrineHum(true, progress)`.

## Invariants

1. `RebuildRunStats()` is the single stat source (Meta + Items + In-Run Tomes + Shrine picks + shop purchases).
2. `StageSnapshot` preserves state across Stage 1 -> 2 -> 3.
3. `Camera.main.targetTexture == null` (native resolution) and `InputSystemUIInputModule.AssignDefaultActions()` stays active for real OS mouse clicks.
4. `Hud` public signatures stay backward compatible unless changed here first.
5. Zero League of Legends systems: no Ability Bar, Champion Kits, Summoners, Keystones, Forge/Recall,
   Drakes, Jungle Camps, Stealth Brush or Rift Pit.

## Working principles (adopted 2026-12-22 after reviewing Donchitos/Claude-Code-Game-Studios)

- **Session checkpoint is memory**: `HANDOFF.md` is the project's memory, not the conversation.
  Read it first after any compaction or restart; update it at the end of every working pass.
- **Probes emit observations, never verdicts**: scripts under `AgentScripts/` log raw values
  (positions, counts, timings, shader names) and never print PASS/FAIL. A scorer that judges
  will eventually contradict a state it cannot see; the QA/vision chat makes the verdict.
- **Config resolution**: shared defaults live in this file. Per-chat or per-developer overrides
  belong in a gitignored `project.local.yaml`-style file, never inline in shared docs.
- **Approval boundary**: a chat acts autonomously inside its own scope; anything touching
  another chat's files needs a note here first.

## Chat 4 mechanics log - warrior, sword, tomes (2026-12-22)

### What changed
- **Warrior starts with the sword**: `CharacterDefinition` gained `StartingWeaponId`
  (optional ctor arg). The knight is `"blade"` (RIFT BLADE, Cleave). `GameDirector.StartRun`
  prefers the character's signature weapon; the menu weapon pick is the fallback.
- **One-direction swing**: `PlayerController.PlayAttack` always drives `AttackIndex = 0`
  (no alternating backhand), so the arc FX and the hit cone always agree.
- **Sword scales with tomes/stats**:
  - `CleaveHandler` reach = `Area * Size`: Tome of Size widens both the arc visual and the hit lobes.
  - `GameDirector.TickWeapons` multiplies weapon rate by `Stats.FireRate / base 2.2`:
    Tome of Haste speeds swings (Rage still stacks).
  - `GameDirector.BuildWeaponContext` scales weapon damage by `Stats.Damage / base 1.5`:
    Tome of Might, items and character multipliers affect every weapon.
- **8 new in-run tomes** (`TomeEffect` + `TomeDatabase`): `vigor` (+1 max integrity/lvl),
  `regeneration` (regen interval -12%/lvl), `armor` (+1/lvl), `magnetism` (+15% pickup radius/lvl),
  `velocity` (+10% projectile speed/lvl), `lifesteal` (+2%/lvl), `thorns` (+1/lvl),
  `wind` (dash cooldown -8%/lvl). Total in-run tomes: 18.

### Files touched outside Chat 4's own scope
- `Content/CharacterDefinition.cs` (Chat 2): added `StartingWeaponId` optional arg + knight entry.
- `Content/InRunTomeDefinition.cs`: new TomeEffect members and entries.
- `Gameplay/Weapons/CleaveHandler.cs`: size-scaled reach.
- `Gameplay/GameDirector.cs` (Chat 1): signature starting weapon, haste and damage scaling.

### UI notes (Chat 3)
- No new art required: new tomes flow through offers and the unlocks shop automatically
  (`OfferType.Tome` uses `icon_tome`; the shop loops `TomeDatabase.All`).
- Recommended follow-ups: the speedometer should read `CurrentHorizontalSpeed / BaseMoveSpeed`;
  key hints should say Shift = DASH, Ctrl = SLIDE (hold or toggle per
  `GameSettings.CrouchSlideToggle`), Space/Scroll = JUMP.
- Character select copy for the knight now says "starts with the sword".

### Follow-up pass - live swing path
- **Swing animation on the live path**: the handler registry is the only fire path, so
  `TickWeapons` now calls `Player.PlayAttack()` for Cleave weapons (the legacy archetype
  switch never runs). The model's one-direction slash yaw is driven from the same punch timer.
- **Hit lobes match the arc**: cleave near/far damage lobes stop exactly at the visible radius
  (`0.72 + 0.28 = 1.0` reach), so nothing is hit outside the swing.
- **The swing aims**: the cleave turns toward the nearest enemy (`DirectionToTarget`) while
  keeping a single swing direction, so the sword still cuts when the warrior runs away.
- **Tests**: `Tests/EditMode/WarriorMechanicsTests.cs` (signature sword, Size-scaled reach,
  generic tome stats). Live probe: knight run starts with `blade`, Might/Haste/Size move the
  context damage 4.20 -> 4.62, rate 2.20 -> 2.38, reach 2.92 -> 3.21, swing punch 0.32.

## FX contracts (Chat 2 - Assets, Models & Animation)

`CombatFx` (`Assets/Rift/Scripts/Fx/CombatFx.cs`) is the FX entry point. Its original signatures are unchanged:

```csharp
CombatFx.SpawnArc(Vector3 position, Vector3 forward, float radius, Color color);
CombatFx.SpawnNova(Vector3 position, float radius, Color color);
CombatFx.SpawnImpact(Vector3 position, Color color, float scale = 1f);
CombatFx.CreateOrbitBlades(Transform owner, int count, Color color); // returns the orbit root
```

New optional effects (safe to call; no gameplay file has to change):

| Method | When |
|---|---|
| `SpawnShield(position, radius, color)` | dash / invulnerability |
| `SpawnHeal(position, large)` | hp gain |
| `SpawnPlayerHit(position)` | player damage |
| `SpawnDeath(position)` | player death |
| `SpawnChargeAura(position, color)` | charge shrine build (returns a `ChargeFx`; set progress, destroy when done) |

`WarriorVfxDirector` and `ShrineVfxBinder` are attached at runtime by `RiftVfxBootstrap`
(`RuntimeInitializeOnLoadMethod`), so no scene or gameplay script needs to change. Effects are pooled
(`RiftFxPool`) with per-effect caps; a spawn allocates nothing after warm-up.

Art rules: pixel textures with `FilterMode.Point` under `Assets/Rift/Resources/Fx/Textures/`; materials are
`Rift/PaintedFX` or `Rift/FxShell` (URP, see `Assets/Rift/Vfx/THIRD_PARTY_NOTICES.md`); body colours come from
`Palette` / weapon colours with a warm-white core and an ink backing.
