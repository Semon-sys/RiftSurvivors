using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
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
    /// Look speed and the default zoom are read from <see cref="GameSettings"/>
    /// (never written) so the settings menu applies live.
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [Tooltip("Player to follow. If null the camera keeps its current position.")]
        public PlayerController Target;

        [Header("Look")]
        [Tooltip("Degrees per mouse pixel of input. Re-synced from GameSettings.Sensitivity when that setting changes.")]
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
        [Tooltip("Extra metres of third-person distance at full speed rush: the world opens up as you zoom.")]
        public float SpeedDolly = 2.2f;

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
        float _speedRush;
        float _lastSettingsSensitivity = float.NaN;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _baseFov = BaseFov > 0f ? BaseFov : (_camera != null ? _camera.fieldOfView : 60f);
            _pivot = transform.position + Vector3.up * PivotHeight;
        }

        void Start()
        {
            if (LockCursorOnStart) SetCursorLock(true);
            ApplySettings(true);
        }

        /// <summary>Locks and hides the OS cursor, or releases it for menus.</summary>
        public void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>Feeds the shared screen-shake pool consumed in LateUpdate.</summary>
        public void AddShake(float amount) => Juice.AddShake(amount);

        /// <summary>
        /// Reads the persisted camera settings (read-only): the sensitivity slider
        /// scales the look speed and the saved distance is the default zoom.
        /// Runs every frame so a menu change applies without restarting the run.
        /// </summary>
        void ApplySettings(bool resetDistance)
        {
            float sensitivity = Mathf.Clamp(GameSettings.Sensitivity, 0.2f, 3f);
            if (!Mathf.Approximately(sensitivity, _lastSettingsSensitivity))
            {
                _lastSettingsSensitivity = sensitivity;
                Sensitivity = 0.14f * sensitivity;
            }

            if (resetDistance)
                Distance = Mathf.Clamp(GameSettings.CameraDistance, MinDistance, MaxDistance);
        }

        void Update()
        {
            ApplySettings(false);

            float dt = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                // Only steer while the cursor is captured (or the player is right-dragging).
                bool looking = Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed;
                if (looking)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    Yaw += delta.x * Sensitivity;
                    float ySign = GameSettings.InvertY ? 1f : -1f;
                    Pitch += delta.y * Sensitivity * ySign;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (!GameSettings.ScrollWheelBhop && Mathf.Abs(scroll) > 0.01f)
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
            float distance = Distance + SpeedDolly * _speedRush;
            Vector3 desired = _pivot - rotation * Vector3.forward * distance;

            // Only static geometry pushes the camera in; the player sits on Ignore Raycast.
            if (Physics.Linecast(_pivot, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Clamp((hit.point - _pivot).magnitude - CollisionPadding, MinCollisionDistance, distance);
                desired = _pivot - rotation * Vector3.forward * allowed;
            }

            if (!_initialized)
            {
                _smoothedPosition = desired;
                _initialized = true;
            }

            _smoothedPosition = Vector3.Lerp(_smoothedPosition, desired, t);

            transform.position = _smoothedPosition + Juice.TickShake(dt) * Mathf.Clamp01(GameSettings.ScreenShake);
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(_pivot - _smoothedPosition), t);
        }

        /// <summary>FOV only widens past this multiple of base move speed.</summary>
        const float RushSpeedMultiplier = 1.15f;

        /// <summary>Full kick at this multiple; the safety ceiling bounds the rest.</summary>
        const float RushFullMultiplier = 1.9f;

        void UpdateFov(float dt)
        {
            if (_camera == null) return;

            float speedRatio = 0f;
            if (Target != null && Target.Stats != null)
                speedRatio = Target.CurrentHorizontalSpeed / Mathf.Max(1f, Target.BaseMoveSpeed);

            // Nothing below 1.15x: a plain walk or first jump never widens the view.
            float rush = speedRatio > RushSpeedMultiplier
                ? Mathf.Clamp01((speedRatio - RushSpeedMultiplier) / (RushFullMultiplier - RushSpeedMultiplier))
                : 0f;
            rush = Mathf.SmoothStep(0f, 1f, rush);

            float baseFov = BaseFov > 0f ? BaseFov : Mathf.Clamp(GameSettings.BaseFov, 65f, 105f);
            _baseFov = baseFov;
            float fovKick = GameSettings.HighSpeedFovKick ? FovKick : 0f;

            // One smoothed rush drives both the FOV and the speed dolly, so the
            // zoom-out and the field-of-view widen together and never pop.
            _speedRush = Mathf.Lerp(_speedRush, rush, 1f - Mathf.Exp(-FovSmooth * dt));
            float targetFov = _baseFov + fovKick * _speedRush;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1f - Mathf.Exp(-FovSmooth * dt));
        }
    }
}
