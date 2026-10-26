using System;
using UnityEngine;

namespace BusPuzzle3D
{
    [Serializable]
    public sealed class MapKeyData
    {
        public int x, y;
        public int width = 5, height = 4;
        public RectInt Bounds => new RectInt(x, y, width, height);
        public MapKeyData Copy() => new MapKeyData { x = x, y = y, width = width, height = height };
    }
}
