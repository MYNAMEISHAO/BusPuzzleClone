using BusPuzzle3D.Caching;
using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
    public static class ComponentCache
    {
        private struct ColliderOwners { public TileHuman Human; public Car Car; }
        private static readonly LookupCache<Collider, ColliderOwners> colliderOwners = new LookupCache<Collider, ColliderOwners>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearColliderOwners() => colliderOwners.Clear();

        // Prefab colliders retain their owner while pooled. Clear on level reload;
        // do not cache enabled/boarding state, which changes during gameplay.
        private static ColliderOwners GetOwners(Collider collider)
        {
            if (collider == null) return default;
            if (!colliderOwners.TryGet(collider, out var owners))
            {
                owners = new ColliderOwners { Human = collider.GetComponentInParent<TileHuman>(),
                    Car = collider.GetComponentInParent<Car>() };
                colliderOwners.Store(collider, owners);
            }
            return owners;
        }

        public static TileHuman HumanOwner(Collider collider) => GetOwners(collider).Human;
        public static Car CarOwner(Collider collider) => GetOwners(collider).Car;

        public static T[] Collect<T>(Transform root) where T:Component
        {
            var list=new List<T>();
            Collect(root,list);
            return list.ToArray();
        }
        static void Collect<T>(Transform root,List<T> list) where T:Component
        {
            list.AddRange(root.GetComponents<T>());
            for(int i=0;i<root.childCount;i++)
                Collect(root.GetChild(i),list);
        }
    }
}
