using RiftSurvivors.Visuals;
using UnityEngine;

var terrain = Object.FindAnyObjectByType<TerrainBuilder>();
if (terrain == null) return "no terrain";
terrain.SetBiome(BiomeId.Desert);
return "biome " + terrain.Biome;
