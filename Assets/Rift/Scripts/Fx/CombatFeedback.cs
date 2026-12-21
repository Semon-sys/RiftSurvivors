using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Self-contained combat feedback built from pooled primitives: hit flashes, tumbling corpses,
    /// pop bursts and ground telegraph rings. Callers only need one static call; the small helper
    /// MonoBehaviours that drive each effect live at the bottom of this file.
    /// </summary>
    public static class CombatFeedback
    {
        /// <summary>Default color for telegraph rings. Callers may pass their own color instead.</summary>
        public static Color TelegraphColor = Palette.Cyan;

        // ------------------------------------------------------------ hit flash

        /// <summary>Flashes the given renderers to <paramref name="color"/> for a short duration.</summary>
        public static void HitFlash(Renderer[] renderers, Color color, float duration)
        {
            if (renderers == null || renderers.Length == 0) return;
            HitFlashDriver.Rent().Begin(renderers, color, Mathf.Max(0.02f, duration));
        }

        // --------------------------------------------------------- corpse launch

        static readonly List<Collider> ColliderBuffer = new List<Collider>(8);

        /// <summary>
        /// Tumbles an already-detached corpse with the given impulse and random spin,
        /// then pops it (burst + destroy) after roughly 0.45 seconds.
        /// </summary>
        public static void LaunchCorpse(GameObject body, Vector3 impulse)
        {
            LaunchCorpse(body, impulse, null);
        }

        /// <summary>
        /// Tumbles a detached corpse, then pops it after roughly 0.45 seconds. When
        /// <paramref name="onFinished"/> is set the body is handed to it instead of being
        /// destroyed, so an owner can recycle the corpse into a pool.
        /// </summary>
        public static void LaunchCorpse(GameObject body, Vector3 impulse, Action<GameObject> onFinished)
        {
            if (body == null) return;

            ColliderBuffer.Clear();
            body.GetComponentsInChildren(true, ColliderBuffer);
            for (int i = 0; i < ColliderBuffer.Count; i++) ColliderBuffer[i].enabled = false;

            Rigidbody rb = body.GetComponent<Rigidbody>();
            if (rb == null) rb = body.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.None;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.35f;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.VelocityChange);
            rb.AddTorque(
                new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized
                * Random.Range(7f, 13f), ForceMode.VelocityChange);

            // Reuse the tumbler on recycled corpses instead of stacking components every death.
            CorpseTumbler tumbler = body.GetComponent<CorpseTumbler>();
            if (tumbler == null) tumbler = body.AddComponent<CorpseTumbler>();
            tumbler.Begin(0.45f, BodyColor(body), onFinished);
        }

        // ------------------------------------------------------------- pop burst

        /// <summary>Spawns a small burst of tinted shards that flies outwards and fades.</summary>
        public static void SpawnPopBurst(Vector3 pos, Color color)
        {
            PopBurstDriver.Rent().Play(pos, color);
        }

        // --------------------------------------------------------- telegraph ring

        /// <summary>An expanding, flat ring on the ground that warns of an area for <paramref name="duration"/>.</summary>
        public static void TelegraphRing(Vector3 pos, float radius, float duration, Color color)
        {
            TelegraphRingDriver.Rent().Play(pos, Mathf.Max(0.2f, radius), Mathf.Max(0.05f, duration), color);
        }

        /// <summary>Telegraph ring using <see cref="TelegraphColor"/>.</summary>
        public static void TelegraphRing(Vector3 pos, float radius, float duration)
        {
            TelegraphRing(pos, radius, duration, TelegraphColor);
        }

        // ------------------------------------------------------------- crit juice

        /// <summary>
        /// Crit hit package: a micro hit-stop through <see cref="Juice"/>, a directional
        /// camera kick away from the hit and a fatter pop burst. The existing method
        /// signatures are untouched; callers opt in by calling this instead of SpawnImpact.
        /// </summary>
        public static void CritImpact(Vector3 position, Vector3 direction, Color color)
        {
            Juice.AddHitStop(0.045f);
            DirectionalShake(direction, 0.2f);
            SpawnPopBurst(position, color);
            SpawnPopBurst(position + Vector3.up * 0.2f, Color.Lerp(color, Color.white, 0.35f));
        }

        /// <summary>
        /// Camera shake biased along a hit direction. The global shake pool stays scalar,
        /// so the direction rides on a small camera driver; the radial pool still fires.
        /// </summary>
        public static void DirectionalShake(Vector3 direction, float amount)
        {
            if (amount <= 0f) return;
            Juice.AddShake(amount * 0.6f);
            DirectionalCameraShake driver = DirectionalCameraShake.Get();
            if (driver != null) driver.Kick(direction, amount);
        }

        /// <summary>
        /// Shows a damage number and punches its scale (gold crits stay DamageNumbers' job).
        /// Kept here so DamageNumbers itself needs no changes.
        /// </summary>
        public static void ShowDamageNumber(DamageNumbers numbers, Vector3 position, int amount, bool crit)
        {
            if (numbers == null) return;
            numbers.Show(position, amount, crit);
            ScalePunch.Punch(numbers.transform, amount.ToString(), crit);
        }

        static Color BodyColor(GameObject body)
        {
            Renderer renderer = body.GetComponentInChildren<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial.color;
            return Palette.Amber;
        }
    }

    /// <summary>Property-block flash over a set of renderers, then clears them. Pooled per hit.</summary>
    internal sealed class HitFlashDriver : MonoBehaviour
    {
        static readonly Stack<HitFlashDriver> Pool = new Stack<HitFlashDriver>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        Color _color;
        float _duration;
        float _time;

        // MaterialPropertyBlock creates a native object, which Unity forbids during
        // MonoBehaviour construction - a field initializer throws CreateImpl. Create it
        // in Awake instead; pooled instances keep it for their whole lifetime.
        void Awake() => _block = new MaterialPropertyBlock();

        public static HitFlashDriver Rent()
        {
            while (Pool.Count > 0)
            {
                HitFlashDriver pooled = Pool.Pop();
                if (pooled == null) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            var go = new GameObject("FxHitFlash");
            return go.AddComponent<HitFlashDriver>();
        }

        public void Begin(Renderer[] renderers, Color color, float duration)
        {
            _renderers = renderers;
            _color = color;
            _duration = duration;
            _time = 0f;
            enabled = true;
        }

        void Update()
        {
            _time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_time / _duration);
            float strength = 1f - t * t;

            // HDR base color: URP Lit multiplies it with the albedo texture, so values
            // above 1 blow the whole silhouette toward the flash color without touching
            // the shared material (no keyword or asset mutation, safe with pooling).
            Color flash = _color * (1.5f + 2.5f * strength);

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null) continue;
                _block.SetColor(BaseColorId, flash);
                _block.SetColor(ColorId, flash);
                _block.SetColor(EmissionColorId, flash * (strength * 3f));
                renderer.SetPropertyBlock(_block);
            }

            if (t >= 1f) Release();
        }

        void Release()
        {
            ClearRenderers();
            _renderers = null;
            enabled = false;
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        void ClearRenderers()
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
            }
        }

        void OnDestroy() => ClearRenderers();
    }

    /// <summary>Scales a corpse up at the end of its tumble, pops a burst and recycles or destroys it.</summary>
    internal sealed class CorpseTumbler : MonoBehaviour
    {
        public float Duration = 0.45f;
        public Color PopColor = Color.white;

        Vector3 _startScale;
        float _time;
        Action<GameObject> _onFinished;

        /// <summary>Starts a tumble; the body is handed to <paramref name="onFinished"/> when set.</summary>
        public void Begin(float duration, Color popColor, Action<GameObject> onFinished)
        {
            Duration = duration;
            PopColor = popColor;
            _onFinished = onFinished;
            _time = 0f;
            _startScale = transform.localScale;
            enabled = true;
        }

        void Update()
        {
            _time += Time.deltaTime;
            float t = _time / Mathf.Max(0.01f, Duration);
            if (t < 0.85f) return;

            float pop = Mathf.InverseLerp(0.85f, 1f, t);
            transform.localScale = _startScale * (1f + pop * 0.4f);
            if (t < 1f) return;

            CombatFeedback.SpawnPopBurst(transform.position + Vector3.up * 0.4f, PopColor);
            enabled = false;
            Action<GameObject> finished = _onFinished;
            _onFinished = null;
            if (finished != null) finished(gameObject);
            else Destroy(gameObject);
        }
    }

    /// <summary>Pooled shard burst.</summary>
    internal sealed class PopBurstDriver : MonoBehaviour
    {
        const int ShardCount = 7;
        const float Lifetime = 0.28f;

        static readonly Stack<PopBurstDriver> Pool = new Stack<PopBurstDriver>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        readonly Transform[] _shards = new Transform[ShardCount];
        readonly Renderer[] _renderers = new Renderer[ShardCount];
        readonly Vector3[] _directions = new Vector3[ShardCount];
        readonly Vector3[] _spins = new Vector3[ShardCount];

        MaterialPropertyBlock _block;
        Color _color;
        float _time;

        public static PopBurstDriver Rent()
        {
            while (Pool.Count > 0)
            {
                PopBurstDriver pooled = Pool.Pop();
                if (pooled == null) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            var go = new GameObject("FxPopBurst");
            PopBurstDriver driver = go.AddComponent<PopBurstDriver>();
            driver.Build();
            return driver;
        }

        void Build()
        {
            _block = new MaterialPropertyBlock();
            Material material = PrimitiveFactory.Material(Color.white, 1.6f);
            for (int i = 0; i < ShardCount; i++)
            {
                GameObject shard = PrimitiveFactory.Primitive(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.12f, Color.white);
                shard.transform.SetParent(transform, false);
                var renderer = shard.GetComponent<MeshRenderer>();
                Material original = renderer.sharedMaterial;
                renderer.sharedMaterial = material;
                if (original != null) Destroy(original);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _shards[i] = shard.transform;
                _renderers[i] = renderer;

                float angle = i / (float)ShardCount * Mathf.PI * 2f;
                _directions[i] = new Vector3(Mathf.Cos(angle), Random.Range(0.35f, 1.2f), Mathf.Sin(angle)).normalized;
                _spins[i] = new Vector3(Random.Range(120f, 420f), Random.Range(120f, 420f), Random.Range(120f, 420f));
            }
        }

        public void Play(Vector3 position, Color color)
        {
            transform.position = position;
            _color = color;
            _time = 0f;
            for (int i = 0; i < ShardCount; i++)
            {
                _shards[i].localPosition = Vector3.zero;
                _shards[i].localScale = Vector3.one * 0.1f;
                _shards[i].localRotation = Random.rotation;
            }
        }

        void Update()
        {
            _time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_time / Lifetime);
            float ease = 1f - (1f - t) * (1f - t);
            Color tint = _color * (1f - t);
            Color emission = _color * (3f * (1f - t));

            for (int i = 0; i < ShardCount; i++)
            {
                Transform shard = _shards[i];
                shard.localPosition = _directions[i] * (ease * 1.1f) + Vector3.up * (0.4f * t - 1.4f * t * t);
                shard.localScale = Vector3.one * Mathf.Lerp(0.14f, 0.01f, t);
                shard.Rotate(_spins[i] * Time.unscaledDeltaTime, Space.Self);
                _block.SetColor(BaseColorId, tint);
                _block.SetColor(ColorId, tint);
                _block.SetColor(EmissionColorId, emission);
                _renderers[i].SetPropertyBlock(_block);
            }

            if (t >= 1f)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
            }
        }
    }

    /// <summary>Pooled expanding ground ring made of flat segments.</summary>
    internal sealed class TelegraphRingDriver : MonoBehaviour
    {
        const int SegmentCount = 28;

        static readonly Stack<TelegraphRingDriver> Pool = new Stack<TelegraphRingDriver>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        readonly Transform[] _segments = new Transform[SegmentCount];
        readonly Renderer[] _renderers = new Renderer[SegmentCount];

        MaterialPropertyBlock _block;
        Color _color;
        float _radius;
        float _duration;
        float _time;

        public static TelegraphRingDriver Rent()
        {
            while (Pool.Count > 0)
            {
                TelegraphRingDriver pooled = Pool.Pop();
                if (pooled == null) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            var go = new GameObject("FxTelegraphRing");
            TelegraphRingDriver driver = go.AddComponent<TelegraphRingDriver>();
            driver.Build();
            return driver;
        }

        void Build()
        {
            _block = new MaterialPropertyBlock();
            Material material = PrimitiveFactory.Material(Color.white, 2.2f);
            for (int i = 0; i < SegmentCount; i++)
            {
                GameObject segment = PrimitiveFactory.Primitive(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.08f, Color.white);
                segment.transform.SetParent(transform, false);
                var renderer = segment.GetComponent<MeshRenderer>();
                Material original = renderer.sharedMaterial;
                renderer.sharedMaterial = material;
                if (original != null) Destroy(original);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _segments[i] = segment.transform;
                _renderers[i] = renderer;
            }
        }

        public void Play(Vector3 position, float radius, float duration, Color color)
        {
            transform.position = position + Vector3.up * 0.06f;
            _radius = radius;
            _duration = duration;
            _color = color;
            _time = 0f;
            for (int i = 0; i < SegmentCount; i++) _segments[i].localScale = Vector3.zero;
        }

        void Update()
        {
            _time += Time.deltaTime;
            float t = Mathf.Clamp01(_time / _duration);
            float ease = 1f - (1f - t) * (1f - t);
            float radius = Mathf.Lerp(_radius * 0.2f, _radius, ease);
            float alpha = 1f - t;
            float thickness = Mathf.Max(0.05f, radius * 0.035f);
            float length = Mathf.Max(0.1f, 2f * Mathf.PI * radius / SegmentCount * 1.15f);

            for (int i = 0; i < SegmentCount; i++)
            {
                float angle = i / (float)SegmentCount * Mathf.PI * 2f;
                Transform segment = _segments[i];
                segment.localPosition = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                segment.localRotation = Quaternion.LookRotation(
                    new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)), Vector3.up);
                segment.localScale = new Vector3(thickness, thickness, length);

                Color tint = _color * alpha;
                _block.SetColor(BaseColorId, tint);
                _block.SetColor(ColorId, tint);
                _block.SetColor(EmissionColorId, tint * 2.5f);
                _renderers[i].SetPropertyBlock(_block);
            }

            if (t >= 1f)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
            }
        }
    }

    /// <summary>
    /// One-shot scale punch for a pooled damage number. DamageNumbers owns text, colour and
    /// position; this only animates localScale, so the two never fight over the same property.
    /// </summary>
    internal sealed class ScalePunch : MonoBehaviour
    {
        const float Duration = 0.18f;

        Vector3 _baseScale;
        float _strength;
        float _age;

        public static void Punch(Transform root, string text, bool crit)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                TextMesh candidate = child.GetComponent<TextMesh>();
                if (candidate == null || candidate.text != text) continue;

                ScalePunch punch = child.GetComponent<ScalePunch>();
                if (punch == null) punch = child.gameObject.AddComponent<ScalePunch>();
                punch.Kick(crit);
                return;
            }
        }

        void Kick(bool crit)
        {
            _baseScale = transform.localScale;
            _strength = crit ? 1f : 0.45f;
            _age = 0f;
        }

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_age / Duration);
            float punch = Mathf.Sin(t * Mathf.PI) * (1f - t) * _strength;
            transform.localScale = _baseScale * (1f + punch * 0.8f);
            if (t >= 1f) Destroy(this);
        }
    }

    /// <summary>
    /// Directional camera shake layered on top of the scalar <see cref="Juice"/> pool: the
    /// offset is biased along the hit direction and decays quickly. Runs after the camera
    /// controllers (execution order 10000) so its offset survives to the rendered frame.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    internal sealed class DirectionalCameraShake : MonoBehaviour
    {
        static DirectionalCameraShake _instance;

        Vector3 _direction = Vector3.up;
        Vector3 _perpendicular = Vector3.right;
        float _amplitude;
        float _phase;

        public static DirectionalCameraShake Get()
        {
            if (_instance != null) return _instance;
            Camera camera = Camera.main;
            if (camera == null) return null;
            _instance = camera.GetComponent<DirectionalCameraShake>();
            if (_instance == null) _instance = camera.gameObject.AddComponent<DirectionalCameraShake>();
            return _instance;
        }

        public void Kick(Vector3 direction, float amount)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.up;
            _direction = direction.normalized;
            _perpendicular = Vector3.Cross(_direction, Vector3.up);
            if (_perpendicular.sqrMagnitude < 0.0001f) _perpendicular = Vector3.right;
            else _perpendicular.Normalize();
            _amplitude = Mathf.Max(_amplitude, amount);
            _phase = 0f;
        }

        void LateUpdate()
        {
            if (_amplitude <= 0.0005f) return;
            float dt = Time.unscaledDeltaTime;
            _phase += dt * 70f;
            float decay = Mathf.Exp(-14f * dt);
            float offset = Mathf.Sin(_phase) * _amplitude;
            transform.position += (_direction * 0.7f + _perpendicular * 0.45f * Random.Range(-1f, 1f)) * offset;
            _amplitude *= decay;
        }
    }
}
