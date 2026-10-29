using System;
using UnityEngine;

namespace BusPuzzle3D
{
    [Serializable]
    public sealed class GlassHouseData
    {
        public int x, y;
        public int width = 2, height = 2;
        [Min(1)] public int requiredBoarded = 5;
        public RectInt Bounds => new RectInt(x, y, width, height);
        public GlassHouseData Copy() => new GlassHouseData
        {
            x = x, y = y, width = width, height = height, requiredBoarded = requiredBoarded
        };
    }
}
