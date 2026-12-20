using NUnit.Framework;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    public class GameSettingsTests
    {
        static readonly string[] TestKeys =
        {
            "RiftTest.Master", "RiftTest.Music", "RiftTest.Sfx", "RiftTest.Pixel", "RiftTest.Fullscreen"
        };

        [Test]
        public void GameSettingsRoundTripPersistsAllFields()
        {
            string savedPrefix = GameSettings.Prefix;
            float master = GameSettings.Master;
            float music = GameSettings.Music;
            float sfx = GameSettings.Sfx;
            int pixel = GameSettings.PixelScale;
            bool fullscreen = GameSettings.Fullscreen;
            GameSettings.Prefix = "RiftTest.";
            try
            {
                GameSettings.Master = 0.2f;
                GameSettings.Music = 0.4f;
                GameSettings.Sfx = 0.6f;
                GameSettings.PixelScale = 2;
                GameSettings.Fullscreen = true;
                GameSettings.Save();

                // Wipe the in-memory values back to their defaults before loading.
                GameSettings.Master = 1f;
                GameSettings.Music = 0.32f;
                GameSettings.Sfx = 1f;
                GameSettings.PixelScale = 1;
                GameSettings.Fullscreen = false;
                GameSettings.Load();

                Assert.AreEqual(0.2f, GameSettings.Master, 0.0001f);
                Assert.AreEqual(0.4f, GameSettings.Music, 0.0001f);
                Assert.AreEqual(0.6f, GameSettings.Sfx, 0.0001f);
                Assert.AreEqual(2, GameSettings.PixelScale);
                Assert.IsTrue(GameSettings.Fullscreen);
            }
            finally
            {
                foreach (string key in TestKeys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                GameSettings.Prefix = savedPrefix;
                GameSettings.Master = master;
                GameSettings.Music = music;
                GameSettings.Sfx = sfx;
                GameSettings.PixelScale = pixel;
                GameSettings.Fullscreen = fullscreen;
            }
        }
    }

    public class PixelStageTests
    {
        [Test]
        public void PixelStageSetLevelReleasesPreviousRenderTexture()
        {
            var cameraGo = new GameObject("TestCamera");
            try
            {
                Camera camera = cameraGo.AddComponent<Camera>();
                // Create() builds the RawImage-backed stage, binds it to the camera and sets level 1.
                PixelStage stage = PixelStage.Create(camera);
                try
                {
                    stage.SetLevel(0);
                    RenderTexture previous = stage.CurrentTexture;
                    Assert.IsTrue(previous != null);
                    Assert.AreEqual(180, previous.height);

                    stage.SetLevel(2);
                    Assert.IsTrue(previous == null, "the previous RenderTexture must be destroyed");
                    Assert.IsTrue(stage.CurrentTexture != null, "a new RenderTexture must be live");
                    Assert.AreNotSame(previous, stage.CurrentTexture);
                    Assert.AreEqual(405, stage.CurrentTexture.height);
                    Assert.AreSame(stage.CurrentTexture, camera.targetTexture);
                }
                finally
                {
                    Object.DestroyImmediate(stage.gameObject);
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraGo);
            }
        }
    }
}
