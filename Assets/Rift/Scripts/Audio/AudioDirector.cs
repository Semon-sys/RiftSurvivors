using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Audio
{
    /// <summary>Loads generated WAVs from Resources/Audio and plays them with pitch variation.</summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        static readonly string[] Names =
        {
            "shoot", "hit", "explode", "pickup", "levelup", "dash", "hurt", "gameover", "music"
        };

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        AudioSource _sfx;
        AudioSource _music;

        void Awake()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = 0.3f;
            _music.spatialBlend = 0f;

            foreach (string name in Names)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
                if (clip != null) _clips[name] = clip;
            }

            if (_clips.TryGetValue("music", out AudioClip music)) _music.clip = music;
        }

        public void Play(string name, float volume = 1f, float pitchJitter = 0.08f)
        {
            if (!_clips.TryGetValue(name, out AudioClip clip) || clip == null) return;
            _sfx.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _sfx.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void PlayMusic()
        {
            if (_music.clip != null && !_music.isPlaying) _music.Play();
        }

        public void SetMusicPitch(float pitch)
        {
            _music.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        }
    }
}
