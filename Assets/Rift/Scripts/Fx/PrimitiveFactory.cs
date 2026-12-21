using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>Creates primitives and emissive URP materials so the game needs no art assets.</summary>
    public static class PrimitiveFactory
    {
        static Shader _lit;

        static Shader Lit
        {
            get
            {
                if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
                return _lit;
            }
        }

        public static Material Material(Color color, float emission = 0f)
        {
            var mat = new Material(Lit) { color = color };
            if (emission > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return mat;
        }

        public static GameObject Primitive(PrimitiveType type, Vector3 position, Vector3 scale, Color color, float emission = 0f, Transform parent = null, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.material = Material(color, emission);
            if (!keepCollider)
            {
                var collider = go.GetComponent<Collider>();
                if (collider != null)
                {
                    // EditMode tests and tools build these too: Destroy is a no-op there.
                    if (Application.isPlaying) Object.Destroy(collider);
                    else Object.DestroyImmediate(collider);
                }
            }
            return go;
        }

        public static GameObject Quad(Vector3 position, Vector3 scale, Color color, float emission = 0f, Transform parent = null)
        {
            return Primitive(PrimitiveType.Quad, position, scale, color, emission, parent);
        }
    }
}
