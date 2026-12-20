using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Runtime access to the generated low-poly art set: OBJ models and pixel
    /// textures live under Resources ("Art/Models/...", "Art/Textures/...") and
    /// palette materials are cached URP Lit instances.
    /// </summary>
    public static class ModelLibrary
    {
        public const string ModelRoot = "Art/Models/";
        public const string TextureRoot = "Art/Textures/";

        /// <summary>Unity's built-in "Ignore Raycast" layer.</summary>
        public const int IgnoreRaycastLayer = 2;

        static readonly Dictionary<string, GameObject> ModelCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<MaterialKey, Material> MaterialCache = new Dictionary<MaterialKey, Material>();

        /// <summary>Colour + emission pair used as the palette material cache key.</summary>
        struct MaterialKey : IEquatable<MaterialKey>
        {
            readonly Color32 _color;
            readonly int _emission;

            public MaterialKey(Color color, float emission)
            {
                _color = color;
                _emission = Mathf.RoundToInt(Mathf.Clamp01(emission) * 255f);
            }

            public bool Equals(MaterialKey other)
            {
                return _emission == other._emission && _color.Equals(other._color);
            }

            public override bool Equals(object obj)
            {
                return obj is MaterialKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked { return (_color.GetHashCode() * 397) ^ _emission; }
            }
        }

        static Shader FindLitShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return shader;
        }

        /// <summary>
        /// Loads a generated model by name (for example "char_knight") from
        /// Resources/Art/Models. Returns null when the model is missing.
        /// </summary>
        public static GameObject LoadModel(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (ModelCache.TryGetValue(name, out GameObject cached)) return cached;

            GameObject model = Resources.Load<GameObject>(ModelRoot + name);
            ModelCache[name] = model;
            if (model == null)
            {
                Debug.LogWarning("[ModelLibrary] Missing model at Resources/" + ModelRoot + name);
            }
            return model;
        }

        /// <summary>
        /// Loads a generated texture by name (for example "tex_grass") from
        /// Resources/Art/Textures. Pixel art stays crisp via point filtering.
        /// Returns null when the texture is missing.
        /// </summary>
        public static Texture2D LoadTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (TextureCache.TryGetValue(name, out Texture2D cached)) return cached;

            Texture2D texture = Resources.Load<Texture2D>(TextureRoot + name);
            if (texture != null) texture.filterMode = FilterMode.Point;
            TextureCache[name] = texture;
            if (texture == null)
            {
                Debug.LogWarning("[ModelLibrary] Missing texture at Resources/" + TextureRoot + name);
            }
            return texture;
        }

        /// <summary>
        /// Returns a cached URP Lit material for the colour/emission pair so
        /// repeated spawns share one material.
        /// </summary>
        public static Material PaletteMaterial(Color color, float emission = 0f)
        {
            var key = new MaterialKey(color, emission);
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Shader shader = FindLitShader();
            if (shader == null)
            {
                Debug.LogWarning("[ModelLibrary] No Lit shader found; palette material unavailable.");
                return null;
            }

            var material = new Material(shader)
            {
                name = "Palette_" + ColorUtility.ToHtmlStringRGB(color),
            };
            material.color = color;
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            MaterialCache[key] = material;
            return material;
        }

        /// <summary>
        /// Instantiates a generated model under <paramref name="parent"/>.
        /// Colliders are stripped, the instance is moved to the Ignore Raycast
        /// layer and - when a tint is supplied - default materials are replaced
        /// with a cached palette material (authored materials are kept).
        /// <paramref name="position"/> is local to the parent, or world space
        /// when the parent is null. Returns null when the model is missing.
        /// </summary>
        public static GameObject Spawn(string name, Transform parent, Vector3 position,
                                       float scale = 1f, Color? tint = null)
        {
            GameObject prefab = LoadModel(name);
            if (prefab == null) return null;

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            instance.name = name;

            Transform transform = instance.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localScale = Vector3.one * scale;

            StripColliders(instance);
            ApplyPalette(instance, tint);
            SetLayerRecursively(instance, IgnoreRaycastLayer);
            return instance;
        }

        static void StripColliders(GameObject root)
        {
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(collider);
                else UnityEngine.Object.DestroyImmediate(collider);
            }
        }

        static void ApplyPalette(GameObject root, Color? tint)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material existing = materials[i];
                    if (!IsDefaultMaterial(existing)) continue; // keep authored materials
                    Color color = tint ?? (existing != null ? existing.color : Color.white);
                    Material palette = PaletteMaterial(color);
                    if (palette == null) continue;
                    materials[i] = palette;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        /// <summary>True for null materials and the importer's default material.</summary>
        static bool IsDefaultMaterial(Material material)
        {
            if (material == null) return true;
            return material.name.StartsWith("Default", StringComparison.OrdinalIgnoreCase);
        }

        static void SetLayerRecursively(GameObject root, int layer)
        {
            foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
            {
                transform.gameObject.layer = layer;
            }
        }
    }
}
