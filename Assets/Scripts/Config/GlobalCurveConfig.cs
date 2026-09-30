using UnityEngine;

namespace BusPuzzle3D
{
    [CreateAssetMenu(
        fileName = "GlobalCurveConfig",
        menuName = "Bus Puzzle/Global Curve Config")]
    public class GlobalCurveConfig : ScriptableObject
    {
        private const string ResourcePath = "Configs/GlobalCurveConfig";

        private static GlobalCurveConfig instance;

        public static GlobalCurveConfig Instance
        {
            get
            {
                if (instance != null)
                    return instance;

                instance = Resources.Load<GlobalCurveConfig>(ResourcePath);

                if (instance == null)
                {
                    throw new System.InvalidOperationException(
                        "Không tìm thấy GlobalCurveConfig tại " +
                        "Assets/Resources/Configs/GlobalCurveConfig.asset");
                }

                return instance;
            }
        }

        [Header("Car Pull Out")]
        [Tooltip("Normalized time to reverse arc progress. Keep a non-decreasing curve from (0, 0) to (1, 1).")]
        [SerializeField] private AnimationCurve carPullOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public AnimationCurve CarPullOutCurve => carPullOutCurve;

        // Reset cache khi vào Play, kể cả khi tắt Domain Reload.
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            instance = null;
        }
    }
}
