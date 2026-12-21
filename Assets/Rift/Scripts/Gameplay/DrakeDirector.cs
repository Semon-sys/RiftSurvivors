using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEngine;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Applies the visible map transformation for every elemental drake slain:
    /// fog and ambient colour, a tinted ground, drifting motes, extra rocks and
    /// wind. Transformations stack, so a second drake deepens the effect instead
    /// of replacing it. The render settings it changed are restored on destroy.
    /// </summary>
    public sealed class DrakeDirector : MonoBehaviour
    {
        /// <summary>Tint shown before any drake is slain.</summary>
        public static readonly Color NeutralTint = Color.white;

        const int MaxAtmosphereStacks = 4;

        readonly List<DrakeType> _collected = new List<DrakeType>();
        readonly Dictionary<DrakeType, int> _stacks = new Dictionary<DrakeType, int>();
        readonly List<Material> _groundMaterials = new List<Material>();
        readonly List<Color> _groundBaseColors = new List<Color>();

        Color _currentTint = NeutralTint;
        bool _enabled;
        int _rockIndex;

        bool _settingsCaptured;
        bool _fogEnabled;
        FogMode _fogMode;
        Color _fogColor;
        float _fogStart;
        float _fogEnd;
        float _fogDensity;
        Color _ambient;

        ParticleSystem _motes;
        ParticleSystem _embers;
        Light _glow;
        WindZone _wind;
        Transform _rocksRoot;
        Material _rockMaterial;

        /// <summary>Every drake slain so far, in order; duplicates are kept.</summary>
        public IReadOnlyList<DrakeType> Collected => _collected;

        /// <summary>Average element tint of everything collected; <see cref="NeutralTint"/> when empty.</summary>
        public Color CurrentTint => _currentTint;

        /// <summary>Pure colour lookup for one element, shared by fog, light, motes and rocks.</summary>
        public static Color TintFor(DrakeType type) => type switch
        {
            DrakeType.Ember => new Color(1f, 0.32f, 0.12f),
            DrakeType.Tide => new Color(0.12f, 0.5f, 1f),
            DrakeType.Terra => new Color(0.2f, 0.8f, 0.28f),
            DrakeType.Storm => new Color(0.6f, 0.3f, 1f),
            _ => NeutralTint
        };

        /// <summary>Creates a director under the given root and starts listening for drake kills.</summary>
        public static DrakeDirector Create(Transform parent)
        {
            var go = new GameObject("DrakeDirector");
            if (parent != null) go.transform.SetParent(parent, false);
            var director = go.AddComponent<DrakeDirector>();
            director.Enable();
            return director;
        }

        /// <summary>Subscribes to <see cref="ElementalDrake.DrakeSlain"/>; safe to call twice.</summary>
        public void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            ElementalDrake.DrakeSlain += OnDrakeSlain;
        }

        /// <summary>Unsubscribes from drake kills; the map keeps its current transformation.</summary>
        public void Disable()
        {
            if (!_enabled) return;
            _enabled = false;
            ElementalDrake.DrakeSlain -= OnDrakeSlain;
        }

        /// <summary>Applies one more layer of the element's map transformation.</summary>
        public void Register(DrakeType type)
        {
            _collected.Add(type);
            _stacks.TryGetValue(type, out int stacks);
            _stacks[type] = ++stacks;
            RecomputeTint();

            ApplyAtmosphere();
            ApplyMotes();
            ApplyGlow();

            switch (type)
            {
                case DrakeType.Ember:
                    ApplyEmbers(stacks);
                    break;
                case DrakeType.Terra:
                    SpawnRocks(6);
                    break;
                case DrakeType.Storm:
                    ApplyWind(stacks);
                    break;
            }

            // Tide tints the ground; keep it in sync when any later drake changes the blend.
            if (_stacks.TryGetValue(DrakeType.Tide, out int tideStacks)) ApplyGroundTint(tideStacks);

            // Persist the collection in the meta save. GameDirector.I is null in
            // edit-mode tests, where this is skipped; old saves are repaired on load.
            GameDirector director = GameDirector.I;
            if (director != null) director.RecordDrakeCollected(type);
        }

        void Awake() => CaptureRenderSettings();

        void OnDestroy()
        {
            Disable();
            RestoreRenderSettings();
            for (int i = 0; i < _groundMaterials.Count; i++)
                if (_groundMaterials[i] != null) _groundMaterials[i].color = _groundBaseColors[i];
        }

        void OnDrakeSlain(DrakeType type, Vector3 position)
        {
            if (this == null) return; // a destroyed director may still sit in the static event
            Register(type);
        }

        void RecomputeTint()
        {
            if (_collected.Count == 0)
            {
                _currentTint = NeutralTint;
                return;
            }

            Color sum = Color.clear;
            for (int i = 0; i < _collected.Count; i++) sum += TintFor(_collected[i]);
            _currentTint = sum / _collected.Count;
            _currentTint.a = 1f;
        }

        // ------------------------------------------------------ atmosphere

        void CaptureRenderSettings()
        {
            if (_settingsCaptured) return;
            _settingsCaptured = true;
            _fogEnabled = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _fogDensity = RenderSettings.fogDensity;
            _ambient = RenderSettings.ambientLight;
        }

        void RestoreRenderSettings()
        {
            if (!_settingsCaptured) return;
            RenderSettings.fog = _fogEnabled;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.ambientLight = _ambient;
        }

        /// <summary>Warm/blue/green/violet fog and ambient, blended from the captured values.</summary>
        void ApplyAtmosphere()
        {
            CaptureRenderSettings();
            float depth = Mathf.Clamp01(_collected.Count / (float)MaxAtmosphereStacks);
            float blend = 0.35f + 0.45f * depth;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(_fogColor, _currentTint, blend);
            RenderSettings.fogStartDistance = Mathf.Lerp(_fogStart, 16f, blend);
            RenderSettings.fogEndDistance = Mathf.Lerp(_fogEnd, 70f, blend);
            RenderSettings.ambientLight = Color.Lerp(_ambient, _currentTint * 0.55f, blend);
        }

        void ApplyGlow()
        {
            if (_glow == null)
            {
                var go = new GameObject("DrakeGlow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 14f, 0f);
                _glow = go.AddComponent<Light>();
                _glow.type = LightType.Point;
                _glow.range = 70f;
                _glow.shadows = LightShadows.None;
            }
            _glow.color = _currentTint;
            _glow.intensity = 0.4f + 0.15f * _collected.Count;
        }

        // -------------------------------------------------------- elements

        /// <summary>Tide: pulls the terrain's ground material towards the cool tint.</summary>
        void ApplyGroundTint(int stacks)
        {
            if (_groundMaterials.Count == 0) CollectGroundMaterials();
            float blend = Mathf.Clamp01(0.15f + 0.1f * stacks);
            for (int i = 0; i < _groundMaterials.Count; i++)
            {
                Material material = _groundMaterials[i];
                if (material == null) continue;
                material.color = Color.Lerp(_groundBaseColors[i], _currentTint, blend);
            }
        }

        void CollectGroundMaterials()
        {
            TerrainBuilder terrain = FindAnyObjectByType<TerrainBuilder>();
            if (terrain == null) return;
            MeshRenderer[] renderers = terrain.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].gameObject.name != "Terrain") continue;
                Material[] materials = renderers[i].sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] == null) continue;
                    _groundMaterials.Add(materials[m]);
                    _groundBaseColors.Add(materials[m].color);
                }
            }
        }

        /// <summary>Terra: scatters extra boulders on a golden-angle spiral.</summary>
        void SpawnRocks(int count)
        {
            if (_rocksRoot == null)
            {
                _rocksRoot = new GameObject("DrakeRocks").transform;
                _rocksRoot.SetParent(transform, false);
            }
            if (_rockMaterial == null)
                _rockMaterial = PrimitiveFactory.Material(Color.Lerp(new Color(0.16f, 0.14f, 0.2f), _currentTint, 0.35f));
            else
                _rockMaterial.color = Color.Lerp(new Color(0.16f, 0.14f, 0.2f), _currentTint, 0.35f);

            for (int i = 0; i < count; i++)
            {
                float angle = _rockIndex * 137.508f * Mathf.Deg2Rad;
                float radius = 9f + (_rockIndex % 6) * 4f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float scale = 0.7f + (_rockIndex % 4) * 0.3f;

                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "DrakeRock";
                rock.transform.SetParent(_rocksRoot, false);
                rock.transform.position = new Vector3(x, TerrainField.HeightAt(x, z) + scale * 0.3f, z);
                rock.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                rock.transform.localScale = new Vector3(scale * 1.3f, scale, scale * 1.1f);
                rock.layer = 2; // Ignore Raycast, matching the terrain rocks
                rock.GetComponent<MeshRenderer>().sharedMaterial = _rockMaterial;
                _rockIndex++;
            }
        }

        /// <summary>Storm: a directional wind zone whose strength grows with each storm drake.</summary>
        void ApplyWind(int stacks)
        {
            if (_wind == null)
            {
                var go = new GameObject("DrakeWind");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
                _wind = go.AddComponent<WindZone>();
                _wind.mode = WindZoneMode.Directional;
                _wind.windTurbulence = 0.6f;
                _wind.windPulseMagnitude = 0.4f;
                _wind.windPulseFrequency = 0.25f;
            }
            _wind.windMain = 0.8f * stacks;
        }

        // -------------------------------------------------------- particles

        void ApplyMotes()
        {
            if (_motes == null) _motes = BuildMotes("DrakeMotes", 0.8f, 0.12f);
            if (_motes == null) return;
            ParticleSystem.MainModule main = _motes.main;
            main.startColor = new ParticleSystem.MinMaxGradient(_currentTint);
            ParticleSystem.EmissionModule emission = _motes.emission;
            emission.rateOverTime = 10f * _collected.Count;
        }

        /// <summary>Ember: a warmer, faster rising mote stream.</summary>
        void ApplyEmbers(int stacks)
        {
            if (_embers == null) _embers = BuildMotes("DrakeEmbers", 2.6f, 0.16f);
            if (_embers == null) return;
            ParticleSystem.MainModule main = _embers.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(TintFor(DrakeType.Ember), _currentTint, 0.5f));
            ParticleSystem.EmissionModule emission = _embers.emission;
            emission.rateOverTime = 25f * stacks;
        }

        ParticleSystem BuildMotes(string name, float riseSpeed, float size)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) return null;

            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.4f, riseSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(_currentTint);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 10f, 60f);

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(riseSpeed);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(shader) { name = name };

            ps.Play();
            return ps;
        }
    }
}
