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
        /// <summary>Restyled variants (SM_WarriorKnight palette + ink outline); preferred when present.</summary>
        public const string ModelRootStyled = "Art/ModelsRestyled/";
        public const string TextureRoot = "Art/Textures/";

        /// <summary>Unity's built-in "Ignore Raycast" layer.</summary>
        public const int IgnoreRaycastLayer = 2;

        static readonly Dictionary<string, GameObject> ModelCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, string> ModelPathCache = new Dictionary<string, string>();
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
        /// Loads a generated model by name (for example "char_knight"), preferring
        /// the restyled set under Resources/Art/ModelsRestyled and falling back to
        /// Resources/Art/Models. Returns null when the model is missing from both.
        /// </summary>
        public static GameObject LoadModel(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (ModelCache.TryGetValue(name, out GameObject cached)) return cached;

            string path = ModelRootStyled + name;
            GameObject model = Resources.Load<GameObject>(path);
            if (model == null)
            {
                path = ModelRoot + name;
                model = Resources.Load<GameObject>(path);
            }
            ModelCache[name] = model;
            if (model == null)
            {
                ModelPathCache.Remove(name);
                Debug.LogWarning("[ModelLibrary] Missing model at Resources/" + ModelRootStyled + name +
                                 " or Resources/" + ModelRoot + name);
            }
            else
            {
                ModelPathCache[name] = path;
            }
            return model;
        }

        /// <summary>
        /// True when a restyled or legacy model exists for <paramref name="name"/>.
        /// </summary>
        public static bool HasModel(string name)
        {
            return LoadModel(name) != null;
        }

        /// <summary>
        /// Returns the Resources path actually used for <paramref name="name"/>
        /// (for example "Art/ModelsRestyled/char_knight" or "Art/Models/char_knight"),
        /// or null when the model is missing from both locations.
        /// </summary>
        public static string ModelPath(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (LoadModel(name) == null) return null;
            return ModelPathCache.TryGetValue(name, out string path) ? path : null;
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
            NormalizeModelScale(instance);

            StripColliders(instance);
            ApplyPalette(instance, tint);
            SetLayerRecursively(instance, IgnoreRaycastLayer);
            return instance;
        }

        /// <summary>
        /// FBX unit quirk: Blender writes the file in centimetres, so the imported mesh node can
        /// arrive with a uniform scale (100, 10 or 0.01). The metre geometry inside is authored
        /// correctly - normalise the uniform node scale to 1 so models render at their real size.
        /// </summary>
        static void NormalizeModelScale(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Vector3 ls = t.lossyScale;
                if (Mathf.Abs(ls.x - 1f) < 0.0001f) continue;
                if (Mathf.Abs(ls.x - ls.y) > 0.0001f || Mathf.Abs(ls.x - ls.z) > 0.0001f) continue;
                t.localScale /= ls.x;
            }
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
            RiftArtMaterials.Apply(root, tint);   // restyled slots (painted atlas + ink) handled there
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
