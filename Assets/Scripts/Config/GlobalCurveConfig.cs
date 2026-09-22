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

        [Header("Human Movement")]
        [Tooltip("Trục X (0->1) là Góc lệch (0->180 độ). Trục Y là Hệ số nhân tốc độ xoay.")]
        [SerializeField] private AnimationCurve humanTurnSpeedCurve = AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1.5f);

        // Bạn có thể thêm nhiều loại Curve khác ở đây sau này (ví dụ: Curve nhảy lên xe, Curve xe chạy...)
        // [SerializeField] private AnimationCurve carAccelerationCurve;

        [Header("Car Pull Out")]
        [Tooltip("Normalized time to reverse arc progress. Keep a non-decreasing curve from (0, 0) to (1, 1).")]
        [SerializeField] private AnimationCurve carPullOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public AnimationCurve CarPullOutCurve => carPullOutCurve;
        public AnimationCurve HumanTurnSpeedCurve => humanTurnSpeedCurve;

        // Reset cache khi vào Play, kể cả khi tắt Domain Reload.
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            instance = null;
        }
    }
}