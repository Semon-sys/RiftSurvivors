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

        /// <summary>Height budget for the player warrior, shop NPCs and menu characters (metres).</summary>
        public const float CharacterHeight = 1.8f;
        /// <summary>Height budget for standard enemies (metres) - inside the 1.4-2.0u band.</summary>
        public const float EnemyHeight = 1.5f;
        /// <summary>Height budget for stage bosses (metres) - inside the 3.2-4.2u band.</summary>
        public const float BossHeight = 3.6f;
        /// <summary>Height budget for mini bosses (metres).</summary>
        public const float MinibossHeight = 3.2f;
        /// <summary>Height budget for breakable pots (metres).</summary>
        public const float PotHeight = 0.9f;
        /// <summary>Height budget for shrines and altars (metres).</summary>
        public const float ShrineHeight = 2.4f;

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
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/SimpleLit");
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
        /// Maps every playable character id in CharacterDatabase to a valid Resources model name
        /// plus a subtle class tint so all 10 classes render distinctly and never return null.
        /// </summary>
        public static string CharacterModelFor(string characterId, out Color? tint)
        {
            switch (characterId)
            {
                case "knight":
                    tint = null;
                    return "char_warrior_custom";
                case "ranger":
                    tint = new Color(0.55f, 0.92f, 0.58f);
                    return "char_fox";
                case "mage":
                    tint = new Color(0.62f, 0.78f, 1f);
                    return "char_mage";
                case "berserker":
                    tint = new Color(1f, 0.52f, 0.48f);
                    return "char_brawler";
                case "cleric":
                    tint = new Color(1f, 0.94f, 0.74f);
                    return "char_climber";
                case "ninja":
                    tint = new Color(0.42f, 0.54f, 0.82f);
                    return "char_fox";
                case "gunslinger":
                    tint = new Color(0.96f, 0.74f, 0.44f);
                    return "char_climber";
                case "druid":
                    tint = new Color(0.46f, 0.88f, 0.52f);
                    return "char_mage";
                case "sentinel":
                    tint = new Color(0.68f, 0.80f, 0.96f);
                    return "char_knight";
                case "warlock":
                    tint = new Color(0.78f, 0.52f, 1f);
                    return "char_skelly";
                default:
                    tint = null;
                    return "char_knight";
            }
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
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.enableInstancing = true;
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

            // Outer pivot: holds the normalised scale and is what callers move.
            // The Animator lives deeper, so no clip can ever overwrite this scale.
            var instance = new GameObject(name);
            Transform outer = instance.transform;
            outer.SetParent(parent, false);
            outer.localPosition = position;
            outer.localRotation = Quaternion.identity;   // +Z forward
            outer.localScale = Vector3.one;

            // Isolated animation pivot: the visual (with its Animator) hangs below
            // this transform; procedural layers only ever touch the pivot.
            var pivotObject = new GameObject("ModelPivot");
            Transform pivot = pivotObject.transform;
            pivot.SetParent(outer, false);

            GameObject visual = UnityEngine.Object.Instantiate(prefab);
            visual.name = name + "_Visual";
            Transform visualTransform = visual.transform;
            visualTransform.SetParent(pivot, false);
            visualTransform.localPosition = Vector3.zero;
            visualTransform.localRotation = Quaternion.identity;
            visualTransform.localScale = Vector3.one;

            StripColliders(visual);
            ApplyPalette(visual, tint);
            SetLayerRecursively(instance, IgnoreRaycastLayer);

            float targetHeight = TargetHeight(name);
            if (targetHeight > 0f)
            {
                // Bounds come from every renderer (SkinnedMeshRenderer, MeshRenderer
                // under MeshFilter, ...), in world space, so nested parent scaling is
                // folded in before the height is normalised.
                if (TryMeasureWorldBounds(instance, out Bounds bounds) && bounds.size.y > 0.0001f)
                {
                    float target = targetHeight * Mathf.Max(0.01f, scale);
                    outer.localScale = Vector3.one * (target / bounds.size.y);
                }
                else
                {
                    outer.localScale = Vector3.one * scale;
                }

                // Feet pivot: the visual is lifted so its lowest point sits on the
                // spawn point's floor plane (y = 0 in the model's own space).
                if (TryMeasureWorldBounds(instance, out Bounds placed))
                {
                    float feetDelta = outer.position.y - placed.min.y;
                    if (Mathf.Abs(feetDelta) > 0.0001f) outer.position += Vector3.up * feetDelta;
                }
            }
            else
            {
                // Props keep the caller's scale so terrain scatter stays varied.
                outer.localScale = Vector3.one * scale;
            }

            AttachAnimation(visual, name);
            return instance;
        }

        /// <summary>
        /// Authored world height for a model category, or 0 when the caller's scale
        /// should be kept (generic props). Every creature shares one readable
        /// silhouette scale no matter what units its FBX was exported in.
        /// </summary>
        static float TargetHeight(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0f;
            if (name.StartsWith("char_", StringComparison.OrdinalIgnoreCase)) return CharacterHeight;
            if (name.StartsWith("enemy_", StringComparison.OrdinalIgnoreCase))
            {
                if (name.IndexOf("stage_boss", StringComparison.OrdinalIgnoreCase) >= 0) return BossHeight;
                if (name.IndexOf("miniboss", StringComparison.OrdinalIgnoreCase) >= 0) return MinibossHeight;
                return EnemyHeight;
            }
            if (name.StartsWith("prop_pot_", StringComparison.OrdinalIgnoreCase)) return PotHeight;
            if (name.StartsWith("prop_shrine_", StringComparison.OrdinalIgnoreCase)) return ShrineHeight;
            return 0f;
        }

        /// <summary>
        /// Combined world bounds of every visible renderer under <paramref name="root"/>.
        /// Renderer.bounds is used for both SkinnedMeshRenderer and MeshFilter
        /// hierarchies; a skinned renderer that has not been posed yet (empty world
        /// bounds in edit mode) falls back to its authored local bounds.
        /// </summary>
        static bool TryMeasureWorldBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            if (root == null) return false;

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !renderer.enabled) continue;
                if (!renderer.gameObject.activeInHierarchy) continue;
                if (renderer.gameObject.name.IndexOf("_COL", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer) continue;

                Bounds world = renderer.bounds;
                if (world.size.sqrMagnitude > 1e-8f)
                {
                    if (!has) { bounds = world; has = true; }
                    else bounds.Encapsulate(world);
                    continue;
                }

                Bounds local = renderer.localBounds;
                if (local.size.sqrMagnitude <= 1e-8f) continue;
                Matrix4x4 matrix = renderer.localToWorldMatrix;
                Vector3 min = local.min;
                Vector3 max = local.max;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? min.x : max.x,
                        (i & 2) == 0 ? min.y : max.y,
                        (i & 4) == 0 ? min.z : max.z);
                    Vector3 point = matrix.MultiplyPoint3x4(corner);
                    if (!has) { bounds = new Bounds(point, Vector3.zero); has = true; }
                    else bounds.Encapsulate(point);
                }
            }
            return has;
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
                    Color color = tint ?? (existing != null && existing.HasProperty("_Color") ? existing.color : Color.white);
                    Material palette = PaletteMaterial(color);
                    if (palette == null) continue;
                    materials[i] = palette;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
            SanitizeMaterials(root);
        }

        /// <summary>True for null materials and the importer's default material.</summary>
        static bool IsDefaultMaterial(Material material)
        {
            if (material == null) return true;
            return material.name.StartsWith("Default", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Guarantees every shared material renders under URP: pink
        /// Hidden/InternalErrorShader and built-in Standard slots become URP
        /// Lit/SimpleLit, textures sample with point filtering and instancing is on.
        /// </summary>
        static void SanitizeMaterials(GameObject root)
        {
            var resolved = new Dictionary<Material, Material>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null) continue;
                    if (!resolved.TryGetValue(material, out Material fixedMaterial))
                    {
                        fixedMaterial = SanitizeMaterial(material);
                        resolved[material] = fixedMaterial;
                    }
                    if (!ReferenceEquals(fixedMaterial, material))
                    {
                        materials[i] = fixedMaterial;
                        changed = true;
                    }
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        static Material SanitizeMaterial(Material material)
        {
            if (material == null) return null;
            Shader shader = material.shader;
            if (shader == null || IsBrokenShader(shader))
            {
                Shader lit = FindLitShader();
                if (lit == null) return material;
                var replacement = new Material(lit) { name = material.name + "_URP" };
                Color color = material.HasProperty("_Color") ? material.color : Color.white;
                replacement.color = color;
                if (replacement.HasProperty("_BaseColor")) replacement.SetColor("_BaseColor", color);
                if (material.HasProperty("_MainTex"))
                {
                    Texture main = material.mainTexture;
                    if (main != null)
                    {
                        replacement.mainTexture = main;
                        if (replacement.HasProperty("_BaseMap")) replacement.SetTexture("_BaseMap", main);
                    }
                }
                material = replacement;
            }

            material.enableInstancing = true;
            foreach (string property in material.GetTexturePropertyNames())
            {
                Texture texture = material.GetTexture(property);
                if (texture != null && texture.filterMode != FilterMode.Point) texture.filterMode = FilterMode.Point;
            }
            return material;
        }

        /// <summary>True for the pink error shader and any other hidden shader Unity cannot render.</summary>
        static bool IsBrokenShader(Shader shader)
        {
            if (shader == null) return true;
            string shaderName = shader.name;
            if (shaderName == "Hidden/InternalErrorShader") return true;
            if (shaderName.StartsWith("Hidden/", StringComparison.OrdinalIgnoreCase)) return true;
            // The built-in Standard shader renders magenta under URP.
            return shaderName == "Standard" || shaderName.StartsWith("Standard (", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Rigged characters get an Animator (WarriorAnimator for the imported
        /// warrior) plus a <see cref="CharacterAnimDriver"/> so Idle/Run cross-fades
        /// instead of freezing in the bind pose. The driver runs after the Animator
        /// and owns the scale of the transform it sits on.
        /// </summary>
        static void AttachAnimation(GameObject visual, string name)
        {
            if (visual == null || string.IsNullOrEmpty(name)) return;
            if (!name.StartsWith("char_", StringComparison.OrdinalIgnoreCase)) return;

            bool warrior = string.Equals(name, "char_warrior_custom", StringComparison.OrdinalIgnoreCase);
            Animator animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                if (!warrior) return;
                animator = visual.AddComponent<Animator>();
            }

            if (animator.runtimeAnimatorController == null && warrior)
            {
                RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("WarriorAnimator");
                if (controller != null) animator.runtimeAnimatorController = controller;
            }
            animator.applyRootMotion = false;
            if (animator.runtimeAnimatorController == null) return;

            if (animator.gameObject.GetComponent<CharacterAnimDriver>() == null)
                animator.gameObject.AddComponent<CharacterAnimDriver>();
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
