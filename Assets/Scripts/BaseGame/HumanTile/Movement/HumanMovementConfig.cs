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
        [Min(0f)] public float avoidanceCooldown = .35f;
        [Min(.05f)] public float avoidanceTurnTimeout = .4f;
        [Min(1f)] public float returnTurnSpeed = 120f;
        [Min(.05f)] public float blockedRetryDelay = .2f;
        [Header("Score")]
        [Min(0f)] public float targetWeight = 4f;
        [Min(0f)] public float clearanceWeight = 6f;
        [Min(0f)] public float continuityWeight = 1.5f;
        [Min(0f)] public float separationWeight = 5f;
        [Min(0f)] public float crowdWeight = 3f;
        [Min(0f)] public float sideBiasWeight = .35f;

        [Header("Overlap Recovery")]
        [Tooltip("Maximum separation speed in world units per game second. Set to 0 to disable.")]
        [Min(0f)] public float overlapRecoverySpeed = .4f;
        [Tooltip("Total separation distance allowed per movement tick, shared by all neighbours.")]
        [Min(0f)] public float overlapMaxStep = .03f;
        [Tooltip("Maximum passes over overlapping colliders per movement tick.")]
        [Range(1, 8)] public int overlapRecoveryIterations = 4;

        [Header("Human Avoidance")]
        [Min(.1f)] public float separationRadius = .7f;
        [Min(.1f)] public float crowdProbeDistance = .8f;
        [Min(.1f)] public float crowdProbeRadius = .45f;
        public LayerMask humanMask;

        [Header("Hard Obstacles")]
        public LayerMask obstacleMask;
        [Min(0f)] public float collisionSkin = .03f;

        [Header("Speed Reduction")]
        [Range(0f, 1f)] public float turnSlowAmount = .6f;
        [Range(0f, 1f)] public float obstacleSlowAmount = .8f;
        [Range(0f, 1f)] public float crowdSlowAmount = .45f;

        [Header("Debug")]
        public bool debugMovement;
        public bool debugLogs = true;
        public bool debugSteeringSamples;
        public string debugHumanName;
    }
}
