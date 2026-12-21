using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RiftSurvivors.Audio;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Polish-pass coverage: the deterministic generative map (POI carving, flat
    /// clearings, rideable interior slopes), the custom warrior model binding, the
    /// generated UI art manifest, the Forge craft + tome-preserving rebuild and the
    /// announcer's priority queue. Map checks rely on the generator being purely
    /// seed-driven, so the same seed always reproduces the exact same layout.
    /// </summary>
    public class GenerativeMapAndPolishTests
    {
        const float Eps = 0.0001f;

        // ------------------------------------------------------- generative map

        /// <summary>Order-sensitive hash of a 48x48 height sample grid over the whole arena.</summary>
        static ulong HashHeightmap(GenerativeMapBuilder builder, int resolution = 48)
        {
            const ulong offset = 1469598103934665603UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            float half = builder.WorldSize * 0.5f;
            for (int i = 0; i < resolution; i++)
            {
                float x = -half + 2f * half * i / (resolution - 1f);
                for (int j = 0; j < resolution; j++)
                {
                    float z = -half + 2f * half * j / (resolution - 1f);
                    long quantized = (long)System.Math.Round(builder.SampleHeight(x, z) * 1000.0);
                    hash ^= (ulong)quantized;
                    hash *= prime;
                }
            }
            return hash;
        }

        [Test]
        public void DifferentSeedsGenerateDifferentMaps()
        {
            var first = new GenerativeMapBuilder(12345);
            var second = new GenerativeMapBuilder(67890);

            Assert.AreNotEqual(HashHeightmap(first), HashHeightmap(second),
                "different seeds must not produce the same heightfield");

            Assert.AreEqual(first.Pois.Count, second.Pois.Count, "the POI set is the same size for every seed");
            bool poiMoved = false;
            for (int i = 0; i < first.Pois.Count; i++)
            {
                Assert.AreEqual(first.Pois[i].Name, second.Pois[i].Name, "POI order is stable across seeds");
                if ((first.Pois[i].Position - second.Pois[i].Position).sqrMagnitude > 0.0001f) poiMoved = true;
            }
            Assert.IsTrue(poiMoved, "at least one POI should move when the seed changes");
        }

        [Test]
        public void SameSeedIsDeterministic()
        {
            var first = new GenerativeMapBuilder(12345);
            var second = new GenerativeMapBuilder(12345);

            Assert.AreEqual(HashHeightmap(first), HashHeightmap(second),
                "the same seed must rebuild the exact same heightfield");
            Assert.AreEqual(first.Pois.Count, second.Pois.Count);
            for (int i = 0; i < first.Pois.Count; i++)
            {
                Assert.AreEqual(first.Pois[i].Name, second.Pois[i].Name);
                Assert.AreEqual(first.Pois[i].Position, second.Pois[i].Position,
                    "POI " + first.Pois[i].Name + " must land in the exact same spot");
                Assert.AreEqual(first.Pois[i].Radius, second.Pois[i].Radius);
            }
        }

        [Test]
        public void PoiClearingsAreFlatAndNavigable()
        {
            // Seed 707 gives a fully separated POI layout, so every clearing is a clean pad.
            var builder = new GenerativeMapBuilder(707);
            Assert.AreEqual(10, builder.Pois.Count, "spawn, five landmark POIs and four charge shrines");

            foreach (PoiPlacement poi in builder.Pois)
            {
                Assert.Less(Mathf.Abs(poi.Position.x), builder.WorldSize * 0.5f, poi.Name + " x is inside the arena");
                Assert.Less(Mathf.Abs(poi.Position.y), builder.WorldSize * 0.5f, poi.Name + " z is inside the arena");

                const int steps = 4;
                float maxSlope = 0f;
                for (int ix = -steps; ix <= steps; ix++)
                {
                    for (int iz = -steps; iz <= steps; iz++)
                    {
                        float offsetX = ix / (float)steps * poi.Radius * 0.5f;
                        float offsetZ = iz / (float)steps * poi.Radius * 0.5f;
                        if (offsetX * offsetX + offsetZ * offsetZ > poi.Radius * poi.Radius * 0.25f) continue;
                        Vector3 normal = builder.SampleNormal(poi.Position.x + offsetX, poi.Position.y + offsetZ);
                        maxSlope = Mathf.Max(maxSlope, Vector3.Angle(normal, Vector3.up));
                    }
                }
                Assert.Less(maxSlope, 15f,
                    poi.Name + " clearing should stay flat inside half its radius (max " + maxSlope + " deg)");
            }
        }

        [Test]
        public void PlayableTerrainSlopesAreRideable()
        {
            var builder = new GenerativeMapBuilder(707);
            const float radius = 50f;
            var slopes = new List<float>();
            for (float x = -radius; x <= radius; x += 1f)
            {
                for (float z = -radius; z <= radius; z += 1f)
                {
                    if (x * x + z * z >= radius * radius) continue;
                    slopes.Add(Vector3.Angle(builder.SampleNormal(x, z), Vector3.up));
                }
            }

            Assert.Greater(slopes.Count, 7000, "the interior sample grid should be dense");
            slopes.Sort();
            float p95 = slopes[Mathf.FloorToInt(slopes.Count * 0.95f)];
            Assert.Less(p95, 40f, "95% of the rideable interior should be under 40 degrees (p95 " + p95 + ")");
        }

        [Test]
        public void MapBuilderSeedAndWorldSizeDefaults()
        {
            var builder = new GenerativeMapBuilder(7);
            Assert.AreEqual(7, builder.Seed);
            Assert.AreEqual(168f, GenerativeMapBuilder.DefaultWorldSize, Eps);
            Assert.AreEqual(GenerativeMapBuilder.DefaultWorldSize, builder.WorldSize, Eps);
            Assert.GreaterOrEqual(builder.WorldSize, 160f, "the arena contract range starts at 160");
            Assert.LessOrEqual(builder.WorldSize, 180f, "the arena contract range ends at 180");
        }

        [Test]
        public void SampleNormalIsUnitLength()
        {
            var builder = new GenerativeMapBuilder(12345);
            for (int ix = -4; ix <= 4; ix++)
            {
                for (int iz = -4; iz <= 4; iz++)
                {
                    float x = ix * 12f;
                    float z = iz * 12f;
                    Vector3 normal = builder.SampleNormal(x, z);
                    Assert.AreEqual(1f, normal.magnitude, 0.001f, "normal at " + x + "," + z);
                }
            }
        }

        [Test]
        public void SampleNormalFacesUpward()
        {
            var builder = new GenerativeMapBuilder(12345);
            for (int ix = -4; ix <= 4; ix++)
            {
                for (int iz = -4; iz <= 4; iz++)
                {
                    float x = ix * 12f;
                    float z = iz * 12f;
                    Vector3 normal = builder.SampleNormal(x, z);
                    Assert.Greater(normal.y, 0f, "normal at " + x + "," + z + " should point up");
                    Assert.Less(Vector3.Angle(normal, Vector3.up), 90f, "normal at " + x + "," + z);
                }
            }
        }

        [Test]
        public void PoisContainTheRequiredNames()
        {
            string[] required = { "Spawn", "BossPortal", "DrakePit", "RiftPit", "JungleCamp1", "JungleCamp2" };
            var builder = new GenerativeMapBuilder(12345);

            foreach (string name in required)
            {
                bool found = false;
                for (int i = 0; i < builder.Pois.Count; i++)
                    if (builder.Pois[i].Name == name) found = true;
                Assert.IsTrue(found, "missing POI " + name);
            }

            Assert.AreEqual("Spawn", builder.Pois[0].Name, "the spawn pad is carved first");
            Assert.AreEqual(required.Length + 4, builder.Pois.Count, "four charge shrines round out the layout");
        }

        [Test]
        public void PoisDoNotOverlap()
        {
            var builder = new GenerativeMapBuilder(707);
            for (int i = 0; i < builder.Pois.Count; i++)
            {
                for (int j = i + 1; j < builder.Pois.Count; j++)
                {
                    PoiPlacement a = builder.Pois[i];
                    PoiPlacement b = builder.Pois[j];
                    float distance = Vector2.Distance(a.Position, b.Position);
                    Assert.Greater(distance, a.Radius + b.Radius,
                        a.Name + " (" + a.Radius + ") overlaps " + b.Name + " (" + b.Radius + ") at " + distance);
                }
            }
        }

        // ------------------------------------------------------------ terrain field

        [Test]
        public void TerrainFieldCurrentSeedFollowsRebuild()
        {
            try
            {
                TerrainField.Rebuild(4242);
                Assert.AreEqual(4242, TerrainField.CurrentSeed);
                Assert.AreEqual(GenerativeMapBuilder.DefaultWorldSize, TerrainField.WorldSize, Eps);

                TerrainField.Rebuild(-7);
                Assert.AreEqual(-7, TerrainField.CurrentSeed, "negative seeds are valid");
            }
            finally
            {
                TerrainField.Rebuild(0);
            }
            Assert.AreEqual(0, TerrainField.CurrentSeed, "the default field is restored for other tests");
        }

        [Test]
        public void HeightAtIsAnAliasOfSampleHeight()
        {
            try
            {
                TerrainField.Rebuild(31337);
                for (int i = 0; i < 12; i++)
                {
                    float x = i * 7.3f - 40f;
                    float z = i * -5.1f + 23f;
                    Assert.AreEqual(TerrainField.SampleHeight(x, z), TerrainField.HeightAt(x, z), 0f,
                        "the legacy alias must return the exact same height at " + x + "," + z);
                }
            }
            finally
            {
                TerrainField.Rebuild(0);
            }
        }

        // ---------------------------------------------------------------- content

        [Test]
        public void CustomWarriorModelLoadsAndIsBound()
        {
            Assert.AreEqual("Art/Models/char_warrior_custom", PlayerController.WarriorResourcePath);
            GameObject model = Resources.Load<GameObject>(PlayerController.WarriorResourcePath);
            Assert.IsNotNull(model, "char_warrior_custom.fbx must import into Resources");
            Assert.IsTrue(model.name.StartsWith("char_warrior_custom"), "unexpected asset name " + model.name);

            CharacterDefinition knight = CharacterDatabase.Get("knight");
            Assert.IsNotNull(knight, "the knight must exist for the warrior model to bind to");
            Assert.AreEqual("knight", knight.Id);
            Assert.AreSame(CharacterDatabase.All[0], knight, "the knight is the default roster entry");
        }

        // ------------------------------------------------------------------- UI

        [Test]
        public void UiArtAssetsLoadNonNull()
        {
            string[] names = { "panel_dark", "card_legendary", "bar_hp", "icon_gold", "icon_chest" };
            foreach (string name in names)
            {
                Texture2D texture = Resources.Load<Texture2D>("Art/UI/" + name);
                Assert.IsNotNull(texture, "Art/UI/" + name + ".png is missing from Resources");
                Assert.Greater(texture.width, 0);
                Assert.IsTrue(UiArt.Exists(name), name + " should also be visible through UiArt");
            }
        }

        [Test]
        public void UiArtSliceBordersAreConfigured()
        {
            try
            {
                Assert.AreEqual(new Vector4(18f, 18f, 18f, 18f), UiArt.BorderOf("panel_dark"));
                Assert.AreEqual(new Vector4(22f, 22f, 22f, 22f), UiArt.BorderOf("card_legendary"));
                Assert.AreEqual(Vector4.zero, UiArt.BorderOf("icon_gold"), "icons are full-rect sprites with no border");
                Assert.AreEqual(Vector4.zero, UiArt.BorderOf("not_an_asset"));

                Sprite sprite = UiArt.Load("panel_dark");
                Assert.IsNotNull(sprite);
                Assert.AreEqual("panel_dark", sprite.name);
            }
            finally
            {
                UiArt.ClearCache();
            }
        }

        // ----------------------------------------------------------------- forge

        [Test]
        public void ForgeResetAndTryCraftIntegration()
        {
            ForgeRecipe recipe = ForgeDatabase.All[0];
            Assert.IsNotNull(recipe);
            var owned = new List<string>(recipe.ComponentItemIds);
            const string spare = "plating";
            owned.Add(spare);
            int gold = recipe.GoldCost + 10;

            Assert.IsTrue(ForgeRunner.TryCraft(recipe, ref gold, owned));

            Assert.AreEqual(10, gold, "exactly the recipe cost is spent");
            Assert.AreEqual(2, owned.Count, "components are consumed and the result is appended");
            Assert.IsTrue(owned.Contains(recipe.ResultItemId), "the forged item is added");
            Assert.IsTrue(owned.Contains(spare), "an unrelated spare copy survives");
            for (int i = 0; i < recipe.ComponentItemIds.Length; i++)
                Assert.IsFalse(owned.Contains(recipe.ComponentItemIds[i]),
                    "component " + recipe.ComponentItemIds[i] + " is removed");

            // A tome-boosted stat must survive the post-craft pipeline rebuild: recompute
            // from items, then reapply the in-run tome layer exactly like the director does.
            CharacterDefinition character = CharacterDatabase.Get("knight");
            var items = new List<ItemDefinition> { ItemDatabase.Get(recipe.ResultItemId) };
            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 2 }
            };

            PlayerStats boosted = GameDirector.ApplyRunStatLayers(
                StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0), tomes, null);
            float expectedDamage = boosted.Damage;

            PlayerStats rebuilt = StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0);
            Assert.Less(rebuilt.Damage, expectedDamage, "the raw pipeline must not already carry the tome layer");

            GameDirector.ApplyRunStatLayers(rebuilt, tomes, null);
            Assert.AreEqual(expectedDamage, rebuilt.Damage, Eps, "the tome layer applies exactly once after the rebuild");
        }

        // ------------------------------------------------------------- announcer

        [Test]
        public void AllAnnouncerPriorityTriggersQueueCleanly()
        {
            var canvasGo = new GameObject("PolishAnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);
                string[] triggers =
                {
                    "BOSS SPAWNED", "BOSS SLAIN", "RIFT SOVEREIGN",
                    "STAGE CLEARED", "OVERTIME", "DRAKE SLAIN"
                };

                foreach (string trigger in triggers)
                {
                    view.Announce(trigger, "sub", Color.white);
                    int inFlight = view.PendingCount + (view.IsPlaying ? 1 : 0);
                    Assert.LessOrEqual(inFlight, 8, "the announcer queue is capped at eight");
                }

                Assert.AreEqual(triggers.Length, view.PendingCount);
                for (int i = 0; i < triggers.Length; i++)
                {
                    view.Tick(0f);
                    Assert.IsTrue(view.IsPlaying, "banner " + i + " should start");
                    Assert.AreEqual(triggers[i],
                        view.Root.Find("Title").GetComponent<Text>().text,
                        "banners play FIFO at index " + i);

                    view.Tick(AnnouncerView.BannerSeconds);
                    Assert.IsFalse(view.IsPlaying, "banner " + i + " should finish");
                }
                Assert.AreEqual(0, view.PendingCount, "every trigger played exactly once");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // ----------------------------------------------------------------- audio

        [Test]
        public void AudioDirectorLegacyAliasesResolveToShippedClips()
        {
            Assert.IsTrue(typeof(MonoBehaviour).IsAssignableFrom(typeof(AudioDirector)),
                "AudioDirector is still a Unity component");

            FieldInfo field = typeof(AudioDirector).GetField("LegacyAliases",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "AudioDirector.LegacyAliases is the legacy name mapping");
            var aliases = field.GetValue(null) as Dictionary<string, string>;
            Assert.IsNotNull(aliases);

            Assert.AreEqual("sfx_bonk_hit", aliases["shoot"]);
            Assert.AreEqual("sfx_bonk_hit", aliases["hit"]);
            Assert.AreEqual("sfx_enemy_pop", aliases["explode"]);
            Assert.AreEqual("sfx_xp_pickup", aliases["pickup"]);
            Assert.AreEqual("sfx_levelup", aliases["levelup"]);
            Assert.AreEqual("sfx_jump", aliases["dash"]);
            Assert.AreEqual("sfx_player_hurt", aliases["hurt"]);
            Assert.AreEqual("sfx_boss_roar", aliases["gameover"]);
            Assert.AreEqual("bgm_forest", aliases["music"]);

            foreach (KeyValuePair<string, string> pair in aliases)
            {
                string folder = pair.Value.StartsWith("bgm_") ? "Audio/Music/" : "Audio/Sfx/";
                Assert.IsNotNull(Resources.Load<AudioClip>(folder + pair.Value),
                    "legacy alias " + pair.Key + " -> " + pair.Value + " must ship in Resources");
            }
        }
    }
}
