# RIFT SURVIVORS - PLAYTEST & QA CHECKLIST

The gate order every RiftSurvivors change must pass. Run from the project root.
A stale report file is never a result - delete it first.

## 0. Preflight

- One Unity instance per project: `Get-Process Unity` must show no Editor on the project
  (the licensing/auth broker alone is fine).
- `git status` + `git log -1`: know exactly what tree you are testing.
- Dirty work from another chat is NOT your baseline: verify in a clean worktree
  (`git worktree add ../RiftSurvivors-qa <sha> --detach`) when the main tree is busy.

## 1. Headless compile

```powershell
unity run <project> --timeout 900 --log-file .\Logs\gate.log --no-tail -- -executeMethod RiftSurvivors.EditorTools.ProjectSetup.SetupProject
Select-String -Path .\Logs\gate.log -Pattern 'error CS|Compilation failed|project setup complete'
```

Require `project setup complete` and zero `error CS`.

## 2. EditMode suite

```powershell
unity test <project> --mode EditMode -o .\Logs\editmode.xml --timeout 600 -- -nographics
```

Require 100% passed, 0 failed. `Assets/Rift/Tests/EditMode/PivotVerificationTests.cs`
guards native resolution, restyled-model geometry/shaders, LoL leftovers, shop stock,
`RebuildRunStats` safety and `StageSnapshot` integrity.

## 3. Live Play-Mode audit

```powershell
unity test <project> --mode PlayMode -o .\Logs\playmode.xml --timeout 600
```

Do NOT pass `-nographics`; the audit renders frames. The probe
(`Assets/Rift/Tests/PlayMode/LiveAuditProbe.cs` + `LiveAuditTests.cs`) boots
`Assets/Scenes/RiftSurvivors.unity` and logs `[LIVE-AUDIT]` lines with exact numbers:
native resolution, real-mouse EventSystem, per-model mesh/vertex/shader/bone data,
0.4s bone delta, two fresh run seeds with distinct POI/terrace hashes, LoL leftover
counts, shop NPC count, bunnyhop chain cap, single-hop distance, t=10s spawn pacing
and console error/warning counts.

Mesh rules: use `SkinnedMeshRenderer.sharedMesh` or `MeshFilter.sharedMesh`.
`MeshRenderer` has no `sharedMesh`.

Reports: `Logs/qa_live_audit.txt`; screenshots: `Logs/qa_screens/*.png`
(rendered into a 1920x1080 RenderTexture, so full resolution even in batch mode).

## 4. Screenshot audit

Inspect EVERY screenshot before claiming a visual pass. Required set:
`qa_main_menu.png`, `qa_char_select.png`, `qa_gameplay_blocky.png`,
`qa_npc_shrine_pot.png`, `qa_tab_stats.png`.

Check: pink/`Hidden/InternalErrorShader` materials, floating or sunken props,
turntable visibility behind the UI, clipped text, overlapping panels, muddy
lighting, unreadable ground noise.

## 5. Windows build

```powershell
unity build <project> --target StandaloneWindows64 --output .\Build\RiftSurvivors.exe --allow-dirty-build --timeout 900
```

Require `Build Finished, Result: Success` in the build log and a fresh
`Build/RiftSurvivors.exe`. The CLI may report exit code 1 for unrelated Editor-log
noise (e.g. `Curl error 42`) after a successful build - read the log, not just the code.

## 6. Repository hygiene + commit

- `git check-ignore -v Library Build Logs Temp` -> all ignored by `.gitignore`.
- Revert tracked settings churn a Unity run leaves behind (`Assets/Settings`,
  `ProjectSettings`) and delete `Assets/InitTestScene*.unity`.
- Commit only owned files. Never push a tree that failed step 1 or 2.

## Known open defects (audit of 2995293, 2026-12-22)

- Main menu button stack hides the turntable character.
- Character-select roster rows overflow/clip below their panel (only rows 9-10 visible).
- Ground texture reads as high-frequency noise; repeated speckle everywhere.
- Floating prop blocks in the air around the spawn clearing / shop.
- Shop keeper model clips through the stall counter.
- Enemies pile onto the player with no separation.
- `RiftPit` (1) and `StealthBrush` (4) still spawn; the zero-LoL invariant lists both.
- `Docs/CONTRACTS.md` is referenced by the boundary rules but does not exist.
- One POI pad is off the 1.25u terrace grid per run (e.g. BossPortal 8.593).
- Restyled FBX meshes import non-readable (`isReadable = false`); triangle counts
  cannot be audited and runtime mesh access is limited.
- `PrimitiveFactory` uses `Destroy` for primitive colliders, which logs errors when
  world objects are built in EditMode.
- Single hop at 2995293 travelled 11.28u (mission target < 9u) - Chat 4's movement
  pass reports 5.07u on the newer baseline.
