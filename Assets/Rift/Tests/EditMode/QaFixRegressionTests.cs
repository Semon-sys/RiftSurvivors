using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiftSurvivors.Tests.EditMode
{
    /// <summary>
    /// Permanent regression coverage for Operation Total Fix:
    /// all 10 class models, terrain analytic/collider sync, level-up queue drain,
    /// downhill crouch-slide acceleration on gentle slopes, zero LoL hits,
    /// 4-tab settings + ResetToDefaults, ChargeShrine submesh indexing,
    /// BossPortal bounds, ShopNpc count and StageTimeline purity.
    /// </summary>
    public sealed class QaFixRegressionTests
    {
        [Test]
        public void AllTenClassesResolveValidModels()
        {
            Assert.AreEqual(10, CharacterDatabase.All.Count, "expected 10 playable classes");
            for (int i = 0; i < CharacterDatabase.All.Count; i++)
            {
                CharacterDefinition def = CharacterDatabase.All[i];
                string modelName = ModelLibrary.CharacterModelFor(def.Id, out Color? _);
                Assert.IsFalse(string.IsNullOrEmpty(modelName), def.Id + " mapped to empty model name");
                Assert.IsTrue(ModelLibrary.HasModel(modelName), def.Id + " -> " + modelName + " missing from Resources");

                GameObject spawned = ModelLibrary.Spawn(modelName, null, Vector3.zero, 1f, null);
                try
                {
                    Assert.IsNotNull(spawned, def.Id + " spawned null");
                    Assert.Greater(spawned.GetComponentsInChildren<Renderer>(true).Length, 0,
                        def.Id + " has no renderers");
                }
                finally
                {
                    if (spawned != null) Object.DestroyImmediate(spawned);
                }
            }
        }

        [Test]
        public void TerrainFieldRebuildSyncsTerrainBuilderCollidersUnderPointZeroFive()
        {
            var root = new GameObject("TerrainSyncTest");
            try
            {
                TerrainBuilder builder = TerrainBuilder.Create(root.transform);
                TerrainField.Rebuild(795716);
                Physics.SyncTransforms();

                var rng = new System.Random(42);
                float half = TerrainField.WorldSize * 0.5f - 8f;
                int hits = 0;
                float maxError = 0f;
                string worstInfo = "";
                for (int i = 0; i < 100; i++)
                {
                    float x = (float)(rng.NextDouble() * 2 - 1) * half;
                    float z = (float)(rng.NextDouble() * 2 - 1) * half;
                    float expected = TerrainField.SampleHeight(x, z);
                    if (!Physics.Raycast(new Vector3(x, 260f, z), Vector3.down, out RaycastHit hit, 420f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    hits++;
                    float err = Mathf.Abs(hit.point.y - expected);
                    if (err > maxError)
                    {
                        maxError = err;
                        worstInfo = $"hit={hit.collider.name} parent={hit.collider.transform.parent?.name} at=({x:F1},{z:F1}) hitY={hit.point.y:F2} expY={expected:F2} seed={TerrainField.CurrentSeed}";
                    }
                }
                Assert.Greater(hits, 90, "expected terrain collider hits across map");
                Assert.Less(maxError, 0.05f, "analytic height vs collider max error " + maxError + " " + worstInfo);
                Assert.NotNull(builder);
            }
            finally
            {
                Object.DestroyImmediate(root);
                TerrainField.Rebuild(0);
            }
        }

        [Test]
        public void DownhillCrouchSlideAcceleratesEvenOnTenDegreeSlope()
        {
            float maxSpeed = new PlayerStats().MoveSpeed;
            float slope = 10f * Mathf.Deg2Rad;
            Vector3 normal = new Vector3(Mathf.Sin(slope), Mathf.Cos(slope), 0f);
            Vector3 vel = new Vector3(maxSpeed, 0f, 0f);
            const float dt = 0.02f;

            for (int i = 0; i < 30; i++) // 0.6s downhill
                vel = PlayerController.StepMegabonkHorizontal(vel, Vector2.zero,
                    Vector3.forward, Vector3.right, maxSpeed, true, true, false, normal, dt);

            Assert.Greater(vel.magnitude, maxSpeed * 1.15f,
                "10-deg downhill crouch-slide must accelerate past walk speed, got " + vel.magnitude);
        }

        [Test]
        public void LevelUpQueueDrainsCleanlyToZero()
        {
            var xp = new XpSystem();
            xp.Add(400);
            int pending = xp.PendingLevelUps;
            Assert.Greater(pending, 0);
            for (int i = 0; i < pending; i++) xp.ConsumeLevelUp();
            Assert.AreEqual(0, xp.PendingLevelUps);
        }

        [Test]
        public void ZeroLoLTermsInRuntimeScripts()
        {
            string[] terms =
            {
                "AbilityRunner", "AbilityBarView", "ChampionKit", "Summoner", "Keystone",
                "Forge", "Recall", "DrakeDirector", "ElementalDrake", "JungleCamp",
                "StealthBrush", "RiftPit", "AbilityHaste", "PixelScale"
            };
            string root = Path.Combine(Application.dataPath, "Rift", "Scripts");
            var hits = new List<string>();
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) == "MegaQaSuite.cs") continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (string term in terms)
                    {
                        if (lines[i].IndexOf(term, StringComparison.Ordinal) < 0) continue;
                        hits.Add(Path.GetFileName(file) + ":" + (i + 1) + " [" + term + "]");
                        break;
                    }
                }
            }
            Assert.AreEqual(0, hits.Count, "Remaining LoL/PixelScale hits: " + string.Join(", ", hits));
        }

        [Test]
        public void ZeroBilinearTexturesUnderArtTexturesAndUi()
        {
            string[] roots =
            {
                Path.Combine(Application.dataPath, "Rift", "Resources", "Art", "Textures"),
                Path.Combine(Application.dataPath, "Rift", "Resources", "Art", "UI")
            };
            var bad = new List<string>();
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string meta in Directory.GetFiles(root, "*.png.meta", SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(meta);
                    if (text.Contains("filterMode: 1") || text.Contains("filterMode: 2"))
                        bad.Add(Path.GetFileName(meta));
                }
            }
            Assert.AreEqual(0, bad.Count, "Non-Point textures: " + string.Join(", ", bad));
        }

        [Test]
        public void ChargeShrineProgressStepsEmitZeroErrors()
        {
            bool prevIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            ChargeShrine shrine = null;
            try
            {
                shrine = ChargeShrine.Create(Vector3.zero, null, false);
                MethodInfo setSteps = typeof(ChargeShrine).GetMethod("SetProgressSteps",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(setSteps);
                LogAssert.ignoreFailingMessages = false;
                for (int i = 0; i <= 40; i++)
                    setSteps.Invoke(shrine, new object[] { i });
            }
            finally
            {
                LogAssert.ignoreFailingMessages = prevIgnore;
                if (shrine != null) Object.DestroyImmediate(shrine.gameObject);
            }
        }

        [Test]
        public void BossPortalBoundsHeightUnderSixUnits()
        {
            bool prevIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            BossPortal portal = null;
            try
            {
                portal = BossPortal.Create(Vector3.zero, null);
                Bounds bounds = default;
                bool has = false;
                foreach (Renderer r in portal.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (!has) { bounds = r.bounds; has = true; }
                    else bounds.Encapsulate(r.bounds);
                }
                Assert.IsTrue(has);
                Assert.LessOrEqual(bounds.size.y, 6f, "BossPortal height must be <= 6u, got " + bounds.size.y);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = prevIgnore;
                if (portal != null) Object.DestroyImmediate(portal.gameObject);
            }
        }

        [Test]
        public void WorldSpawnerSpawnsExactlyTwoShopNpcs()
        {
            bool prevIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            GameObject world = null;
            try
            {
                world = WorldSpawner.SpawnAll(null, new Rect(-60f, -60f, 120f, 120f), 112233);
                Assert.AreEqual(2, world.GetComponentsInChildren<ShopNpc>(true).Length,
                    "expected 2 shops per run (gold + item)");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = prevIgnore;
                if (world != null) Object.DestroyImmediate(world);
                TerrainField.Rebuild(0);
            }
        }

        [Test]
        public void SettingsViewHasFourTabsAndResetDefaults()
        {
            var canvasGo = new GameObject("SettingsTestCanvas", typeof(Canvas));
            try
            {
                var view = new SettingsView();
                view.Build(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                Assert.AreEqual(4, view.TabCount);
                for (int t = 0; t < 4; t++)
                {
                    view.SelectTab(t);
                    Assert.AreEqual(t, view.ActiveTab);
                    Assert.GreaterOrEqual(view.CurrentTabRowCount, 5);
                }
                GameSettings.DisplayMode = 0;
                view.ClickResetDefaults();
                Assert.AreEqual(2, GameSettings.DisplayMode);
                Assert.IsFalse(GameSettings.Fullscreen);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void StageTimelineHasNoObjectiveEventApi()
        {
            Assert.IsNull(typeof(StageTimeline).GetMethod("ConsumeObjective"),
                "ConsumeObjective must be removed with Zero-LoL purge");
        }
    }
}
