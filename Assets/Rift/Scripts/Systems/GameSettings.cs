using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>
    /// All persisted user settings across the 4 Settings tabs (GAMEPLAY, VIDEO, AUDIO, CONTROLS).
    /// Stored in PlayerPrefs under <see cref="Prefix"/> and applied live via <see cref="Apply"/>.
    /// </summary>
    public static class GameSettings
    {
        public static readonly (int Width, int Height, string Label)[] Resolutions =
        {
            (1280, 720, "1280x720"),
            (1600, 900, "1600x900"),
            (1920, 1080, "1920x1080"),
            (2560, 1440, "2560x1440")
        };

        public static readonly int[] FpsCaps = { 60, 120, 144, 165, 0 }; // 0 = UNLIMITED
        public static readonly float[] UiScales = { 0.85f, 1.0f, 1.15f };

        // ---- GAMEPLAY
        public static bool DamageNumbers = true;
        public static bool Speedometer = true;
        public static bool FpsCounter;
        public static bool ShowStageTimer = true;
        public static bool ShowMinimap = true;
        public static float ScreenShake = 1f;
        public static bool HighSpeedFovKick = true;
        public static int MinimapZoom = 1; // 0 = CLOSE, 1 = NORMAL, 2 = WIDE

        // ---- VIDEO
        public static int DisplayMode = 2; // 0 = FULLSCREEN, 1 = BORDERLESS, 2 = WINDOWED
        public static int ResolutionIndex = 1; // 1600x900 default
        public static int FpsCap = 144;
        public static bool VSync;
        public static float BaseFov = 75f; // 65..105
        public static int Shadows = 2; // 0 = OFF, 1 = LOW, 2 = HIGH
        public static int UiScale = 1; // 0 = 85%, 1 = 100%, 2 = 115%

        /// <summary>Live fullscreen flag wired directly to <see cref="DisplayMode"/> and Screen.fullScreenMode.</summary>
        public static bool Fullscreen
        {
            get => DisplayMode != 2;
            set => DisplayMode = value ? 0 : 2;
        }

        // ---- AUDIO
        public static float Master = 1f;
        public static float Music = 0.32f;
        public static float Sfx = 1f;
        public static bool MasterMuted;
        public static bool MusicMuted;
        public static bool SfxMuted;
        public static bool UiClickSounds = true;
        public static bool MuteWhenUnfocused;

        // ---- CONTROLS
        public static float Sensitivity = 1f; // 0.2..3.0
        public static bool InvertY;
        public static float CameraDistance = 10f; // 4.5..12.0 (clamped cleanly by camera)
        public static bool CrouchSlideToggle; // false = HOLD, true = TOGGLE
        public static bool ScrollWheelBhop = true;

        // ---- MISC
        public static int TelegraphColorIndex;
        /// <summary>Master switch for item offers, toggled from the Unlocks shop.</summary>
        public static bool ItemDrops = true;

        /// <summary>PlayerPrefs key prefix; tests can override it so user prefs are not polluted.</summary>
        public static string Prefix = "Rift.";

        static string Key(string name) => Prefix + name;

        public static void Load()
        {
            DamageNumbers = PlayerPrefs.GetInt(Key("DamageNumbers"), 1) == 1;
            Speedometer = PlayerPrefs.GetInt(Key("Speedometer"), 1) == 1;
            FpsCounter = PlayerPrefs.GetInt(Key("FpsCounter"), 0) == 1;
            ShowStageTimer = PlayerPrefs.GetInt(Key("ShowStageTimer"), 1) == 1;
            ShowMinimap = PlayerPrefs.GetInt(Key("ShowMinimap"), 1) == 1;
            ScreenShake = Mathf.Clamp01(PlayerPrefs.GetFloat(Key("ScreenShake"), 1f));
            HighSpeedFovKick = PlayerPrefs.GetInt(Key("HighSpeedFovKick"), 1) == 1;
            MinimapZoom = Mathf.Clamp(PlayerPrefs.GetInt(Key("MinimapZoom"), 1), 0, 2);

            int legacyFullscreen = PlayerPrefs.GetInt(Key("Fullscreen"), 0);
            DisplayMode = Mathf.Clamp(PlayerPrefs.GetInt(Key("DisplayMode"), legacyFullscreen == 1 ? 0 : 2), 0, 2);
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(Key("ResolutionIndex"), 1), 0, Resolutions.Length - 1);
            FpsCap = PlayerPrefs.GetInt(Key("FpsCap"), 144);
            VSync = PlayerPrefs.GetInt(Key("VSync"), 0) == 1;
            BaseFov = Mathf.Clamp(PlayerPrefs.GetFloat(Key("BaseFov"), 75f), 65f, 105f);
            Shadows = Mathf.Clamp(PlayerPrefs.GetInt(Key("Shadows"), 2), 0, 2);
            UiScale = Mathf.Clamp(PlayerPrefs.GetInt(Key("UiScale"), 1), 0, 2);

            Master = Mathf.Clamp01(PlayerPrefs.GetFloat(Key("Master"), 1f));
            Music = Mathf.Clamp01(PlayerPrefs.GetFloat(Key("Music"), 0.32f));
            Sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(Key("Sfx"), 1f));
            MasterMuted = PlayerPrefs.GetInt(Key("MasterMuted"), 0) == 1;
            MusicMuted = PlayerPrefs.GetInt(Key("MusicMuted"), 0) == 1;
            SfxMuted = PlayerPrefs.GetInt(Key("SfxMuted"), 0) == 1;
            UiClickSounds = PlayerPrefs.GetInt(Key("UiClickSounds"), 1) == 1;
            MuteWhenUnfocused = PlayerPrefs.GetInt(Key("MuteWhenUnfocused"), 0) == 1;

            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Key("Sensitivity"), 1f), 0.2f, 3f);
            InvertY = PlayerPrefs.GetInt(Key("InvertY"), 0) == 1;
            CameraDistance = Mathf.Clamp(PlayerPrefs.GetFloat(Key("CameraDistance"), 10f), 4.5f, 12f);
            CrouchSlideToggle = PlayerPrefs.GetInt(Key("CrouchSlideToggle"), 0) == 1;
            ScrollWheelBhop = PlayerPrefs.GetInt(Key("ScrollWheelBhop"), 1) == 1;

            TelegraphColorIndex = Mathf.Clamp(PlayerPrefs.GetInt(Key("TelegraphColor"), 0), 0, 2);
            ItemDrops = PlayerPrefs.GetInt(Key("ItemDrops"), 1) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(Key("DamageNumbers"), DamageNumbers ? 1 : 0);
            PlayerPrefs.SetInt(Key("Speedometer"), Speedometer ? 1 : 0);
            PlayerPrefs.SetInt(Key("FpsCounter"), FpsCounter ? 1 : 0);
            PlayerPrefs.SetInt(Key("ShowStageTimer"), ShowStageTimer ? 1 : 0);
            PlayerPrefs.SetInt(Key("ShowMinimap"), ShowMinimap ? 1 : 0);
            PlayerPrefs.SetFloat(Key("ScreenShake"), Mathf.Clamp01(ScreenShake));
            PlayerPrefs.SetInt(Key("HighSpeedFovKick"), HighSpeedFovKick ? 1 : 0);
            PlayerPrefs.SetInt(Key("MinimapZoom"), Mathf.Clamp(MinimapZoom, 0, 2));

            PlayerPrefs.SetInt(Key("DisplayMode"), Mathf.Clamp(DisplayMode, 0, 2));
            PlayerPrefs.SetInt(Key("Fullscreen"), Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Key("ResolutionIndex"), Mathf.Clamp(ResolutionIndex, 0, Resolutions.Length - 1));
            PlayerPrefs.SetInt(Key("FpsCap"), FpsCap);
            PlayerPrefs.SetInt(Key("VSync"), VSync ? 1 : 0);
            PlayerPrefs.SetFloat(Key("BaseFov"), Mathf.Clamp(BaseFov, 65f, 105f));
            PlayerPrefs.SetInt(Key("Shadows"), Mathf.Clamp(Shadows, 0, 2));
            PlayerPrefs.SetInt(Key("UiScale"), Mathf.Clamp(UiScale, 0, 2));

            PlayerPrefs.SetFloat(Key("Master"), Mathf.Clamp01(Master));
            PlayerPrefs.SetFloat(Key("Music"), Mathf.Clamp01(Music));
            PlayerPrefs.SetFloat(Key("Sfx"), Mathf.Clamp01(Sfx));
            PlayerPrefs.SetInt(Key("MasterMuted"), MasterMuted ? 1 : 0);
            PlayerPrefs.SetInt(Key("MusicMuted"), MusicMuted ? 1 : 0);
            PlayerPrefs.SetInt(Key("SfxMuted"), SfxMuted ? 1 : 0);
            PlayerPrefs.SetInt(Key("UiClickSounds"), UiClickSounds ? 1 : 0);
            PlayerPrefs.SetInt(Key("MuteWhenUnfocused"), MuteWhenUnfocused ? 1 : 0);

            PlayerPrefs.SetFloat(Key("Sensitivity"), Mathf.Clamp(Sensitivity, 0.2f, 3f));
            PlayerPrefs.SetInt(Key("InvertY"), InvertY ? 1 : 0);
            PlayerPrefs.SetFloat(Key("CameraDistance"), Mathf.Clamp(CameraDistance, 4.5f, 12f));
            PlayerPrefs.SetInt(Key("CrouchSlideToggle"), CrouchSlideToggle ? 1 : 0);
            PlayerPrefs.SetInt(Key("ScrollWheelBhop"), ScrollWheelBhop ? 1 : 0);

            PlayerPrefs.SetInt(Key("TelegraphColor"), Mathf.Clamp(TelegraphColorIndex, 0, 2));
            PlayerPrefs.SetInt(Key("ItemDrops"), ItemDrops ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Restores every setting to its factory default and persists it.</summary>
        public static void ResetToDefaults()
        {
            DamageNumbers = true;
            Speedometer = true;
            FpsCounter = false;
            ShowStageTimer = true;
            ShowMinimap = true;
            ScreenShake = 1f;
            HighSpeedFovKick = true;
            MinimapZoom = 1;

            DisplayMode = 2;
            ResolutionIndex = 1;
            FpsCap = 144;
            VSync = false;
            BaseFov = 75f;
            Shadows = 2;
            UiScale = 1;

            Master = 1f;
            Music = 0.32f;
            Sfx = 1f;
            MasterMuted = false;
            MusicMuted = false;
            SfxMuted = false;
            UiClickSounds = true;
            MuteWhenUnfocused = false;

            Sensitivity = 1f;
            InvertY = false;
            CameraDistance = 10f;
            CrouchSlideToggle = false;
            ScrollWheelBhop = true;

            TelegraphColorIndex = 0;
            ItemDrops = true;
            Save();
        }

        public static FullScreenMode TargetFullScreenMode => DisplayMode switch
        {
            0 => FullScreenMode.ExclusiveFullScreen,
            1 => FullScreenMode.FullScreenWindow,
            _ => FullScreenMode.Windowed
        };

        public static float MinimapPixelsPerUnit => MinimapZoom switch
        {
            0 => 0.62f,
            2 => 0.26f,
            _ => 0.42f
        };

        public static float UiScaleFactor => UiScales[Mathf.Clamp(UiScale, 0, UiScales.Length - 1)];

        public static void Apply(Audio.AudioDirector audio)
        {
            AudioListener.volume = MasterMuted ? 0f : Mathf.Clamp01(Master);
            if (audio != null)
            {
                audio.SetMusicVolume(MusicMuted ? 0f : Mathf.Clamp01(Music));
                audio.SetSfxVolume(SfxMuted ? 0f : Mathf.Clamp01(Sfx));
            }

            FullScreenMode mode = TargetFullScreenMode;
            Screen.fullScreenMode = mode;
            Screen.fullScreen = Fullscreen;
            if (!Application.isBatchMode && !Application.isEditor)
            {
                var res = Resolutions[Mathf.Clamp(ResolutionIndex, 0, Resolutions.Length - 1)];
                Screen.SetResolution(res.Width, res.Height, mode);
            }

            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FpsCap <= 0 ? -1 : FpsCap;
            QualitySettings.shadows = Shadows switch
            {
                0 => ShadowQuality.Disable,
                1 => ShadowQuality.HardOnly,
                _ => ShadowQuality.All
            };
        }

        public static string DisplayModeLabel => DisplayMode switch
        {
            0 => "FULLSCREEN",
            1 => "BORDERLESS",
            _ => "WINDOWED"
        };

        public static string ResolutionLabel =>
            Resolutions[Mathf.Clamp(ResolutionIndex, 0, Resolutions.Length - 1)].Label;

        public static string FpsCapLabel => FpsCap <= 0 ? "UNLIMITED" : FpsCap.ToString();

        public static string ShadowsLabel => Shadows switch
        {
            0 => "OFF",
            1 => "LOW",
            _ => "HIGH"
        };

        public static string UiScaleLabel => UiScale switch
        {
            0 => "85%",
            2 => "115%",
            _ => "100%"
        };

        public static string MinimapZoomLabel => MinimapZoom switch
        {
            0 => "CLOSE",
            2 => "WIDE",
            _ => "NORMAL"
        };
    }
}
