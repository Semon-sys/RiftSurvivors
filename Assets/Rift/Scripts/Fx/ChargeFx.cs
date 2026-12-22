using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Charge-shrine build aura, driven by <see cref="World.ChargeShrine.ChargeProgress"/>: two tilted
    /// orbit bands tighten onto a growing core while motes accelerate inward. No flash during the
    /// build - the single release flash is a separate pooled impact/nova.
    /// </summary>
    public sealed class ChargeFx : MonoBehaviour
    {
        const int MoteCount = 12;
        const float CoreHeight = 1.55f;

        Transform _core;
        Transform _bandA;
        Transform _bandB;
        Transform[] _motes;
        Renderer[] _renderers;
        MaterialPropertyBlock[] _blocks;
        Color _color;
        float _time;
        float _progress;

        public static ChargeFx Create(Vector3 position, Color color)
        {
            var go = new GameObject("ChargeFx");
            go.transform.position = position;
            var fx = go.AddComponent<ChargeFx>();
            fx.Build(color);
            return fx;
        }

        void Build(Color color)
        {
            _color = color;
            Material soft = RiftFxMaterials.Painted("fx_soft", additive: true);
            Material ring = RiftFxMaterials.Painted("fx_ring", additive: true);

            _core = MakePart("core", soft, FxMeshLibrary.Quad, out Renderer coreRenderer);
            _bandA = MakePart("bandA", ring, FxMeshLibrary.Quad, out Renderer bandARenderer);
            _bandB = MakePart("bandB", ring, FxMeshLibrary.Quad, out Renderer bandBRenderer);
            _motes = new Transform[MoteCount];
            _renderers = new Renderer[3 + MoteCount];
            _blocks = new MaterialPropertyBlock[3 + MoteCount];
            _renderers[0] = coreRenderer;
            _renderers[1] = bandARenderer;
            _renderers[2] = bandBRenderer;
            for (int i = 0; i < MoteCount; i++)
            {
                _motes[i] = MakePart("mote" + i, soft, FxMeshLibrary.Quad, out Renderer moteRenderer);
                _renderers[3 + i] = moteRenderer;
            }
            for (int i = 0; i < _renderers.Length; i++) _blocks[i] = new MaterialPropertyBlock();
            _bandA.localRotation = Quaternion.Euler(70f, 0f, 0f);
            _bandB.localRotation = Quaternion.Euler(-55f, 0f, 25f);
            Apply();
        }

        Transform MakePart(string name, Material material, Mesh mesh, out Renderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        public void SetProgress(float progress)
        {
            _progress = Mathf.Clamp01(progress);
        }

        /// <summary>Editor preview: pose the aura at a progress/time without waiting for Update.</summary>
        public void PreviewAt(float progress, float time)
        {
            _progress = Mathf.Clamp01(progress);
            _time = time;
            Apply();
        }

        void Update()
        {
            _time += Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            float p = _progress;
            bool visible = p > 0.001f;
            float eased = p * p;

            SetMpb(0, new Color(_color.r, _color.g, _color.b, (0.2f + 0.6f * p) * (visible ? 1 : 0)), 0f);
            _core.localPosition = Vector3.up * CoreHeight;
            _core.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.9f, p);

            SetMpb(1, new Color(_color.r, _color.g, _color.b, (0.25f + 0.6f * p) * (visible ? 1 : 0)), 0f);
            _bandA.localPosition = Vector3.up * CoreHeight;
            _bandA.localRotation = Quaternion.Euler(70f, _time * 90f, 0f);
            _bandA.localScale = Vector3.one * Mathf.Lerp(1.7f, 0.55f, p);

            SetMpb(2, new Color(_color.r, _color.g, _color.b, (0.2f + 0.5f * p) * (visible ? 1 : 0)), 0f);
            _bandB.localPosition = Vector3.up * CoreHeight;
            _bandB.localRotation = Quaternion.Euler(-55f, -_time * 120f, 25f);
            _bandB.localScale = Vector3.one * Mathf.Lerp(1.45f, 0.4f, p) * 0.9f;

            for (int i = 0; i < MoteCount; i++)
            {
                float angle = i / (float)MoteCount * Mathf.PI * 2f + _time * (1.4f + p * 3f);
                float radius = Mathf.Lerp(1.35f, 0.16f, eased);
                float y = CoreHeight + Mathf.Sin(i * 1.7f + p * 5f) * 0.5f;
                _motes[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                _motes[i].localScale = Vector3.one * Mathf.Lerp(0.12f, 0.22f, p);
                SetMpb(3 + i, new Color(_color.r, _color.g, _color.b, p * (visible ? 0.85f : 0f)), 0f);
            }
        }

        void SetMpb(int index, Color color, float erosion)
        {
            if (_renderers[index] == null) return;
            MaterialPropertyBlock block = _blocks[index];
            block.SetColor(RiftFxMaterials.TintProperty, color);
            block.SetFloat(RiftFxMaterials.ErosionProperty, erosion);
            _renderers[index].SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            // nothing shared is destroyed: materials and meshes belong to the global caches
        }
    }
}
