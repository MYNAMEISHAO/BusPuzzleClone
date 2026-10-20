using System.Collections.Generic;

namespace BusPuzzle3D.Caching
{
    // Main-thread cache. The owner decides when values become stale, including cached nulls.
    public sealed class LookupCache<TKey, TValue>
    {
        private readonly Dictionary<TKey, TValue> entries;
        public LookupCache(int capacity = 0) => entries = new Dictionary<TKey, TValue>(capacity);
        public int Count => entries.Count;
        public bool TryGet(TKey key, out TValue value) => entries.TryGetValue(key, out value);
        public void Store(TKey key, TValue value) => entries[key] = value;
        public bool Remove(TKey key) => entries.Remove(key);
        public void Clear() => entries.Clear();
    }
}
