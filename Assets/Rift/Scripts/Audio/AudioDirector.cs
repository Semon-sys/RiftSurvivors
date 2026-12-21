using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Audio
{
    /// <summary>
    /// Plays the generated WAVs from Resources/Audio with a pooled SFX voice set,
    /// per-cue rate limiting, pitch-randomized one-shots, an escalating XP pickup
    /// pitch, looping surface beds (slide whoosh, shrine hum) and crossfading BGM
    /// with light music ducking under the heaviest hits.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const string DefaultMusicTrack = "bgm_forest";

        /// <summary>Concurrent one-shot SFX voices; the pool steals the oldest under load.</summary>
        public const int SfxVoiceCount = 8;
        public const float DefaultCrossfadeSeconds = 1.5f;
        /// <summary>Default pitch spread is +/-6%, i.e. 0.94-1.06 as the design calls for.</summary>
        public const float DefaultPitchJitter = 0.06f;
        /// <summary>The volume sliders span this many decibels from silence-ish to full.</summary>
        public const float VolumeSliderRangeDb = 24f;

        const int MaxLoopVoices = 3;
        const float XpStreakWindow = 0.60f;
        const float XpMaxSemitones = 8f;
        const float XpDecaySemitonesPerSecond = 10f;
        const float DefaultCueCooldown = 0.02f;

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

        /// <summary>Per-cue minimum spacing so a 400-enemy horde cannot stack one sound.</summary>
        static readonly Dictionary<string, float> CueCooldowns = new Dictionary<string, float>
        {
            { "sfx_bonk_hit", 0.045f },
            { "sfx_crit_bonk", 0.045f },
            { "sfx_enemy_pop", 0.05f },
            { "sfx_xp_pickup", 0.03f },
            { "sfx_gold_pickup", 0.04f },
            { "sfx_silver_pickup", 0.04f },
            { "sfx_bhop_tick", 0.035f },
            { "sfx_pot_crack", 0.05f },
            { "sfx_pot_shatter", 0.08f },
            { "sfx_player_hurt", 0.12f },
        };

        /// <summary>Cues loud enough to briefly duck the music.</summary>
        static readonly HashSet<string> DuckCues = new HashSet<string>
        {
            "sfx_crit_bonk", "sfx_boss_roar", "sfx_nuke", "sfx_pot_shatter", "sfx_overtime_horn",
        };

        sealed class LoopVoice
        {
            public AudioSource Source;
            public float Level;
            public float FadeSpeed;
            public bool Stopping;
        }

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] _sfxVoices = new AudioSource[SfxVoiceCount];
        readonly float[] _voiceBusyUntil = new float[SfxVoiceCount];
        readonly Dictionary<string, float> _cueLastPlayed = new Dictionary<string, float>();
        readonly Dictionary<string, float> _cueCooldownOverrides = new Dictionary<string, float>();
        readonly Dictionary<string, LoopVoice> _loops = new Dictionary<string, LoopVoice>();
        readonly List<string> _finishedLoops = new List<string>();

        AudioSource[] _musicSources;
        AudioSource _musicCurrent;
        AudioSource _musicPrevious;

        string _currentTrack = DefaultMusicTrack;
        float _musicVolume = 0.3f;
        float _musicPitch = 1f;
        float _sfxVolume = 1f;

        float _xpSemitones;
        float _lastXpTime = -100f;
        float _crossfade = 1f;
        float _crossfadeSeconds = DefaultCrossfadeSeconds;
        bool _crossfading;

        float _duckCurrent = 1f;
        float _duckLevel = 1f;
        float _duckUntil;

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
            float now = Time.unscaledTime;

            // The XP pitch climbs while pickups are rapid, then falls back once they stop.
            if (_xpSemitones > 0f && now - _lastXpTime > XpStreakWindow)
                _xpSemitones = Mathf.Max(0f, _xpSemitones - XpDecaySemitonesPerSecond * dt);

            UpdateDucking(dt, now);
            UpdateMusic(dt);
            UpdateLoops(dt);
        }

        void UpdateDucking(float dt, float now)
        {
            float target = now < _duckUntil ? _duckLevel : 1f;
            // Duck fast, release slowly.
            float speed = target < _duckCurrent ? 1f / 0.05f : 1f / 0.30f;
            _duckCurrent = Mathf.MoveTowards(_duckCurrent, target, speed * dt);
        }

        void UpdateMusic(float dt)
        {
            float effective = _musicVolume * _duckCurrent;
            if (_crossfading)
            {
                _crossfade += dt / _crossfadeSeconds;
                float t = Mathf.Clamp01(_crossfade);
                if (_musicCurrent != null) _musicCurrent.volume = effective * t;
                if (_musicPrevious != null) _musicPrevious.volume = effective * (1f - t);
                if (t < 1f) return;

                _crossfading = false;
                if (_musicPrevious == null) return;
                _musicPrevious.Stop();
                _musicPrevious.clip = null;
                _musicPrevious = null;
                return;
            }
            if (_musicCurrent != null) _musicCurrent.volume = effective;
        }

        void UpdateLoops(float dt)
        {
            _finishedLoops.Clear();
            foreach (KeyValuePair<string, LoopVoice> pair in _loops)
            {
                LoopVoice loop = pair.Value;
                float target = loop.Stopping ? 0f : loop.Level * _sfxVolume;
                loop.Source.volume = Mathf.MoveTowards(loop.Source.volume, target, loop.FadeSpeed * dt);
                if (loop.Stopping && loop.Source.volume <= 0.0001f) _finishedLoops.Add(pair.Key);
            }

            for (int i = 0; i < _finishedLoops.Count; i++)
            {
                LoopVoice loop = _loops[_finishedLoops[i]];
                loop.Source.Stop();
                loop.Source.clip = null;
                _loops.Remove(_finishedLoops[i]);
            }
        }

        // ------------------------------------------------------------ public API

        public void Play(string name, float volume = 1f, float pitchJitter = DefaultPitchJitter)
        {
            PlayInternal(name, volume, pitchJitter, 1f);
        }

        /// <summary>Plays a cue at an explicit pitch multiplier (used by chain-scaled ticks).</summary>
        public void PlayPitched(string name, float volume, float pitch, float pitchJitter = 0f)
        {
            PlayInternal(name, volume, pitchJitter, pitch);
        }

        void PlayInternal(string name, float volume, float pitchJitter, float pitchMultiplier)
        {
            if (string.IsNullOrEmpty(name)) return;

            string clipName = ResolveName(name);
            float now = Time.unscaledTime;
            if (_cueLastPlayed.TryGetValue(clipName, out float last) && now - last < CooldownFor(clipName))
                return; // rate-limited: a horde burst collapses into one clean hit

            AudioClip clip = LoadClip(clipName);
            if (clip == null) return;

            float pitch = pitchMultiplier * (1f + Random.Range(-pitchJitter, pitchJitter));
            if (clipName == "sfx_xp_pickup") pitch *= RegisterXpPickup();
            pitch = Mathf.Clamp(pitch, 0.5f, 2.5f);

            int index = RentVoice(now);
            AudioSource voice = _sfxVoices[index];
            voice.pitch = pitch;
            voice.PlayOneShot(clip, Mathf.Clamp01(volume));

            _voiceBusyUntil[index] = now + clip.length / Mathf.Max(0.1f, pitch);
            _cueLastPlayed[clipName] = now;

            if (DuckCues.Contains(clipName)) DuckMusic(0.6f, 0.25f);
        }

        /// <summary>Overrides the minimum spacing for one cue (0 disables the limit).</summary>
        public void SetCueCooldown(string name, float seconds)
        {
            _cueCooldownOverrides[ResolveName(name)] = Mathf.Max(0f, seconds);
        }

        /// <summary>Rising micro-chime for each chained bunnyhop (one semitone per hop, capped an octave).</summary>
        public void PlayBhopTick(int chainCount)
        {
            int semitones = Mathf.Clamp(chainCount - 1, 0, 12);
            float pitch = Mathf.Pow(2f, semitones / 12f);
            PlayPitched("sfx_bhop_tick", Mathf.Clamp01(0.35f + 0.03f * chainCount), pitch);
        }

        /// <summary>Plays the current (or default) music track.</summary>
        public void PlayMusic() => FadeToTrack(_currentTrack, 0.8f);

        /// <summary>Crossfades to a music track over <see cref="DefaultCrossfadeSeconds"/>.</summary>
        public void PlayMusic(string trackName) => FadeToTrack(trackName, DefaultCrossfadeSeconds);

        /// <summary>
        /// Loads "Audio/Music/&lt;track&gt;" from Resources and crossfades to it.
        /// Accepts "bgm_boss" or just "boss"; shorter fades are used for stings.
        /// </summary>
        public void FadeToTrack(string trackName, float fadeSeconds = 0.8f)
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
            _crossfadeSeconds = Mathf.Max(0.05f, fadeSeconds);
            _crossfading = true;
        }

        public void SetMusicPitch(float pitch)
        {
            _musicPitch = Mathf.Clamp(pitch, 0.5f, 2f);
            for (int i = 0; i < _musicSources.Length; i++) _musicSources[i].pitch = _musicPitch;
        }

        /// <summary>Takes the 0-1 UI slider value and applies the decibel volume curve.</summary>
        public void SetMusicVolume(float slider)
        {
            _musicVolume = SliderToVolume(slider);
        }

        /// <summary>Takes the 0-1 UI slider value and applies the decibel volume curve.</summary>
        public void SetSfxVolume(float slider)
        {
            _sfxVolume = SliderToVolume(slider);
            for (int i = 0; i < _sfxVoices.Length; i++)
                if (_sfxVoices[i] != null) _sfxVoices[i].volume = _sfxVolume;
        }

        /// <summary>
        /// Maps a 0-1 UI slider to amplitude along a decibel curve: the slider is
        /// linear in dB (0 dB at the top, -<see cref="VolumeSliderRangeDb"/> dB at
        /// the bottom), so quiet settings stay perceptually even instead of
        /// collapsing at the low end.
        /// </summary>
        public static float SliderToVolume(float slider)
        {
            slider = Mathf.Clamp01(slider);
            if (slider <= 0.0001f) return 0f;
            return Mathf.Pow(10f, (slider - 1f) * VolumeSliderRangeDb / 20f);
        }

        /// <summary>Briefly lowers the music under a heavy hit, then releases it back.</summary>
        public void DuckMusic(float level = 0.6f, float seconds = 0.25f)
        {
            _duckLevel = Mathf.Clamp01(level);
            _duckUntil = Mathf.Max(_duckUntil, Time.unscaledTime + Mathf.Max(0.02f, seconds));
        }

        /// <summary>Starts (or retunes) a looping SFX bed such as the slide whoosh.</summary>
        public void StartLoop(string name, float level = 1f, float fadeSeconds = 0.12f)
        {
            if (string.IsNullOrEmpty(name)) return;
            string clipName = ResolveName(name);
            if (_loops.TryGetValue(clipName, out LoopVoice loop))
            {
                loop.Level = Mathf.Clamp01(level);
                loop.Stopping = false;
                loop.FadeSpeed = 1f / Mathf.Max(0.01f, fadeSeconds);
                if (!loop.Source.isPlaying) loop.Source.Play();
                return;
            }

            AudioClip clip = LoadClip(clipName);
            if (clip == null || _loops.Count >= MaxLoopVoices) return;

            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.volume = 0f;
            source.Play();
            _loops[clipName] = new LoopVoice
            {
                Source = source,
                Level = Mathf.Clamp01(level),
                FadeSpeed = 1f / Mathf.Max(0.01f, fadeSeconds),
            };
        }

        /// <summary>Fades a loop bed out and stops it.</summary>
        public void StopLoop(string name, float fadeSeconds = 0.15f)
        {
            if (!_loops.TryGetValue(ResolveName(name), out LoopVoice loop)) return;
            loop.Stopping = true;
            loop.FadeSpeed = loop.Source.volume / Mathf.Max(0.01f, fadeSeconds) + 0.01f;
        }

        /// <summary>Convenience bed for downhill crouch-slides; intensity is 0-1.</summary>
        public void SetSlideLoop(bool active, float intensity = 1f)
        {
            if (active) StartLoop("sfx_slide_loop", 0.35f + 0.45f * Mathf.Clamp01(intensity), 0.10f);
            else StopLoop("sfx_slide_loop", 0.18f);
        }

        /// <summary>Convenience bed for charge shrines; progress (0-1) raises pitch and level.</summary>
        public void SetShrineHum(bool active, float progress = 1f)
        {
            if (active)
            {
                StartLoop("sfx_shrine_hum", 0.30f + 0.30f * Mathf.Clamp01(progress), 0.20f);
                if (_loops.TryGetValue("sfx_shrine_hum", out LoopVoice loop))
                    loop.Source.pitch = 0.9f + 0.25f * Mathf.Clamp01(progress);
            }
            else
            {
                StopLoop("sfx_shrine_hum", 0.25f);
            }
        }

        /// <summary>Fades every running loop bed out (e.g. on death or scene change).</summary>
        public void StopAllLoops(float fadeSeconds = 0.2f)
        {
            foreach (KeyValuePair<string, LoopVoice> pair in _loops) StopLoop(pair.Key, fadeSeconds);
        }

        // -------------------------------------------------------------- internals

        int RentVoice(float now)
        {
            int best = 0;
            float bestRemaining = float.MaxValue;
            for (int i = 0; i < SfxVoiceCount; i++)
            {
                float remaining = _voiceBusyUntil[i] - now;
                if (remaining <= 0f) return i;
                if (remaining < bestRemaining)
                {
                    bestRemaining = remaining;
                    best = i;
                }
            }
            return best; // everything is busy: steal the almost-finished voice
        }

        float CooldownFor(string clipName)
        {
            if (_cueCooldownOverrides.TryGetValue(clipName, out float cooldown)) return cooldown;
            return CueCooldowns.TryGetValue(clipName, out cooldown) ? cooldown : DefaultCueCooldown;
        }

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
