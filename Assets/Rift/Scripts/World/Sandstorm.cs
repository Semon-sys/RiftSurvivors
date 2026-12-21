using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Periodic desert sandstorm: every <see cref="Interval"/> seconds the fog turns
    /// warm and dense for <see cref="Duration"/> seconds while a sideways wind pushes
    /// the player and any particle systems that opt into external forces.
    /// Self-contained: it captures the scene fog when it wakes up, blends towards the
    /// storm values and restores the original fog when the storm ends or it is destroyed.
    /// </summary>
    public sealed class Sandstorm : MonoBehaviour
    {
        [Header("Cycle")]
        public float Interval = 90f;
        public float Duration = 15f;
        [Tooltip("Seconds for the fog and wind to blend in and out.")]
        public float RampSeconds = 2f;
        [Tooltip("Only run the cycle on the Desert biome (always runs when no terrain exists).")]
        public bool DesertOnly = true;

        [Header("Wind")]
        [Tooltip("Force applied to the player's rigidbody while the storm is at full strength.")]
        public float WindStrength = 18f;
        [Tooltip("Metres per second the player is nudged while the storm is at full strength.")]
        public float PushSpeed = 1.8f;
        public Vector3 WindDirection = new Vector3(1f, 0f, 0.35f);

        [Header("Storm fog")]
        public Color StormFogColor = new Color(0.70f, 0.50f, 0.24f);
        public float StormFogStart = 2f;
        public float StormFogEnd = 24f;

        public bool IsStorming { get; private set; }
        public float StormBlend { get; private set; }

        float _timer;
        float _stormTime;
        bool _fogCaptured;
        bool _fogApplied;
        Color _fogColor;
        float _fogStart;
        float _fogEnd;
        float _fogDensity;
        FogMode _fogMode;
        bool _fogEnabled;
        TerrainBuilder _terrain;
        WindZone _wind;
        ParticleSystem _dust;

        public static Sandstorm Create(Transform parent)
        {
            var go = new GameObject("Sandstorm");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<Sandstorm>();
        }

        void Awake()
        {
            CaptureFog();
            _timer = Interval;

            _wind = gameObject.AddComponent<WindZone>();
            _wind.mode = WindZoneMode.Directional;
            _wind.windMain = 0f;
            _wind.windTurbulence = 0f;
            _wind.windPulseMagnitude = 0.4f;
            _wind.windPulseFrequency = 0.25f;
            _dust = BuildDust();
        }

        void Start()
        {
            _terrain = FindAnyObjectByType<TerrainBuilder>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _timer -= dt;

            if (IsStorming)
            {
                _stormTime += dt;
                StormBlend = Mathf.MoveTowards(StormBlend, 1f, dt / Mathf.Max(0.01f, RampSeconds));
                if (_stormTime >= Duration) EndStorm();
            }
            else if (_timer <= 0f)
            {
                if (CanStorm())
                {
                    BeginStorm();
                }
                else
                {
                    _timer = Interval;
                }
            }
            else
            {
                StormBlend = Mathf.MoveTowards(StormBlend, 0f, dt / Mathf.Max(0.01f, RampSeconds));
            }

            ApplyFog();
            ApplyWind();
            FollowPlayerWithDust();
            PushPlayer(dt);
        }

        /// <summary>Starts a storm immediately (also used by the timer).</summary>
        public void BeginStorm()
        {
            IsStorming = true;
            _stormTime = 0f;
            _timer = Interval; // storms start every ~Interval seconds
        }

        /// <summary>Ends the storm; the fog and wind ramp back out over RampSeconds.</summary>
        public void EndStorm()
        {
            IsStorming = false;
            _stormTime = 0f;
        }

        bool CanStorm()
        {
            if (!DesertOnly) return true;
            if (_terrain == null) _terrain = FindAnyObjectByType<TerrainBuilder>();
            return _terrain == null || _terrain.Biome == BiomeId.Desert;
        }

        Vector3 WindVector()
        {
            Vector3 direction = WindDirection;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.right;
        }

        void PushPlayer(float dt)
        {
            if (StormBlend <= 0.01f || GameDirector.I == null) return;
            PlayerController player = GameDirector.I.Player;
            if (player == null) return;

            float gust = 0.75f + 0.25f * Mathf.Sin(Time.time * 0.9f);
            Vector3 wind = WindVector() * (PushSpeed * StormBlend * gust * dt);

            // The survivor rewrites its own velocity every physics step, so a pure
            // force gets cancelled - the positional nudge guarantees the gust is felt.
            player.transform.position += wind;

            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null)
                body.AddForce(WindVector() * (WindStrength * StormBlend * gust), ForceMode.Force);
        }

        void ApplyFog()
        {
            if (!_fogCaptured) return;

            if (StormBlend <= 0.001f)
            {
                if (_fogApplied)
                {
                    RestoreFog();
                    _fogApplied = false;
                }
                return;
            }

            _fogApplied = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(_fogColor, StormFogColor, StormBlend);
            RenderSettings.fogStartDistance = Mathf.Lerp(_fogStart, StormFogStart, StormBlend);
            RenderSettings.fogEndDistance = Mathf.Lerp(_fogEnd, StormFogEnd, StormBlend);
        }

        void ApplyWind()
        {
            Vector3 direction = WindVector();
            if (_wind != null)
            {
                _wind.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                _wind.windMain = 1.5f * StormBlend;
                _wind.windTurbulence = 0.6f * StormBlend;
            }

            if (_dust == null) return;
            ParticleSystem.EmissionModule emission = _dust.emission;
            emission.rateOverTime = 90f * StormBlend;
            if (StormBlend > 0.01f && !_dust.isPlaying) _dust.Play();
        }

        void FollowPlayerWithDust()
        {
            if (_dust == null || StormBlend <= 0.01f) return;
            PlayerController player = GameDirector.I != null ? GameDirector.I.Player : null;
            if (player != null)
                _dust.transform.position = player.transform.position + Vector3.up * 6f;
        }

        void CaptureFog()
        {
            _fogEnabled = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _fogDensity = RenderSettings.fogDensity;
            _fogCaptured = true;
        }

        void RestoreFog()
        {
            if (!_fogCaptured) return;
            RenderSettings.fog = _fogEnabled;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.fogDensity = _fogDensity;
        }

        void OnDestroy() => RestoreFog();

        /// <summary>Drifting sand specks; returns null when no suitable shader exists.</summary>
        ParticleSystem BuildDust()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) return null;

            var go = new GameObject("SandDust");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.62f, 0.34f, 0.45f));
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(50f, 12f, 50f);

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(7f, 12f);
            velocity.z = new ParticleSystem.MinMaxCurve(2f, 4f);

            ParticleSystem.ExternalForcesModule external = ps.externalForces;
            external.enabled = true;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(shader) { name = "SandDust" };

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }
    }
}
