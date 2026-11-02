using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        [Header("Board Obstacles")]
        [UnityEngine.Serialization.FormerlySerializedAs("glassHouseContainer")]
        [SerializeField] private ObstacleContainer obstacleContainer;

        public ObstacleContainer Obstacles
        {
            get
            {
                if (obstacleContainer != null) return obstacleContainer;
                obstacleContainer = GetComponentInChildren<ObstacleContainer>(true);
                if (obstacleContainer != null) return obstacleContainer;
                var root = new GameObject("Obstacles");
                root.transform.SetParent(transform, false);
                obstacleContainer = root.AddComponent<ObstacleContainer>();
                return obstacleContainer;
            }
        }
    }
}
