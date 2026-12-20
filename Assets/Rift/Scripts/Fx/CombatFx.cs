using UnityEngine;
using UnityEngine.Rendering;

namespace RiftSurvivors.Fx
{
    /// <summary>Short-lived combat effects built from primitives: melee arcs, novas, impacts and orbiting blades.</summary>
    public static class CombatFx
    {
        const int ArcSegments = 15;
        const int NovaSegments = 28;
        const float OrbitRadius = 1.2f;
        const float OrbitHeight = 0.4f;

        // ----------------------------------------------------------------- arc

        /// <summary>A quick melee arc flash: a flat, expanding half-ring of small cubes in front of the player.</summary>
        public static void SpawnArc(Vector3 position, Vector3 forward, float radius, Color color)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            radius = Mathf.Max(0.25f, radius);

            var root = new GameObject("FxArc");
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward.normalized, Vector3.up));

            Material material = PrimitiveFactory.Material(color, 3.2f);
            float thickness = radius * 0.09f;
            for (int i = 0; i < ArcSegments; i++)
            {
                float angle = Mathf.Lerp(-85f, 85f, i / (float)(ArcSegments - 1));
                float radians = angle * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
                Part(root.transform, PrimitiveType.Cube, dir * radius,
                    new Vector3(radius * 0.18f, thickness * 0.5f, thickness), material,
                    Quaternion.Euler(0f, angle, 0f));
            }

            Fade(root, material, color, duration: 0.24f, startFactor: 0.45f, endFactor: 1.1f,
                scaleEnd: 0f, pop: 0.35f, spin: 0f, rise: 0f, emission: 3.2f);
        }

        // ---------------------------------------------------------------- nova

        /// <summary>An expanding shockwave ring lying on the ground (XZ plane) that fades out.</summary>
        public static void SpawnNova(Vector3 position, float radius, Color color)
        {
            radius = Mathf.Max(0.25f, radius);
            var root = new GameObject("FxNova");
            root.transform.position = position + Vector3.up * 0.05f;

            Material material = PrimitiveFactory.Material(color, 2.8f);
            for (int i = 0; i < NovaSegments; i++)
            {
                float radians = i / (float)NovaSegments * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                Part(root.transform, PrimitiveType.Cube, dir * radius,
                    new Vector3(radius * 0.035f, 0.05f, radius * 0.2f), material,
                    Quaternion.Euler(0f, -radians * Mathf.Rad2Deg, 0f));
            }

            int inner = NovaSegments / 2;
            for (int i = 0; i < inner; i++)
            {
                float radians = (i + 0.5f) / inner * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                Part(root.transform, PrimitiveType.Cube, dir * radius * 0.55f,
                    new Vector3(radius * 0.025f, 0.04f, radius * 0.13f), material,
                    Quaternion.Euler(0f, -radians * Mathf.Rad2Deg, 0f));
            }

            Fade(root, material, color, duration: 0.45f, startFactor: 0.3f, endFactor: 1.15f,
                scaleEnd: 0.15f, pop: 0f, spin: 55f, rise: 0f, emission: 2.8f);
        }

        // --------------------------------------------------------------- orbit

        /// <summary>Spawns 'count' blade primitives orbiting 'owner' and returns the root GameObject. The caller owns the result.</summary>
        public static GameObject CreateOrbitBlades(Transform owner, int count, Color color)
        {
            count = Mathf.Max(1, count);
            var root = new GameObject("OrbitBlades");
            if (owner != null) root.transform.SetParent(owner, false);
            root.transform.localPosition = Vector3.up * OrbitHeight;

            Material material = PrimitiveFactory.Material(color, 2.4f);
            OrbitBladesDriver driver = root.AddComponent<OrbitBladesDriver>();
            driver.BaseY = OrbitHeight;
            driver.SharedMaterial = material;

            for (int i = 0; i < count; i++)
            {
                float radians = i / (float)count * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                Part(root.transform, PrimitiveType.Cube, dir * OrbitRadius,
                    new Vector3(0.09f, 0.5f, 0.3f), material,
                    Quaternion.Euler(0f, 90f - radians * Mathf.Rad2Deg, 18f));
            }

            return root;
        }

        // -------------------------------------------------------------- impact

        /// <summary>Small impact flash at a point.</summary>
        public static void SpawnImpact(Vector3 position, Color color, float scale = 1f)
        {
            scale = Mathf.Max(0.05f, scale);
            var root = new GameObject("FxImpact");
            root.transform.position = position;

            Material material = PrimitiveFactory.Material(color, 4f);
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.2f * scale, material, Quaternion.identity);

            const int shards = 6;
            for (int i = 0; i < shards; i++)
            {
                float radians = i / (float)shards * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(radians), 0.7f + (i & 1) * 0.5f, Mathf.Sin(radians)).normalized;
                Part(root.transform, PrimitiveType.Cube, dir * 0.3f * scale,
                    Vector3.one * 0.055f * scale, material,
                    Quaternion.Euler(37f * i, 53f * i, 29f * i));
            }

            Fade(root, material, color, duration: 0.22f, startFactor: 0.15f, endFactor: 1f,
                scaleEnd: 0f, pop: 0.9f, spin: 0f, rise: 0.7f, emission: 4f);
        }

        // ------------------------------------------------------------- helpers

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 scale, Material material, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;

            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return go;
        }

        static void Fade(GameObject root, Material material, Color color, float duration, float startFactor, float endFactor,
            float scaleEnd, float pop, float spin, float rise, float emission)
        {
            FxFade fade = root.AddComponent<FxFade>();
            fade.Duration = duration;
            fade.StartFactor = startFactor;
            fade.EndFactor = endFactor;
            fade.ScaleEnd = scaleEnd;
            fade.Pop = pop;
            fade.Spin = spin;
            fade.Rise = rise;
            fade.Tint = color;
            fade.Emission = emission;
            fade.SharedMaterial = material;
        }
    }

    /// <summary>Expands, shrinks and fades a group of child primitives on unscaled time, then destroys its root.</summary>
    internal sealed class FxFade : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float Duration = 0.3f;
        public float StartFactor = 0.35f;
        public float EndFactor = 1f;
        public float ScaleEnd;
        public float Pop;
        public float Spin;
        public float Rise;
        public Color Tint = Color.white;
        public float Emission = 2f;
        public Material SharedMaterial;

        Transform[] _children;
        Vector3[] _localPositions;
        Vector3[] _localScales;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        float _time;

        // Children must exist before this component is added.
        void Awake()
        {
            int count = transform.childCount;
            _children = new Transform[count];
            _localPositions = new Vector3[count];
            _localScales = new Vector3[count];
            _renderers = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                Transform child = transform.GetChild(i);
                _children[i] = child;
                _localPositions[i] = child.localPosition;
                _localScales[i] = child.localScale;
                _renderers[i] = child.GetComponent<Renderer>();
            }
            _block = new MaterialPropertyBlock();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _time += dt;
            float t = Mathf.Clamp01(_time / Mathf.Max(0.01f, Duration));
            float ease = 1f - (1f - t) * (1f - t);
            float expand = Mathf.Lerp(StartFactor, EndFactor, ease);
            float shrink = Mathf.Lerp(1f + Pop, ScaleEnd, t);
            float alpha = 1f - t;

            if (Spin != 0f) transform.Rotate(0f, Spin * dt, 0f, Space.Self);
            if (Rise != 0f) transform.position += Vector3.up * (Rise * dt);

            Color baseColor = Tint * alpha;
            Color emissionColor = Tint * (Emission * alpha);

            for (int i = 0; i < _children.Length; i++)
            {
                Transform child = _children[i];
                if (child == null) continue;
                child.localPosition = _localPositions[i] * expand;
                child.localScale = _localScales[i] * shrink;

                Renderer renderer = _renderers[i];
                if (renderer == null) continue;
                _block.SetColor(BaseColorId, baseColor);
                _block.SetColor(EmissionColorId, emissionColor);
                renderer.SetPropertyBlock(_block);
            }

            if (t >= 1f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (SharedMaterial != null) Destroy(SharedMaterial);
        }
    }

    /// <summary>Keeps a ring of blades rotating around its parent and bobbing them up and down.</summary>
    internal sealed class OrbitBladesDriver : MonoBehaviour
    {
        public float BaseY;
        public float Speed = 150f;
        public float BobAmplitude = 0.12f;
        public float BobSpeed = 2.6f;
        public Material SharedMaterial;

        float _angle;
        float _time;

        void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            _angle += Speed * dt;

            transform.localRotation = Quaternion.Euler(0f, _angle, 0f);
            Vector3 position = transform.localPosition;
            position.y = BaseY + Mathf.Sin(_time * BobSpeed) * BobAmplitude;
            transform.localPosition = position;

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform blade = transform.GetChild(i);
                Vector3 bladePosition = blade.localPosition;
                bladePosition.y = Mathf.Sin(_time * 3.2f + i * 1.7f) * 0.09f;
                blade.localPosition = bladePosition;
                blade.Rotate(0f, 240f * dt, 0f, Space.Self);
            }
        }

        void OnDestroy()
        {
            if (SharedMaterial != null) Destroy(SharedMaterial);
        }
    }
}
