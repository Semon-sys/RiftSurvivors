using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Audio
{
    /// <summary>
    /// Plays the generated WAVs from Resources/Audio with a pooled SFX voice set,
    /// pitch-randomized one-shots, an escalating XP pickup pitch and crossfading BGM.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const string DefaultMusicTrack = "bgm_forest";

        const int SfxVoiceCount = 8;
        const float MusicCrossfadeSeconds = 1.5f;
        const float XpStreakWindow = 0.55f;
        const float XpMaxSemitones = 8f;
        const float XpDecaySemitonesPerSecond = 10f;

        /// <summary>Legacy clip names used by existing call sites, mapped to the new generated set.</summary>
        static readonly Dictionary<string, string> LegacyAliases = new Dictionary<string, string>
        {
            { "shoot", "sfx_bonk_hit" },
            { "hit", "sfx_bonk_hit" },
            { "explode", "sfx_enemy_pop" },
            { "pickup", "sfx_xp_pickup" },
            { "levelup", "sfx_levelup" },
            { "dash", "sfx_jump" },
            { "hurt", "sfx_player_hurt" },
            { "gameover", "sfx_boss_roar" },
            { "music", "bgm_forest" },
        };

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] _sfxVoices = new AudioSource[SfxVoiceCount];

        AudioSource[] _musicSources;
        AudioSource _musicCurrent;
        AudioSource _musicPrevious;

        int _nextVoice;
        string _currentTrack = DefaultMusicTrack;
        float _musicVolume = 0.3f;
        float _musicPitch = 1f;
        float _sfxVolume = 1f;

        float _xpSemitones;
        float _lastXpTime = -100f;
        float _crossfade = 1f;
        bool _crossfading;

        void Awake()
        {
            for (int i = 0; i < SfxVoiceCount; i++)
            {
                AudioSource voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.volume = _sfxVolume;
                _sfxVoices[i] = voice;
            }

            _musicSources = new AudioSource[2];
            for (int i = 0; i < _musicSources.Length; i++)
            {
                AudioSource music = gameObject.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.loop = true;
                music.spatialBlend = 0f;
                music.volume = 0f;
                music.pitch = _musicPitch;
                _musicSources[i] = music;
            }
            _musicCurrent = _musicSources[0];
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // The XP pitch climbs while pickups are rapid, then falls back once they stop.
            if (_xpSemitones > 0f && Time.unscaledTime - _lastXpTime > XpStreakWindow)
                _xpSemitones = Mathf.Max(0f, _xpSemitones - XpDecaySemitonesPerSecond * dt);

            if (!_crossfading) return;

            _crossfade += dt / MusicCrossfadeSeconds;
            float t = Mathf.Clamp01(_crossfade);
            if (_musicCurrent != null) _musicCurrent.volume = _musicVolume * t;
            if (_musicPrevious != null) _musicPrevious.volume = _musicVolume * (1f - t);
            if (t < 1f) return;

            _crossfading = false;
            if (_musicPrevious == null) return;
            _musicPrevious.Stop();
            _musicPrevious.clip = null;
            _musicPrevious = null;
        }

        // ------------------------------------------------------------ public API

        public void Play(string name, float volume = 1f, float pitchJitter = 0.08f)
        {
            if (string.IsNullOrEmpty(name)) return;

            string clipName = ResolveName(name);
            AudioClip clip = LoadClip(clipName);
            if (clip == null) return;

            AudioSource voice = _sfxVoices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % SfxVoiceCount;

            float pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            if (clipName == "sfx_xp_pickup") pitch *= RegisterXpPickup();
            voice.pitch = Mathf.Clamp(pitch, 0.5f, 2.5f);
            voice.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>Plays the current (or default) music track.</summary>
        public void PlayMusic() => PlayMusic(_currentTrack);

        /// <summary>Loads "Audio/Music/&lt;track&gt;" from Resources and crossfades to it.</summary>
        public void PlayMusic(string trackName)
        {
            string track = ResolveTrack(trackName);
            if (track == _currentTrack && _musicCurrent != null && _musicCurrent.isPlaying && !_crossfading) return;

            AudioClip clip = LoadClip(track);
            if (clip == null) return;

            AudioSource incoming;
            if (_crossfading && _musicPrevious != null)
            {
                // A fade is already running: keep fading from whichever source is
                // louder and reuse the quieter one so three tracks never overlap.
                AudioSource outgoing = _musicCurrent.volume >= _musicPrevious.volume ? _musicCurrent : _musicPrevious;
                incoming = outgoing == _musicSources[0] ? _musicSources[1] : _musicSources[0];
                _musicPrevious = outgoing;
            }
            else
            {
                _musicPrevious = _musicCurrent;
                incoming = _musicCurrent == _musicSources[0] ? _musicSources[1] : _musicSources[0];
            }

            incoming.Stop();
            incoming.clip = clip;
            incoming.pitch = _musicPitch;
            incoming.volume = 0f;
            incoming.Play();

            _musicCurrent = incoming;
            _currentTrack = track;
            _crossfade = 0f;
            _crossfading = true;
        }

        public void SetMusicPitch(float pitch)
        {
            _musicPitch = Mathf.Clamp(pitch, 0.5f, 2f);
            for (int i = 0; i < _musicSources.Length; i++) _musicSources[i].pitch = _musicPitch;
        }

        public void SetMusicVolume(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            if (_crossfading) return; // Update applies the new level during the fade
            if (_musicCurrent != null) _musicCurrent.volume = _musicVolume;
            if (_musicPrevious != null) _musicPrevious.volume = 0f;
        }

        public void SetSfxVolume(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
            for (int i = 0; i < _sfxVoices.Length; i++)
                if (_sfxVoices[i] != null) _sfxVoices[i].volume = _sfxVolume;
        }

        // -------------------------------------------------------------- internals

        float RegisterXpPickup()
        {
            float now = Time.unscaledTime;
            if (now - _lastXpTime <= XpStreakWindow)
                _xpSemitones = Mathf.Min(XpMaxSemitones, _xpSemitones + 1f);
            else
                _xpSemitones = 0f;
            _lastXpTime = now;
            return Mathf.Pow(2f, _xpSemitones / 12f);
        }

        static string ResolveName(string name)
        {
            return LegacyAliases.TryGetValue(name, out string alias) ? alias : name;
        }

        static string ResolveTrack(string trackName)
        {
            if (string.IsNullOrEmpty(trackName)) return DefaultMusicTrack;
            string name = ResolveName(trackName);
            return name.StartsWith("bgm_") ? name : "bgm_" + name;
        }

        AudioClip LoadClip(string clipName)
        {
            if (_clips.TryGetValue(clipName, out AudioClip cached)) return cached;
            string folder = clipName.StartsWith("bgm_") ? "Audio/Music/" : "Audio/Sfx/";
            AudioClip clip = Resources.Load<AudioClip>(folder + clipName);
            _clips[clipName] = clip;
            return clip;
        }
    }
}
