using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>One animated piece of an effect: a transform + renderer with a timeline.</summary>
    public sealed class FxPart
    {
        public Transform T;
        public Renderer R;
        public MaterialPropertyBlock Block;

        public Vector3 Pos0;
        public Vector3 Pos1;
        public Vector3 Vel;
        public float Gravity;

        public Vector3 Scale0 = Vector3.one;
        public Vector3 Scale1 = Vector3.one;
        public Vector3 Spin;
        public Quaternion BaseRot = Quaternion.identity;

        public float Delay;
        public float Life = 0.3f;

        public Color Color0 = Color.white;
        public Color Color1 = Color.white;

        /// <summary>Alpha ramp in, as a fraction of life (0 = instant).</summary>
        public float FadeIn = 0.12f;
        /// <summary>Alpha ramp out, as a fraction of life.</summary>
        public float FadeOut = 0.6f;

        public float Erosion0;
        public float Erosion1;
        public bool Shell;
        public float Scan0 = -1f;
        public float Scan1 = -1f;
    }

    /// <summary>
    /// Timeline that drives a list of <see cref="FxPart"/>s on unscaled-by-hitstop game time and returns
    /// the root to <see cref="RiftFxPool"/> when done. Effects build their parts once per pooled root and
    /// reconfigure them on every rent, so a spawn allocates nothing after warm-up.
    /// </summary>
    public sealed class RiftFxPlayer : MonoBehaviour
    {
        public readonly List<FxPart> Parts = new List<FxPart>();
        public float Duration = 0.4f;
        public string PoolKey;

        float _time;
        bool _playing;

        public void Begin(string poolKey, float duration)
        {
            PoolKey = poolKey;
            Duration = Mathf.Max(0.01f, duration);
            _time = 0f;
            _playing = true;
            enabled = true;
        }

        public FxPart AddPart(Transform parent, Material material, Mesh mesh, bool shell = false)
        {
            var go = new GameObject("p" + Parts.Count);
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var part = new FxPart
            {
                T = go.transform,
                R = renderer,
                Block = new MaterialPropertyBlock(),
                Shell = shell,
            };
            Parts.Add(part);
            return part;
        }

        void Update()
        {
            if (!_playing) return;
            _time += Time.deltaTime;
            Evaluate(_time);
            if (_time >= Duration)
            {
                _playing = false;
                RiftFxPool.Return(PoolKey, gameObject);
            }
        }

        /// <summary>Poses every part at an absolute time (also called by the editor preview tool).</summary>
        public void Evaluate(float time)
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                FxPart p = Parts[i];
                if (p.T == null) continue;
                if (time < p.Delay)
                {
                    p.T.localScale = Vector3.zero;
                    continue;
                }
                float elapsed = time - p.Delay;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, p.Life));
                float ease = 1f - (1f - t) * (1f - t);

                p.T.localPosition = Vector3.LerpUnclamped(p.Pos0, p.Pos1, ease)
                                    + p.Vel * elapsed
                                    + Vector3.down * (0.5f * p.Gravity * elapsed * elapsed);
                p.T.localRotation = p.BaseRot * Quaternion.Euler(p.Spin * elapsed);
                p.T.localScale = Vector3.LerpUnclamped(p.Scale0, p.Scale1, ease);

                float fadeIn = p.FadeIn > 0f ? Mathf.Clamp01(t / p.FadeIn) : 1f;
                float fadeOut = p.FadeOut > 0f ? Mathf.Clamp01((1f - t) / p.FadeOut) : 1f;
                float alpha = Mathf.Min(fadeIn, fadeOut);
                Color color = Color.LerpUnclamped(p.Color0, p.Color1, ease);
                color.a *= alpha;

                if (p.R != null && p.Block != null)
                {
                    if (p.Shell)
                    {
                        p.Block.SetColor(RiftFxMaterials.RimProperty, color);
                        Color body = color;
                        body.a *= 0.35f;
                        p.Block.SetColor(RiftFxMaterials.ColorProperty, body);
                        p.Block.SetFloat(RiftFxMaterials.OpacityProperty, color.a);
                        if (p.Scan0 >= 0f)
                            p.Block.SetFloat(RiftFxMaterials.ScanProperty, Mathf.Lerp(p.Scan0, p.Scan1, ease));
                    }
                    else
                    {
                        p.Block.SetColor(RiftFxMaterials.TintProperty, color);
                    }
                    p.Block.SetFloat(RiftFxMaterials.ErosionProperty, Mathf.LerpUnclamped(p.Erosion0, p.Erosion1, t));
                    p.R.SetPropertyBlock(p.Block);
                }
            }
        }
    }
}
