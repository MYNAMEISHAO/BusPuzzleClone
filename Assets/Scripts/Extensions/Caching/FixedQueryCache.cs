using System;

namespace BusPuzzle3D.Caching
{
    // Direct-mapped cache: collisions replace entries, but full key equality prevents false hits.
    // No expiry timer or per-frame maintenance. Clear when the source data changes.
    public sealed class FixedQueryCache<TKey, TValue> where TKey : struct, IEquatable<TKey>
    {
        private struct Entry { internal bool Valid; internal TKey Key; internal TValue Value; }
        private readonly Entry[] entries;
        public FixedQueryCache(int capacity)
        {
            if (capacity <= 0 || (capacity & (capacity - 1)) != 0) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be a power of two.");
            entries = new Entry[capacity];
        }
        public bool TryGet(TKey key, out TValue value)
        {
            var entry = entries[key.GetHashCode() & (entries.Length - 1)];
            if (entry.Valid && entry.Key.Equals(key)) { value = entry.Value; return true; }
            value = default;
            return false;
        }
        public void Store(TKey key, TValue value) => entries[key.GetHashCode() & (entries.Length - 1)] = new Entry { Valid = true, Key = key, Value = value };
        public void Clear() => Array.Clear(entries, 0, entries.Length);
    }
}
