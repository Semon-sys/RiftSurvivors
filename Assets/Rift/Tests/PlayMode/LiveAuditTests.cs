using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Live Play-Mode audit: boots the real game scene and measures native resolution,
    /// mouse input, model geometry/shaders, bone animation, LoL leftovers, shop NPCs,
    /// per-run map seeds, bunnyhop speed and ten-second spawn pacing - capturing the
    /// five audit screenshots along the way. Numbers are logged, never assumed.
    /// </summary>
    public class LiveAuditTests
    {
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) _errors.Add(condition);
            else if (type == LogType.Warning) _warnings.Add(condition);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _errors.Clear();
            _warnings.Clear();
            Application.logMessageReceived += OnLog;
            LiveAuditProbe.Reset();
            yield return LiveAuditProbe.LoadGameScene();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= OnLog;
            LiveAuditProbe.ResetTimeScale();
            string report = LiveAuditProbe.Flush(TestContext.CurrentContext.Test.Name);
            Debug.Log("[LIVE-AUDIT] report=" + report);
            yield return null;
        }

        void AuditConsoleTail()
        {
            LiveAuditProbe.Log("CONSOLE errors=" + _errors.Count + " warnings=" + _warnings.Count);
            for (int i = 0; i < Mathf.Min(5, _errors.Count); i++)
                LiveAuditProbe.Log("CONSOLE error[" + i + "]=" + _errors[i]);
            for (int i = 0; i < Mathf.Min(5, _warnings.Count); i++)
                LiveAuditProbe.Log("CONSOLE warn[" + i + "]=" + _warnings[i]);
            Assert.AreEqual(0, _errors.Count, "Play Mode logged errors");
        }

        // ------------------------------------------------------------------ menu

        [UnityTest]
        public IEnumerator T1_MenuIsNativeResolutionWithRealMouseInput()
        {
            LiveAuditProbe.AuditNativeResolution();
            LiveAuditProbe.AuditMouseInput();

            Camera camera = Camera.main;
            Assert.IsNotNull(camera);
            Assert.IsNull(camera.targetTexture, "the world camera must render straight to the screen");
            Assert.IsNotNull(EventSystem.current, "the HUD builds an EventSystem");
            Assert.IsNotNull(EventSystem.current.GetComponent<InputSystemUIInputModule>(),
                "mouse input must go through the Input System module, not the legacy one");
            Assert.IsNotNull(Object.FindFirstObjectByType<GraphicRaycaster>(), "the canvas needs a GraphicRaycaster");

            yield return LiveAuditProbe.Capture("qa_main_menu.png");
            AuditConsoleTail();
        }

        [UnityTest]
        public IEnumerator T2_CharacterSelectRenders()
        {
            GameDirector director = LiveAuditProbe.Director;
            Assert.IsNotNull(director);
            LiveAuditProbe.InvokePrivate(director, "ShowMenuScreen", UiScreen.Characters);
            yield return null;
            yield return null;

            yield return LiveAuditProbe.Capture("qa_char_select.png");
            AuditConsoleTail();
        }

        // ----------------------------------------------------------------- seeds

        [UnityTest]
        public IEnumerator T3_TwoFreshRunsGenerateDifferentMaps()
        {
            GameDirector director = LiveAuditProbe.Director;
            Assert.IsNotNull(director);

            LiveAuditProbe.InvokePrivate(director, "StartRun");
            yield return null;
            yield return null;
            LiveAuditProbe.RunFingerprint first = LiveAuditProbe.FingerprintCurrentRun();
            LiveAuditProbe.Log("RUN1 " + first);
            int aligned = CountFlatPois();
            LiveAuditProbe.Log("RUN1 poiFlat=" + aligned + "/" + TerrainField.Current.Pois.Count);

            LiveAuditProbe.InvokePrivate(director, "StartRun");
            yield return null;
            yield return null;
            LiveAuditProbe.RunFingerprint second = LiveAuditProbe.FingerprintCurrentRun();
            LiveAuditProbe.Log("RUN2 " + second);

            Assert.AreNotEqual(first.Seed, second.Seed, "each run rolls a fresh seed");
            Assert.AreNotEqual(first.Pois, second.Pois, "POI coordinates must differ between runs");
            Assert.AreNotEqual(first.HeightHash, second.HeightHash, "terrace heights must differ between runs");
            AuditConsoleTail();
        }

        static int CountFlatPois()
        {
            int flat = 0;
            foreach (PoiPlacement poi in TerrainField.Current.Pois)
            {
                Vector3 normal = TerrainField.SampleNormal(poi.Position.x, poi.Position.y);
                float center = TerrainField.SampleHeight(poi.Position.x, poi.Position.y);
                float rim = TerrainField.SampleHeight(poi.Position.x + poi.Radius * 0.5f, poi.Position.y);
                bool level = normal.y > 0.999f && Mathf.Abs(rim - center) < 0.05f;
                if (level) flat++;
                else LiveAuditProbe.Log("PAD poi=" + poi.Name + " normalY=" + normal.y.ToString("F4") +
                                        " delta=" + (rim - center).ToString("F3"));
            }
            return flat;
        }

        // ---------------------------------------------------------------- models

        [UnityTest]
        public IEnumerator T4_ModelsRenderWithoutPinkShadersAndAnimate()
        {
            int pink = LiveAuditProbe.AuditModel("char_warrior_custom");
            GameObject[] restyled = Resources.LoadAll<GameObject>("Art/ModelsRestyled");
            LiveAuditProbe.Log("MODELS restyledCount=" + restyled.Length);
            foreach (GameObject model in restyled)
            {
                pink += LiveAuditProbe.AuditModel(model.name);
                Assert.AreEqual("Art/ModelsRestyled/" + model.name, RiftSurvivors.Fx.ModelLibrary.ModelPath(model.name),
                    model.name + " must resolve through the restyled set");
            }
            Assert.AreEqual(0, pink, "no model may use Hidden/InternalErrorShader");

            SkinnedMeshRenderer animated = null;
            foreach (SkinnedMeshRenderer renderer in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer.bones == null || renderer.bones.Length == 0) continue;
                if (animated == null || renderer.bones.Length > animated.bones.Length) animated = renderer;
            }
            Assert.IsNotNull(animated, "the menu turntable must show a skinned warrior");
            yield return LiveAuditProbe.MeasureBoneDelta(animated.gameObject, "menuWarrior", 0.4f);
            AuditConsoleTail();
        }

        // ------------------------------------------------------- world and shops

        [UnityTest]
        public IEnumerator T5_RunWorldSpawnsNoRetiredLolEntitiesAndBothShops()
        {
            GameDirector director = LiveAuditProbe.Director;
            Assert.IsNotNull(director);
            LiveAuditProbe.InvokePrivate(director, "StartRun");
            yield return null;
            yield return new WaitForSeconds(1f);

            LiveAuditProbe.AuditLolAndShopCounts();
            Assert.AreEqual(0, LiveAuditProbe.CountTypeByName("ElementalDrake"), "no elemental drakes in a run");
            Assert.AreEqual(0, LiveAuditProbe.CountTypeByName("JungleCamp"), "no jungle camps in a run");
            Assert.GreaterOrEqual(LiveAuditProbe.CountType<ShopNpc>(), 2, "both shop keepers stand in the spawn clearing");

            ShopNpc shop = Object.FindFirstObjectByType<ShopNpc>();
            Assert.IsNotNull(shop);
            float nearestShrine = NearestDistance<ChargeShrine>(shop.transform.position);
            float nearestPot = NearestDistance<BreakablePot>(shop.transform.position);
            LiveAuditProbe.Log("SHOP nearestChargeShrine=" + nearestShrine.ToString("F1") + "u nearestPot=" + nearestPot.ToString("F1") + "u");

            yield return new WaitForSeconds(1.5f);
            yield return LiveAuditProbe.Capture("qa_gameplay_blocky.png");

            LiveAuditProbe.FrameCamera(shop.transform.position + Vector3.up * 1.4f, new Vector3(0f, 2.6f, -5.2f));
            yield return null;
            yield return null;
            yield return LiveAuditProbe.Capture("qa_npc_shrine_pot.png");
            AuditConsoleTail();
        }

        static float NearestDistance<T>(Vector3 point) where T : Component
        {
            float best = float.MaxValue;
            foreach (T component in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
                best = Mathf.Min(best, Vector3.Distance(point, component.transform.position));
            return best;
        }

        // --------------------------------------------------------- hop + pacing

        [UnityTest]
        public IEnumerator T6_BhopChainIsCappedAndTenSecondPacingIsSane()
        {
            GameDirector director = LiveAuditProbe.Director;
            Assert.IsNotNull(director);
            LiveAuditProbe.InvokePrivate(director, "StartRun");
            yield return null;
            yield return new WaitForSeconds(0.5f);

            PlayerController player = director.Player;
            Assert.IsNotNull(player);
            player.SetInvulnerable(120f);
            player.Stats.XpGain = 0f; // keep the run from pausing on level-up offers while measuring

            LiveAuditProbe.AuditBhopChain(player);
            Assert.LessOrEqual(player.HopSpeedMultiplier, PlayerController.MaxHopSpeedMultiplier + 0.001f,
                "the hop chain never exceeds its ceiling");

            yield return LiveAuditProbe.MeasureSingleJump(player);
            yield return LiveAuditProbe.MeasureTenSecondPacing(director);

            TabStatsData stats = (TabStatsData)LiveAuditProbe.InvokePrivateResult(director, "BuildTabStats");
            LiveAuditProbe.Hud.SetTabOverlay(true, stats);
            yield return null;
            yield return null;
            yield return LiveAuditProbe.Capture("qa_tab_stats.png");
            LiveAuditProbe.Hud.SetTabOverlay(false, default);
            AuditConsoleTail();
        }
    }
}
