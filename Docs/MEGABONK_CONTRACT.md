# MEGABONK-PARITY CONTRACT (locked)

Baseline: `7c1096e`. All content is original - no Megabonk files, names, or assets are used.
Environment: Python 3.12.10, PIL 13.0.0, no numpy, no Blender.

## Data contracts

```csharp
public enum RarityTier { Common, Uncommon, Rare, Epic, Legendary }
public enum BiomeId { Forest, Desert }
public enum RunTier { Tier1 = 1, Tier2 = 2, Tier3 = 3 }

public enum InteractableType
{
    ChargeShrine, GoldenChargeShrine, GreedShrine, BossCurseAltar, ItemStatue,
    DuplicatorStation, PaidChest, GoldChest, NormalPot, SilverPot, BossPortal, NextStagePortal
}

public enum PowerupType { Heart, Magnet, SpeedBoost, Rage, GoldRush, Shield, Stopwatch, Nuke }
```

Existing definitions to extend (never break their current public API):
- `WeaponDefinition` (`Content/WeaponDefinition.cs`) - keep ctor and members; add optional fields only.
- `ItemDefinition` (`Content/ItemDefinition.cs`) - same.
- `CharacterDefinition` (`Content/CharacterDefinition.cs`) - same.
- Tomes (in-run) get a new `InRunTomeDefinition` in `Content/`.

`RarityTier` is new; existing `UpgradeRarity` (`Common/Rare/Epic`) stays for the current stat-upgrade pool
and maps: Common→Common, Rare→Rare, Epic→Epic. New content uses `RarityTier`.

## Asset path manifest

Models (`.obj`, Y-up, pivot at feet, flat-shaded):
```
Assets/Rift/Art/Models/char_knight.obj        char_fox.obj        char_skelly.obj
Assets/Rift/Art/Models/char_brawler.obj       char_mage.obj       char_climber.obj
Assets/Rift/Art/Models/enemy_slime.obj        enemy_goblin.obj    enemy_skeleton.obj
Assets/Rift/Art/Models/enemy_brute.obj        enemy_bomber.obj    enemy_wisp.obj
Assets/Rift/Art/Models/enemy_miniboss.obj     enemy_stage_boss.obj
Assets/Rift/Art/Models/prop_pine_tree.obj     prop_cactus.obj     prop_rock.obj
Assets/Rift/Art/Models/prop_pot_normal.obj    prop_pot_silver.obj prop_chest.obj
Assets/Rift/Art/Models/prop_shrine_charge.obj prop_shrine_greed.obj prop_shrine_curse.obj
Assets/Rift/Art/Models/prop_statue_moai.obj   prop_duplicator.obj prop_boss_portal.obj
Assets/Rift/Art/Models/wpn_sword.obj          wpn_bow.obj         wpn_bone.obj
Assets/Rift/Art/Models/wpn_staff.obj          wpn_hammer.obj      wpn_aura_ring.obj
Assets/Rift/Art/Models/pickup_xp_gem.obj      pickup_coin.obj     pickup_silver.obj
Assets/Rift/Art/Models/pickup_powerup_orb.obj
```

Textures (`.png`, nearest-neighbor):
```
Assets/Rift/Art/Textures/tex_grass.png  tex_desert.png  tex_stone.png
Assets/Rift/Art/Textures/tex_wood.png   tex_palette_atlas.png  tex_portal_swirl.png
```

Audio:
```
Assets/Rift/Audio/Sfx/sfx_bonk_hit.wav sfx_crit_bonk.wav sfx_enemy_pop.wav
Assets/Rift/Audio/Sfx/sfx_player_hurt.wav sfx_jump.wav sfx_slide.wav
Assets/Rift/Audio/Sfx/sfx_xp_pickup.wav sfx_gold_pickup.wav sfx_silver_pickup.wav
Assets/Rift/Audio/Sfx/sfx_levelup.wav sfx_chest_open.wav sfx_shrine_tick.wav
Assets/Rift/Audio/Sfx/sfx_shrine_complete.wav sfx_portal_activate.wav
Assets/Rift/Audio/Sfx/sfx_boss_roar.wav sfx_powerup.wav sfx_nuke.wav
Assets/Rift/Audio/Sfx/sfx_ui_hover.wav sfx_ui_click.wav
Assets/Rift/Audio/Music/bgm_menu.wav bgm_forest.wav bgm_desert.wav bgm_boss.wav
```

## Compatibility rules for this phase

- `TerrainField` keeps `HeightAt(x, z)` working (alias of the new `SampleHeight`) so `TerrainBuilder`,
  `GameDirector` and props keep compiling; add `SampleNormal(x, z)`.
- `PlayerController` keeps its existing public API (`Stats`, `Hp`, `MaxHp`, `IsGrounded`, `Model`,
  `HpChanged`, `Died`, `Damage`, `Heal`, `Launch`, `PlayAttack`, `AddWeapon`, `UpgradeWeapon`,
  `AddItem`, `AddStatUpgrade`, `EquipCharacter`, `RecomputeStats`) and adds `CurrentSpeed`.
- `CameraRig.cs` is NOT touched this phase. `ThirdPersonCamera.cs` is a new standalone component.
- `PixelStage` keeps `Create(Camera)`, `SetLevel(int)`, `Bind(Camera, RawImage)`, `CurrentTexture`;
  adds `raycastTarget = false` on its RawImage and automatic resolution rebuild.
- `AudioDirector` keeps `Play(string, float, float)`, `PlayMusic()`, `SetMusicPitch(float)`,
  `SetMusicVolume(float)`, `SetSfxVolume(float)` and adds track crossfading + pooled sources.

## UI & event contracts (locked for later phases)

- `Hud` stays the facade. Menu click events: `MainOptionClicked(int)`, `TomeRowClicked(int)`,
  `SettingsRowClicked(int)`, `OfferClicked(int)`.
- Real OS mouse: `EventSystem` + `InputSystemUIInputModule` + `GraphicRaycaster` on the UI canvas;
  `PixelStage`'s RawImage must have `raycastTarget = false`.
- Minimap data feed: `public void UpdateMinimap(Vector3 player, float yaw, IReadOnlyList<MinimapBlip> blips)`
  with `struct MinimapBlip { public Vector2 Position; public Color Color; public float Size; }`.

## Ownership map (Phase 1)

| Worker | Exclusive write scope |
|---|---|
| swarm-3d-art-factory | `Tools/AssetGen/generate_models.py`, `generate_textures.py`, `Assets/Rift/Art/**`, `Fx/ModelLibrary.cs` |
| swarm-audio-factory | `Tools/AssetGen/generate_audio.py`, `Assets/Rift/Audio/**`, `Audio/AudioDirector.cs` |
| swarm-movement-camera-terrain | `Gameplay/PlayerController.cs`, `Gameplay/ThirdPersonCamera.cs` (new), `Core/TerrainField.cs`, `Fx/PixelStage.cs` |
| Orchestrator | `Docs/**`, asmdefs, integration, gates |

No worker may edit another worker's files. Nothing outside a worker's scope may change.

## Pass 2 Wiring Addendum (locked)

- **Camera**: `ThirdPersonCamera.Target` is a `PlayerController`; `SetCursorLock(bool)`, `AddShake(float)`, `Distance` clamped 6-18. It becomes the active gameplay camera; `CameraRig` retires from gameplay (menu camera stays on the turntable).
- **Biome**: `BiomeId` gains `Desert`; `Forest` maps to `VerdantRuins`. `TerrainBuilder.SetBiome` accepts every value.
- **Offers**: `OfferType` gains `Tome` and `TomeLevel`. `OfferContext` gains `List<string> OwnedTomeIds`, `Dictionary<string,int> TomeLevels`, `int MaxTomes = 2`.
- **Weapons**: `WeaponRunner.AddTome(InRunTomeDefinition)`, `UpgradeTome(string id)`, `List<TomeInstance> Tomes`.
- **Portal**: `BossPortal` gains `static event System.Action NextStageRequested;` and activates a Next-Stage Portal when all stage bosses are dead.
- **Quests**: `QuestTracker` hooks `OnEnemyKilled()`, `OnShrineCharged()`, `OnChestOpened()`, `OnLevelReached(int)`, `OnBossCurseActivated()`, `OnStageCleared(int)`, `OnOvertimeSeconds(float)`.
- **Greed Shrine pays GOLD**: `static event System.Action<int> GoldRequested;` (SilverRequested kept for compatibility).
- **Canonical model folder**: `Assets/Rift/Resources/Art/Models/`; the duplicate mirror `Assets/Rift/Art/Models/` is removed and `generate_models.py` updated.

## Pass 3 Addendum (locked)

- **Single stat rebuild path**: `public void GameDirector.RebuildRunStats()` aggregates base character stats + meta tome upgrades + equipped items + active in-run tome levels + charge-shrine stat picks, in that order, and is the ONLY way stats are recomputed after a pickup. `ItemStatue`, `DuplicatorStation`, `ChargeShrine`, `Chest`, `ApplyOffer` and the next-stage rebuild must call it (never `Player.RecomputeStats()` directly).
- **Weapon dispatch**: `WeaponRunner` exposes `public bool HasDedicatedHandler(string behaviorId)` and `public bool HasDedicatedHandler(WeaponBehavior behavior)` backed by a handler registry; all 15 weapons must return true and the legacy archetype fallback must be unreachable for them.
- **Stage preservation**: advancing stages keeps Level, Weapons, Tomes, Items, Gold, Shrine stats, ThirdPersonCamera target and Sanctuary Beacon extra shrines; the final stage boss sets a Victory state that settles Silver + QuestTracker progress.
- **Tests**: at least 115 EditMode tests, including `StatueAndDuplicatorPreserveTomeBonuses`, `AllFifteenWeaponBehaviorsHaveDedicatedHandlers`, `NextStageAdvancePreservesFullLoadout`, `MultiWeaponTomeScalingMath`.
