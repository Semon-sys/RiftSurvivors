using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Smooth follow camera you can move yourself: right-drag to orbit,
    /// scroll to zoom, Q/E to rotate. Only terrain/static geometry can push it in.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public Vector3 PivotOffset;
        public float Distance = 11f;
        public float MinDistance = 6f;
        public float MaxDistance = 20f;
        public float Yaw;
        public float Pitch = 42f;
        public float Smooth = 14f;

        Vector3 _smoothedPosition;
        bool _initialized;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Yaw += mouse.delta.x.ReadValue() * 0.18f;
                    Pitch -= mouse.delta.y.ReadValue() * 0.14f;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Distance -= scroll * 0.01f;
            }
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) Yaw -= 90f * dt;
                if (kb.eKey.isPressed) Yaw += 90f * dt;
            }

            Pitch = Mathf.Clamp(Pitch, 25f, 75f);
            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
            if (Target == null) Yaw += 6f * dt;
        }

        void LateUpdate()
        {
            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = (Target != null ? Target.position + Vector3.up * 1.2f : new Vector3(0f, 1.2f, 0f))
                + rotation * PivotOffset;
            Vector3 desired = pivot - rotation * Vector3.forward * Distance;

            // Pull in only for static geometry; dynamic objects sit on the Ignore Raycast layer.
            if (Physics.Linecast(pivot, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Clamp((hit.point - pivot).magnitude - 0.35f, 4f, Distance);
                desired = pivot - rotation * Vector3.forward * allowed;
            }

            if (!_initialized)
            {
                _smoothedPosition = desired;
                _initialized = true;
            }

            float t = 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime);
            _smoothedPosition = Vector3.Lerp(_smoothedPosition, desired, t);

            transform.position = _smoothedPosition + Fx.Juice.TickShake(Time.unscaledDeltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(pivot - _smoothedPosition), t);
        }
    }
}
