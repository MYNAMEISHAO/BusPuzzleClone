using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        [Header("Glass Houses")]
        [SerializeField] private GlassHouseContainer glassHouseContainer;

        public GlassHouseContainer GlassHouses
        {
            get
            {
                if (glassHouseContainer != null) return glassHouseContainer;
                glassHouseContainer = GetComponentInChildren<GlassHouseContainer>(true);
                if (glassHouseContainer != null) return glassHouseContainer;
                var root = new GameObject("GlassHouses");
                root.transform.SetParent(transform, false);
                glassHouseContainer = root.AddComponent<GlassHouseContainer>();
                return glassHouseContainer;
            }
        }
    }
}
