---
name: rift-unity-gates
description: The standard RiftSurvivors verification gates - headless compile, EditMode test suite, a fixed Play-Mode probe that uses SkinnedMeshRenderer/MeshFilter (never MeshRenderer.sharedMesh), and screenshot audit rules. Use before claiming any change is done.
---

# Rift Unity gates

Run in this order and never skip a gate.

## 1. Headless compile

```powershell
unity run C:\Users\PC\Projects\RiftSurvivors --timeout 900 --log-file .\Logs\gate.log --no-tail -- -executeMethod RiftSurvivors.EditorTools.ProjectSetup.SetupProject
Select-String -Path .\Logs\gate.log -Pattern 'error CS|Compilation failed|project setup complete'
```

Require: `project setup complete` and no `error CS`.

## 2. EditMode suite

```powershell
unity test C:\Users\PC\Projects\RiftSurvivors --mode EditMode --output .\Logs\test-results.xml --timeout 600
```

Require: 100% passed, 0 failed. A stale XML from an earlier run is NOT a result - delete it first.

## 3. Play-Mode probe

- Open `Assets/Scenes/RiftSurvivors.unity` FIRST (never an untitled scene).
- Check `Get-Process Unity` first - one instance only.
- Mesh checks use `SkinnedMeshRenderer.sharedMesh` or `MeshFilter.sharedMesh`.
  **`MeshRenderer.sharedMesh` does not exist** - that mistake has failed a probe before.
- Warm any new eval script in Edit Mode before entering Play Mode, because a fresh eval
  compilation triggers a domain reload that stops Play Mode.
- Log exact values, not just "ok".

## 4. Screenshot audit

- Capture at 1920x1080 (Game view pinned to 1920x1080).
- Inspect EVERY screenshot with the vision model before claiming a visual pass.
- Check: pink materials, floating/sunken props, clipped text, overlapping panels, muddy lighting.

## 5. Build

```powershell
unity build C:\Users\PC\Projects\RiftSurvivors --target StandaloneWindows64 --output .\Build\RiftSurvivors.exe --allow-dirty-build --timeout 900
```

Require `Build Successful`. Then commit only when all gates are green.
