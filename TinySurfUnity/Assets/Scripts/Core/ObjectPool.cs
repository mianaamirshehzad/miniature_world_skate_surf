using System.Collections.Generic;
using UnityEngine;

namespace TinySurf.Core
{
    /// <summary>
    /// Lightweight generic GameObject pool to eliminate runtime GC allocations
    /// on mobile and WebGL targets (60 fps budget).
    /// </summary>
    public class ObjectPool : MonoBehaviour
    {
        [System.Serializable]
        public struct PoolEntry
        {
            public string key;
            public GameObject prefab;
            public int initialSize;
        }

        [SerializeField] private List<PoolEntry> entries = new List<PoolEntry>();

        private readonly Dictionary<string, Queue<GameObject>> _pools = new Dictionary<string, Queue<GameObject>>();
        private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();

        private void Awake()
        {
            foreach (var entry in entries)
            {
                if (entry.prefab == null || string.IsNullOrEmpty(entry.key)) continue;
                RegisterPool(entry.key, entry.prefab, entry.initialSize);
            }
        }

        public void RegisterPool(string key, GameObject prefab, int initialSize)
        {
            if (_pools.ContainsKey(key)) return;

            var queue = new Queue<GameObject>(initialSize);
            _pools[key] = queue;
            _prefabs[key] = prefab;

            for (int i = 0; i < initialSize; i++)
            {
                GameObject instance = Instantiate(prefab, transform);
                instance.SetActive(false);
                queue.Enqueue(instance);
            }
        }

        public GameObject Spawn(string key, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (!_pools.TryGetValue(key, out var queue))
            {
                Debug.LogWarning($"[ObjectPool] Missing pool key: {key}");
                return null;
            }

            GameObject obj = queue.Count > 0 ? queue.Dequeue() : Instantiate(_prefabs[key], transform);
            obj.transform.SetParent(parent != null ? parent : transform, false);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.SetActive(true);
            return obj;
        }

        public void Despawn(string key, GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            obj.transform.SetParent(transform, false);

            if (_pools.TryGetValue(key, out var queue))
            {
                queue.Enqueue(obj);
            }
            else
            {
                Destroy(obj);
            }
        }
    }
}
