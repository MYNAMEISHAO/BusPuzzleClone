using UnityEngine;
namespace BusPuzzle3D
{
    // Retains the existing component GUID so authored prefabs migrate without missing scripts.
    [DisallowMultipleComponent, AddComponentMenu("Bus Puzzle/Human ORCA Settings")]
    public sealed class HumanSteeringSolver : MonoBehaviour
    {
        [Min(.05f), Tooltip("Prediction horizon in game seconds.")]
        public float timeHorizon = .8f;
        [Min(.1f), Tooltip("Neighbour search distance at unit Human scale.")]
        public float neighbourDistance = 3f;
        [Range(1, 32)] public int maxNeighbours = 16;
        [Min(.01f), Tooltip("ORCA disc radius at unit Human scale. Should match the visible footprint.")]
        public float agentRadius = .3f;

        [Header("Lateral Spacing")]
        [Min(1f), Tooltip("Desired lateral spacing as a multiple of the combined Human radii.")]
        public float lateralSpacing = 1.6f;
        [Range(0f, 1f), Tooltip("Sideways preference relative to forward speed. Zero disables spreading.")]
        public float lateralSpreadStrength = .45f;

        [Header("Stuck Recovery")]
        [Min(0f), Tooltip("Game seconds without movement before bypassing ORCA until entering another grid cell. Zero disables this check.")]
        public float stuckTimeout = 1f;

        [Header("Overlap Recovery")]
        [Min(.01f), Tooltip("Thời gian (giây) mong muốn để thoát khỏi trạng thái chồng lấp. Càng lớn đẩy càng mềm.")]
        public float overlapRecoveryTime = 0.5f;
        [Min(0f), Tooltip("Vận tốc tương đối tối đa để tách nhau. Giá trị 0 là vô hạn.")]
        public float maxOverlapRecoverySpeed = 2f;
    }
}
