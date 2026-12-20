using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Visuals
{
    /// <summary>A one-use obelisk that grants a random upgrade when touched. Resets every run.</summary>
    public sealed class Shrine : MonoBehaviour
    {
        Transform _crystal;
        bool _used;

        public static Shrine Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("Shrine");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var shrine = go.AddComponent<Shrine>();
            shrine.Build();
            return shrine;
        }

        void Build()
        {
            PrimitiveFactory.Primitive(PrimitiveType.Cylinder, transform.position + Vector3.up * 0.3f,
                new Vector3(1.6f, 0.3f, 1.6f), Palette.Violet, 0.9f, transform);
            GameObject crystal = PrimitiveFactory.Primitive(PrimitiveType.Cube, transform.position + Vector3.up * 1.7f,
                new Vector3(0.5f, 2.2f, 0.5f), Palette.Magenta, 2.4f, transform);
            crystal.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            _crystal = crystal.transform;
        }

        public void ResetShrine()
        {
            _used = false;
            gameObject.SetActive(true);
        }

        void Update()
        {
            GameDirector director = GameDirector.I;
            if (director == null || director.Player == null || !director.IsSimulating) return;

            if (_crystal != null) _crystal.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
            if (_used) return;

            Vector3 to = director.Player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1.6f * 1.6f) return;

            _used = true;
            gameObject.SetActive(false);
            director.GrantShrineReward(transform.position);
        }
    }
}
