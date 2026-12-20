using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Visuals
{
    /// <summary>A glowing pad that launches the player into the air.</summary>
    public sealed class JumpPad : MonoBehaviour
    {
        const float TriggerRadius = 1.3f;
        const float LaunchSpeed = 15f;
        float _cooldown;
        Transform _disc;

        public static JumpPad Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("JumpPad");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var pad = go.AddComponent<JumpPad>();
            pad.Build();
            return pad;
        }

        void Build()
        {
            GameObject disc = PrimitiveFactory.Primitive(PrimitiveType.Cylinder, transform.position + Vector3.up * 0.12f,
                new Vector3(1.8f, 0.06f, 1.8f), Palette.Amber, 2f, transform);
            _disc = disc.transform;
            PrimitiveFactory.Primitive(PrimitiveType.Sphere, transform.position + Vector3.up * 0.2f,
                Vector3.one * 2.4f, Palette.A(Palette.Amber, 0.4f), 1.4f, transform);
        }

        void Update()
        {
            if (_disc != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.08f;
                _disc.localScale = new Vector3(1.8f * pulse, 0.06f, 1.8f * pulse);
            }

            GameDirector director = GameDirector.I;
            if (director == null || director.Player == null || !director.IsSimulating) return;
            if (_cooldown > 0f)
            {
                _cooldown -= Time.deltaTime;
                return;
            }

            Vector3 to = director.Player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > TriggerRadius * TriggerRadius) return;

            _cooldown = 0.6f;
            director.Player.Launch(Vector3.up * LaunchSpeed + to.normalized * 2f);
            director.PlayAudio("dash", 0.7f, 0.15f);
            Juice.AddShake(0.1f);
        }
    }
}
