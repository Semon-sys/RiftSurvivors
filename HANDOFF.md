# HANDOFF - cross-chat state

Ownership, Unity lock rule and public interfaces live in `Docs/CONTRACTS.md`.
Fusion contracts live in `Docs/LOL_FUSION_CONTRACT.md`; map/UI in `Docs/UI_AND_MAP_OVERHAUL_CONTRACT.md`.

## Current state (Chat 1)

- Branch `main`, HEAD `f43b647`. QA worktree: `C:\Users\PC\Projects\RiftSurvivors-qa` (`qa/chat8-live-audit`).
- Last verified gates: full-source Roslyn compile **clean** (runtime/Editor/tests).
- Last executed EditMode count: **201** (before the Clean Slate pass). The current suite has not been executed since - your Editor must be out of Play Mode for `unity test`.
- Windows build: last successful `Build\RiftSurvivors.exe` predates the Clean Slate pass.

## Architectural decisions

1. `GameDirector.RebuildRunStats()` is the single stat source. Never call `Player.RecomputeStats()` directly.
2. `StageSnapshot` preserves run state across stage transitions.
3. Native resolution: `Camera.main.targetTexture == null`; `PixelStage` is disabled by default.
4. Weapon firing goes through `WeaponRunner.TryFire(weapon, WeaponFireContext)`; the legacy archetype switch is only a fallback.
5. Enemies/projectiles/pickups are pooled (`Systems/ObjectPool<T>`) and proximity is queried through `Systems/SpatialHashGrid`.
6. One Unity instance per project at a time. Check `Get-Process Unity` first.

## Breaking-contract notes for Chats 2-8

- `WorldObjective` no longer binds to player ability/summoner events (LoL purge). Weapon damage must call each objective's public `TakeDamage`.
- `ModelLibrary.LoadModel` prefers `Art/ModelsRestyled/` then `Art/Models/`; use `HasModel` / `ModelPath` for diagnostics.
- `PlayerController`: `SetInvulnerable(float)` is public; `MaxHopSpeedMultiplier = 2.2`, `SlopeLimit = 50`, `JumpSpeed = 10.5`.

## Queued for Chat 8 pre-merge audit

- Re-run the EditMode suite (Play Mode must be off) and update the count above.
- Live jump/ramp/horde probes from `Docs` gate checklists.
- Vision audit of the 5 Clean Slate screenshots (none captured yet).
- Push `main` to GitHub (last push blocked by the stored credential - use GitHub Desktop).

## Chat 8 QA audit (2026-12-22, HEAD `bb0f8b9`)

Status: **PASS** (pre-merge gate)

- EditMode: **190/190 passed** (`Logs/final_editmode_bb0.xml`) - includes the 8 pivot tests and the re-anchored hop test.
- Live Play-Mode audit: **6/6 passed**, 0 console errors/warnings (`Logs/final_playmode_bb0.xml`).
  - Native resolution: `Camera.main.targetTexture == null`.
  - Real mouse: `EventSystem` + `InputSystemUIInputModule` (default actions) + `GraphicRaycaster`.
  - LoL leftovers: AbilityBar/ChampionKit/SummonerSpell/Keystone/ElementalDrake/JungleCamp/StealthBrush/RiftPit = **0**; shop NPCs = **2**.
  - Two fresh runs: distinct seeds and POI/terrace hashes; 10/10 POIs on the 1.25u grid.
  - Single hop **5.70u < 9u**; bhop chain 1.05x -> 1.98x over 14 hops (cap 2.2x).
  - t=10s pacing: spawn interval 1.908s, speed scale 0.813, 1 enemy.
- Windows build: `Build\RiftSurvivors.exe` successful at this revision (`Build/RiftSurvivors.provenance.json`).
- Fixed by QA in `bb0f8b9`: `HitFlashDriver` created its `MaterialPropertyBlock` in a field initializer (live `CreateImpl` exception + teardown NRE) - now created in `Awake`; `BunnyhopAndPacingTests` re-anchored to live tuning after `JumpSpeed` 9.4 -> 10.5.
- Vision audit (5 screenshots at 1920x1080, inspected by the QA agent): menus, character select, run HUD, shop NPC and Tab stats render; no pink/error shaders. Open visual defects routed to owners: a floating magenta prop in the world, the OPERATIVES roster panel renders empty, the shop keeper sword clips the stall counter.
- Push: still blocked - GitHub reports 403 for `Semon-sys` (dry-run, `origin/main` `9eb4afc`). Use GitHub Desktop with a write-capable credential.
