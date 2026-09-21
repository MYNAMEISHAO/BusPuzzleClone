//// LEGACY RVO: preserved for existing scene references only.
//// HumanLocalMovement now uses Unity NavMeshAgent + NavMeshObstacle.
//// This component deliberately never advances RVO.Simulator.
//using UnityEngine;

//namespace BusPuzzle3D
//{
//    [AddComponentMenu("")]
//    public class RVOController : MonoBehaviour
//    {
//        public static RVOController Instance { get; private set; }
//        [Header("LEGACY RVO - unused by NavMesh movement")]
//        public float neighborDist = 2f;
//        public int maxNeighbors = 24;
//        public float timeHorizon = 1f;
//        public float radius = 0.35f;
//        public float maxSpeed = 5f;

//        private void Awake()
//        {
//            Instance = this;
//            enabled = false;
//        }

//        // Compatibility only. Do not create a controller for NavMesh humans.
//        public static RVOController EnsureInstance() => Instance;
//        public void InitRVO() { enabled = false; }
//        private void OnDestroy() { if (Instance == this) Instance = null; }
//    }
//}
