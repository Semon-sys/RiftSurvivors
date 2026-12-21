# LoL x Megabonk Fusion Contract (locked)

Baseline: `81f3a64` - 116/116 EditMode tests, Megabonk parity locked.
Originality: 100% original names, models, VFX and synthesized audio. No League of Legends
names, assets or exact numbers are copied - only the general MOBA genre structure.

## Keybinds (no conflicts)

| Input | Action |
|---|---|
| WASD, Space, Shift/Ctrl | existing 3D movement |
| E | world interactables (shrines, chests, portal) |
| Tab | map / stats |
| **Q** | Ability 1 |
| **Right Mouse / C** | Ability 2 |
| **R** | Ultimate - locked until Lv 6, ranks at Lv 11 and Lv 16, only in State.Playing |
| **F** | Summoner Spell 1 |
| **V** | Summoner Spell 2 |

## Data contracts

```csharp
public enum ChampionKitId { IronExecutioner, PrismArcanist, BountyGunner, ShadowBlade }

public enum SummonerSpellId { Blink, Phantom, Smite, Scorch, Bulwark, Enfeeble }

public enum KeystoneId { Warlord, SoulHarvest, TempoSurge, StormProc, Windrunner, VanguardStrike }

public enum AbilitySlot { Primary, Secondary, Ultimate }
```

Enemy status (fields added to `Enemy`, all float timers default 0):
`BleedStacks(int)`, `LumenMarked(bool)`, `RootTimer`, `SlowFactor` (1 = normal),
`EnfeebledTimer`, `ScorchTimer`, `AirborneTimer`.

Ability haste formula (single source of truth, pure + testable):
```csharp
public static float EffectiveCooldown(float baseCooldown, float abilityHaste)
    => baseCooldown * (100f / (100f + Mathf.Max(0f, abilityHaste)));
```

## Module contracts

```csharp
// Gameplay/Abilities/AbilityRunner.cs
public sealed class AbilityRunner : MonoBehaviour
{
    public ChampionKitDefinition Kit { get; }
    public float AbilityHaste;
    public float CooldownOf(AbilitySlot slot);
    public bool TryCast(AbilitySlot slot);       // false when on cooldown / locked / no target
    public void Tick(float dt);
    public event System.Action<AbilitySlot, float> CooldownChanged; // slot, remaining
}

// Gameplay/Abilities/SummonerRunner.cs
public sealed class SummonerRunner : MonoBehaviour
{
    public SummonerSpellId Spell1 { get; set; }
    public SummonerSpellId Spell2 { get; set; }
    public bool TryCast(int index);              // 0 = F, 1 = V
}

// Gameplay/Abilities/KeystoneEngine.cs
public sealed class KeystoneEngine : MonoBehaviour
{
    public KeystoneId Keystone { get; set; }
    public void OnHit(Enemy enemy, float damage, bool crit);
    public void OnKill(Enemy enemy);
    public void Tick(float dt);
}

// UI/AbilityBarView.cs
public void Refresh(ChampionKitDefinition kit, float[] remaining, float[] totals,
                    SummonerSpellId spell1, SummonerSpellId spell2, int level);
```

`GameDirector` owns the three runners on the player, feeds them `RebuildRunStats()` values
(ability haste from tomes/items), routes input, and passes their events to `AbilityBarView`.

## Rarity / progression notes

- Ultimate ranks unlock at levels 6, 11, 16 (rank 1-3).
- Ability damage scales with `Player.Stats.Damage` and the champion kit's per-rank numbers.
- Keystones trigger from the existing `DamageEnemy` / `OnEnemyKilled` paths.

## Ownership map (Phase 1)

| Worker | Exclusive scope |
|---|---|
| swarm-champion-kits | `Content/ChampionKitDefinition.cs`, `Gameplay/Abilities/**` (AbilityRunner, kit handlers, VFX) |
| swarm-summoner-keystones | `Content/SummonerSpellDefinition.cs`, `Content/KeystoneDefinition.cs`, `Gameplay/Abilities/SummonerRunner.cs`, `Gameplay/Abilities/KeystoneEngine.cs` |
| swarm-ability-ui | `UI/AbilityBarView.cs`, `UI/HudTypes.Ability.cs` (new), `UI/CharacterSelectView.cs` (kit display) |

No worker edits another's files. `GameDirector.cs`, `PlayerController.cs`, `Enemy.cs` and `Hud.cs`
belong to the Orchestrator for integration after the workers land.

## Cycle 3 Addendum (locked)

```csharp
// Enemy status engine (Gameplay/Enemy.cs + Gameplay/StatusEffects.cs)
public void ApplyBleed(int stacks, float duration);   // stacks add, duration refreshes
public void ApplyLumenMark(float duration);
public bool ConsumeLumenMark();                        // true if marked, then clears
public void ApplyRoot(float duration);
public void ApplySlow(float factor, float duration);   // factor 0.5 = half speed
public void ApplyEnfeeble(float duration);             // -25% outgoing damage
public void ApplyScorch(float damagePerTick, float duration);
public void ApplyAirborne(float duration);
public int BleedStacks { get; }
public bool LumenMarked { get; }
public float RootTimer { get; }
public float SlowFactor { get; }   // 1 = normal
public float EnfeebledTimer { get; }
public float ScorchTimer { get; }
public float AirborneTimer { get; }
```

Rules:
- `Enemy.Update` respects Root (no horizontal movement), Airborne (no movement, visual pop), SlowFactor (movement multiplier), and Bleed/Scorch tick damage through the existing `TakeDamage`.
- `PlayerStats.AbilityHaste` (float, default 0) is the dedicated MOBA stat; `AbilityRunner.AbilityHaste` reads it.
- `RebuildRunStats()` folds the keystone multipliers (`AttackSpeedMultiplier`, `MoveSpeedMultiplier`, `SoulDamageMultiplier`) after tomes and shrine picks.
- Summoner effects use the status API: Scorch -> ApplyScorch, Enfeeble -> ApplySlow + ApplyEnfeeble, Bulwark -> temporary armor/invulnerability window, Phantom -> brief invulnerability + speed, Blink -> reposition, Smite -> burst.

## Ownership map (Cycle 3)

| Worker | Exclusive scope |
|---|---|
| swarm-status-engine | `Gameplay/Enemy.cs`, `Gameplay/StatusEffects.cs` (new) |
| swarm-summons-keystones-real | `Gameplay/Abilities/SummonerRunner.cs`, `Gameplay/Abilities/KeystoneEngine.cs` |
| swarm-stats-loadout-ui | `Gameplay/GameDirector.cs`, `Core/PlayerStats.cs`, `UI/CharacterSelectView.cs`, `UI/TabStatsOverlayView.cs` |
| swarm-tests-cycle3 | `Tests/EditMode/**` (after the others land) |

## Cycle 4 Addendum (locked)

- **Invulnerability window**: `PlayerController.SetInvulnerable(float seconds)` is public; `SummonerRunner` calls it for Bulwark/Phantom instead of approximating with heals.
- **Keystone re-evaluation**: `KeystoneEngine` raises `event System.Action StatsChanged;` whenever stacks/multipliers change; `GameDirector` subscribes and calls `RebuildRunStats()`.
- **New world objectives** (`RiftSurvivors.World`), each with `static Create(...)` and static events the director subscribes to:
  - `JungleCamp` (creep camp, clears for gold + buff)
  - `ElementalDrake` with `enum DrakeType { Ember, Tide, Terra, Storm }` - on kill raises `DrakeSlain(DrakeType, Vector3)`
  - `StealthBrush` - player hidden inside (enemies lose target: exposed via `static bool PlayerInBrush`)
  - `RiftPit` - mega objective, spawns a boss and a big reward on completion
- **Drake map transformation**: `Gameplay/DrakeDirector.cs` listens to `DrakeSlain` and applies a visible map change per DrakeType (Ember = warm red fog/light, Tide = blue fog + ground tint, Terra = green tint + extra rocks, Storm = violet fog + wind), stacking.
- `StageTimeline` gains objective milestones: jungle camps at 90s, first Drake at 150s, Rift Pit at 300s (pure schedule, unit-testable).

## Ownership map (Cycle 4)

| Worker | Exclusive scope |
|---|---|
| swarm-jungle-objectives | `World/**` (JungleCamp, ElementalDrake, StealthBrush, RiftPit, WorldSpawner) |
| swarm-drake-map-timeline | `Core/StageTimeline.cs`, `Gameplay/DrakeDirector.cs` (new) |
| swarm-caveat-fixes | `Gameplay/PlayerController.cs`, `Gameplay/Abilities/SummonerRunner.cs`, `Gameplay/Abilities/KeystoneEngine.cs` |
| swarm-tests-cycle4 | `Tests/EditMode/**` (after the others land) |

## Cycle 5 Addendum (locked)

- **Forge / Recall**: `Recall` key is **B** in `State.Playing` (pauses the run and opens the Forge). Data: `public sealed class ForgeRecipe { public string Id; public string ResultItemId; public string[] ComponentItemIds; public int GoldCost; }` + `ForgeDatabase.All/Get`. New `Gameplay/ForgeRunner.cs` with `public bool CanCraft(ForgeRecipe, int gold, IReadOnlyCollection<string> ownedItemIds)`, `public bool TryCraft(ForgeRecipe, ref int gold, List<string> ownedItemIds)` (pure math, unit-testable).
- **Iconic passives**: 6 items flagged with an `IconicPassive` enum handled by `Gameplay/IconicPassives.cs` (`public static void Apply(PlayerStats stats, IReadOnlyList<ItemDefinition> items)`), invoked from `RebuildRunStats`.
- **Announcer**: `UI/AnnouncerView.cs` - `public void Announce(string title, string subtitle, Color color)` with a timed queue (2.5s per banner, fade). Triggers: killstreaks 5/10/20, drake slain, boss spawn, boss killed, stage cleared.
- **Cycle 4 caveat fixes**: `Enemy` steering multiplies by `StealthBrush.EnemyTrackFactor`; `GameDirector` consumes `StageTimeline.ConsumeObjective` to activate the pre-placed JungleCamp/Drake/RiftPit; `DrakeDirector` persists collected drakes through `MetaData.DrakesCollected` (new list field).

## Ownership map (Cycle 5)

| Worker | Exclusive scope |
|---|---|
| swarm-forge-crafting | `Content/ForgeRecipeDefinition.cs` (new), `Gameplay/ForgeRunner.cs` (new), `UI/ForgeShopView.cs` (new) |
| swarm-passives-announcer | `Gameplay/IconicPassives.cs` (new), `UI/AnnouncerView.cs` (new) |
| swarm-cycle4-caveats | `Gameplay/Enemy.cs`, `Gameplay/GameDirector.cs`, `Gameplay/DrakeDirector.cs`, `Systems/MetaProgression.cs` |
| swarm-tests-cycle5 | `Tests/EditMode/**` (after the others land) |
