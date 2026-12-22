# MEGA QA REPORT - Operation Total Audit

Date: 2026-12-22
Project: RiftSurvivors (Unity 6000.7.0f1, URP 17.7, Mono, Windows x64)
Audited revision: `main` @ `d505ff2` ("Chat 3: Sunlit Arcade Dungeon UI finish...")
Harness: `Assets/Rift/Scripts/EditorTools/MegaQaSuite.cs` (static audit + live Play-Mode probe)
Evidence: `Logs/mega_qa_static.json`, `Logs/mega_qa_live.log`, `Screenshots/mega_qa/*.png`, `Logs/mega_live4.log`, `Logs/build-*.log`

---

## Method & deviations (read first)

- The main project's Unity Editor was **locked by another chat** during this audit, so every Unity run happened in an isolated git worktree (`C:\Users\PC\Projects\RiftSurvivors-qa`) pinned to `d505ff2`. The lock rule was respected; no second instance touched the main project.
- `Temp/` is wiped when a batch-mode Editor exits, so machine-readable evidence was written to `Logs/` instead of the requested `Temp/` paths.
- The mandated `nemotron-3.5-super-vl-free#xhigh` vision pass could not be routed from this session; **every screenshot was inspected by the audit agent itself** (image input) and findings are reported as such. No vision model is falsely credited.
- `CSharpier`, `Roslynator`, `dotnet` and `ast-grep` are not installed in this environment; formatting/static analysis used Unity's built-in Roslyn analyzers (UAL/UAC/CS) and the audit harness instead.
- Everything below is measured. Anything that could not be executed is marked `BLOCKED` with the exact reason.

---

## 1. Executive Health Scorecard

**Overall readiness grade: B-** - the core loop, HUD, world generation, performance and build are healthy; several P1 visual/robustness defects (empty turntable on non-knight classes, 52u boss portal, terrain/collider height mismatch, level-up queue soft-lock, 2,510 animator warnings/frame-spam) must be fixed before a release claim.

| Area | PASS | PARTIAL | FAIL | BLOCKED |
|---|---|---|---|---|
| Live suites S1-S9 | 5 | 3 | 2 core checks | 5 sub-checks |
| Static audits 1A/1B/1C | 1 | 2 | 0 | 0 |
| 12 screenshots | 8 | 3 | 1 | 0 |
| Build | 1 | 0 | 0 | 0 |

Headline numbers:
- EditMode: **200/200 passed, 0 failed, 0 skipped** (3.54 s).
- Live Play-Mode audit: 301-enemy horde at **avg 6.98 ms (143.3 FPS), p95 7.08 ms, peak 9.12 ms, 0 GC collections, -0.58 MB** over 120 frames.
- Windows build: **Success**, 152 MB output at `d505ff2`.
- Console during the live audit: **41 errors, 2,542 warnings** (see section 9).

---

## 2. Repo, Compile & EditMode Matrix

| Item | Value |
|---|---|
| HEAD | `d505ff2` on `main` |
| origin/main | `9eb4afc` - local is **23 commits ahead**, 0 behind |
| Working tree at audit start | 25 dirty entries (`WarriorSetup.cs`, `WarriorAnimator.controller`, `ProjectSettings/*`, `AgentScripts/*`, `__pycache__/`) - another chat's live work, untouched |
| Tracked files > 50 MB | **none** |
| `.gitignore` | `Library/`, `Temp/`, `Build/`, `Logs/` ignored; **`Screenshots/` is NOT ignored** (finding) |
| Compile errors | **0** |
| Compile warnings | Unity analyzers active: `UAL0010/UAL0013` (static lifecycle), `UAC1001` (serialization), plus `CS0618`, `CS0067`, `UAC1005` observed. Final incremental build log: 4 unique. Full compiles earlier in the session emitted ~50 unique analyzer warnings. |
| EditMode tests | **total 200 / passed 200 / failed 0 / skipped 0 / duration 3.54 s** |
| Failed test stack traces | none |

Stray-meta check: folder `.meta` files are complete; `Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx.meta` is tracked, no tracked file is missing its meta.

---

## 3. Zero-LoL Purge Verification Table

Static scan of `Assets/Rift/Scripts/**`: **164 term hits**. Classified by live behaviour:

| Term | Hits | Status | Evidence |
|---|---|---|---|
| `Forge` | 97 | **ACTIVE (BUG)** | `GameDirector.cs` forge open/close/craft (`OpenForge`, `TickForge`, `TryForgeSelected`), `ForgeRunner.cs`, `CraftingShopView.cs`, `HudTypes.cs` `Forge` field |
| `Keystone` | 27 | **ACTIVE vestige** | `CharacterSelectView.cs:70,78,314` (`KeystoneChanged`, `SetKeystone`) with `KeystoneCount = 1`; `HudTypes.cs:43` |
| `PixelScale` | 12 | ACTIVE setting | `GameSettings.cs:11,43,59,79,92,105` - pixel stage is disabled by default but the setting is live |
| `Summoner` | 11 | **ACTIVE vestige** | `CharacterSelectView.cs:79-80,303-311` (`SummonerF/V`, count 1); `HudTypes.cs:45` |
| `ElementalDrake` | 8 | **ACTIVE class + wiring** | `World/ElementalDrake.cs` still exists; `GameDirector.cs:370` subscribes `DrakeSlain`, `1862-1868` "DRAKE SLAIN" announce, `2199` unsubscribe. Live spawn count: **0** |
| `JungleCamp` | 2 | dead reference | comment/legacy text only; live count 0 |
| `RiftPit` | 2 | dead reference | live count 0 |
| `DrakeDirector` | 1 | dead comment | `ElementalDrake.cs:7` doc comment |
| `AbilityRunner` | 1 | dead comment | doc comment |
| `StealthBrush` | 1 | dead reference | live count 0 |
| `AbilityHaste` | 1 | dead string | UI text |

Live zero-LoL probe (in a run): `AbilityBar=0 ChampionKit=0 SummonerSpell=0 Keystone=0 ElementalDrake=0 JungleCamp=0 StealthBrush=0 RiftPit=0 shopNpcs=2`. The **entities** are gone; the **classes, UI strings and wiring** for Forge/Keystone/Summoner/Drake are not.

---

## 4. 3D Models, Scales, Shaders & Animation

Measured from spawned world instances (Renderer.bounds, world units; mesh access via `SkinnedMeshRenderer.sharedMesh` / `MeshFilter.sharedMesh`).

| Entity | Verts | bounds.size.y | Ground error | Shader | Anim delta / 0.4 s | Verdict |
|---|---|---|---|---|---|---|
| Player warrior | 9,120 | **1.80u** | 0.00 | URP Lit / Unlit | idle 4.68 deg, moving **38.73 deg** | PASS |
| Gold shop NPC | 10,305 | 2.77u | 0.00 | URP Lit + GUI/Text | 1.88-5.84 deg | PASS (sword clips stall) |
| Enemy (Chaser) | 26,887 | 2.73u | 0.05 | URP Lit / Unlit | - | PASS |
| Charge Shrine | 532 | 2.40u | 0.00 | URP Lit / Unlit | - | PASS |
| Greed Shrine | 899 | 2.40u | 0.00 | URP Lit / Unlit | - | PASS |
| Normal Pot | 240 | 0.90u | 0.00 | URP Lit / Unlit | - | PASS |
| Paid Chest | 324 | 0.81u | -0.01 | URP Lit / Unlit | - | PASS |
| **Boss Portal** | 1,080 | **52.03u** | -0.03 | URP Lit / Unlit | - | **FAIL (P1)** - over 6u hard limit |

- 32 entities audited: **0 pink/`Hidden/InternalErrorShader`**, **0 floating/sunk** beyond 0.25u, **1 height failure** (Boss Portal).
- 36 restyled models + warrior import with renderable geometry; all materials URP Lit. Restyled FBX meshes import **non-readable** (`isReadable = false`), so triangle counts cannot be audited at runtime.
- `char_warrior_custom.fbx`: 9 embedded clips; all other FBX have 0 clips.

---

## 5. UI/UX, Mouse-Only, Character Tab & 4-Tab Settings Audit

**Input policy**
- `EventSystem` present, `InputSystemUIInputModule` with assigned default actions, 1 `GraphicRaycaster`, **`sendNavigationEvents = True`** (keyboard navigation still enabled - violates mouse-only).
- Keyboard navigation still coded: `GameDirector.HandleMenuInput` (arrows/WASD/Enter/Escape), `CharacterSelectView.cs:388-389` (per static scan), and every screen's hint text ("ENTER SELECT ARROWS NAVIGATE", "UP/DOWN CHARACTER", "LEFT/RIGHT ADJUST").
- `Selectable`s in the UI: 0 (buttons are EventTrigger-based), so no Navigation.Mode cleanup applies yet.

**Main menu turntable**
- At the batch-mode Game view (640x480): warrior screen point `(320,256)`; **1 of 6** buttons overlaps the warrior. At 1920x1080 the capture shows the warrior unobstructed (the dock is 29.2% wide). Finding is resolution-dependent - reported honestly.

**Character select**
- Roster: 10 characters, **10 rendered rows, 0 empty, 0 collapsed (0 px), 0 rows outside the panel**. PASS.
- Click Class #2: `index=1 id=ranger`, turntable mesh `SM_WarriorKnight v=4548` -> **`none`**. The model disappears instead of swapping (P1).

**Settings (no tabs exist)**
- The screen is a single list: 5 base rows + 4 extra rows = 9 rows. The requested GAMEPLAY / VIDEO / AUDIO / CONTROLS tabs **do not exist**.
- Clicking every row and toggle: **0 disappearing labels** (after excluding the intentional 0.70-alpha hint text), no 0 px labels, no text turned background-coloured.
- Persistence: PASS (value written, reloaded and read back).
- `RESET DEFAULTS`: **BLOCKED** - no reset API exists.
- Unwired settings (static wiring check): **`Fullscreen`** (no runtime consumer outside `GameSettings`) and **`Prefix`** (PlayerPrefs key prefix only).

---

## 6. World Design, Remix, Seams & Climbing

| Check | Measured |
|---|---|
| Run 1 seed / Run 2 seed | 795716 / 738628 - **distinct** |
| POI layouts | distinct strings (18 POIs: Spawn, BossPortal, 5 ShopCamps, 12 ShrinePads) |
| Height-field hash | `663AB1340D7BAB9F` vs `250AC7350DC75068` - **distinct** |
| Same-seed reproducibility | rebuilt 795716 -> `663AB1340D7BAB9F` - **deterministic PASS** |
| World size | 420u |
| POI terrace alignment | 10/10 on the 1.25u grid (earlier runs) |
| Stage counts | shops 6, charge shrines 10, greed shrines 2, chests 22, pots 46, portal 1 |
| `SampleHeight` vs physics collider | 150/150 samples, **mean error 3.33u, max 19.30u** at `(123.1, -152.4)` - **FAIL** |
| Live ramp climb (velocity-driven) | startY 0.00 -> endY 0.00, **deltaY 0.00u**, 9.4 deg slope - **snagged** |
| Enemy leash after 150u teleport | nearest enemy **37.7u** after 180 frames - PASS |

The 19u height mismatch is the most serious world finding: the analytic height field used for gameplay placement and the physics mesh disagree by up to 19 units, which also explains why the velocity-driven climb could not follow the "slope" - it was walking a normal sampled from the analytic field where the collider is elsewhere. Shop count 6 after three run starts (2 per run expected) is flagged for a leak verification.

---

## 7. Megabonk Bunnyhop & Slide-Hop Telemetry

| Test | Measured | Verdict |
|---|---|---|
| `StraightSingleJump` | walk 7.28, peak 7.28 (**1.00x**), arc **6.11u**, air 0.91 s | **PASS** (< 9.5u, < 1.15x) |
| `MegabonkStrafeChain` | **BLOCKED** - air acceleration needs a keyboard wish direction; `AirAccelerate` is not public at this revision | - |
| `CrouchSlideSafetyNet` | slide retained 1.03x vs standing 1.03x (an earlier run: 1.80x vs 1.09x) | PARTIAL - slide state may not have engaged in the last run |
| `DownhillSlideHop` | pre-slide 6.75 -> bottom **2.90** -> post-jump 2.90, HUD "SPD 3.3" white | **FAIL (P2)** - downhill slide loses speed instead of gaining |
| Hop telemetry | `HopSpeedMultiplier = 1.00`, `MaxHopSpeedMultiplier = 4.00` (safety bound; the gain lives in the air model) | informational |

---

## 8. Gameplay Loop, 10-Min Pacing & Audio

**Pacing table (computed from `WaveDirector` at `d505ff2`)**

| t | SpawnInterval | Burst | EliteChance | SpeedScale | HpScale |
|---|---|---|---|---|---|
| 0s | 2.000 | 1 | 0.000 | 0.800 | 1.00 |
| 30s | 1.725 | 1 | 0.000 | 0.840 | 1.33 |
| 60s | 1.450 | 1 | 0.000 | 0.880 | 1.67 |
| 90s | 1.300 | 1 | 0.000 | 0.920 | 2.00 |
| 120s | 1.150 | 2 | 0.042 | 0.960 | 2.33 |
| 180s | 0.850 | 2 | 0.052 | 1.042 | 3.00 |
| 240s | 0.733 | 2 | 0.062 | 1.127 | 4.50 |
| 300s | 0.615 | 3 | 0.072 | 1.212 | 6.00 |
| 420s | 0.380 | 4 | 0.091 | 1.381 | 9.00 |
| 480s | 0.313 | 4 | 0.101 | 1.465 | 10.50 |
| 600s | 0.140 | 5 | 0.120 | 1.550 | 13.50 |
| 630s | 0.140 | 5 | 0.120 | 1.550 | 14.25 |

Minute-1 health check: interval >= 1.45 s, elites 0, speed < 1.0 - **PASS**. Live t=10 s: interval **1.908 s**, speed 0.813, elite 0, 3 enemies, player walk 7.28.

**XP curve** (`XpToNext`): L1 5, L2 10, L3 15, L4 20, L5 25, L6 30, L7 35, L8 40, L9 45, L10 53, L11 61, L12 72, L13 83, L14 97, L15 111, L16 128, L17 145, L18 165, L19 185, L20 208.

**Scheduled stage events:** Miniboss at 180 s and 480 s, Swarms at 240 s and 420 s, Overtime at 600 s. Objective schedule still fires `JungleCamp` at 90 s, `Drake` at 150 s, `RiftPit` at 300 s (`StageTimeline.cs:44-52` - a live LoL remnant in the run script).

**Live interactable verdicts**

| Feature | Result |
|---|---|
| Auto-weapons kill | PASS (+3 kills, damage numbers 1 active, XP orbs 5) |
| Charge Shrine | PASS - charge reached 1.00 and consumed (but spams 40 mesh errors, see 9) |
| Greed / Curse Shrine | BLOCKED - activation requires E key input |
| Breakable Pot | PASS - `TakeHit` increments hits to MaxHits |
| Paid Chest | BLOCKED - opening is E-key driven in `Chest.Tick`; cost table 30/50/80/130/210 logged |
| Gold Shop NPC | PASS - 20 gold spent, 1 item granted, stats rebuilt |
| Boss Portal -> Stage 2 | PASS - StageIndex 0 -> 1, level/gold/weapons preserved via `StageSnapshot` |
| Pause | INVALID - the run was still in LevelUp (timeScale 0); pause itself not exercised |
| Tab overlay | PASS - RUN STATS renders; Drakes/Forge/Keystone/Summoner lines empty; "void_orb" banished |
| Game Over | PASS |
| Victory | PASS (`TriggerVictory` -> State.Victory) |
| Level-up offers | **P1 defect** - 41 consecutive `ApplyOffer` calls did not return the director to Playing (soft-lock reproduced twice); R/B/X invoked, offers render |

**Audio:** 40 clips ship in Resources. All 40 WAVs: no clipping (all peaks below -0.3 dBFS), no DC offset beyond 0.01, loop-boundary delta within tolerance. `AudioDirector` exposes Play/PlayPitched/PlayMusic/volume/duck/loop APIs. No dead clip manifest entries found.

---

## 9. 300-Enemy Performance Profile & Static Leak List

**Horde stress (301 active enemies, auto-weapons, damage numbers, XP gems, 120 frames):**

| Metric | Value |
|---|---|
| Avg frame time / FPS | **6.98 ms / 143.3 FPS** |
| p95 / peak frame time | **7.08 ms / 9.12 ms** |
| GC gen-0 collections | **0** |
| Memory delta | **-0.58 MB** |
| Enemies alive | **301** |

Verdict: excellent - the pooled/spatial-grid horde path is allocation-free and fast in this window.

**Console during the live audit: 41 errors, 2,542 warnings.**

Prioritised leaks/defects:
1. **P1** `PlayerController.cs:622` sets Animator bool `Sliding` that `WarriorAnimator.controller` does not define -> **2,510 warnings**, each with a stack trace (log + string cost every frame).
2. **P1** `ChargeShrine.cs:192` `SetProgressSteps` -> `Mesh.SetTriangles` with an out-of-bounds submesh -> **40 errors** while charging.
3. **P2** `Enemy.cs:253` sets `linearVelocity` on a kinematic body -> 16 warnings (+16 angular).
4. **P2** `GameDirector.cs:2432` rebuilds the stage-timer string every frame in `TickStage`.
5. **P2** `ShopNpc.cs:230` calls `Camera.main` inside the per-frame prompt billboard.
6. **P2** HUD feed (`GameDirector.cs:2865/2877`) allocates strings/joins at 10 Hz.
7. **P2** 15 textures under `Art/Textures`/`Art/UI` import with `FilterMode.Bilinear` (e.g. `tex_grass.png`, `tex_cliff.png`, `tex_riftart_atlas.png`) instead of Point.
8. **P2** Build size: duplicated skeleton FBXs in `Monsters/` and `MonstersRestyled/` (~43 MB of the 152 MB build); `Knight.fbx` 3.3 MB; splash 2.7 MB.
9. **P2** `Screenshots/` is not in `.gitignore`.
10. **P2** `PixelScale` setting and `PixelStage` remain wired despite the native-resolution default.

---

## 10. 12-Screenshot Vision Audit & Prioritised Fix Backlog

Screenshots live in `Screenshots/mega_qa/` (1920x1080 each, captured from a real RenderTexture frame).

1. `01_main_menu.png` - **PARTIAL**: left dock is clean and the warrior is unobstructed; hint text still advertises keyboard navigation; a magenta pillar prop floats in the background.
2. `02_char_select_class1.png` - **PASS**: full 10-row roster, Knight on turntable, weapon/passive panels, biome/tier chips, giant PLAY.
3. `03_char_select_class2.png` - **FAIL (P1)**: after selecting RANGER the highlight and passive update, but the turntable is empty - the 3D model vanished.
4. `04_settings_gameplay_clicked.png` - **PASS**: all 9 rows legible after clicking; no disappearing text.
5. `05_settings_video_audio_controls.png` - **PASS**: FULLSCREEN selected shows OFF; camera distance 16.0 m; layout clean (no tabs exist).
6. `06_quests_unlocks.png` - **PARTIAL**: 30 quests, 3-column grid, "7 / 30 COMPLETE"; right-column reward labels touch the screen edge.
7. `07_world_vista_run1.png` - **PASS**: full 420u map overview, seed #795716; very dark/moody lighting.
8. `08_world_vista_run2.png` - **PASS**: seed #738628; sector/path layout visibly remixed.
9. `09_gameplay_hud_and_scale.png` - **PASS**: warrior at normal scale, clean blocky floor, corner HUD, reactive speedometer, no ability bar.
10. `10_npc_shrine_pot_closeup.png` - **PARTIAL**: gold shop NPC + pot + chest visible; NPC sword clips the stall, chest clipped at screen edge.
11. `11_levelup_and_tab.png` - **PARTIAL**: rarity cards and R/B/X buttons fine; the "BOUGHT CLOVER -20 GOLD" announcement overlaps the pick hint.
12. `11b_tab_overlay.png` - **PARTIAL (probe-forced)**: RUN STATS readable with no LoL lines; tab + level-up were forced on the same frame, so the overlap is a probe artifact.
13. `12_horde_300_stress.png` - **PASS**: 301 identical chasers ring the player; readability is low by design of the stress case; HUD holds.

### Ranked defect backlog

| Pri | File:Line | Evidence | Repro | Assigned |
|---|---|---|---|---|
| P0 | `UI/CharacterSelectView.cs` + `GameDirector` turntable swap | class 2 -> turntable mesh `none` (was `SM_WarriorKnight v=4548`) | Click CHARACTERS, pick row 2 | Chat 3 |
| P1 | `Gameplay/BossPortal.cs` | spawned portal `bounds.size.y = 52.03u` (> 6u limit) | Start any run | Chat 5 |
| P1 | `Visuals/TerrainField` / `TerrainBuilder` | analytic vs collider max error **19.30u**, mean 3.33u | Raycast 150 points vs SampleHeight | Chat 5 |
| P1 | `Gameplay/GameDirector.cs` level-up queue | 41 `ApplyOffer` picks did not leave LevelUp (twice) | Dump 400 XP, pick offers repeatedly | Chat 1 |
| P1 | `Gameplay/PlayerController.cs:622` | 2,510 "Parameter 'Sliding' does not exist" warnings | Run for 30 s | Chat 4 / Chat 2 (controller) |
| P1 | `World/ChargeShrine.cs:192` | 40 "Failed getting triangles" errors while charging | Stand in a charge shrine 4 s | Chat 5 |
| P2 | `Gameplay/Enemy.cs:253` | 32 kinematic velocity warnings | Spawn/kill enemies | Chat 1 |
| P2 | `GameDirector.cs:2432` | per-frame stage-timer string | Runtime profile | Chat 1 |
| P2 | `World/ShopNpc.cs:230` | per-frame `Camera.main` | Runtime profile | Chat 5 |
| P2 | `World/ShopNpc.cs` / stall | NPC sword clips the counter | Inspect close-up | Chat 5 |
| P2 | `Gameplay/GameDirector.cs` forge/keystone/summoner/drake remnants | 164 static hits; ElementalDrake subscribed | Code audit | Chat 1 |
| P2 | `Core/StageTimeline.cs:44-52` | objective schedule still fires JungleCamp/Drake/RiftPit | Run 90/150/300 s | Chat 6 |
| P2 | `Systems/GameSettings.cs` | `Fullscreen` and `Prefix` unwired | Code audit | Chat 3 |
| P2 | `PlayerController` downhill slide | speed 6.75 -> 2.90 downhill | Slide down a ramp | Chat 4 |
| P2 | `Resources/Monsters*` | duplicated skeleton FBXs (~43 MB of 152 MB build) | Build report | Chat 7 / Chat 2 |
| P2 | `.gitignore` | `Screenshots/` not ignored | `git status` | Chat 8 |
