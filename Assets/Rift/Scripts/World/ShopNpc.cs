using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Chunky low-poly shop keeper standing at a stall near the spawn clearing.
    /// It idles with a bob and sway, turns to watch the player, waves now and
    /// then and shows a floating "[E] ..." prompt. Pressing E in range raises
    /// <see cref="ShopOpened"/> with the shop id ("gold_shop" / "item_shop") so
    /// the director can sell an item for gold.
    /// </summary>
    public sealed class ShopNpc : Interactable
    {
        /// <summary>Cheap in-run vendor: random item for a small gold price.</summary>
        public const string GoldShopId = "gold_shop";
        /// <summary>Premium in-run vendor: rarer item for a bigger gold price.</summary>
        public const string ItemShopId = "item_shop";

        /// <summary>Distance at which the NPC turns to watch the player.</summary>
        public const float LookRadius = 8f;

        /// <summary>Shop id this NPC opens ("gold_shop" or "item_shop").</summary>
        public string ShopId { get; private set; } = GoldShopId;

        /// <summary>Floating prompt shown above the NPC.</summary>
        public string Prompt { get; private set; } = "[E] GOLD SHOP";

        /// <summary>Raised with the shop id ("gold_shop"/"item_shop") when the player presses E near a shop NPC.</summary>
        public static event System.Action<string> ShopOpened;

        Transform _body;
        Vector3 _bodyHome;
        float _yaw;

        Transform _armPivot;
        float _waveCountdown = 4f;
        float _waveTime = -1f;
        float _idle;

        TextMesh _prompt;
        Transform _promptRoot;
        Camera _cachedCamera;
        Color _tint;
        float _shopCooldown;

        public static ShopNpc Create(Vector3 position, Transform parent, string shopId = GoldShopId)
        {
            bool premium = shopId == ItemShopId;
            var go = new GameObject(premium ? "ItemShopNpc" : "GoldShopNpc");
            go.transform.SetParent(parent, false);
            var npc = go.AddComponent<ShopNpc>();
            npc.ShopId = string.IsNullOrEmpty(shopId) ? GoldShopId : shopId;
            npc.Prompt = npc.ShopId == ItemShopId ? "[E] ITEM SHOP" : "[E] GOLD SHOP";
            npc.InteractRadius = 2.8f;
            npc.PlaceAt(position);
            npc.Build();
            return npc;
        }

        void Build()
        {
            _tint = ShopId == ItemShopId ? Palette.Violet : Palette.Amber;
            BuildStall();
            BuildBody();
            BuildArm();
            BuildPrompt();
            _waveCountdown = 3f + Mathf.Abs(transform.position.x * 0.21f + transform.position.z * 0.13f) % 4f;
        }

        protected override void Tick(float dt)
        {
            Animate(dt);
            _shopCooldown = Mathf.Max(0f, _shopCooldown - dt);
            if (_shopCooldown > 0f || !PlayerNear(InteractRadius) || !InteractPressed()) return;

            _shopCooldown = 0.4f;
            ShopOpened?.Invoke(ShopId);
            Play("pickup", 0.5f);
        }

        // ------------------------------------------------------------- visuals

        void BuildStall()
        {
            Color wood = new Color(0.16f, 0.11f, 0.08f);
            Vector3 origin = transform.position;

            PrimitiveFactory.Primitive(PrimitiveType.Cube, origin + new Vector3(0f, 0.45f, 1.55f),
                new Vector3(1.8f, 0.9f, 0.65f), wood, 0.05f, transform);
            PrimitiveFactory.Primitive(PrimitiveType.Cube, origin + new Vector3(0f, 0.93f, 1.55f),
                new Vector3(1.9f, 0.08f, 0.72f), _tint, 1.3f, transform);

            for (int side = -1; side <= 1; side += 2)
            {
                PrimitiveFactory.Primitive(PrimitiveType.Cube, origin + new Vector3(side * 0.8f, 1.35f, 1.32f),
                    new Vector3(0.1f, 2.7f, 0.1f), wood, 0.05f, transform);
            }

            PrimitiveFactory.Primitive(PrimitiveType.Cube, origin + new Vector3(0f, 2.72f, 1.42f),
                new Vector3(2f, 0.1f, 0.9f), _tint, 0.9f, transform);
        }

        void BuildBody()
        {
            GameObject model = ModelLibrary.Spawn("char_warrior_custom", transform, Vector3.zero, 1f, _tint);
            bool warrior = model != null;
            if (model == null) model = ModelLibrary.Spawn("char_knight", transform, Vector3.zero, 1f, _tint);
            if (model == null) model = ModelLibrary.Spawn("char_skelly", transform, Vector3.zero, 1f, _tint);
            if (model == null)
                model = PrimitiveFactory.Primitive(PrimitiveType.Capsule, transform.position + Vector3.up * 0.8f,
                    new Vector3(0.72f, 0.8f, 0.72f), _tint, 0.9f, transform);

            HideCollisionProxies(model);
            if (warrior) PlayIdle(model);
            NormalizeHeight(model, 1.65f);
            _body = model.transform;
            _body.localPosition += new Vector3(0f, 0f, -0.25f);
            _bodyHome = _body.localPosition;
        }

        /// <summary>Runs the shared warrior Idle on the shop keeper so it is not stuck in its bind pose.</summary>
        static void PlayIdle(GameObject model)
        {
            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("WarriorAnimator");
            if (controller != null) animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
        }

        void BuildArm()
        {
            var pivot = new GameObject("WaveArm");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = new Vector3(0.45f, 1.2f, 0f);
            _armPivot = pivot.transform;

            Vector3 shoulder = pivot.transform.position;
            PrimitiveFactory.Primitive(PrimitiveType.Capsule, shoulder + Vector3.up * 0.16f,
                new Vector3(0.1f, 0.16f, 0.1f), _tint, 0.7f, pivot.transform);
            PrimitiveFactory.Primitive(PrimitiveType.Sphere, shoulder + Vector3.up * 0.36f,
                Vector3.one * 0.15f, _tint, 1.4f, pivot.transform);

            pivot.SetActive(false);
        }

        void BuildPrompt()
        {
            var go = new GameObject("Prompt");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            _promptRoot = go.transform;

            _prompt = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _prompt.font = font;
            _prompt.text = Prompt;
            _prompt.fontSize = 48;
            _prompt.characterSize = 0.06f;
            _prompt.anchor = TextAnchor.MiddleCenter;
            _prompt.alignment = TextAlignment.Center;
            _prompt.color = _tint;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (font != null) renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ----------------------------------------------------------- animation

        void Animate(float dt)
        {
            _idle += dt;

            Transform player = PlayerTransform;
            if (player != null)
            {
                Vector3 to = player.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.001f && to.sqrMagnitude <= LookRadius * LookRadius)
                {
                    float target = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, target, 200f * dt);
                }
            }

            if (_body != null)
            {
                float bob = Mathf.Sin(_idle * 2.4f) * 0.045f;
                float sway = Mathf.Sin(_idle * 1.4f) * 3.5f;
                _body.localPosition = _bodyHome + Vector3.up * bob;
                _body.localRotation = Quaternion.Euler(0f, _yaw, sway);
            }

            AnimateWave(dt);
            AnimatePrompt();
        }

        void AnimateWave(float dt)
        {
            if (_waveTime < 0f)
            {
                _waveCountdown -= dt;
                if (_waveCountdown > 0f) return;
                _waveTime = 0f;
            }

            const float duration = 1.6f;
            _waveTime += dt;
            float t = _waveTime / duration;
            if (_armPivot == null || t >= 1f)
            {
                _waveTime = -1f;
                _waveCountdown = 7f + Mathf.Abs(Mathf.Sin(_idle * 0.7f)) * 6f;
                if (_armPivot != null)
                {
                    _armPivot.localRotation = Quaternion.identity;
                    _armPivot.gameObject.SetActive(false);
                }
                return;
            }

            _armPivot.gameObject.SetActive(true);
            float raise = Mathf.Sin(t * Mathf.PI);
            float wave = Mathf.Sin(t * Mathf.PI * 8f) * 18f;
            _armPivot.localRotation = Quaternion.Euler(0f, _yaw, -(50f + wave) * raise);
        }

        void AnimatePrompt()
        {
            if (_promptRoot == null) return;
            if (_cachedCamera == null) _cachedCamera = Camera.main;
            if (_cachedCamera != null) _promptRoot.rotation = _cachedCamera.transform.rotation;

            float bob = Mathf.Sin(_idle * 2f) * 0.06f;
            _promptRoot.localPosition = new Vector3(0f, 2.35f + bob, 0f);

            if (_prompt == null) return;
            bool near = PlayerNear(InteractRadius);
            Color color = near ? Color.white : _tint;
            color.a = near ? 1f : 0.7f;
            _prompt.color = color;
        }

        // -------------------------------------------------------------- models

        static void HideCollisionProxies(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].gameObject.name.IndexOf("_COL", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    renderers[i].enabled = false;
            }
        }

        static void NormalizeHeight(GameObject model, float targetHeight)
        {
            if (!MeasureBounds(model, out Bounds bounds) || bounds.size.y <= 0.001f) return;

            Transform body = model.transform;
            body.localScale *= targetHeight / bounds.size.y;

            if (!MeasureBounds(model, out bounds)) return;
            float parentY = body.parent != null ? body.parent.position.y : 0f;
            body.localPosition -= Vector3.up * (bounds.min.y - parentY);
        }

        static bool MeasureBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                if (!has)
                {
                    bounds = renderers[i].bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }
            return has;
        }
    }
}
