#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D.Tools
{
    [CreateAssetMenu(menuName = "Bus Puzzle 3D/Tool Recording")]
    public sealed class LevelToolRecording : ScriptableObject
    {
        [Serializable]
        public sealed class Step
        {
            public int carId;
            public float gameTime;
            public bool movedToSlot;
        }

        public LevelData sourceLevel;
        [HideInInspector] public string levelSnapshot;
        public int randomSeed;
        public List<Step> steps = new List<Step>();
    }
}
#endif
