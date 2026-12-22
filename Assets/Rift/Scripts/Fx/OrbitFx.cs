using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Orbiting blade weapon visual: painted blade bodies with an ink backing, all sharing cached
    /// materials (tint per blade through MaterialPropertyBlock). The driver only moves transforms.
    /// </summary>
    public static class OrbitFx
    {
        const float OrbitRadius = 1.2f;
        const float OrbitHeight = 0.4f;

        public static GameObject Create(Transform owner, int count, Color color)
        {
            count = Mathf.Max(1, count);
            var root = new GameObject("OrbitBlades");
            if (owner != null) root.transform.SetParent(owner, false);
            root.transform.localPosition = Vector3.up * OrbitHeight;

            var driver = root.AddComponent<OrbitBladesDriver>();
            driver.BaseY = OrbitHeight;

            Material body = RiftFxMaterials.Painted("fx_arc_gradient", additive: true);
            Material ink = RiftFxMaterials.Painted(null);
            for (int i = 0; i < count; i++)
            {
                float radians = i / (float)count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                var blade = new GameObject("blade" + i);
                blade.transform.SetParent(root.transform, false);
                blade.transform.localPosition = dir * OrbitRadius;
                blade.transform.localRotation = Quaternion.Euler(0f, 90f - radians * Mathf.Rad2Deg, 18f);

                MakeBox(blade.transform, "ink", ink, new Color(0.01f, 0.01f, 0.02f, 0.9f),
                    new Vector3(0.115f, 0.56f, 0.34f));
                MakeBox(blade.transform, "body", body, color, new Vector3(0.09f, 0.5f, 0.3f));
            }
            return root;
        }

        static void MakeBox(Transform parent, string name, Material material, Color color, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = FxMeshLibrary.Box;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetColor(RiftFxMaterials.TintProperty, color);
            renderer.SetPropertyBlock(block);
        }
    }

    /// <summary>Keeps a ring of blades rotating around its parent and bobbing them up and down.</summary>
    internal sealed class OrbitBladesDriver : MonoBehaviour
    {
        public float BaseY;
        public float Speed = 150f;
        public float BobAmplitude = 0.12f;
        public float BobSpeed = 2.6f;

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
    }
}
