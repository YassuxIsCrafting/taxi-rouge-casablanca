using System.Collections.Generic;
using UnityEngine;

namespace GTA.Core
{
    /// <summary>Simple component pool for frequently spawned objects (pedestrians, traffic cars, projectiles, VFX).</summary>
    public sealed class ComponentPool<T> where T : Component
    {
        readonly T _prefab;
        readonly Transform _parent;
        readonly Stack<T> _inactive = new();
        public int CountInactive => _inactive.Count;

        public ComponentPool(T prefab, Transform parent, int prewarm = 0)
        {
            _prefab = prefab;
            _parent = parent;
            for (int i = 0; i < prewarm; i++) Release(Object.Instantiate(_prefab, _parent));
        }

        public T Get(Vector3 position, Quaternion rotation)
        {
            var item = _inactive.Count > 0 ? _inactive.Pop() : Object.Instantiate(_prefab, _parent);
            item.transform.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            item.gameObject.SetActive(false);
            _inactive.Push(item);
        }
    }
}
