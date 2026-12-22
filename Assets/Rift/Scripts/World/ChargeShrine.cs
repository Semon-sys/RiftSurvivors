using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// A shrine that fills while the player stands inside it. When full it grants
    /// a reward through <see cref="RiftSurvivors.Gameplay.GameDirector.GrantShrineReward"/>.
    /// Golden shrines are 10% of spawns, bigger and brighter, and are flagged so a
    /// later system can roll the legendary pool.
    /// </summary>
    public sealed class ChargeShrine : Interactable
    {
        public const float GoldenChance = 0.1f;
        public const float ChargeSeconds = 4f;
        public const float ChargeRadius = 1.8f;

        const int RingSegments = 40;

        public bool IsGolden { get; private set; }
        public float ChargeProgress { get; private set; }
        public bool IsCharging { get; private set; }

        /// <summary>Raised after the reward is granted; <see cref="IsGolden"/> marks the legendary pool.</summary>
        public static event System.Action<ChargeShrine> Charged;

        Transform _crystal;
        Transform _pillar;
        GameObject _baseRing;
        Mesh _progressMesh;
        int[] _progressTriangles;
        int _progressSteps = -1;
        Vector3 _baseRingScale;
        Color _color;
        float _scale = 1f;
        float _spin;

        public static ChargeShrine Create(Vector3 position, Transform parent, bool golden = false)
        {
            var go = new GameObject(golden ? "GoldenChargeShrine" : "ChargeShrine");
            go.transform.SetParent(parent, false);
            var shrine = go.AddComponent<ChargeShrine>();
            shrine.IsGolden = golden;
            shrine.Type = golden ? InteractableType.GoldenChargeShrine : InteractableType.ChargeShrine;
            shrine.PlaceAt(position);
            shrine.Build();
            return shrine;
        }

        void Build()
        {
            _scale = IsGolden ? 1.35f : 1f;
            _color = IsGolden ? Palette.Amber : Palette.Cyan;
            InteractRadius = ChargeRadius + 0.5f;

            SpawnVisual("prop_shrine_charge", Vector3.zero, _scale, _color,
                PrimitiveType.Cylinder, new Vector3(1.4f, 0.35f, 1.4f) * _scale, 1.2f);

            BuildBaseRing();
            BuildProgressRing();
            BuildPillar();
            BuildCrystal();

            var trigger = gameObject.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.radius = ChargeRadius;
            trigger.height = 4f;
            trigger.center = new Vector3(0f, 2f, 0f);
        }

        void BuildBaseRing()
        {
            Vector3[] vertices = BuildRingVertices(1.35f * _scale, 1.75f * _scale, RingSegments, out int[] triangles);
            var mesh = new Mesh { name = "ShrineBaseRing" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("BaseRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ModelLibrary.PaletteMaterial(_color, IsGolden ? 3.2f : 2.4f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _baseRing = go;
            _baseRingScale = go.transform.localScale;
        }

        void BuildProgressRing()
        {
            Vector3[] vertices = BuildRingVertices(0.95f * _scale, 1.3f * _scale, RingSegments, out _progressTriangles);
            _progressMesh = new Mesh { name = "ShrineProgressRing" };
            _progressMesh.vertices = vertices;
            // Submesh 0 must exist before SetProgressSteps trims it.
            _progressMesh.SetTriangles(_progressTriangles, 0);
            _progressMesh.RecalculateBounds();

            var go = new GameObject("ProgressRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = _progressMesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ModelLibrary.PaletteMaterial(_color, IsGolden ? 3.6f : 2.8f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            SetProgressSteps(0);
        }

        void BuildPillar()
        {
            GameObject pillar = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f),
                new Vector3(0.42f, 0.1f, 0.42f) * _scale, _color, IsGolden ? 3.8f : 3f);
            _pillar = pillar.transform;
            SetPillarHeight(0.1f);
        }

        void BuildCrystal()
        {
            GameObject crystal = SpawnGlow(PrimitiveType.Cube, new Vector3(0f, 1.6f * _scale, 0f),
                Vector3.one * 0.45f * _scale, _color, IsGolden ? 3.6f : 2.8f);
            crystal.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            _crystal = crystal.transform;
        }

        protected override void Tick(float dt)
        {
            if (Consumed) return;

            _spin += dt * (IsCharging ? 220f : 60f);
            if (_crystal != null) _crystal.localRotation = Quaternion.Euler(0f, _spin, 0f);

            IsCharging = PlayerNear(ChargeRadius);
            if (IsCharging)
            {
                ChargeProgress = Mathf.Min(1f, ChargeProgress + dt / ChargeSeconds);
                if (ChargeProgress >= 1f)
                {
                    Complete();
                    return;
                }
            }
            UpdateRing();
        }

        void UpdateRing()
        {
            SetProgressSteps(Mathf.RoundToInt(ChargeProgress * RingSegments));

            float pulseSpeed = IsCharging ? 10f : 3f;
            float pulseAmount = IsCharging ? 0.06f : 0.025f;
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
            if (_baseRing != null)
                _baseRing.transform.localScale = new Vector3(_baseRingScale.x * pulse, 1f, _baseRingScale.z * pulse);

            float rise = Mathf.Lerp(0.1f, 1.5f, ChargeProgress) * _scale;
            if (IsCharging) rise += Mathf.Sin(Time.time * 12f) * 0.04f * _scale;
            SetPillarHeight(rise);

            if (_pillar != null)
            {
                float width = 1f + Mathf.Sin(Time.time * (IsCharging ? 14f : 4f)) * 0.08f;
                Vector3 scale = _pillar.localScale;
                _pillar.localScale = new Vector3(0.42f * _scale * width, scale.y, 0.42f * _scale * width);
            }

            if (_crystal != null)
            {
                float bob = Mathf.Sin(Time.time * (IsCharging ? 5f : 2f)) * 0.06f;
                _crystal.localPosition = new Vector3(0f, (1.55f + ChargeProgress * 0.35f) * _scale + bob, 0f);
            }
        }

        void SetPillarHeight(float height)
        {
            if (_pillar == null) return;
            height = Mathf.Max(0.08f, height);
            Vector3 scale = _pillar.localScale;
            _pillar.localScale = new Vector3(scale.x, height * 0.5f, scale.z);
            _pillar.localPosition = new Vector3(0f, height * 0.5f, 0f);
        }

        void SetProgressSteps(int steps)
        {
            steps = Mathf.Clamp(steps, 0, RingSegments);
            if (steps == _progressSteps || _progressMesh == null) return;
            _progressSteps = steps;
            if (steps <= 0)
                _progressMesh.SetTriangles(System.Array.Empty<int>(), 0, false);
            else
                _progressMesh.SetTriangles(_progressTriangles, 0, steps * 6, 0, false);
            _progressMesh.RecalculateNormals();
            _progressMesh.RecalculateBounds();
        }

        /// <summary>
        /// Flat upward-facing ring band on the XZ plane. Triangles are ordered per
        /// segment so the progress ring can reveal a prefix of them.
        /// </summary>
        static Vector3[] BuildRingVertices(float inner, float outer, int segments, out int[] triangles)
        {
            segments = Mathf.Max(1, segments);
            var vertices = new Vector3[(segments + 1) * 2];
            triangles = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices[i * 2] = new Vector3(cos * inner, 0f, sin * inner);
                vertices[i * 2 + 1] = new Vector3(cos * outer, 0f, sin * outer);
            }

            for (int i = 0; i < segments; i++)
            {
                int v = i * 2;
                int t = i * 6;
                // Clockwise from above so the band faces up toward the camera.
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 2;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 1;
            }
            return vertices;
        }

        void Complete()
        {
            ChargeProgress = 1f;
            IsCharging = false;
            UpdateRing();
            MarkConsumed();
            Director?.GrantShrineReward(transform.position);
            Play("levelup", 0.8f);
            Charged?.Invoke(this);
            gameObject.SetActive(false);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            ChargeProgress = 0f;
            IsCharging = false;
            _progressSteps = -1;
            UpdateRing();
        }

        void OnDestroy()
        {
            if (_baseRing != null)
            {
                MeshFilter filter = _baseRing.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) DestroyMesh(filter.sharedMesh);
            }
            DestroyMesh(_progressMesh);
        }

        static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
