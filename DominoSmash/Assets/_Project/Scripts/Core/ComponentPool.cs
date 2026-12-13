using System;
using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Core
{
    /// <summary>
    /// Pool for components on reusable GameObjects. Avoids instantiate/destroy churn (and the GC and
    /// physics-broadphase spikes that come with it) for debris, VFX, audio voices and projectiles.
    /// </summary>
    public sealed class ComponentPool<T> where T : Component
    {
        private readonly Stack<T> _free = new Stack<T>();
        private readonly HashSet<T> _active = new HashSet<T>();
        private readonly Func<T> _factory;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;
        private readonly int _maxSize;

        public ComponentPool(Func<T> factory, Action<T> onGet = null, Action<T> onRelease = null, int maxSize = 512)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _onGet = onGet;
            _onRelease = onRelease;
            _maxSize = maxSize;
        }

        public int ActiveCount => _active.Count;
        public int FreeCount => _free.Count;
        public IReadOnlyCollection<T> Active => _active;

        public void Prewarm(int count)
        {
            var temp = new List<T>(count);
            for (int i = 0; i < count; i++) temp.Add(Get());
            for (int i = 0; i < temp.Count; i++) Release(temp[i]);
        }

        public T Get()
        {
            T item = null;
            while (_free.Count > 0 && item == null) item = _free.Pop();
            if (item == null) item = _factory();
            _active.Add(item);
            _onGet?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !_active.Remove(item)) return;
            _onRelease?.Invoke(item);
            if (_free.Count < _maxSize)
            {
                _free.Push(item);
            }
            else
            {
                UnityEngine.Object.Destroy(item.gameObject);
            }
        }

        public void ReleaseAll()
        {
            if (_active.Count == 0) return;
            var snapshot = new List<T>(_active);
            for (int i = 0; i < snapshot.Count; i++) Release(snapshot[i]);
        }

        public void Clear(bool destroyObjects)
        {
            if (destroyObjects)
            {
                foreach (T item in _active)
                {
                    if (item != null) UnityEngine.Object.Destroy(item.gameObject);
                }

                while (_free.Count > 0)
                {
                    T item = _free.Pop();
                    if (item != null) UnityEngine.Object.Destroy(item.gameObject);
                }
            }

            _active.Clear();
            _free.Clear();
        }
    }
}
