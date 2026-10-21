using System;
using UnityEngine;
using System.Collections.Generic;
using Component = UnityEngine.Component;
using Object = UnityEngine.Object;
namespace TW.Utility.DesignPattern
{
    public static partial class SimplePool
    {
        /// <summary>
        /// Spawns a copy of the specified prefab (instantiating one if required).
        /// NOTE: Remember that Awake() or Start() will only run on the very first
        /// spawn and that member variables won't get reset.  OnEnable will run
        /// after spawning -- but remember that toggling IsActive will also
        /// call that function.
        /// </summary>
        ///
        public static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot)
        {
            Init(prefab);

            return pools[prefab.GetPoolId()].Spawn(pos, rot);
        }

        public static GameObject Spawn(GameObject prefab)
        {
            return Spawn(prefab, Vector3.zero, Quaternion.identity);
        }

        public static T Spawn<T>(T prefab) where T : Component
        {
            return Spawn(prefab, Vector3.zero, Quaternion.identity);
        }

        public static T Spawn<T>(T prefab, Transform parent) where T : Component
        {
            return Spawn(prefab, Vector3.zero, parent);
        }

        public static T Spawn<T>(T prefab, Vector3 pos, Quaternion rot) where T : Component
        {
            Init(prefab.gameObject);
            return pools[prefab.gameObject.GetPoolId()].Spawn<T>(pos, rot);
        }

        public static T Spawn<T>(T prefab, Vector3 pos, Quaternion rot, Transform parent) where T : Component
        {
            Init(prefab.gameObject);
            return pools[prefab.gameObject.GetPoolId()].Spawn<T>(pos, rot, parent);
        }

        public static T Spawn<T>(T prefab, Vector3 pos) where T : Component
        {
            Init(prefab.gameObject);
            // Lấy thẳng rotation từ prefab truyền xuống
            return pools[prefab.gameObject.GetPoolId()].Spawn<T>(pos, prefab.transform.rotation);
        }

        public static T Spawn<T>(T prefab, Vector3 pos, Transform parent) where T : Component
        {
            Init(prefab.gameObject);
            return pools[prefab.gameObject.GetPoolId()].Spawn<T>(pos, prefab.transform.rotation, parent);
        }

        /// <summary>
        /// DeSpawnGameObject the specified gameobject back into its pool.
        /// </summary>
        public static void DeSpawn(GameObject obj)
        {
            Pool p = null;
            foreach (var pool in pools.Values)
            {
                if (pool.m_MemberIDs.Contains(obj.GetPoolId()))
                {
                    p = pool;
                    break;
                }
            }

            if (p == null)
            {
                Object.Destroy(obj);
            }
            else
            {
                p.DeSpawnGameObject(obj);
                obj.transform.SetParent(GetRootGameObject());
            }
        }

        public static int GetStackCount(GameObject prefab)
        {
            if (pools == null)
            {
#if UNITY_6000_5_OR_NEWER
                pools = new Dictionary<EntityId, Pool>();
#else
                pools = new Dictionary<int, Pool>();
#endif
            }
            if (prefab == null) return 0;
            return pools.ContainsKey(prefab.GetPoolId()) ? pools[prefab.GetPoolId()].StackCount : 0;
        }

        public static void ClearPool()
        {
            if (pools != null)
            {
                pools.Clear();
            }
        }

    }
}
