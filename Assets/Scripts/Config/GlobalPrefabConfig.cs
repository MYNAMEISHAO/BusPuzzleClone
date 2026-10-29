using UnityEngine;

namespace BusPuzzle3D
{
    [CreateAssetMenu(
        fileName = "GlobalPrefabConfig",
        menuName = "Bus Puzzle/Global Prefab Config")]
    public class GlobalPrefabConfig : ScriptableObject
    {
        private const string ResourcePath = "Configs/GlobalPrefabConfig";

        private static GlobalPrefabConfig instance;

        public static GlobalPrefabConfig Instance
        {
            get
            {
                if (instance != null)
                    return instance;

                instance = Resources.Load<GlobalPrefabConfig>(ResourcePath);

                if (instance == null)
                {
                    throw new System.InvalidOperationException(
                        "Không tìm thấy GlobalPrefabConfig tại " +
                        "Assets/Resources/Configs/GlobalPrefabConfig.asset");
                }

                return instance;
            }
        }

        [Header("Level")]
        [SerializeField] private Level levelPrefab;

        [Header("Entities")]
        [SerializeField] private TileHuman humanPrefab;
        [SerializeField] private Car carPrefab;
        [SerializeField] private WaitSlot waitSlotPrefab;
        [SerializeField] private GameObject keyPrefab;
        [SerializeField] private Lock lockPrefab;
        [SerializeField] private ParticleSystem lockSmokeBurstPrefab;
        [SerializeField] private ParticleSystem lockChainBurstPrefab;
        [SerializeField] private RuntimeAnimatorController lockReactionController;
        [SerializeField] private GlassHouse glassHousePrefab;

        [Header("Containers")]
        [SerializeField] private CarLine carLinePrefab;

        public Level LevelPrefab => levelPrefab;
        public TileHuman HumanPrefab => humanPrefab;
        public Car CarPrefab => carPrefab;
        public CarLine CarLinePrefab => carLinePrefab;
        public WaitSlot WaitSlotPrefab => waitSlotPrefab;
        public GameObject KeyPrefab => keyPrefab;
        public Lock LockPrefab => lockPrefab;
        public ParticleSystem LockSmokeBurstPrefab => lockSmokeBurstPrefab;
        public ParticleSystem LockChainBurstPrefab => lockChainBurstPrefab;
        public RuntimeAnimatorController LockReactionController => lockReactionController;
        public GlassHouse GlassHousePrefab => glassHousePrefab;

        // Reset cache khi vào Play, kể cả khi tắt Domain Reload.
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            instance = null;
        }
    }
}
