---
name: rift-art-style
description: The RiftSurvivors visual style guide - native resolution, point-filtered pixel textures, y=0 pivots, URP Lit/SimpleLit only, and the chunky low-poly warrior proportions. Use when creating, importing or reviewing any model, texture or material.
---

# Rift art style

## Rendering

- Native resolution: `Camera.main.targetTexture == null`. No screen downscaling
  (`PixelStage` stays disabled). The pixel look comes from assets, not from a low-res frame.
- Textures: `FilterMode.Point`, no compression blur, 64-128 px pixel art.
- URP `Lit` or `SimpleLit` only (plus Unlit for ink shells / UI). Never a pink/error shader:
  check `material.shader.name` when importing.

## Models

- Pivot at the feet: lowest vertex `y = 0`. Forward axis `+Z`. Height ~1.8u for characters.
- Low-poly, flat-shaded, chunky proportions in the style of the `SM_WarriorKnight` warrior:
  oversized head/weapon silhouette, short legs, readable from the third-person camera.
- No colliders on visuals; set layer 2 (Ignore Raycast) for decorative instances.

## Textures

- BaseColor + Emission (+ optional MaskMap). Hard-edged pixels, no gradients with noise.
- Palette: saturated jewel tones on dark slate for UI; bright sunlit greens/sands for the world.

## Checklist before handing over

1. `y = 0` pivot, `+Z` forward, ~1.8u tall.
2. Shader is URP Lit/SimpleLit/Unlit - not pink.
3. FilterMode.Point on every texture.
4. Reads clearly at gameplay camera distance.
