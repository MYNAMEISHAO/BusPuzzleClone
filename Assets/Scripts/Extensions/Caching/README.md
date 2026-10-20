# Cache utilities

Main-thread utilities. There is no manager, update loop, reflection or factory delegate.

- `LookupCache<TKey, TValue>`: dictionary-backed reference/result lookup. `TryGet`, `Store`, `Remove`, `Clear`. A cached null is a valid hit. The owner must invalidate entries if components or ownership change.
- `FixedQueryCache<TKey, TValue>`: power-of-two fixed capacity, direct-mapped replacement. A hash collision may evict an entry but never return another key's value. Keys must implement exact equality and a matching hash. `Clear` when source data changes.
- `NativeBufferUtility.Ensure`: grow-only scratch NativeArray allocation (minimum 16, rounded to power of two). Growth discards old contents. Complete all jobs using the array before calling. The caller still owns disposal.

## Integrated owners

`ComponentCache` clears collider-owner lookup on subsystem registration and the existing level reset hook. `SimplePool` clears its reference lookups on subsystem registration and `ClearPool`; ordinary despawn retains valid references. `HumanStaticWallMap` clears its exact segment cache in `Rebuild`. ORCA and Motion use the same buffer-growth helper without changing job completion/disposal order.

```csharp
if (!cache.TryGet(key, out var value))
{
    value = Calculate(key);
    cache.Store(key, value);
}
// Owner explicitly invalidates after changing the source:
cache.Clear();
```

FlowField stamps, crowd snapshots, search snapshots and object pooling remain specialized. Do not cache changing activity/boarding flags as object-lifetime references. Do not use these managed caches inside Burst jobs.
