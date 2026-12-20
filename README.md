# RIFT SURVIVORS

A 3D horde-survival roguelike for Unity 6 (URP), in the spirit of Megabonk: you auto-fire, the horde closes in, you level up and pick upgrades. Built end-to-end by an AI agent on a procedurally generated forest/mountain world.

The player is a low-poly knight by [KayKit](https://kaylousberg.itch.io/kaykit-adventurers) (CC0), with Idle / Run / Attack / Hit / Death animations driven by an AnimatorController generated from the FBX's 76 clips. Enemies are animated KayKit skeletons (Warrior, Minion, Rogue, Mage - CC0) with per-monster generated AnimatorControllers, styled after Megabonk's chunky cartoon monsters without copying its copyrighted designs.

## Play

- **WASD / Arrow keys** - move (camera-relative, momentum-based)
- **Space** - jump (coyote time + jump buffering)
- **Left Shift** - dash (brief invulnerability)
- **Right mouse drag** - orbit camera · **Scroll** - zoom · **Q / E** - rotate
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

## Megabonk-style systems

- **Weapons** - Bolt, Cleave, Orbit, Nova, Burst and Aura archetypes, 8 levels each, auto-attacking, up to 5 slots
- **Items** - 30 passive items across 4 rarities, including four Tomes (Might/Haste/Vitality/Greed), with stat, proc (lifesteal, chain, explode, thorns) and synergy effects
- **Mixed offers** - level-ups roll new weapons, weapon levels, items and stat upgrades; reroll (**R**) and banish (**B**) once each per run
- **Loot** - XP shards, silver pots, hearts and chests (every 30 kills and from bosses)
- **Elites & bosses** - gold-tinted elite variants and a Golem boss every 60 seconds
- **Characters** - 8 playable characters (Knight, Ranger, Mage, Berserker, Cleric, Ninja, Gunslinger, Druid) with different stats (pick with 1-8 on the menu)
- **Meta progression** - Silver persists between runs and buys permanent Might/Vitality/Haste tome upgrades on the summary screen
- **Quests** - six quests tracked across runs, each paying Silver once
- **World** - three biome variants rebuilt each run (Verdant Ruins / Crystal Canyon / Ashen Wastes), jump pads you can launch off, and upgrade shrines scattered on the map
- **Retro look** - world rendered at 480x270 with point filtering then upscaled (pixelated), point-filtered character textures, crisp UI on top
- **Camera & UI** - tight orbit/zoom follow camera with terrain-aware collision, floating damage numbers, pause menu (Esc)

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
  Editor/        ProjectSetup (scene + player settings), KnightSetup (FBX import + AnimatorController)
  Tests/EditMode unit tests for the pure logic
  Resources/Audio/  synthesized SFX + music
  Resources/Knight/ KayKit knight model + texture (CC0)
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
