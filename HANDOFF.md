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
