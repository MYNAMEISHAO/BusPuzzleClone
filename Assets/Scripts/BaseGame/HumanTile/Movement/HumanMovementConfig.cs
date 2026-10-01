using System;
using UnityEngine;

namespace BusPuzzle3D
{
    [Serializable]
    public class HumanMovementConfig
    {
        [Header("Movement")]
        [Min(.1f)] public float maxSpeed = 5f;
        [Min(.1f)] public float minSpeed = .8f;
        [Min(.1f)] public float acceleration = 8f;
        [Min(.01f)] public float startupDuration = .2f;
        [Min(1f)] public float rotationSpeed = 720f;
        [Min(.1f)] public float directionSmooth = 12f;

        [Header("Grid Guide")]
        [Min(.01f)] public float waypointReachDistance = .12f;

        [Header("Direction Search")]
        [Min(5)] public int sampleCount = 25;
        [Range(10f, 180f)] public float maxAngle = 170f;
        [Min(.1f)] public float lookAhead = 1.2f;
        [Min(.01f)] public float probeRadius = .18f;
        [Min(0f)] public float probeHeight = .5f;

        [Header("Reactive Avoidance")]
        [Min(0f)] public float forwardReactionTime = .15f;
        [Tooltip("Shared interval for forward avoidance and lateral separation checks.")]
        [Min(0f)] public float avoidanceCooldown = .1f;
        [Header("Score")]
        [Min(0f)] public float targetWeight = 4f;
        [Min(0f)] public float clearanceWeight = 6f;
        [Min(0f)] public float continuityWeight = 1.5f;
        [Tooltip("Separation score weight and lateral steering strength. Zero disables lateral separation.")]
        [Min(0f)] public float separationWeight = 5f;
        [Min(0f)] public float crowdWeight = 3f;
        [Min(0f)] public float sideBiasWeight = .35f;

        [Header("Overlap Escape")]
        [Tooltip("Wait in game seconds after overlap is first detected before testing escape steps.")]
        [Min(0f)] public float overlapWaitTime = .2f;
        [Tooltip("World-space distance of the simulated escape step. The human walks this distance normally.")]
        [Min(.01f)] public float overlapEscapeStep = .5f;

        [Header("Human Avoidance")]
        [Tooltip("Neighbour search radius, also used to fade lateral separation near the boarding zone.")]
        [Min(.1f)] public float separationRadius = .7f;
        [Min(.1f)] public float crowdProbeDistance = .8f;
        [Min(.1f)] public float crowdProbeRadius = .45f;
        public LayerMask humanMask;

        [Header("Hard Obstacles")]
        [Tooltip("Game seconds between movement safety casts on the same heading. Direction or grid changes require a fresh cast. Zero checks every movement tick.")]
        [Min(0f)] public float coolDownCast = .1f;
        public LayerMask obstacleMask;
        [Min(0f)] public float collisionSkin = .03f;

        [Header("Speed Reduction")]
        [Range(0f, 1f)] public float turnSlowAmount = .6f;
        [Range(0f, 1f)] public float obstacleSlowAmount = .8f;

        [Header("Debug")]
        public bool debugMovement;
        public bool debugSteeringSamples;
        public string debugHumanName;
    }
}
