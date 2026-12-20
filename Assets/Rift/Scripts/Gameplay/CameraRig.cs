using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Smooth follow camera you can move yourself: right-drag to orbit,
    /// scroll to zoom, Q/E to rotate. Pulls in when terrain blocks the view.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public float Distance = 12f;
        public float MinDistance = 6f;
        public float MaxDistance = 20f;
        public float Yaw;
        public float Pitch = 52f;
        public float Smooth = 8f;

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
            Vector3 pivot = Target != null ? Target.position + Vector3.up * 1.2f : new Vector3(0f, 1.2f, 0f);
            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 desired = pivot - rotation * Vector3.forward * Distance;

            if (Physics.Linecast(pivot, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
                desired = hit.point + hit.normal * 0.35f;

            float t = 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(pivot - transform.position), t);
            transform.position += Fx.Juice.TickShake(Time.unscaledDeltaTime);
        }
    }
}
