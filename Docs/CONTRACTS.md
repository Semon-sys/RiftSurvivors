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

// PlayerController (movement chat)
public PlayerStats Stats { get; }
public float CurrentSpeed { get; }
public float WalkSpeed { get; }        // effective MoveSpeed after every stat layer
public int BhopChainCount { get; }     // clean hops chained since the last grounded reset
public bool IsSliding { get; }         // crouch-slide driving movement
public bool IsGrounded { get; }
public float VerticalSpeed { get; }    // signed body Y speed (m/s)
public const float MaxUpSpeed = 20f;   // hard body ceiling above every legit launch
public static Vector3 AirAccelerate(Vector3 horizontal, Vector3 wishDirection,
                                    float dt, float acceleration, float wishSpeed);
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

// AudioDirector (audio chat)
public void Play(string name, float volume = 1f, float pitchJitter = 0.08f);
public void PlayMusic(string trackName);
```

## Invariants

1. `RebuildRunStats()` is the single stat source (Meta + Items + In-Run Tomes + Shrine picks + shop purchases).
2. `StageSnapshot` preserves state across Stage 1 -> 2 -> 3.
3. `Camera.main.targetTexture == null` (native resolution) and `InputSystemUIInputModule.AssignDefaultActions()` stays active for real OS mouse clicks.
4. `Hud` public signatures stay backward compatible unless changed here first.
5. Zero League of Legends systems: no Ability Bar, Champion Kits, Summoners, Keystones, Forge/Recall,
   Drakes, Jungle Camps, Stealth Brush or Rift Pit.
