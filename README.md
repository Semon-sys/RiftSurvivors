# RIFT SURVIVORS

A 3D horde-survival roguelike for Unity 6 (URP), in the spirit of Megabonk: you auto-fire, the horde closes in, you level up and pick upgrades. Built end-to-end by an AI agent - every object is a Unity primitive, no art assets.

## Play

- **WASD / Arrow keys** - move (camera-relative)
- **Space / Left Shift** - dash (brief invulnerability)
- Auto-fire locks onto the nearest enemy

Survive waves of chasers, swarms, brutes and the ring-firing **Warden**. Collect lime XP shards, level up, choose one of three upgrades (keys **1/2/3**). Higher waves spawn faster and hit harder.

## Core loop (implemented)

1. Move and dash through a 3D arena while the camera follows.
2. Enemies spawn in a ring around the player and chase you on the XZ plane.
3. Your weapon auto-targets the nearest enemy; projectiles collide by distance, with pierce, crit and homing variants.
4. Kills drop XP orbs that magnetize and level you up.
5. Level-up pauses the game and offers 3 weighted upgrades from a pool of 14.
6. Warden elites every 30s fire radial bullet rings.
7. Death shows stats, saves your best kill count and reboots with **R**.

## Architecture

```
Assets/Rift/
  Scripts/
    Core/        pure logic, unit-tested: XpSystem, WaveDirector, UpgradePool, PlayerStats
    Gameplay/    GameDirector (run orchestration), PlayerController (CharacterController), Enemy, CameraRig
    Fx/          Juice (shake/hit-stop), Palette, PrimitiveFactory (emissive URP materials)
    Audio/       AudioDirector
    UI/          Hud (menu, HUD, level-up cards, game over)
    GameBootstrap.cs  builds the entire scene at runtime
  Editor/        ProjectSetup (scene + player settings)
  Tests/EditMode unit tests for the pure logic
  Resources/Audio/  synthesized SFX + music
```

The scene `Assets/Scenes/RiftSurvivors.unity` contains one object with `GameBootstrap`; everything else is built when you press Play.

## Commands

```powershell
# Rebuild the scene headlessly / compile check
unity run . -- -executeMethod RiftSurvivors.EditorTools.ProjectSetup.SetupProject

# Unit tests
unity test . --mode EditMode

# Windows build
unity build . --target StandaloneWindows64 --output ./Build/RiftSurvivors.exe
```
