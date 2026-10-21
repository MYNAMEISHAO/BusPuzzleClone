using System;
using UnityEngine;
using System.Collections.Generic;
using Component = UnityEngine.Component;
using Object = UnityEngine.Object;

namespace TW.Utility.DesignPattern
{
    public static partial class SimplePool
    {
        // You can avoid resizing of the Stack's internal data by
        // setting this to a number equal to or greater to what you
        // expect most of your pool sizes to be.
        // Note, you can also use Preload() to set the initial size
        // of a pool -- this can be handy if only some of your pools
        // are going to be exceptionally large (for example, your bullets.)
        private const int DefaultPoolSize = 10;

        // Dictionary to store cached transforms for GameObjects
        private static readonly Dictionary<GameObject, Transform> CachedTransforms = new Dictionary<GameObject, Transform>();

        // Dictionary to store cached components for GameObjects
        private static readonly Dictionary<GameObject, Dictionary<Type, Component>> CachedComponents = new Dictionary<GameObject, Dictionary<Type, Component>>();

        private static Transform sRoot = null;

#if UNITY_6000_5_OR_NEWER
        private static Dictionary<EntityId, Pool> pools;
#else
        private static Dictionary<int, Pool> pools;

#endif
        /// <summary>
        /// Initialize our dictionary.
        /// </summary>
        private static void Init(GameObject prefab = null, int qty = DefaultPoolSize)
        {
            if (pools == null)
            {
#if UNITY_6000_5_OR_NEWER
                pools = new Dictionary<EntityId, Pool>();
#else
                pools = new Dictionary<int, Pool>();
#endif
            }

            if (prefab != null)
            {
                //changed from (prefab, Pool) to (int, Pool) which should be faster if we have
                //many different prefabs.
                var prefabID = prefab.GetPoolId();

                if (!pools.ContainsKey(prefabID))
                    pools[prefabID] = new Pool(prefab, qty);
            }
        }

        public static void PoolPreLoad(GameObject prefab, int qty, Transform newParent = null)
        {
            Init(prefab, 1);
            pools[prefab.GetPoolId()].Preload(qty, newParent);
        }

        /// <summary>
        /// If you want to preload a few copies of an object at the start
        /// of a scene, you can use this. Really not needed unless you're
        /// going to go from zero instances to 100+ very quickly.
        /// Could technically be optimized more, but in practice the
        /// Spawn/DeSpawnGameObject sequence is going to be pretty darn quick and
        /// this avoids code duplication.
        /// </summary>
        public static GameObject[] Preload(GameObject prefab, int qty = 1, Transform newParent = null)
        {
            Init(prefab, qty);
            // Make an array to grab the objects we're about to pre-spawn.
            var obs = new GameObject[qty];
            for (int i = 0; i < qty; i++)
            {
                obs[i] = Spawn(prefab, Vector3.zero, Quaternion.identity);
                if (newParent != null)
                    obs[i].transform.SetParent(newParent);
            }

            // Now despawn them all.
            for (int i = 0; i < qty; i++)
                DeSpawn(obs[i]);
            return obs;
        }

        private static Transform GetRootGameObject()
        {
            if (sRoot == null)
            {
                GameObject go = new GameObject();
                go.name = "PoolingRoot";
                sRoot = go.transform;
            }
            return sRoot;
        }

        // Helper method to get the cached component for a GameObject
        private static T GetCachedComponent<T>(this GameObject obj) where T : Component
        {
            if (!CachedComponents.ContainsKey(obj)) CachedComponents[obj] = new Dictionary<Type, Component>();
            if (!CachedComponents[obj].ContainsKey(typeof(T)))
                CachedComponents[obj].Add(typeof(T), obj.GetComponent<T>());
            return CachedComponents[obj][typeof(T)] as T;
        }

        // Helper method to get the cached transform for a GameObject
        private static Transform GetCachedTransform(this GameObject obj)
        {
            if (!CachedTransforms.ContainsKey(obj))
                CachedTransforms.Add(obj, obj.transform);
            return CachedTransforms[obj];
        }

#if UNITY_6000_5_OR_NEWER
        private static EntityId GetPoolId(this GameObject obj) => obj.GetEntityId();
#else
        private static int GetPoolId(this GameObject obj) => obj.GetInstanceID();
#endif

    }
}
