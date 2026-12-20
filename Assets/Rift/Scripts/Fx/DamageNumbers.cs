using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>Pooled floating damage numbers in the world.</summary>
    public sealed class DamageNumbers : MonoBehaviour
    {
        struct Entry
        {
            public TextMesh Text;
            public Vector3 Start;
            public float Life;
            public float MaxLife;
            public Color Color;
        }

        readonly List<Entry> _active = new List<Entry>();
        readonly Stack<TextMesh> _pool = new Stack<TextMesh>();
        Font _font;
        Material _fontMat;

        public static DamageNumbers Create(Transform parent)
        {
            var go = new GameObject("DamageNumbers");
            go.transform.SetParent(parent, false);
            var numbers = go.AddComponent<DamageNumbers>();
            numbers.Init();
            return numbers;
        }

        void Init()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font != null) _fontMat = _font.material;
        }

        public void Show(Vector3 position, int amount, bool crit)
        {
            if (_font == null || _active.Count > 60) return;
            TextMesh text = _pool.Count > 0 ? _pool.Pop() : CreateText();
            text.gameObject.SetActive(true);
            text.text = amount.ToString();
            text.fontSize = crit ? 64 : 40;
            text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = crit ? Palette.Amber : Color.white;
            text.transform.position = position + Random.insideUnitSphere * 0.35f;
            text.transform.localScale = crit ? Vector3.one * 1.3f : Vector3.one;
            _active.Add(new Entry
            {
                Text = text,
                Start = text.transform.position,
                Life = 0.55f,
                MaxLife = 0.55f,
                Color = text.color
            });
        }

        TextMesh CreateText()
        {
            var go = new GameObject("DamageNumber");
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<TextMesh>();
            text.font = _font;
            go.GetComponent<MeshRenderer>().sharedMaterial = _fontMat;
            return text;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Entry e = _active[i];
                e.Life -= dt;
                if (e.Life <= 0f)
                {
                    e.Text.gameObject.SetActive(false);
                    _pool.Push(e.Text);
                    _active.RemoveAt(i);
                    continue;
                }
                float t = 1f - e.Life / e.MaxLife;
                e.Text.transform.position = e.Start + Vector3.up * (t * 1.3f);
                Color c = e.Color;
                c.a = Mathf.Clamp01(e.Life / 0.35f);
                e.Text.color = c;
                _active[i] = e;
            }
        }
    }
}
