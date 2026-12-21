using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>
    /// Reusable pool for Components (enemy bodies, effect drivers, ...). Released items are
    /// deactivated and kept for the next <see cref="Get"/>; destroyed items are skipped.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        readonly Func<T> _factory;
        readonly Stack<T> _idle = new Stack<T>();
        readonly HashSet<T> _idleSet = new HashSet<T>();
        int _active;

        public ObjectPool(Func<T> factory, int prewarm = 0)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            for (int i = 0; i < prewarm; i++)
            {
                T item = _factory();
                if (item == null) continue;
                Release(item);
            }
        }

        /// <summary>Items currently rented out.</summary>
        public int ActiveCount => _active;

        /// <summary>How many times a pooled item was handed out instead of a new one being created.</summary>
        public int ReusedCount { get; private set; }

        /// <summary>Items waiting in the pool.</summary>
        public int IdleCount => _idle.Count;

        /// <summary>Rents an item: reuses an idle one when possible, otherwise calls the factory.</summary>
        public T Get()
        {
            while (_idle.Count > 0)
            {
                T pooled = _idle.Pop();
                _idleSet.Remove(pooled);
                if (!IsAlive(pooled)) continue;
                ReusedCount++;
                _active++;
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            T created = _factory();
            if (created != null) _active++;
            return created;
        }

        /// <summary>Returns an item: deactivates it and keeps it for later. Double releases are ignored.</summary>
        public void Release(T item)
        {
            if (!IsAlive(item)) return;
            if (!_idleSet.Add(item)) return;
            if (_active > 0) _active--;
            item.gameObject.SetActive(false);
            _idle.Push(item);
        }

        // Unity's fake null: cast to Object so the overloaded operator is used inside a generic.
        static bool IsAlive(T item) => (UnityEngine.Object)item != null;
    }
}
