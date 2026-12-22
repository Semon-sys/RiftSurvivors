# Master Map Remix Contract

Status: **locked** for the low-poly Megabonk world (Chat 5 owns the map).
Files: `Assets/Rift/Scripts/Core/GenerativeMapBuilder.cs`, `Core/MasterMapSectors.cs`,
`Visuals/TerrainBuilder.cs`, `Visuals/TerrainField.cs`.

## 1. The world

| Property | Value |
| --- | --- |
| World size | `420 x 420` units, square, centred on the origin |
| Sectors | `3 x 3` master grid, each sector `140 x 140` units |
| Vertex grid | `3.5` unit spacing -> `120 x 120` quads -> `121 x 121` vertices |
| Meshes | 9 chunk meshes, one per sector (`Sector_0` .. `Sector_8`) |
| Playable area | disc of radius `190`; a sculpted mountain ring fills the square border outside it |

The sector at slot `4` (centre) is always the hub, `MasterMapSectors.All[0]`
("Sunlit Crossroads"). The eight outer slots are filled by the shuffled sources
`1..8`.

## 2. Seam rule (why any remix stitches)

Every sector edge eases to the canonical seam height `EdgeHeight = 0` over a
`14`-unit `SeamBlend` band. Because every source sector, at every rotation or
mirror, reaches the same height on its edge, any two sectors can be placed next
to each other. Measured worst-case seam delta: `~0.006 - 0.008` units
(gate: `< 0.05`).

The border mountain ring is added *after* the seamless interior and only outside
the playable disc, so it can never open a seam.

## 3. RemixConfig

`GenerativeMapBuilder.RemixConfig` is the complete description of one run's
remix and is the only thing a probe needs to reproduce a world:

```csharp
public struct RemixConfig
{
    public int RunSeed;                 // the run's seed
    public int WholeMapRotation;        // 0-3, counter-clockwise 90-degree quarters
    public bool MirrorX;                // whole-map mirror after rotation
    public bool MirrorZ;                // whole-map mirror after rotation
    public int[] OuterSectorPermutation; // 8 entries: source sector id per outer slot
    public int[] SectorTransforms;       // 9 entries: rotation (bits 0-1) + mirror (bit 2)
    public int[] SectorRotations { get; } // 9 entries: rotation quarters decoded from transforms
}
```

Rules:

- Slot order for `OuterSectorPermutation` is clockwise from the top-left:
  `{ 0, 1, 2, 5, 8, 7, 6, 3 }` (the hub, slot 4, is excluded).
- `SectorTransforms` is indexed by slot `0..8`; `transform & 3` is the rotation in
  quarters and `transform >= 4` mirrors the source on X before rotating.
- Master-to-world mapping: rotate by `WholeMapRotation`, then mirror X and/or Z.
- Same `RunSeed` -> identical `RemixConfig` -> identical heights and POIs.
  Different seeds must differ (`DifferentSeedsProduceDistinctRemixes`).
- The config is printed by `Describe()` and written into the run report.

## 4. POIs

POIs are the flat plaza pads authored in each sector. Roles are assigned after
the remix:

| Name | Count | Rule |
| --- | --- | --- |
| `Spawn` | 1 | hub centre plaza, at the world origin |
| `BossPortal` | 1 | plaza farthest from spawn |
| `ShopCamp1..5` | 5 | shuffled remaining plazas |
| `ShrinePad1..N` | rest | all other plazas |

Old names (`JungleCamp1/2`, `RiftPit`, `DrakePit`, `ChargeShrine`) no longer
exist. Gameplay code must look up POIs by these names or by `Pois` order, and
must handle a missing name (`Poi(name)` returns `default`).

Pads are applied last, after the mountain ring, so a pad at the mountain foot is
still perfectly flat (measured pad slope `0.0` degrees).

## 5. Sampling and rendering

- `SampleHeight(x, z)` and `SampleNormal(x, z)` interpolate the stored `121 x 121`
  grid over the **same triangle diagonal (`00-11`)** the chunk mesh uses. Do not
  add another interpolation path: the mesh, the collider and gameplay must share
  this one.
- Gate: a downward raycast on every chunk collider must match `SampleHeight`
  within `0.05` units.
- Materials are slope-based (Ground / Path / Rock) with world-scaled UVs and
  `FilterMode.Point` textures. Grass, path, rock and the border ring are chosen
  from the sampled normal, not from per-cell voxel types.
- `PathInfluence(x, z)` returns `0..1` worn-trail strength: the road valleys on
  every sector border plus each sector's curated internal roads. The spawner
  uses it to keep props off paths; the Tab overview uses it to draw roads.

## 6. Walkability

- `MaxWalkRise = 0.577 * 3.5 = 2.0195` units per grid step (30 degrees).
- Ramps are graded at or below that rise; slide runs are gentler.
- Connectivity is verified by flood fill from spawn; any unreachable pad is
  repaired by carving a graded corridor (corridors skip the plaza core).
- Gates: `AllPoisReachable() == true` and `ReachableFraction() >= 0.95`
  (typically `0.99+`).
- There are no voxel steps: along every sector-border road the height change
  between adjacent grid samples never exceeds `MaxWalkRise`.

## 7. Cross-chat invariants

- Camera: `farClipPlane = 550`; fog `110` -> `400`.
- Enemies spawn in a ring `24..42` units around the player; beyond `75` units
  they leash or reposition.
- Minimap: local radar at ~`125` units, Tab shows the full `420 x 420` overview.
- Zero League of Legends content: no Drakes, Jungle Camps, Stealth Brush or
  Rift Pit spawns, ever.
- Other chats must go through `TerrainField` (`SampleHeight`, `SampleNormal`,
  `WorldSize`, `Current`, `Pois`, `PathInfluence`). Do not reference chunk
  internals, voxel APIs (`TerraceStep`, `CellSize`, `CellsPerSide`,
  `CornerHeight`, `SurfaceAtCell`, `MapSurface`, `MapPath`) - they were removed.

## 8. Verification gates

| Gate | Requirement | Where |
| --- | --- | --- |
| Seams | max delta `< 0.05` across 10 seeds | `MasterMapRemixTests.AllNineSectorSeamsStitchCleanly` |
| Reachability | all POIs reachable, fraction `>= 0.95` | `MasterMapRemixTests.WholeRemixedMapIsAccessibleAndClimbable` |
| Variety | different seeds differ; same seed repeats | `MasterMapRemixTests.DifferentSeedsProduceDistinctRemixes` |
| Mesh match | raycast vs `SampleHeight` `< 0.05`, 9 chunks | `MasterMapRemixTests.SampleHeightMatchesExactMeshSurface` |
| No voxel cliffs | border roads rise `<= MaxWalkRise` | `MasterMapRemixTests.ZeroMinecraftVoxelCliffsOnWalkPaths` |
| Border ring | outer mean height `> inner + 4` | `TerrainFieldTests.MountainsRiseTowardsTheEdge` |
