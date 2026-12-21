using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>User settings persisted in PlayerPrefs and applied to audio/renderer.</summary>
    public static class GameSettings
    {
        public static float Master = 1f;
        public static float Music = 0.32f;
        public static float Sfx = 1f;
        public static int PixelScale = 1; // index into PixelStage sizes
        public static bool Fullscreen;

        // Camera and presentation extras (0.5-3, 6-18, toggles, 0-2 color index).
        public static float Sensitivity = 1f;
        public static float CameraDistance = 10f;
        public static bool DamageNumbers = true;
        public static bool Speedometer = true;
        public static int TelegraphColorIndex;
        /// <summary>Master switch for item offers, toggled from the Unlocks shop.</summary>
        public static bool ItemDrops = true;

        /// <summary>PlayerPrefs key prefix; tests can use a different one so real user prefs are not polluted.</summary>
        public static string Prefix = "Rift.";

        static string KeyMaster => Prefix + "Master";
        static string KeyMusic => Prefix + "Music";
        static string KeySfx => Prefix + "Sfx";
        static string KeyPixel => Prefix + "Pixel";
        static string KeyFullscreen => Prefix + "Fullscreen";
        static string KeySensitivity => Prefix + "Sensitivity";
        static string KeyCameraDistance => Prefix + "CameraDistance";
        static string KeyDamageNumbers => Prefix + "DamageNumbers";
        static string KeySpeedometer => Prefix + "Speedometer";
        static string KeyTelegraph => Prefix + "TelegraphColor";
        static string KeyItemDrops => Prefix + "ItemDrops";

        public static void Load()
        {
            Master = PlayerPrefs.GetFloat(KeyMaster, 1f);
            Music = PlayerPrefs.GetFloat(KeyMusic, 0.32f);
            Sfx = PlayerPrefs.GetFloat(KeySfx, 1f);
            PixelScale = PlayerPrefs.GetInt(KeyPixel, 1);
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, 0) == 1;

            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 1f), 0.5f, 3f);
            CameraDistance = Mathf.Clamp(PlayerPrefs.GetFloat(KeyCameraDistance, 10f), 6f, 18f);
            DamageNumbers = PlayerPrefs.GetInt(KeyDamageNumbers, 1) == 1;
            Speedometer = PlayerPrefs.GetInt(KeySpeedometer, 1) == 1;
            TelegraphColorIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyTelegraph, 0), 0, 2);
            ItemDrops = PlayerPrefs.GetInt(KeyItemDrops, 1) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(KeyMaster, Master);
            PlayerPrefs.SetFloat(KeyMusic, Music);
            PlayerPrefs.SetFloat(KeySfx, Sfx);
            PlayerPrefs.SetInt(KeyPixel, PixelScale);
            PlayerPrefs.SetInt(KeyFullscreen, Fullscreen ? 1 : 0);

            PlayerPrefs.SetFloat(KeySensitivity, Mathf.Clamp(Sensitivity, 0.5f, 3f));
            PlayerPrefs.SetFloat(KeyCameraDistance, Mathf.Clamp(CameraDistance, 6f, 18f));
            PlayerPrefs.SetInt(KeyDamageNumbers, DamageNumbers ? 1 : 0);
            PlayerPrefs.SetInt(KeySpeedometer, Speedometer ? 1 : 0);
            PlayerPrefs.SetInt(KeyTelegraph, Mathf.Clamp(TelegraphColorIndex, 0, 2));
            PlayerPrefs.SetInt(KeyItemDrops, ItemDrops ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void Apply(Audio.AudioDirector audio, Fx.PixelStage stage)
        {
            AudioListener.volume = Master;
            if (audio != null)
            {
                audio.SetMusicVolume(Music);
                audio.SetSfxVolume(Sfx);
            }
            if (stage != null) stage.SetLevel(PixelScale);
            Screen.fullScreen = Fullscreen;
        }

        public static string[] Labels = { "MASTER VOLUME", "MUSIC VOLUME", "SFX VOLUME", "PIXEL SCALE", "FULLSCREEN" };

        public static string ValueLabel(int index)
        {
            return index switch
            {
                0 => Mathf.RoundToInt(Master * 100) + "%",
                1 => Mathf.RoundToInt(Music * 100) + "%",
                2 => Mathf.RoundToInt(Sfx * 100) + "%",
                3 => PixelScale switch { 0 => "LOW", 1 => "MEDIUM", _ => "HIGH" },
                _ => Fullscreen ? "ON" : "OFF"
            };
        }

        /// <summary>Adjusts the setting at index by delta (-1/1). Returns true when it changed.</summary>
        public static bool Adjust(int index, int delta)
        {
            switch (index)
            {
                case 0: Master = Mathf.Clamp01(Master + delta * 0.1f); return true;
                case 1: Music = Mathf.Clamp01(Music + delta * 0.1f); return true;
                case 2: Sfx = Mathf.Clamp01(Sfx + delta * 0.1f); return true;
                case 3: PixelScale = Mathf.Clamp(PixelScale + delta, 0, 2); return true;
                case 4: Fullscreen = !Fullscreen; return true;
                default: return false;
            }
        }
    }
}
