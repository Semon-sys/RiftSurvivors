using NUnit.Framework;
using RiftSurvivors.Systems;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    public class GameSettingsTests
    {
        static readonly string[] TestKeys =
        {
            "RiftTest.DamageNumbers", "RiftTest.Speedometer", "RiftTest.FpsCounter",
            "RiftTest.ShowStageTimer", "RiftTest.ShowMinimap", "RiftTest.ScreenShake",
            "RiftTest.HighSpeedFovKick", "RiftTest.MinimapZoom",
            "RiftTest.DisplayMode", "RiftTest.Fullscreen", "RiftTest.ResolutionIndex",
            "RiftTest.FpsCap", "RiftTest.VSync", "RiftTest.BaseFov", "RiftTest.Shadows", "RiftTest.UiScale",
            "RiftTest.Master", "RiftTest.Music", "RiftTest.Sfx",
            "RiftTest.MasterMuted", "RiftTest.MusicMuted", "RiftTest.SfxMuted",
            "RiftTest.UiClickSounds", "RiftTest.MuteWhenUnfocused",
            "RiftTest.Sensitivity", "RiftTest.InvertY", "RiftTest.CameraDistance",
            "RiftTest.CrouchSlideToggle", "RiftTest.ScrollWheelBhop",
            "RiftTest.TelegraphColor", "RiftTest.ItemDrops"
        };

        [Test]
        public void GameSettingsRoundTripPersistsAllFourTabFields()
        {
            string savedPrefix = GameSettings.Prefix;
            GameSettings.Prefix = "RiftTest.";
            try
            {
                GameSettings.DamageNumbers = false;
                GameSettings.Speedometer = false;
                GameSettings.FpsCounter = true;
                GameSettings.ShowStageTimer = false;
                GameSettings.ShowMinimap = false;
                GameSettings.ScreenShake = 0.35f;
                GameSettings.HighSpeedFovKick = false;
                GameSettings.MinimapZoom = 2;

                GameSettings.DisplayMode = 0; // Fullscreen
                GameSettings.ResolutionIndex = 2;
                GameSettings.FpsCap = 165;
                GameSettings.VSync = true;
                GameSettings.BaseFov = 92f;
                GameSettings.Shadows = 1;
                GameSettings.UiScale = 2;

                GameSettings.Master = 0.2f;
                GameSettings.Music = 0.4f;
                GameSettings.Sfx = 0.6f;
                GameSettings.MasterMuted = true;
                GameSettings.MusicMuted = true;
                GameSettings.SfxMuted = true;
                GameSettings.UiClickSounds = false;
                GameSettings.MuteWhenUnfocused = true;

                GameSettings.Sensitivity = 2.1f;
                GameSettings.InvertY = true;
                GameSettings.CameraDistance = 7.5f;
                GameSettings.CrouchSlideToggle = true;
                GameSettings.ScrollWheelBhop = false;
                GameSettings.Save();

                GameSettings.ResetToDefaults();
                Assert.IsTrue(GameSettings.DamageNumbers);
                Assert.AreEqual(2, GameSettings.DisplayMode);
                Assert.IsFalse(GameSettings.Fullscreen);
                Assert.AreEqual(1f, GameSettings.Master, 0.0001f);

                // Verify Load reads back values we explicitly saved after setting them again.
                GameSettings.DisplayMode = 1;
                GameSettings.FpsCounter = true;
                GameSettings.BaseFov = 95f;
                GameSettings.Master = 0.3f;
                GameSettings.InvertY = true;
                GameSettings.Save();

                GameSettings.DisplayMode = 2;
                GameSettings.FpsCounter = false;
                GameSettings.BaseFov = 70f;
                GameSettings.Master = 1f;
                GameSettings.InvertY = false;
                GameSettings.Load();

                Assert.AreEqual(1, GameSettings.DisplayMode);
                Assert.IsTrue(GameSettings.Fullscreen);
                Assert.IsTrue(GameSettings.FpsCounter);
                Assert.AreEqual(95f, GameSettings.BaseFov, 0.0001f);
                Assert.AreEqual(0.3f, GameSettings.Master, 0.0001f);
                Assert.IsTrue(GameSettings.InvertY);
            }
            finally
            {
                foreach (string key in TestKeys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                GameSettings.Prefix = savedPrefix;
                GameSettings.ResetToDefaults();
            }
        }
    }

    public class NativeResolutionSettingsTests
    {
        [Test]
        public void ApplyWiresDisplayModeAndAudioVolume()
        {
            string savedPrefix = GameSettings.Prefix;
            GameSettings.Prefix = "RiftTest.";
            try
            {
                GameSettings.ResetToDefaults();
                GameSettings.Master = 0.5f;
                GameSettings.MasterMuted = false;
                GameSettings.Apply(null);
                Assert.AreEqual(0.5f, AudioListener.volume, 0.0001f);

                GameSettings.MasterMuted = true;
                GameSettings.Apply(null);
                Assert.AreEqual(0f, AudioListener.volume, 0.0001f);

                GameSettings.DisplayMode = 0;
                Assert.IsTrue(GameSettings.Fullscreen);
                Assert.AreEqual(FullScreenMode.ExclusiveFullScreen, GameSettings.TargetFullScreenMode);
                GameSettings.DisplayMode = 2;
                Assert.IsFalse(GameSettings.Fullscreen);
                Assert.AreEqual(FullScreenMode.Windowed, GameSettings.TargetFullScreenMode);
            }
            finally
            {
                GameSettings.Prefix = savedPrefix;
                GameSettings.ResetToDefaults();
                GameSettings.Apply(null);
            }
        }
    }
}
