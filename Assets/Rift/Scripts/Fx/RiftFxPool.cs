using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Per-effect object pool. Effects rent a root, play once through <see cref="RiftFxPlayer"/>
    /// and return it; nothing allocates after warm-up. Caps keep hordes of enemies bounded.
    /// </summary>
    public static class RiftFxPool
    {
        static readonly Dictionary<string, Stack<GameObject>> Pools = new Dictionary<string, Stack<GameObject>>();
        static readonly Dictionary<string, int> Active = new Dictionary<string, int>();
        static readonly Dictionary<string, int> Created = new Dictionary<string, int>();
        static readonly Dictionary<string, int> Caps = new Dictionary<string, int>
        {
            { "arc", 12 }, { "impact", 48 }, { "nova", 16 }, { "shield", 6 },
            { "heal", 8 }, { "hurt", 4 }, { "death", 2 },
        };

        static Transform _root;

        public static Transform Root
        {
            get
            {
                if (_root == null)
                {
                    var go = new GameObject("RiftFxPool");
                    if (Application.isPlaying) Object.DontDestroyOnLoad(go);
                    _root = go.transform;
                }
                return _root;
            }
        }

        public static GameObject Rent(string key)
        {
            if (!Pools.TryGetValue(key, out Stack<GameObject> stack))
            {
                stack = new Stack<GameObject>();
                Pools[key] = stack;
            }
            GameObject go = null;
            // Skip entries whose object was destroyed while pooled (run resets and
            // editor cleanup can leave stale references in the stack).
            while (stack.Count > 0 && go == null) go = stack.Pop();
            if (go != null)
            {
                go.SetActive(true);
            }
            else
            {
                go = new GameObject("Fx_" + key);
                go.transform.SetParent(Root, false);
                Created.TryGetValue(key, out int created);
                Created[key] = created + 1;
            }
            Active.TryGetValue(key, out int active);
            Active[key] = active + 1;
            return go;
        }

        public static void Return(string key, GameObject go)
        {
            if (go == null || !go.activeSelf) return;   // never double-return
            Active.TryGetValue(key, out int active);
            Active[key] = Mathf.Max(0, active - 1);
            if (!Pools.TryGetValue(key, out Stack<GameObject> stack))
            {
                stack = new Stack<GameObject>();
                Pools[key] = stack;
            }
            Caps.TryGetValue(key, out int cap);
            if (cap == 0) cap = 16;
            if (stack.Count >= cap)
            {
                Object.Destroy(go);
                Created.TryGetValue(key, out int created);
                Created[key] = Mathf.Max(0, created - 1);
                return;
            }
            go.SetActive(false);
            go.transform.SetParent(Root, false);
            stack.Push(go);
        }

        public static int ActiveCount(string key) => Active.TryGetValue(key, out int n) ? n : 0;

        public static int CreatedCount(string key) => Created.TryGetValue(key, out int n) ? n : 0;

        public static int PooledCount(string key) => Pools.TryGetValue(key, out Stack<GameObject> s) ? s.Count : 0;

        /// <summary>Clears every pooled object (used when leaving a run / in tests).</summary>
        public static void Clear()
        {
            foreach (Stack<GameObject> stack in Pools.Values)
            {
                while (stack.Count > 0) Object.Destroy(stack.Pop());
            }
            Pools.Clear();
            Active.Clear();
            Created.Clear();
        }

#if UNITY_EDITOR
        /// <summary>Editor-tool cleanup: destroys pooled and live objects immediately.</summary>
        public static void ClearImmediate()
        {
            foreach (Stack<GameObject> stack in Pools.Values)
                while (stack.Count > 0) Object.DestroyImmediate(stack.Pop());
            Pools.Clear();
            Active.Clear();
            Created.Clear();
            if (_root != null)
                for (int i = _root.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(_root.GetChild(i).gameObject);
        }
#endif
    }
}
