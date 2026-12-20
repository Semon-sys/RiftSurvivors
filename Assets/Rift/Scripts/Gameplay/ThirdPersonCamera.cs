using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Standalone third-person mouse-look camera: yaw/pitch orbit, scroll zoom,
    /// smooth follow, terrain collision and a speed-scaled FOV kick.
    /// It targets a <see cref="PlayerController"/> (chosen over a bare Transform so the
    /// FOV kick can read <see cref="PlayerController.CurrentSpeed"/> and
    /// <see cref="PlayerController.Stats"/> directly); assign Target when spawning.
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [Tooltip("Player to follow. If null the camera keeps its current position.")]
        public PlayerController Target;

        [Header("Look")]
        [Tooltip("Degrees per mouse pixel of input.")]
        public float Sensitivity = 0.14f;
        public float MinPitch = -25f;
        public float MaxPitch = 80f;

        [Header("Zoom")]
        public float Distance = 10f;
        public float MinDistance = 6f;
        public float MaxDistance = 18f;
        [Tooltip("Scroll units to metres.")]
        public float ZoomStep = 0.01f;

        [Header("Follow")]
        public float Smooth = 14f;
        public float PivotHeight = 1.2f;
        public float CollisionPadding = 0.35f;
        public float MinCollisionDistance = 1.5f;

        [Header("FOV kick")]
        [Tooltip("Field of view at rest; the camera's own FOV is used when this is 0.")]
        public float BaseFov;
        [Tooltip("Extra degrees at full speed (MoveSpeed and beyond).")]
        public float FovKick = 5f;
        public float FovSmooth = 8f;

        [Header("Cursor")]
        public bool LockCursorOnStart;

        /// <summary>Camera yaw in degrees; kept public so gameplay code can align movement.</summary>
        public float Yaw;
        /// <summary>Camera pitch in degrees (positive looks down from above).</summary>
        public float Pitch = 25f;

        Camera _camera;
        Vector3 _smoothedPosition;
        Vector3 _pivot;
        bool _initialized;
        float _baseFov;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _baseFov = BaseFov > 0f ? BaseFov : (_camera != null ? _camera.fieldOfView : 60f);
            _pivot = transform.position + Vector3.up * PivotHeight;
        }

        void Start()
        {
            if (LockCursorOnStart) SetCursorLock(true);
        }

        /// <summary>Locks and hides the OS cursor, or releases it for menus.</summary>
        public void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>Feeds the shared screen-shake pool consumed in LateUpdate.</summary>
        public void AddShake(float amount) => Juice.AddShake(amount);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool looking = Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed;
                if (looking)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    Yaw += delta.x * Sensitivity;
                    Pitch -= delta.y * Sensitivity;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    Distance = Mathf.Clamp(Distance - scroll * ZoomStep, MinDistance, MaxDistance);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursorLock(false);

            Pitch = Mathf.Clamp(Pitch, MinPitch, MaxPitch);
            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
            UpdateFov(dt);
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float t = 1f - Mathf.Exp(-Smooth * dt);

            Vector3 desiredPivot = Target != null
                ? Target.transform.position + Vector3.up * PivotHeight
                : _pivot;
            _pivot = _initialized ? Vector3.Lerp(_pivot, desiredPivot, t) : desiredPivot;

            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 desired = _pivot - rotation * Vector3.forward * Distance;

            // Only static geometry pushes the camera in; the player sits on Ignore Raycast.
            if (Physics.Linecast(_pivot, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Clamp((hit.point - _pivot).magnitude - CollisionPadding, MinCollisionDistance, Distance);
                desired = _pivot - rotation * Vector3.forward * allowed;
            }

            if (!_initialized)
            {
                _smoothedPosition = desired;
                _initialized = true;
            }

            _smoothedPosition = Vector3.Lerp(_smoothedPosition, desired, t);

            transform.position = _smoothedPosition + Juice.TickShake(dt);
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(_pivot - _smoothedPosition), t);
        }

        void UpdateFov(float dt)
        {
            if (_camera == null) return;

            float speedRatio = 0f;
            if (Target != null && Target.Stats != null)
                speedRatio = Mathf.Clamp(Target.CurrentSpeed / Mathf.Max(1f, Target.Stats.MoveSpeed), 0f, 1.6f);

            float targetFov = _baseFov + FovKick * speedRatio;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1f - Mathf.Exp(-FovSmooth * dt));
        }
    }
}
