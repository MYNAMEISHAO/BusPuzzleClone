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
    }
}
