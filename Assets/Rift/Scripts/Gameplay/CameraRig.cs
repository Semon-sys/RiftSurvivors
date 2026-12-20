using UnityEngine;

namespace RiftSurvivors.Gameplay
{
    /// <summary>Smooth third-person follow camera with shake.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public Vector3 Offset = new Vector3(0f, 11f, -9f);
        public float Smooth = 6f;

        void LateUpdate()
        {
            if (Target == null) return;
            Vector3 desired = Target.position + Offset;
            float t = 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
            transform.LookAt(Target.position + Vector3.up * 1.2f);
            transform.position += Fx.Juice.TickShake(Time.unscaledDeltaTime);
        }
    }
}
