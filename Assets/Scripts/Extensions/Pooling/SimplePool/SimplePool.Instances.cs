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
        /// The Pool class represents the pool for a particular prefab.
        /// </summary>
        public class Pool
        {
            // We append an id to the name of anything we instantiate.
            // This is purely cosmetic.
            private int m_NextId = 1;

            // The structure containing our inactive objects.
            // Why a Stack and not a List? Because we'll never need to
            // pluck an object from the start or middle of the array.
            // We'll always just grab the last one, which eliminates
            // any need to shuffle the objects around in memory.
            private readonly Queue<GameObject> m_Inactive;
            //A Hashset which contains all unique object ids from the instantiated GameObjects
            //so we know which GameObject is a member of this pool.
#if UNITY_6000_5_OR_NEWER
            public readonly HashSet<EntityId> m_MemberIDs;
#else
            public readonly HashSet<int> m_MemberIDs;
#endif

            // The prefab that we are pooling
            private readonly GameObject m_Prefab;

            public int StackCount => m_Inactive.Count;

            // Constructor
            public Pool(GameObject prefab, int initialQty)
            {
                m_Prefab = prefab;
                // If Stack uses a linked list internally, then this
                // whole initialQty thing is a placebo that we could
                // strip out for more minimal code. But it can't *hurt*.
                m_Inactive = new Queue<GameObject>(initialQty);
#if UNITY_6000_5_OR_NEWER
                m_MemberIDs = new HashSet<EntityId>();
#else
                m_MemberIDs = new HashSet<int>();
#endif
            }

            public void Preload(int initialQty, Transform parent = null)
            {
                for (int i = 0; i < initialQty; i++)
                {
                    // instantiate a whole new object.
                    GameObject obj = Object.Instantiate(m_Prefab, parent);
                    obj.name = $"{m_Prefab.name} ({m_NextId++})";

                    // Add the unique GameObject ID to our MemberHashset so we know this GO belongs to us.
                    m_MemberIDs.Add(obj.GetPoolId());

                    obj.SetActive(false);

                    m_Inactive.Enqueue(obj);
                }
            }

            // Spawn an object from our pool
            public GameObject Spawn(Vector3 pos, Quaternion rot)
            {
                while (true)
                {
                    GameObject obj;
                    if (m_Inactive.Count == 0)
                    {
                        // We don't have an object in our pool, so we
                        // instantiate a whole new object.
                        obj = Object.Instantiate(m_Prefab, pos, rot);
                        obj.name = $"{m_Prefab.name} ({m_NextId++})";

                        // Add the unique GameObject ID to our MemberHashset so we know this GO belongs to us.
                        m_MemberIDs.Add(obj.GetPoolId());
                    }
                    else
                    {
                        // Grab the last object in the inactive array
                        obj = m_Inactive.Dequeue();

                        if (obj == null)
                        {
                            // The inactive object we expected to find no longer exists.
                            // The most likely causes are:
                            //   - Someone calling Destroy() on our object
                            //   - A scene change (which will destroy all our objects).
                            //     NOTE: This could be prevented with a DontDestroyOnLoad
                            //	   if you really don't want this.
                            // No worries -- we'll just try the next one in our sequence.

                            continue;
                        }
                    }
                    obj.transform.SetPositionAndRotation(pos, rot);
                    obj.SetActive(true);
                    return obj;
                }
            }
            // Spawn an object from our pool
            public GameObject Spawn(Vector3 pos, Quaternion rot, Transform parent)
            {
                while (true)
                {
                    GameObject obj;
                    if (m_Inactive.Count == 0)
                    {
                        // We don't have an object in our pool, so we
                        // instantiate a whole new object.
                        obj = Object.Instantiate(m_Prefab, pos, rot, parent);
                        obj.name = $"{m_Prefab.name} ({m_NextId++})";

                        // Add the unique GameObject ID to our MemberHashset so we know this GO belongs to us.
                        m_MemberIDs.Add(obj.GetPoolId());
                    }
                    else
                    {
                        // Grab the last object in the inactive array
                        obj = m_Inactive.Dequeue();

                        if (obj == null)
                        {
                            // The inactive object we expected to find no longer exists.
                            // The most likely causes are:
                            //   - Someone calling Destroy() on our object
                            //   - A scene change (which will destroy all our objects).
                            //     NOTE: This could be prevented with a DontDestroyOnLoad
                            //	   if you really don't want this.
                            // No worries -- we'll just try the next one in our sequence.

                            continue;
                        }
                    }
                    obj.transform.SetPositionAndRotation(pos, rot);
                    obj.GetCachedTransform().SetParent(parent);
                    obj.SetActive(true);
                    return obj;
                }
            }

            public T Spawn<T>(Vector3 pos, Quaternion rot) where T : Component
            {
                return Spawn(pos, rot).GetCachedComponent<T>();
            }
            public T Spawn<T>(Vector3 pos, Quaternion rot, Transform parent) where T : Component
            {
                return Spawn(pos, rot, parent).GetCachedComponent<T>();
            }

            //public void ManuelPush(GameObject obj)
            //{
            //    inactive.Push(obj);
            //}
            // Return an object to the inactive pool.
            public void DeSpawnGameObject(GameObject obj)
            {
                if (!obj.activeSelf)
                    return;
                obj.SetActive(false);
                // Since Stack doesn't have a Capacity member, we can't control
                // the growth factor if it does have to expand an internal array.
                // On the other hand, it might simply be using a linked list
                // internally.  But then, why does it allow us to specify a size
                // in the constructor? Maybe it's a placebo? Stack is weird.
                m_Inactive.Enqueue(obj);
            }
        }

    }
}
