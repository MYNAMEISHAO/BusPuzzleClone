using Unity.Collections;
using UnityEngine;

namespace BusPuzzle3D.Caching
{
    public static class NativeBufferUtility
    {
        // Scratch buffer only: growing discards old contents. Complete users' jobs before calling.
        // Ownership and Dispose remain with the caller.
        public static void Ensure<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }
    }
}
