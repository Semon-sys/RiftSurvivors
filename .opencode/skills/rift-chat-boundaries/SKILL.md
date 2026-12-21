---
name: rift-chat-boundaries
description: Enforces RiftSurvivors folder ownership across the 8 OpenCode chats and the zero-League-of-Legends invariant. Use before editing any file in the project or when a task seems to cross into another chat's files.
---

# Rift chat boundaries

Read `Docs/CONTRACTS.md` for the live ownership table.

## Rules

- Edit only files owned by your chat. If a fix needs another chat's file, write a request in
  `Docs/CONTRACTS.md` (or tell the human) instead of editing it.
- Minimal glue calls in `GameDirector.cs` are the only allowed exception, and they must be
  agreed in `Docs/CONTRACTS.md`.
- One Unity instance per project. Check `Get-Process Unity` before running the CLI or Editor.
- Never delete `Temp/UnityLockfile`.

## Zero-League-of-Legends invariant

The game is a pure Megabonk-style 3D retro action roguelike. It must NOT contain:
Ability Bar, Champion Kits, Summoner Spells, Keystones, AbilityHaste, Forge/Recall, Drakes,
Jungle Camps, Stealth Brush or Rift Pit.

When you find a leftover, remove it (or report it to the owning chat). Original names and
assets only - never copy League of Legends content.
