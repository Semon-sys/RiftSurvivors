# UI & MAP OVERHAUL CONTRACT (locked)

Baseline: HEAD `9eb4afc` (the prompt said `483a329` - one UI-sync pass ahead). `origin` = https://github.com/Semon-sys/RiftSurvivors (public). 184/184 EditMode tests.

## Custom warrior model

- **Source**: `C:\Users\PC\Documents\LowPolyWarrior\out\SM_WarriorKnight.fbx` (2.1 MB), plus `SM_WarriorKnight.glb`, `SM_WarriorKnight.blend`, textures `SM_WarriorKnight_BaseColor.png` / `_Emission.png` / `_MaskMap.png` (in `.fbm\` and `tex\`).
- Rig/clip tooling lives beside it (`warrior_rig.py`, `warrior_clips.py`, `warrior_anim.py`, `render_anims.py`), so the model is expected to be rigged with animation clips.
- **Source OpenCode session ID: not retrievable** - `opencode session list` returned no output on this PC. File path is the authoritative record.
- **Unity target**: `Assets/Rift/Resources/Art/Models/char_warrior_custom.*`
- Normalization: scale to ~1.8u tall, pivot at feet (`y = 0`), forward `+Z`, URP materials from the BaseColor texture (never pink).

## Megabonk visual reference breakdown (from Docs/reference/megabonk_0..2.jpg)

- **Panels/cards**: chunky dark slabs with thick near-black outlines, bright bevel edges, generous padding, strong drop shadows; text bold and high-contrast with a dark shadow.
- **Palette**: saturated jewel tones (emerald, sapphire, amethyst, gold) on dark slate; rarity hierarchy via border color + glow.
- **HUD**: corner-anchored compact widgets, big readable numbers, icons over text.
- **World**: bright sunlit stylized colors, chunky silhouettes, strong value contrast between ground and enemies.

## Map teardown plan

- Old generation (`Visuals/TerrainBuilder.cs` mesh + scatter, `Visuals/TerrainField.cs` height function) is replaced by a new `GenerativeMapBuilder` seeded per run.
- Compatibility kept for gameplay: `TerrainField.SampleHeight(x, z)`, `SampleNormal(x, z)`, `HeightAt(x, z)` alias, `Snap(Vector3)`, `WorldSize`.
- POI clearings are carved flat before placement so nothing floats or sinks.

## Ownership map

| Worker | Exclusive scope |
|---|---|
| swarm-ui-art-overhaul | `Tools/AssetGen/generate_ui_art.py`, `Assets/Rift/Resources/Art/UI/**`, `Assets/Rift/Scripts/UI/**` |
| swarm-generative-map | `Visuals/TerrainField.cs`, `Visuals/TerrainBuilder.cs`, `Core/GenerativeMapBuilder.cs` (new), `World/WorldSpawner.cs`, `World/DrakeDirector.cs`, `Tools/AssetGen/generate_textures.py`, `Resources/Art/Textures/**` |
| swarm-warrior-juice-fixes | `Resources/Art/Models/char_warrior_custom*`, `Content/CharacterDefinition.cs`, `Gameplay/GameDirector.cs`, `Fx/CombatFeedback.cs`, `Gameplay/PlayerController.cs`, `GameBootstrap.cs`, `Editor/ProjectSetup.cs` |
| swarm-tests-overhaul | `Tests/EditMode/**` (after the others land) |
