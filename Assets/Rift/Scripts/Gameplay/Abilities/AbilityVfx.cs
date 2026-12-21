using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Primitive-based ability VFX in the CombatFx style: an instant flash, a ground
    /// telegraph ring and a short-lived projectile sphere. Every effect destroys itself.
    /// </summary>
    public static class AbilityVfx
    {
        /// <summary>Instant impact flash at a point.</summary>
        public static void Flash(Vector3 position, Color color, float scale = 1f)
        {
            CombatFx.SpawnImpact(position, color, Mathf.Max(0.1f, scale));
        }

        /// <summary>Ground ring telegraph that expands and fades over its duration.</summary>
        public static void TelegraphRing(Vector3 position, float radius, Color color, float duration = 0.4f)
        {
            radius = Mathf.Max(0.25f, radius);
            var root = new GameObject("AbilityTelegraph");
            root.transform.position = position + Vector3.up * 0.04f;

            Material material = PrimitiveFactory.Material(color, 2.6f);
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float radians = i / (float)segments * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                Part(root.transform, PrimitiveType.Cube, dir * radius,
                    new Vector3(radius * 0.05f, 0.04f, radius * 0.18f), material,
                    Quaternion.Euler(0f, -radians * Mathf.Rad2Deg, 0f));
            }

            Fade(root, material, color, duration, 0.55f, 1f, 0.85f, 0f, 30f, 0f, 2.6f);
        }

        /// <summary>Short-lived projectile sphere with a trailing shard. Returns the root object.</summary>
        public static GameObject Projectile(Vector3 origin, Vector3 direction, Color color,
            float speed = 18f, float radius = 0.18f, float lifetime = 0.5f)
        {
            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            var root = new GameObject("AbilityProjectile");
            root.transform.position = origin;
            root.transform.rotation = Quaternion.LookRotation(dir);

            Material material = PrimitiveFactory.Material(color, 3.6f);
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero,
                Vector3.one * (radius * 2f), material, Quaternion.identity);
            Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -radius * 1.8f),
                new Vector3(radius * 0.5f, radius * 0.5f, radius * 2.6f), material, Quaternion.identity);

            var mover = root.AddComponent<AbilityVfxProjectile>();
            mover.Direction = dir;
            mover.Speed = speed;
            mover.Lifetime = Mathf.Max(0.05f, lifetime);
            mover.SharedMaterial = material;
            return root;
        }

        /// <summary>Slot-flavoured burst: flash for Primary, telegraph for Secondary, nova for Ultimate.</summary>
        public static void Cast(AbilitySlot slot, Vector3 origin, Vector3 aim, float radius, Color color)
        {
            Vector3 direction = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector3.forward;
            switch (slot)
            {
                case AbilitySlot.Primary:
                    Flash(origin + direction * 0.5f, color, 0.9f);
                    break;

                case AbilitySlot.Secondary:
                    TelegraphRing(origin, Mathf.Max(1f, radius), color, 0.35f);
                    Flash(origin, color, 1.2f);
                    break;

                default:
                    CombatFx.SpawnNova(origin, Mathf.Max(1.5f, radius), color);
                    CombatFx.SpawnArc(origin + Vector3.up * 0.5f, direction, Mathf.Max(1.5f, radius), color);
                    Flash(origin, color, 2f);
                    break;
            }
        }

        // ------------------------------------------------------------- helpers

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 scale,
            Material material, Quaternion rotation)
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

        static void Fade(GameObject root, Material material, Color color, float duration,
            float startFactor, float endFactor, float scaleEnd, float pop, float spin, float rise, float emission)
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

    /// <summary>Moves a short-lived VFX sphere forward, spins it and destroys it at the end of its life.</summary>
    sealed class AbilityVfxProjectile : MonoBehaviour
    {
        public Vector3 Direction = Vector3.forward;
        public float Speed = 18f;
        public float Lifetime = 0.5f;
        public Material SharedMaterial;

        float _time;

        void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            transform.position += Direction * (Speed * dt);
            transform.Rotate(0f, 900f * dt, 0f, Space.Self);
            if (_time >= Lifetime) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (SharedMaterial != null) Destroy(SharedMaterial);
        }
    }
}
