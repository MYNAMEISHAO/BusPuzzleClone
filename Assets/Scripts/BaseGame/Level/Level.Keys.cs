using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        [Header("Keys and locks")]
        [SerializeField] private KeyContainer keyContainer;
        public KeyContainer Keys
        {
            get
            {
                if (keyContainer == null)
                {
                    keyContainer = GetComponentInChildren<KeyContainer>(true);
                    if (keyContainer == null)
                    {
                        var root = new GameObject("Keys");
                        root.transform.SetParent(transform, false);
                        keyContainer = root.AddComponent<KeyContainer>();
                    }
                }
                return keyContainer;
            }
        }

        internal void OnCarParked(Car car)
        {
            Keys.OnCarParked(car);
            TriggerDispatchCheck();
        }

        private void OnDestroy() => keyContainer?.Clear();
    }
}
