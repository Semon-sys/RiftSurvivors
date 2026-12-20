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

        /// <summary>PlayerPrefs key prefix; tests can use a different one so real user prefs are not polluted.</summary>
        public static string Prefix = "Rift.";

        static string KeyMaster => Prefix + "Master";
        static string KeyMusic => Prefix + "Music";
        static string KeySfx => Prefix + "Sfx";
        static string KeyPixel => Prefix + "Pixel";
        static string KeyFullscreen => Prefix + "Fullscreen";

        public static void Load()
        {
            Master = PlayerPrefs.GetFloat(KeyMaster, 1f);
            Music = PlayerPrefs.GetFloat(KeyMusic, 0.32f);
            Sfx = PlayerPrefs.GetFloat(KeySfx, 1f);
            PixelScale = PlayerPrefs.GetInt(KeyPixel, 1);
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, 0) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(KeyMaster, Master);
            PlayerPrefs.SetFloat(KeyMusic, Music);
            PlayerPrefs.SetFloat(KeySfx, Sfx);
            PlayerPrefs.SetInt(KeyPixel, PixelScale);
            PlayerPrefs.SetInt(KeyFullscreen, Fullscreen ? 1 : 0);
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
